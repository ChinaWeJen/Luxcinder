param(
    [string]$RepoRoot = "",
    [string]$PreviewDir = ""
)
# Offline "AE-style" bake for NightmareContractSlashTrail.fx / BloodthirstySlashTrail.fx (2026-12-21, v2).
# Ribbon UV space: x = along arc (0 tail -> 1 head), y = across 0..1 (symmetric around y = 0.5).
# IMPORTANT: every map stores data in RGB only, alpha is ALWAYS opaque (255) - FNA/tML texture loading
# premultiplies RGB by alpha, so never put masks/data in the alpha channel.
#   ...TrailBed.png     (atlas 4x2, 256x128 cell, 8 frames, A=255)
#                       Nightmare: R=cloud shade  G=central void   B=nebula density
#                       Blood:     R=flow shade   G=clot mask      B=inner heat
#   ...TrailStrokes.png (same atlas, A=255)
#                       Nightmare: R=moon rim     G=jagged spine   B=lightning fissure
#                       Blood:     R=broken rim   G=blood strands  B=ember spine
#   ...TrailMask.png    (same atlas, A=255) R=coverage  G=stars / edge splash+droplets  B=1
#   ...TrailFlow.png    (single 256x128, A=255) RG=16-bit arc travel time  B=strand phase
#   ...TrailGlow.png    (same atlas, A=255) R=near halo  G=wide halo  B=core bloom (offline blurred)
if (-not $RepoRoot) { $RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..\..")).Path }
if (-not $PreviewDir) { $PreviewDir = [Environment]::GetFolderPath("Desktop") }
$src = @'
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

public sealed class TrailAtlas
{
    public byte[] Bed;
    public byte[] Strokes;
    public byte[] Mask;
    public byte[] Glow;
    public byte[] Flow;
}

public static class SlashTrailBakedMaps
{
    const int CW = 256;
    const int CH = 128;
    const int HH = CH / 2;
    const int COLS = 4;
    const int ROWS = 2;
    const int FRAMES = COLS * ROWS;
    const int AW = CW * COLS;
    const int AH = CH * ROWS;
    const double Tau = 6.283185307179586;
    const float FrameRate = 8.0f;

    // ---------------------------------------------------------------- basic helpers
    static float Clamp01(float v) { return v < 0f ? 0f : (v > 1f ? 1f : v); }
    static float Clamp(float v, float lo, float hi) { return v < lo ? lo : (v > hi ? hi : v); }
    static int ClampI(int v, int lo, int hi) { return v < lo ? lo : (v > hi ? hi : v); }
    static float Smooth(float t) { t = Clamp01(t); return t * t * (3f - 2f * t); }
    static float Lerp(float a, float b, float t) { return a + (b - a) * t; }
    static float SmoothStep(float a, float b, float x) { return Smooth((x - a) / (b - a)); }
    static float Fract(float v) { return v - (float)Math.Floor(v); }

    static float Hash(int x, int y, int seed)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            return (h & 0xFFFFFF) / 16777216f;
        }
    }

    static float ValueNoise(float x, float y, int seed)
    {
        int x0 = (int)Math.Floor(x), y0 = (int)Math.Floor(y);
        float fx = Smooth(x - x0), fy = Smooth(y - y0);
        float a = Hash(x0, y0, seed), b = Hash(x0 + 1, y0, seed);
        float c = Hash(x0, y0 + 1, seed), d = Hash(x0 + 1, y0 + 1, seed);
        return Lerp(Lerp(a, b, fx), Lerp(c, d, fx), fy);
    }

    static float Fbm(float x, float y, int seed, int octaves)
    {
        float sum = 0f, amp = 0.5f, norm = 0f;
        for (int i = 0; i < octaves; i++)
        {
            sum += ValueNoise(x, y, seed + i * 19) * amp;
            norm += amp;
            x = x * 2.03f + 1.37f; y = y * 2.01f - 0.71f; amp *= 0.5f;
        }
        return sum / norm;
    }

    static float[] BoxBlur(float[] src, int w, int h, int radius)
    {
        float[] tmp = new float[w * h];
        float[] dst = new float[w * h];
        float inv = 1f / (radius * 2 + 1);
        for (int y = 0; y < h; y++)
        {
            float acc = 0f;
            for (int k = -radius; k <= radius; k++) acc += src[y * w + ClampI(k, 0, w - 1)];
            for (int x = 0; x < w; x++)
            {
                tmp[y * w + x] = acc * inv;
                acc += src[y * w + ClampI(x + radius + 1, 0, w - 1)] - src[y * w + ClampI(x - radius, 0, w - 1)];
            }
        }
        for (int x = 0; x < w; x++)
        {
            float acc = 0f;
            for (int k = -radius; k <= radius; k++) acc += tmp[ClampI(k, 0, h - 1) * w + x];
            for (int y = 0; y < h; y++)
            {
                dst[y * w + x] = acc * inv;
                acc += tmp[ClampI(y + radius + 1, 0, h - 1) * w + x] - tmp[ClampI(y - radius, 0, h - 1) * w + x];
            }
        }
        return dst;
    }

    static float[] BlurSoft(float[] src, int w, int h, int radius, int passes)
    {
        float[] current = src;
        for (int p = 0; p < passes; p++)
            current = BoxBlur(current, w, h, radius);
        return current;
    }

    static void ExpandMirror(float[] half, float[] full)
    {
        for (int y = 0; y < HH; y++)
        {
            int rA = HH - 1 - y;
            int rB = HH + y;
            int hBase = y * CW;
            int fA = rA * CW;
            int fB = rB * CW;
            for (int x = 0; x < CW; x++)
            {
                float v = half[hBase + x];
                full[fA + x] = v;
                full[fB + x] = v;
            }
        }
    }

    // Data is stored in RGB with opaque alpha (FNA premultiplies RGB by alpha when loading PNG).
    static void WriteCellPixel(byte[] atlas, int frame, int px, int py, float r, float g, float b)
    {
        int col = frame % COLS;
        int row = frame / COLS;
        int ax = col * CW + px;
        int ay = row * CH + py;
        int idx = (ay * AW + ax) * 4;
        atlas[idx + 0] = (byte)Math.Round(Clamp01(b) * 255f);
        atlas[idx + 1] = (byte)Math.Round(Clamp01(g) * 255f);
        atlas[idx + 2] = (byte)Math.Round(Clamp01(r) * 255f);
        atlas[idx + 3] = 255;
    }

    static void WriteCellHalfSym(byte[] atlas, int frame, float[] r, float[] g, float[] b)
    {
        for (int y = 0; y < HH; y++)
        {
            int pyA = HH - 1 - y;
            int pyB = HH + y;
            int baseIdx = y * CW;
            for (int px = 0; px < CW; px++)
            {
                int i = baseIdx + px;
                WriteCellPixel(atlas, frame, px, pyA, r[i], g[i], b[i]);
                WriteCellPixel(atlas, frame, px, pyB, r[i], g[i], b[i]);
            }
        }
    }

    static void WriteFlowPixel(byte[] flow, int px, int py, float r, float g, float b)
    {
        int idx = (py * CW + px) * 4;
        flow[idx + 0] = (byte)Math.Round(Clamp01(b) * 255f);
        flow[idx + 1] = (byte)Math.Round(Clamp01(g) * 255f);
        flow[idx + 2] = (byte)Math.Round(Clamp01(r) * 255f);
        flow[idx + 3] = 255;
    }

    static void WriteFlowHalfSym(byte[] flow, int px, int y, float r, float g, float b)
    {
        int pyA = HH - 1 - y;
        int pyB = HH + y;
        WriteFlowPixel(flow, px, pyA, r, g, b);
        WriteFlowPixel(flow, px, pyB, r, g, b);
    }

    static void SaveBgra(byte[] buf, int w, int h, string path)
    {
        using (Bitmap bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb))
        {
            BitmapData d = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            Marshal.Copy(buf, 0, d.Scan0, buf.Length);
            bmp.UnlockBits(d);
            bmp.Save(path, ImageFormat.Png);
        }
    }

    // ---------------------------------------------------------------- line segments for fissures
    struct Seg { public float x1, y1, x2, y2, w; }

    static void RasterizeSegments(float[] crisp, float[] soft, List<Seg> segs)
    {
        for (int s = 0; s < segs.Count; s++)
        {
            Seg seg = segs[s];
            float minX = Math.Min(seg.x1, seg.x2) - seg.w * 4f;
            float maxX = Math.Max(seg.x1, seg.x2) + seg.w * 4f;
            float minY = Math.Min(seg.y1, seg.y2) - seg.w * 4f;
            float maxY = Math.Max(seg.y1, seg.y2) + seg.w * 4f;
            int x0 = ClampI((int)Math.Floor(minX), 0, CW - 1);
            int x1 = ClampI((int)Math.Ceiling(maxX), 0, CW - 1);
            int y0 = ClampI((int)Math.Floor(minY), 0, HH - 1);
            int y1 = ClampI((int)Math.Ceiling(maxY), 0, HH - 1);
            float vx = seg.x2 - seg.x1, vy = seg.y2 - seg.y1;
            float len2 = vx * vx + vy * vy;
            if (len2 < 1e-5f) continue;
            for (int py = y0; py <= y1; py++)
            {
                float cy = py + 0.5f;
                for (int px = x0; px <= x1; px++)
                {
                    float cx = px + 0.5f;
                    float t = ((cx - seg.x1) * vx + (cy - seg.y1) * vy) / len2;
                    t = Clamp01(t);
                    float dx = cx - (seg.x1 + vx * t);
                    float dy = cy - (seg.y1 + vy * t);
                    float dist = (float)Math.Sqrt(dx * dx + dy * dy);
                    float q = dist / seg.w;
                    float c1 = (float)Math.Exp(-q * q);
                    float q2 = dist / (seg.w * 3.6f);
                    float c2 = (float)Math.Exp(-q2 * q2) * 0.45f;
                    int idx = py * CW + px;
                    crisp[idx] = Math.Max(crisp[idx], c1);
                    soft[idx] = Math.Max(soft[idx], c2);
                }
            }
        }
    }

    static List<Seg> BuildCracks(int frame, int count, int seed, float xMin, float xMax, float cMin, float cMax, float baseWidth)
    {
        // Smooth periodic boil (only sin/cos of the frame phase): frames stay aligned instead of
        // teleporting, so the 8-frame crossfade reads as animated hand-drawn cracks, not double exposure.
        double ph = Tau * frame / FRAMES;
        float s = (float)Math.Sin(ph), co = (float)Math.Cos(ph);
        List<Seg> segs = new List<Seg>();
        for (int k = 0; k < count; k++)
        {
            float r1 = Hash(k, 1, seed), r2 = Hash(k, 2, seed), r3 = Hash(k, 3, seed);
            float r4 = Hash(k, 4, seed), r5 = Hash(k, 5, seed);
            // Stratified along-arc placement so the cracks spread across the crescent.
            float x0 = Lerp(xMin, xMax, (k + 0.5f) / count + (r1 - 0.5f) * 0.10f);
            float dir = (k % 2 == 0) ? 1f : -1f;
            float spanX = dir * (0.035f + 0.075f * r3);
            float cStart = 0.04f + 0.06f * r4;
            float cEnd = cMax - 0.10f + 0.10f * r5;
            if (cEnd > cMax) cEnd = cMax;
            int segCount = 5;
            float prevX = x0, prevC = cStart;
            float wBase = baseWidth * (0.85f + 0.45f * r3);
            for (int step = 1; step <= segCount; step++)
            {
                float t = step / (float)segCount;
                float wobX = ValueNoise(k * 3.1f + step * 1.7f + 0.50f * co, 7.7f + 0.45f * s + k, seed);
                float wobC = ValueNoise(k * 2.3f + step * 2.1f + 0.50f * s, 3.1f + 0.45f * co + k, seed + 37);
                float nx = x0 + spanX * t + (wobX - 0.5f) * 0.11f * (step < segCount ? 1f : 0.35f);
                float nc = cStart + (cEnd - cStart) * (float)Math.Pow(t, 0.82) + (wobC - 0.5f) * 0.16f * (float)Math.Sin(t * Math.PI);
                nx = Clamp(nx, 0.015f, 0.985f);
                nc = Clamp(nc, 0.035f, cMax);
                Seg seg;
                seg.x1 = prevX * CW; seg.y1 = prevC * HH;
                seg.x2 = nx * CW; seg.y2 = nc * HH;
                seg.w = wBase * Lerp(1.25f, 0.55f, t);
                segs.Add(seg);
                if (step == 2 || step == 3)
                {
                    float forkDir = Hash(k, 10 + step, seed) < 0.5f ? -1f : 1f;
                    float fx = Clamp(nx + forkDir * (0.05f + 0.06f * Hash(k, 20 + step, seed)), 0.015f, 0.985f);
                    float fc = Clamp(nc + 0.13f + 0.08f * Hash(k, 30 + step, seed), 0.035f, cMax);
                    Seg fork;
                    fork.x1 = nx * CW; fork.y1 = nc * HH;
                    fork.x2 = fx * CW; fork.y2 = fc * HH;
                    fork.w = seg.w * 0.72f;
                    segs.Add(fork);
                }
                prevX = nx; prevC = nc;
            }
        }
        return segs;
    }

    // ---------------------------------------------------------------- star / droplet dots
    static float DotField(float X, float C, float c, int frame, int seed, float cellPx, float presence, float cMin, float cMax, bool dropMode)
    {
        if (c < cMin || c > cMax) return 0f;
        double ph = Tau * frame / FRAMES;
        float s = (float)Math.Sin(ph), co = (float)Math.Cos(ph);
        int gx = (int)Math.Floor(X / cellPx);
        int gy = (int)Math.Floor(C / cellPx);
        float best = 0f;
        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                int cx = gx + dx, cy = gy + dy;
                float present = Hash(cx, cy, seed);
                if (present >= presence) continue;
                float jx = Hash(cx, cy, seed + 11), jy = Hash(cx, cy, seed + 23), bri = Hash(cx, cy, seed + 37);
                float pxp = (cx + 0.15f + 0.70f * jx) * cellPx + 1.25f * (float)Math.Sin(ph + bri * Tau);
                float pyp = (cy + 0.15f + 0.70f * jy) * cellPx + 1.15f * (float)Math.Cos(ph + bri * Tau * 1.3f) + (dropMode ? 1.0f * (float)Math.Sin(ph + bri * 5.1f) : 0f);
                if (pxp < 0f || pxp > CW || pyp < 0f || pyp > HH) continue;
                if (dropMode)
                {
                    float pointC = (pyp + 0.5f) / HH;
                    if (pointC < cMin || pointC > cMax) continue;
                }
                float ex = X - pxp, ey = C - pyp;
                float rad = dropMode ? (1.15f + 1.75f * bri * bri) : (1.30f + 2.50f * bri * bri);
                float d2 = dropMode ? (ex * ex + ey * ey * 0.38f) : (ex * ex + ey * ey);
                float q = (float)Math.Sqrt(d2) / rad;
                float dot = (float)Math.Exp(-q * q);
                float tw = dropMode
                    ? (0.62f + 0.38f * (float)Math.Sin(ph + bri * Tau * 1.9f))
                    : (0.58f + 0.42f * (float)Math.Sin(ph + bri * Tau * 2.7f));
                float val = dot * tw * (0.65f + 0.35f * bri);
                if (val > best) best = val;
            }
        }
        return Clamp01(best);
    }

    // ---------------------------------------------------------------- Nightmare Contract bake
    static TrailAtlas BuildNightmare()
    {
        TrailAtlas trail = new TrailAtlas();
        trail.Bed = new byte[AW * AH * 4];
        trail.Strokes = new byte[AW * AH * 4];
        trail.Mask = new byte[AW * AH * 4];
        trail.Glow = new byte[AW * AH * 4];
        trail.Flow = new byte[CW * CH * 4];

        float[] bedR = new float[CW * HH], bedG = new float[CW * HH], bedB = new float[CW * HH];
        float[] strR = new float[CW * HH], strG = new float[CW * HH], strB = new float[CW * HH];
        float[] mskR = new float[CW * HH], mskG = new float[CW * HH], mskB = new float[CW * HH];
        float[] inNear = new float[CW * HH], inWide = new float[CW * HH], inCore = new float[CW * HH];
        float[] fullNear = new float[CW * CH], fullWide = new float[CW * CH], fullCore = new float[CW * CH];
        float[] crackCrisp = new float[CW * HH], crackSoft = new float[CW * HH];

        for (int f = 0; f < FRAMES; f++)
        {
            double ph = Tau * f / FRAMES;
            float s = (float)Math.Sin(ph), co = (float)Math.Cos(ph);

            float[] bnd = new float[CW];
            for (int px = 0; px < CW; px++)
            {
                float x = (px + 0.5f) / CW;
                float n1 = Fbm(x * 3.2f + 0.14f * s * (float)Math.Sin(x * 5.3f + 0.4f), 2.7f + 0.12f * co, 401, 4);
                float n2 = Fbm(x * 7.6f + 0.18f * co * (float)Math.Sin(x * 8.1f + 1.1f), 5.1f + 0.12f * s, 403, 3);
                bnd[px] = Clamp(0.74f + (n1 - 0.5f) * 0.26f + (n2 - 0.5f) * 0.08f, 0.56f, 0.86f);
            }

            for (int i = 0; i < crackCrisp.Length; i++) { crackCrisp[i] = 0f; crackSoft[i] = 0f; }
            List<Seg> segs = BuildCracks(f, 3, 4103, 0.12f, 0.86f, 0.06f, 0.82f, 3.0f);
            RasterizeSegments(crackCrisp, crackSoft, segs);

            for (int y = 0; y < HH; y++)
            {
                float c = (y + 0.5f) / HH;
                for (int px = 0; px < CW; px++)
                {
                    int idx = y * CW + px;
                    float x = (px + 0.5f) / CW;
                    float b = bnd[px];

                    float raw = (b - c) / 0.12f;
                    float body = Smooth(raw);
                    float wisp = Fbm(x * 7.5f + 0.24f * s, c * 5.2f + 0.22f * co, 733, 4);
                    float tear = Lerp(0.55f, 1.0f, SmoothStep(0.34f, 0.64f, wisp));
                    body *= Lerp(1.0f, tear, SmoothStep(0.32f, 0.72f, c));
                    float hole = SmoothStep(0.58f, 0.84f, Fbm(x * 11.0f + 0.32f * co, c * 7.0f + 0.32f * s, 739, 3));
                    body *= 1.0f - 0.42f * hole * SmoothStep(0.40f, 0.78f, c);
                    float endFade = SmoothStep(0.0f, 0.04f, x) * (1.0f - SmoothStep(0.96f, 1.0f, x));
                    body *= endFade;

                    float cloud = Fbm(x * 3.3f + 0.18f * s, c * 2.8f + 0.18f * co, 811, 4);
                    float ridge = Fbm(x * 6.4f - 0.20f * co, c * 4.4f + 0.18f * s, 821, 3);
                    float shade = Clamp01(0.10f + 0.62f * cloud + 0.32f * ridge + 0.10f * (1.0f - c));
                    float voidN = Fbm(x * 5.0f + 0.20f * co, c * 3.1f + 0.20f * s, 907, 3);
                    float voidM = Clamp01((float)Math.Exp(-(c / 0.245f) * (c / 0.245f)) * (0.84f + 0.16f * voidN));
                    float neb = SmoothStep(0.56f, 0.88f, cloud * 0.65f + ridge * 0.35f);
                    float covA = Clamp01(body * (0.86f + 0.14f * cloud));

                    float rimC = b - 0.066f + 0.014f * (ValueNoise(x * 14.0f + 0.32f * s, 1.9f + 0.16f * co, 251) - 0.5f);
                    float rimD = (c - rimC) / 0.056f;
                    float rimBand = (float)Math.Exp(-rimD * rimD);
                    float gateN = 0.65f * ValueNoise(x * 6.2f + 0.26f * s * (float)Math.Sin(x * 9f), 1.7f + 0.14f * co, 211)
                        + 0.35f * Fbm(x * 12.0f + 0.28f * co, 2.1f + 0.16f * s, 313, 3);
                    float rimGate = SmoothStep(0.19f, 0.45f, gateN);
                    float rimI = Clamp01(rimBand * rimGate * (0.80f + 0.20f * ValueNoise(x * 23.0f + 0.40f * co, 3.3f, 257))
                        * (1.0f - SmoothStep(0.90f, 0.99f, c)) * SmoothStep(-0.42f, 0.10f, raw));

                    float spineC = 0.025f + 0.080f * Math.Abs(2.0f * ValueNoise(x * 9.2f + 0.34f * s, 4.3f + 0.16f * co, 557) - 1.0f)
                        + 0.028f * (ValueNoise(x * 27.0f + 0.40f * co, 1.1f + 0.24f * s, 619) - 0.5f);
                    float spineD = (c - spineC) / 0.052f;
                    float spineBand = (float)Math.Exp(-spineD * spineD);
                    float spineGate = SmoothStep(0.13f, 0.40f, ValueNoise(x * 10.5f + 0.38f * s, 2.4f + 0.16f * co, 617));
                    float spineI = Clamp01(spineBand * spineGate * (0.78f + 0.22f * Fbm(x * 17.0f + 0.40f * co, 5.0f, 631, 2)));

                    float inBodyClip = 1.0f - SmoothStep(b - 0.03f, b + 0.02f, c);
                    float crackI = Clamp01(crackCrisp[idx] * inBodyClip);
                    float crackGlow = Clamp01(crackSoft[idx] * inBodyClip);
                    float stars = DotField(px + 0.5f, y + 0.5f, c, f, 1213, 24f, 0.36f, 0.14f, 0.72f, false);

                    bedR[idx] = shade; bedG[idx] = voidM; bedB[idx] = neb;
                    strR[idx] = rimI; strG[idx] = spineI; strB[idx] = crackI;
                    mskR[idx] = covA; mskG[idx] = stars; mskB[idx] = 1f;

                    inNear[idx] = covA * 0.85f + rimI * 0.75f + spineI * 0.50f + crackI * 0.35f;
                    inWide[idx] = covA * 0.45f + rimI * 0.45f + spineI * 0.25f + crackI * 0.25f;
                    inCore[idx] = spineI * 0.90f + crackI * 0.85f + crackGlow * 0.45f + rimI * 0.55f;
                }
            }

            WriteCellHalfSym(trail.Bed, f, bedR, bedG, bedB);
            WriteCellHalfSym(trail.Strokes, f, strR, strG, strB);
            WriteCellHalfSym(trail.Mask, f, mskR, mskG, mskB);

            ExpandMirror(inNear, fullNear);
            ExpandMirror(inWide, fullWide);
            ExpandMirror(inCore, fullCore);
            float[] nearB = BlurSoft(fullNear, CW, CH, 3, 2);
            float[] wideB = BlurSoft(fullWide, CW, CH, 12, 2);
            float[] coreB = BlurSoft(fullCore, CW, CH, 2, 2);
            for (int py = 0; py < CH; py++)
            {
                float across = (py + 0.5f) / CH;
                float c = Math.Abs(across * 2f - 1f);
                float winC = 1.0f - SmoothStep(0.955f, 1.0f, c);
                for (int px = 0; px < CW; px++)
                {
                    float x = (px + 0.5f) / CW;
                    float win = winC * SmoothStep(0.0f, 0.04f, x) * (1.0f - SmoothStep(0.96f, 1.0f, x));
                    int i = py * CW + px;
                    WriteCellPixel(trail.Glow, f, px, py, nearB[i] * win, wideB[i] * win, coreB[i] * win);
                }
            }
        }

        for (int y = 0; y < HH; y++)
        {
            float c = (y + 0.5f) / HH;
            for (int px = 0; px < CW; px++)
            {
                float x = (px + 0.5f) / CW;
                float path = Clamp01(x + 0.028f * (float)Math.Sin(c * 6.2f + x * 3.0f));
                int val = (int)Math.Round(path * 65535f);
                float hi = (val >> 8) / 255f;
                float lo = (val & 255) / 255f;
                float strand = 0.5f + 0.5f * (float)Math.Sin(c * 11.0f + x * 4.0f + ValueNoise(x * 5.0f, c * 3.0f, 981) * 3.2f);
                WriteFlowHalfSym(trail.Flow, px, y, hi, lo, strand);
            }
        }
        return trail;
    }

    // ---------------------------------------------------------------- Bloodthirsty Blade bake
    static TrailAtlas BuildBloodthirsty()
    {
        TrailAtlas trail = new TrailAtlas();
        trail.Bed = new byte[AW * AH * 4];
        trail.Strokes = new byte[AW * AH * 4];
        trail.Mask = new byte[AW * AH * 4];
        trail.Glow = new byte[AW * AH * 4];
        trail.Flow = new byte[CW * CH * 4];

        float[] bedR = new float[CW * HH], bedG = new float[CW * HH], bedB = new float[CW * HH];
        float[] strR = new float[CW * HH], strG = new float[CW * HH], strB = new float[CW * HH];
        float[] mskR = new float[CW * HH], mskG = new float[CW * HH], mskB = new float[CW * HH];
        float[] inNear = new float[CW * HH], inWide = new float[CW * HH], inCore = new float[CW * HH];
        float[] fullNear = new float[CW * CH], fullWide = new float[CW * CH], fullCore = new float[CW * CH];

        for (int f = 0; f < FRAMES; f++)
        {
            double ph = Tau * f / FRAMES;
            float s = (float)Math.Sin(ph), co = (float)Math.Cos(ph);

            float[] bnd = new float[CW];
            for (int px = 0; px < CW; px++)
            {
                float x = (px + 0.5f) / CW;
                float n1 = Fbm(x * 3.0f + 0.15f * s * (float)Math.Sin(x * 5.3f + 0.3f), 2.7f + 0.1f * co, 431, 4);
                float n2 = Fbm(x * 7.2f + 0.18f * co * (float)Math.Sin(x * 9.1f + 0.7f), 5.1f + 0.12f * s, 433, 3);
                bnd[px] = Clamp(0.74f + (n1 - 0.5f) * 0.28f + (n2 - 0.5f) * 0.10f, 0.56f, 0.86f);
            }

            float[] laneBase = new float[3], laneAmp = new float[3], laneFreq = new float[3], lanePhase = new float[3], laneWidth = new float[3];
            for (int k = 0; k < 3; k++)
            {
                laneBase[k] = 0.10f + 0.54f * (k + 0.48f + 0.08f * Hash(k, 6, 521)) / 3f;
                laneAmp[k] = 0.040f + 0.065f * Hash(k, 2, 521);
                laneFreq[k] = 1.10f + 1.45f * Hash(k, 3, 521);
                lanePhase[k] = Hash(k, 4, 521);
                laneWidth[k] = 2.5f + 1.35f * Hash(k, 5, 521);
            }

            for (int y = 0; y < HH; y++)
            {
                float c = (y + 0.5f) / HH;
                for (int px = 0; px < CW; px++)
                {
                    int idx = y * CW + px;
                    float x = (px + 0.5f) / CW;
                    float b = bnd[px];

                    float raw = (b - c) / 0.12f;
                    float body = Smooth(raw);
                    float wisp = Fbm(x * 8.0f + 0.24f * s, c * 5.5f + 0.22f * co, 457, 4);
                    float tear = Lerp(0.54f, 1.0f, SmoothStep(0.34f, 0.66f, wisp));
                    body *= Lerp(1.0f, tear, SmoothStep(0.30f, 0.70f, c));
                    float swell = 0.84f + 0.30f * Fbm(x * 2.3f + 0.12f * s, 3.9f + 0.16f * co, 449, 3);
                    body = Clamp01(body * swell);
                    body *= SmoothStep(0.0f, 0.04f, x) * (1.0f - SmoothStep(0.96f, 1.0f, x));

                    float flowN = Fbm(x * 5.0f + 0.18f * s, c * 2.4f + 0.18f * co, 541, 4);
                    float streak = 0.5f + 0.5f * (float)Math.Sin(x * 13.0f + c * 4.0f + ph);
                    float shade = Clamp01(0.12f + 0.64f * flowN + 0.18f * streak + 0.08f * (1.0f - c));
                    float clot = SmoothStep(0.52f, 0.80f, Fbm(x * 3.4f + 0.10f * s, c * 2.8f + 0.10f * co, 523, 4));
                    float heatN = Fbm(x * 8.0f + 0.20f * co, c * 4.0f + 0.20f * s, 547, 3);
                    float heat = Clamp01((float)Math.Pow(1.0f - c, 1.35f) * (0.48f + 0.52f * heatN) + 0.22f * SmoothStep(0.4f, 0.8f, shade));
                    float covA = Clamp01(body * (0.86f + 0.14f * shade));

                    float rimC = b - 0.062f + 0.016f * (ValueNoise(x * 15.0f + 0.32f * s, 2.1f + 0.16f * co, 761) - 0.5f);
                    float rimD = (c - rimC) / 0.060f;
                    float rimBand = (float)Math.Exp(-rimD * rimD);
                    float gateN = 0.60f * ValueNoise(x * 6.8f + 0.28f * s, 1.9f + 0.14f * co, 701)
                        + 0.40f * ValueNoise(x * 13.0f + 0.24f * co, 3.3f + 0.16f * s, 703);
                    float rimGate = SmoothStep(0.20f, 0.50f, gateN);
                    float rimI = Clamp01(rimBand * rimGate * (0.78f + 0.22f * ValueNoise(x * 20.0f + 0.40f * s, 4.1f, 707))
                        * (1.0f - SmoothStep(0.90f, 0.99f, c)) * SmoothStep(-0.42f, 0.10f, raw));

                    float strands = 0f;
                    for (int k = 0; k < 3; k++)
                    {
                        float cLine = laneBase[k]
                            + laneAmp[k] * (float)Math.Sin(Tau * (laneFreq[k] * x + lanePhase[k]) + 0.32f * s)
                            + 0.024f * (float)Math.Sin(Tau * (laneFreq[k] * 2.3f * x) + 0.35f * co + k);
                        float dPx = (c - cLine) * HH;
                        float w = laneWidth[k];
                        float line = (float)Math.Exp(-(dPx / w) * (dPx / w));
                        float alongPulse = 0.52f + 0.48f * ValueNoise(x * 5.8f + 0.26f * co, k * 1.7f, 811);
                        float gap = SmoothStep(0.12f, 0.34f, ValueNoise(x * 8.5f + 0.32f * s, k * 2.3f + 1.1f, 813));
                        line *= alongPulse * gap;
                        if (line > strands) strands = line;
                    }
                    strands = Clamp01(strands);

                    float spineC = 0.025f + 0.082f * Math.Abs(2.0f * ValueNoise(x * 10.0f + 0.38f * s, 4.7f + 0.16f * co, 823) - 1.0f)
                        + 0.026f * (ValueNoise(x * 27.0f + 0.44f * co, 1.4f + 0.24f * s, 827) - 0.5f);
                    float spineD = (c - spineC) / 0.048f;
                    float spineBand = (float)Math.Exp(-spineD * spineD);
                    float spineGate = SmoothStep(0.12f, 0.38f, ValueNoise(x * 12.0f + 0.32f * s, 2.2f + 0.12f * co, 829));
                    float spineI = Clamp01(spineBand * spineGate * (0.76f + 0.24f * Fbm(x * 19.0f + 0.40f * co, 4.4f, 831, 2)));

                    float mistN = Fbm(x * 9.5f + 0.32f * s, c * 7.0f + 0.32f * co, 853, 4);
                    float mist = (float)Math.Pow(Clamp01(mistN * 1.75f - 0.46f), 2.1f)
                        * SmoothStep(0.48f, 0.86f, c) * (1.0f - SmoothStep(0.93f, 1.0f, c));
                    float drops = DotField(px + 0.5f, y + 0.5f, c, f, 1511, 19f, 0.33f, 0.46f, 0.92f, true);
                    float splash = Clamp01(mist + drops);

                    bedR[idx] = shade; bedG[idx] = clot; bedB[idx] = heat;
                    strR[idx] = rimI; strG[idx] = strands; strB[idx] = spineI;
                    mskR[idx] = covA; mskG[idx] = splash; mskB[idx] = 1f;

                    inNear[idx] = covA * 0.85f + rimI * 0.75f + spineI * 0.50f + strands * 0.35f;
                    inWide[idx] = covA * 0.45f + rimI * 0.45f + strands * 0.35f + splash * 0.40f;
                    inCore[idx] = spineI * 0.90f + strands * 0.80f + rimI * 0.55f + splash * 0.20f;
                }
            }

            WriteCellHalfSym(trail.Bed, f, bedR, bedG, bedB);
            WriteCellHalfSym(trail.Strokes, f, strR, strG, strB);
            WriteCellHalfSym(trail.Mask, f, mskR, mskG, mskB);

            ExpandMirror(inNear, fullNear);
            ExpandMirror(inWide, fullWide);
            ExpandMirror(inCore, fullCore);
            float[] nearB = BlurSoft(fullNear, CW, CH, 3, 2);
            float[] wideB = BlurSoft(fullWide, CW, CH, 12, 2);
            float[] coreB = BlurSoft(fullCore, CW, CH, 2, 2);
            for (int py = 0; py < CH; py++)
            {
                float across = (py + 0.5f) / CH;
                float c = Math.Abs(across * 2f - 1f);
                float winC = 1.0f - SmoothStep(0.955f, 1.0f, c);
                for (int px = 0; px < CW; px++)
                {
                    float x = (px + 0.5f) / CW;
                    float win = winC * SmoothStep(0.0f, 0.04f, x) * (1.0f - SmoothStep(0.96f, 1.0f, x));
                    int i = py * CW + px;
                    WriteCellPixel(trail.Glow, f, px, py, nearB[i] * win, wideB[i] * win, coreB[i] * win);
                }
            }
        }

        for (int y = 0; y < HH; y++)
        {
            float c = (y + 0.5f) / HH;
            for (int px = 0; px < CW; px++)
            {
                float x = (px + 0.5f) / CW;
                float path = Clamp01(x + 0.026f * (float)Math.Sin(c * 5.8f + x * 2.8f));
                int val = (int)Math.Round(path * 65535f);
                float hi = (val >> 8) / 255f;
                float lo = (val & 255) / 255f;
                float strand = 0.5f + 0.5f * (float)Math.Sin(c * 9.0f + x * 5.0f + ValueNoise(x * 5.0f, c * 3.0f, 951) * 2.8f);
                WriteFlowHalfSym(trail.Flow, px, y, hi, lo, strand);
            }
        }
        return trail;
    }

    // ---------------------------------------------------------------- preview sampling
    static void SampleAtlasBilinear(byte[] atlas, float u, float v, float frame, out float r, out float g, out float b)
    {
        int fi = (int)Math.Floor(frame);
        int col = fi % COLS;
        int row = fi / COLS;
        float localU = Clamp(u, 0.5f / CW, 1f - 0.5f / CW) * CW - 0.5f;
        float localV = Clamp(v, 0.5f / CH, 1f - 0.5f / CH) * CH - 0.5f;
        float ax = col * CW + localU;
        float ay = row * CH + localV;
        int x0 = (int)Math.Floor(ax), y0 = (int)Math.Floor(ay);
        float fx = ax - x0, fy = ay - y0;
        int x1 = x0 + 1, y1 = y0 + 1;
        x0 = ClampI(x0, col * CW, (col + 1) * CW - 1);
        x1 = ClampI(x1, col * CW, (col + 1) * CW - 1);
        y0 = ClampI(y0, row * CH, (row + 1) * CH - 1);
        y1 = ClampI(y1, row * CH, (row + 1) * CH - 1);
        float r00, g00, b00, r10, g10, b10, r01, g01, b01, r11, g11, b11;
        ReadPx(atlas, x0, y0, out r00, out g00, out b00);
        ReadPx(atlas, x1, y0, out r10, out g10, out b10);
        ReadPx(atlas, x0, y1, out r01, out g01, out b01);
        ReadPx(atlas, x1, y1, out r11, out g11, out b11);
        r = Lerp(Lerp(r00, r10, fx), Lerp(r01, r11, fx), fy);
        g = Lerp(Lerp(g00, g10, fx), Lerp(g01, g11, fx), fy);
        b = Lerp(Lerp(b00, b10, fx), Lerp(b01, b11, fx), fy);
    }

    static void ReadPx(byte[] atlas, int x, int y, out float r, out float g, out float b)
    {
        int idx = (y * AW + x) * 4;
        b = atlas[idx] / 255f; g = atlas[idx + 1] / 255f; r = atlas[idx + 2] / 255f;
    }

    static void SampleFlowBilinear(byte[] flow, float u, float v, out float r, out float g, out float b)
    {
        float ax = Clamp(u, 0.5f / CW, 1f - 0.5f / CW) * CW - 0.5f;
        float ay = Clamp(v, 0.5f / CH, 1f - 0.5f / CH) * CH - 0.5f;
        int x0 = ClampI((int)Math.Floor(ax), 0, CW - 1);
        int y0 = ClampI((int)Math.Floor(ay), 0, CH - 1);
        int x1 = ClampI(x0 + 1, 0, CW - 1);
        int y1 = ClampI(y0 + 1, 0, CH - 1);
        float fx = ax - (int)Math.Floor(ax), fy = ay - (int)Math.Floor(ay);
        float r00, g00, b00, r10, g10, b10, r01, g01, b01, r11, g11, b11;
        ReadFlowPx(flow, x0, y0, out r00, out g00, out b00);
        ReadFlowPx(flow, x1, y0, out r10, out g10, out b10);
        ReadFlowPx(flow, x0, y1, out r01, out g01, out b01);
        ReadFlowPx(flow, x1, y1, out r11, out g11, out b11);
        r = Lerp(Lerp(r00, r10, fx), Lerp(r01, r11, fx), fy);
        g = Lerp(Lerp(g00, g10, fx), Lerp(g01, g11, fx), fy);
        b = Lerp(Lerp(b00, b10, fx), Lerp(b01, b11, fx), fy);
    }

    static void ReadFlowPx(byte[] flow, int x, int y, out float r, out float g, out float b)
    {
        int idx = (y * CW + x) * 4;
        b = flow[idx] / 255f; g = flow[idx + 1] / 255f; r = flow[idx + 2] / 255f;
    }

    static void ScreenAdd(ref float[] acc, float r, float g, float b, float amount)
    {
        float a = Clamp01(amount);
        acc[0] += (1f - acc[0]) * r * a;
        acc[1] += (1f - acc[1]) * g * a;
        acc[2] += (1f - acc[2]) * b * a;
    }

    static float Mix3(byte[] atlas, float u, float v, float f0, float f1, float mixF, int channel)
    {
        float a0, b0, c0, a1, b1, c1;
        SampleAtlasBilinear(atlas, u, v, f0, out a0, out b0, out c0);
        SampleAtlasBilinear(atlas, u, v, f1, out a1, out b1, out c1);
        if (channel == 0) return Lerp(a0, a1, mixF);
        if (channel == 1) return Lerp(b0, b1, mixF);
        return Lerp(c0, c1, mixF);
    }

    static void ShadeNightmare(TrailAtlas trail, float u, float v, float t, bool haloPass, out float outR, out float outG, out float outB, out float outA)
    {
        float fpos = Fract(t * FrameRate / FRAMES) * FRAMES;
        float f0 = (float)Math.Floor(fpos);
        float f1 = f0 + 1f >= FRAMES ? 0f : f0 + 1f;
        float mixF = fpos - f0;
        float bedR = Mix3(trail.Bed, u, v, f0, f1, mixF, 0);
        float bedG = Mix3(trail.Bed, u, v, f0, f1, mixF, 1);
        float bedB = Mix3(trail.Bed, u, v, f0, f1, mixF, 2);
        float stR = Mix3(trail.Strokes, u, v, f0, f1, mixF, 0);
        float stG = Mix3(trail.Strokes, u, v, f0, f1, mixF, 1);
        float stB = Mix3(trail.Strokes, u, v, f0, f1, mixF, 2);
        float msR = Mix3(trail.Mask, u, v, f0, f1, mixF, 0);
        float msG = Mix3(trail.Mask, u, v, f0, f1, mixF, 1);
        float glR = Mix3(trail.Glow, u, v, f0, f1, mixF, 0);
        float glG = Mix3(trail.Glow, u, v, f0, f1, mixF, 1);
        float flowR, flowG, flowB;
        SampleFlowBilinear(trail.Flow, u, v, out flowR, out flowG, out flowB);
        float pathTime = (flowR * 65280f + flowG * 255f) / 65535f;
        float strand = flowB;
        float n1 = ValueNoise(u * 0.70f + t * 0.03f, v * 0.50f - t * 0.02f, 1901);
        float n2 = ValueNoise(u * 1.30f - t * 0.05f + 0.31f, v * 0.90f + t * 0.03f, 1902);
        float shimmer = 0.85f + 0.15f * n1;
        float p1 = Fract(pathTime * 1.35f - t * 0.60f + strand * 0.37f + (n1 - 0.5f) * 0.05f);
        float p2 = Fract(pathTime * 2.25f - t * 1.00f + strand * 0.71f + 0.5f);
        float packet1 = (float)Math.Pow(Math.Max(0f, (float)Math.Sin(p1 * Math.PI)), 8.0);
        float packet2 = (float)Math.Pow(Math.Max(0f, (float)Math.Sin(p2 * Math.PI)), 13.0);
        float packet = msR * (packet1 + 0.45f * packet2) * (0.78f + 0.22f * n2);
        float haloAmount = Clamp01(glR * 0.60f + glG * 0.80f);
        float colorA = (float)Math.Pow(u, 1.12f) * (1.0f - SmoothStep(0.94f, 1.0f, u) * 0.30f);
        float tail = SmoothStep(0.0f, 0.16f, u);
        float head = 1.0f - SmoothStep(0.96f, 1.0f, u);
        float opacity = colorA * tail * head;

        float[] light = new float[] { 0f, 0f, 0f };
        float cr = Lerp(34f / 255f, 168f / 255f, u), cg = Lerp(4f / 255f, 56f / 255f, u), cb = Lerp(78f / 255f, 242f / 255f, u);
        float midR = 0.10f, midG = 0.025f, midB = 0.28f;
        float vioR = 0.62f, vioG = 0.24f, vioB = 1.00f;
        if (haloPass)
        {
            ScreenAdd(ref light, Lerp(midR, vioR, 0.55f), Lerp(midG, vioG, 0.55f), Lerp(midB, vioB, 0.55f), haloAmount * 0.32f * shimmer);
            ScreenAdd(ref light, vioR, vioG, vioB, glR * 0.18f);
            float cover = Clamp01(haloAmount * 0.55f + glR * 0.25f);
            outR = Clamp01(light[0]) * opacity; outG = Clamp01(light[1]) * opacity; outB = Clamp01(light[2]) * opacity;
            outA = cover * opacity;
            return;
        }
        ScreenAdd(ref light, Lerp(midR, vioR, 0.50f), Lerp(midG, vioG, 0.50f), Lerp(midB, vioB, 0.50f), haloAmount * 0.26f * shimmer);
        ScreenAdd(ref light, vioR, vioG, vioB, glR * 0.16f);
        float shade = SmoothStep(0.15f, 0.85f, bedR);
        float bodyShade = 1f - bedG * 0.95f;
        float bm = Clamp01(0.06f + 0.74f * shade);
        float bcr = Lerp(midR, cr, bm), bcg = Lerp(midG, cg, bm), bcb = Lerp(midB, cb, bm);
        float wispMix = bedB * 0.55f * (1f - bedG * 0.60f);
        bcr = Lerp(bcr, Lerp(vioR, cr, 0.70f), wispMix);
        bcg = Lerp(bcg, Lerp(vioG, cg, 0.70f), wispMix);
        bcb = Lerp(bcb, Lerp(vioB, cb, 0.70f), wispMix);
        ScreenAdd(ref light, bcr, bcg, bcb, msR * bodyShade * (0.20f + 0.30f * shade + 0.12f * bedB + 0.08f * n1));
        ScreenAdd(ref light, vioR, vioG, vioB, msR * bedB * (1f - bedG * 0.70f) * 0.28f);
        ScreenAdd(ref light, 0.72f, 0.86f, 1.00f, stR * (0.72f + 0.20f * packet + 0.10f * haloAmount) * (0.82f + 0.18f * shimmer));
        ScreenAdd(ref light, Lerp(vioR, 1.0f, 0.25f), Lerp(vioG, 0.30f, 0.25f), Lerp(vioB, 0.86f, 0.25f), stB * (0.78f + 0.30f * packet) * (0.55f + 0.45f * msR));
        ScreenAdd(ref light, 0.98f, 0.86f, 1.00f, stG * (0.78f + 0.20f * packet + 0.10f * n2));
        ScreenAdd(ref light, Lerp(0.72f, 1.0f, 0.25f), Lerp(0.86f, 0.30f, 0.25f), Lerp(1.0f, 0.86f, 0.25f), packet * (0.45f + 0.30f * stB + 0.15f * msR));
        float twinkle = 0.65f + 0.35f * (float)Math.Sin(t * 7.0f + n2 * 6.2831853f + u * 41.0f + strand * 5.0f);
        ScreenAdd(ref light, 0.97f, 0.93f, 1.00f, msG * twinkle * (1.55f + 0.35f * packet));
        float center = Math.Abs(v * 2f - 1f);
        float ringPhase = u * 9.0f - t * 3.6f + center * 3.0f + n1 * 3.2f;
        float ring = (float)Math.Pow(Math.Max(0f, (float)Math.Sin(ringPhase) * 0.5f + 0.5f), 12.0);
        ScreenAdd(ref light, 1.0f, 0.30f, 0.86f, ring * msR * (0.16f + 0.10f * stR));
        float coverM = Clamp01(msR * 0.92f + stR * 0.50f + stB * 0.40f + stG * 0.42f + msG * 0.30f + haloAmount * 0.28f + packet * 0.15f);
        outR = Clamp01(light[0]) * opacity; outG = Clamp01(light[1]) * opacity; outB = Clamp01(light[2]) * opacity;
        outA = coverM * opacity;
    }

    static void ShadeBloodthirsty(TrailAtlas trail, float u, float v, float t, bool haloPass, out float outR, out float outG, out float outB, out float outA)
    {
        float fpos = Fract(t * FrameRate / FRAMES) * FRAMES;
        float f0 = (float)Math.Floor(fpos);
        float f1 = f0 + 1f >= FRAMES ? 0f : f0 + 1f;
        float mixF = fpos - f0;
        float bedR = Mix3(trail.Bed, u, v, f0, f1, mixF, 0);
        float bedG = Mix3(trail.Bed, u, v, f0, f1, mixF, 1);
        float bedB = Mix3(trail.Bed, u, v, f0, f1, mixF, 2);
        float stR = Mix3(trail.Strokes, u, v, f0, f1, mixF, 0);
        float stG = Mix3(trail.Strokes, u, v, f0, f1, mixF, 1);
        float stB = Mix3(trail.Strokes, u, v, f0, f1, mixF, 2);
        float msR = Mix3(trail.Mask, u, v, f0, f1, mixF, 0);
        float msG = Mix3(trail.Mask, u, v, f0, f1, mixF, 1);
        float glR = Mix3(trail.Glow, u, v, f0, f1, mixF, 0);
        float glG = Mix3(trail.Glow, u, v, f0, f1, mixF, 1);
        float flowR, flowG, flowB;
        SampleFlowBilinear(trail.Flow, u, v, out flowR, out flowG, out flowB);
        float pathTime = (flowR * 65280f + flowG * 255f) / 65535f;
        float strand = flowB;
        float n1 = ValueNoise(u * 0.70f + t * 0.03f, v * 0.50f - t * 0.02f, 1911);
        float n2 = ValueNoise(u * 1.30f - t * 0.05f + 0.31f, v * 0.90f + t * 0.03f, 1912);
        float shimmer = 0.85f + 0.15f * n1;
        float p1 = Fract(pathTime * 1.45f - t * 0.65f + strand * 0.37f + (n1 - 0.5f) * 0.05f);
        float p2 = Fract(pathTime * 2.35f - t * 1.05f + strand * 0.71f + 0.5f);
        float packet1 = (float)Math.Pow(Math.Max(0f, (float)Math.Sin(p1 * Math.PI)), 8.0);
        float packet2 = (float)Math.Pow(Math.Max(0f, (float)Math.Sin(p2 * Math.PI)), 13.0);
        float packet = msR * (packet1 + 0.45f * packet2) * (0.78f + 0.22f * n2);
        float haloAmount = Clamp01(glR * 0.60f + glG * 0.80f);
        float colorA = (float)Math.Pow(u, 1.15f) * (1.0f - SmoothStep(0.94f, 1.0f, u) * 0.30f);
        float tail = SmoothStep(0.0f, 0.16f, u);
        float head = 1.0f - SmoothStep(0.96f, 1.0f, u);
        float opacity = colorA * tail * head;

        float[] light = new float[] { 0f, 0f, 0f };
        float cr = Lerp(86f / 255f, 242f / 255f, u), cg = Lerp(2f / 255f, 36f / 255f, u), cb = Lerp(8f / 255f, 28f / 255f, u);
        if (haloPass)
        {
            ScreenAdd(ref light, 0.30f, 0.02f, 0.025f, haloAmount * 0.32f * shimmer);
            ScreenAdd(ref light, 1.00f, 0.16f, 0.10f, glR * 0.18f);
            float cover = Clamp01(haloAmount * 0.55f + glR * 0.25f);
            outR = Clamp01(light[0]) * opacity; outG = Clamp01(light[1]) * opacity; outB = Clamp01(light[2]) * opacity;
            outA = cover * opacity;
            return;
        }
        ScreenAdd(ref light, 0.38f, 0.025f, 0.03f, haloAmount * 0.28f * shimmer);
        ScreenAdd(ref light, 1.00f, 0.16f, 0.10f, glR * 0.16f);
        float shade = SmoothStep(0.15f, 0.85f, bedR);
        float bodyShade = 1f - bedG * 0.85f;
        float bm = Clamp01(0.08f + 0.74f * shade);
        float bcr = Lerp(0.13f, cr, bm), bcg = Lerp(0.008f, cg, bm), bcb = Lerp(0.012f, cb, bm);
        float heatMix = bedB * 0.35f;
        bcr = Lerp(bcr, 1.00f, heatMix); bcg = Lerp(bcg, 0.40f, heatMix); bcb = Lerp(bcb, 0.16f, heatMix);
        ScreenAdd(ref light, bcr, bcg, bcb, msR * bodyShade * (0.20f + 0.30f * shade + 0.10f * n1));
        ScreenAdd(ref light, 0.95f, 0.22f, 0.12f, msR * bedB * (1f - bedG * 0.5f) * 0.18f);
        ScreenAdd(ref light, 1.00f, 0.18f, 0.12f, stR * (0.70f + 0.22f * packet + 0.10f * haloAmount) * (0.82f + 0.18f * shimmer));
        float core = (float)Math.Pow(stG, 2.2);
        ScreenAdd(ref light, 1.00f, 0.10f, 0.08f, stG * (0.62f + 0.16f * n2));
        ScreenAdd(ref light, 1.00f, 0.78f, 0.64f, core * (0.58f + 0.24f * packet));
        float heartbeat = 0.76f + 0.24f * (float)Math.Sin(t * 5.4f + u * 9.0f);
        ScreenAdd(ref light, 1.00f, 0.52f, 0.24f, stB * heartbeat * (0.78f + 0.22f * packet + 0.10f * n2));
        ScreenAdd(ref light, 1.00f, 0.78f, 0.64f, packet * (0.42f + 0.30f * msR) * (0.45f + 0.55f * stG + 0.10f));
        float splashTw = 0.62f + 0.38f * (float)Math.Sin(t * 6.6f + n2 * 6.2831853f + strand * 5.0f);
        ScreenAdd(ref light, 1.00f, 0.46f, 0.32f, msG * (0.82f + 0.28f * splashTw));
        float coverM = Clamp01(msR * 0.92f + stR * 0.50f + stG * 0.40f + stB * 0.42f + msG * 0.38f + haloAmount * 0.28f + packet * 0.15f);
        outR = Clamp01(light[0]) * opacity; outG = Clamp01(light[1]) * opacity; outB = Clamp01(light[2]) * opacity;
        outA = coverM * opacity;
    }

    static void RenderPreview(TrailAtlas trail, bool nightmare, string path)
    {
        const int PW = 384, PH = 420, PANELS = 3, GAP = 12;
        int W = PANELS * PW + (PANELS + 1) * GAP;
        int H = PH + GAP * 2;
        byte[] dst = new byte[W * H * 4];
        for (int i = 0; i < dst.Length; i += 4) dst[i + 3] = 255;
        float[] times = nightmare ? new float[] { 0.0f, 0.42f, 0.86f } : new float[] { 0.0f, 0.38f, 0.82f };
        float radius = 235f;
        float theta0 = -2.42f, theta1 = -0.72f;
        for (int panel = 0; panel < PANELS; panel++)
        {
            float t = times[panel];
            int ox = GAP + panel * (PW + GAP);
            float lx = PW * 0.5f;
            float ly = PH - 66f;
            for (int py = 0; py < PH; py++)
            {
                for (int px = 0; px < PW; px++)
                {
                    float dx = px - lx, dy = py - ly;
                    float dist = (float)Math.Sqrt(dx * dx + dy * dy);
                    float theta = (float)Math.Atan2(dy, dx);
                    float u = (theta - theta0) / (theta1 - theta0);
                    float halfWidth = Lerp(10f, 34f, Clamp01(u));
                    halfWidth *= 1f - SmoothStep(0.94f, 1f, Clamp01(u)) * 0.60f;
                    float across = 0.5f + (dist - radius) / (2f * halfWidth);
                    float sr = 6f + 8f * (float)Math.Sin(py * 0.011f + 0.4f) + (nightmare ? 0f : 12f);
                    float sg = 9f + 13f * (float)Math.Sin(py * 0.009f + 1.3f) + (nightmare ? 8f : 0f);
                    float sb = 18f + 20f * (float)Math.Sin(py * 0.013f + 2.1f) + (nightmare ? 16f : 2f);
                    if (u > 0.0f && u < 1.0f && across > 0f && across < 1f)
                    {
                        float r, g, b, a;
                        if (nightmare)
                        {
                            ShadeNightmare(trail, u, across, t, true, out r, out g, out b, out a);
                            sr = sr * (1f - a) + r * 255f; sg = sg * (1f - a) + g * 255f; sb = sb * (1f - a) + b * 255f;
                            ShadeNightmare(trail, u, across, t, false, out r, out g, out b, out a);
                            sr = sr * (1f - a) + r * 255f; sg = sg * (1f - a) + g * 255f; sb = sb * (1f - a) + b * 255f;
                        }
                        else
                        {
                            ShadeBloodthirsty(trail, u, across, t, true, out r, out g, out b, out a);
                            sr = sr * (1f - a) + r * 255f; sg = sg * (1f - a) + g * 255f; sb = sb * (1f - a) + b * 255f;
                            ShadeBloodthirsty(trail, u, across, t, false, out r, out g, out b, out a);
                            sr = sr * (1f - a) + r * 255f; sg = sg * (1f - a) + g * 255f; sb = sb * (1f - a) + b * 255f;
                        }
                    }
                    int di = ((GAP + py) * W + (ox + px)) * 4;
                    dst[di] = (byte)Math.Round(Clamp(sb, 0, 255));
                    dst[di + 1] = (byte)Math.Round(Clamp(sg, 0, 255));
                    dst[di + 2] = (byte)Math.Round(Clamp(sr, 0, 255));
                    dst[di + 3] = 255;
                }
            }
        }
        SaveBgra(dst, W, H, path);
    }

    static void SaveAtlases(TrailAtlas trail, string outDir, string prefix)
    {
        SaveBgra(trail.Bed, AW, AH, Path.Combine(outDir, prefix + "Bed.png"));
        SaveBgra(trail.Strokes, AW, AH, Path.Combine(outDir, prefix + "Strokes.png"));
        SaveBgra(trail.Mask, AW, AH, Path.Combine(outDir, prefix + "Mask.png"));
        SaveBgra(trail.Glow, AW, AH, Path.Combine(outDir, prefix + "Glow.png"));
        SaveBgra(trail.Flow, CW, CH, Path.Combine(outDir, prefix + "Flow.png"));
    }

    public static void Build(string repoRoot, string previewDir)
    {
        string outDir = Path.Combine(repoRoot, "Assets", "Textures", "Trails");
        if (!Directory.Exists(outDir)) Directory.CreateDirectory(outDir);
        if (!Directory.Exists(previewDir)) Directory.CreateDirectory(previewDir);

        TrailAtlas nm = BuildNightmare();
        SaveAtlases(nm, outDir, "NightmareContractTrail");
        RenderPreview(nm, true, Path.Combine(previewDir, "NightmareContractSlashTrail_AE_preview.png"));

        TrailAtlas bt = BuildBloodthirsty();
        SaveAtlases(bt, outDir, "BloodthirstyTrail");
        RenderPreview(bt, false, Path.Combine(previewDir, "BloodthirstySlashTrail_AE_preview.png"));
    }
}
'@
Add-Type -TypeDefinition $src -ReferencedAssemblies System.Drawing
[SlashTrailBakedMaps]::Build($RepoRoot, $PreviewDir)
Write-Output (Join-Path $PreviewDir "NightmareContractSlashTrail_AE_preview.png")
Write-Output (Join-Path $PreviewDir "BloodthirstySlashTrail_AE_preview.png")
