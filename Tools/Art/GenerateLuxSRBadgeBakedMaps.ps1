param(
    [string]$RepoRoot = "",
    [string]$PreviewPath = ""
)
# Offline "AE-style" bake for the LuxSR-enabled badge hypercube (2026-12-20).
# Produces layered art maps for MainMenuLuxSRHypercube.fx:
#   HypercubeBed.png     -> translucent 4D facet body (R=shade, A=coverage) per frame
#   HypercubeStrokes.png -> crisp edges/nodes (R=depth, G=node, B=strand, A=coverage) per frame
#   HypercubeFlow.png    -> RG=16-bit edge travel time, B=strand, A=edge mask per frame
#   HypercubeGlow.png    -> R=near halo, G=wide halo, B=core bloom per frame
# Atlas: 12 x 10 cells of 64px (120 frames, 20s seamless loop, 6 fps).
if (-not $RepoRoot) { $RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..\..")).Path }
if (-not $PreviewPath) { $PreviewPath = Join-Path ([Environment]::GetFolderPath("Desktop")) "LuxSRBadgeAE_preview.png" }
$outDir = Join-Path $RepoRoot "Content\Menu\LuxSRBadge"
if (-not (Test-Path -LiteralPath $outDir)) { New-Item -ItemType Directory -Force -Path $outDir | Out-Null }

$src = @'
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

public static class LuxSRBadgeHypercubeBake
{
    const int Cell = 64;
    const int Cols = 12;
    const int Rows = 10;
    const int Frames = Cols * Rows; // 120
    const int AtlasW = Cell * Cols;
    const int AtlasH = Cell * Rows;
    const int SS = 2;
    const double Tau = 6.283185307179586;
    const double LoopSeconds = 20.0;
    const double Margin = 8.0;

    struct Edge { public int A; public int B; }

    static Edge[] BuildEdges()
    {
        Edge[] list = new Edge[32];
        int n = 0;
        for (int i = 0; i < 16; i++)
        {
            for (int b = 0; b < 4; b++)
            {
                int bit = 1 << b;
                if ((i & bit) == 0)
                {
                    list[n].A = i;
                    list[n].B = i | bit;
                    n++;
                }
            }
        }
        return list;
    }

    static int[][] BuildFaces()
    {
        int[][] dims = new int[][]
        {
            new int[] { 0, 1 }, new int[] { 0, 2 }, new int[] { 0, 3 },
            new int[] { 1, 2 }, new int[] { 1, 3 }, new int[] { 2, 3 }
        };
        int[][] faces = new int[24][];
        int n = 0;
        for (int d = 0; d < dims.Length; d++)
        {
            int da = dims[d][0], db = dims[d][1];
            int[] rest = new int[2];
            int rn = 0;
            for (int k = 0; k < 4; k++)
                if (k != da && k != db) rest[rn++] = k;
            for (int fixedBits = 0; fixedBits < 4; fixedBits++)
            {
                int bits = 0;
                if ((fixedBits & 1) != 0) bits |= 1 << rest[0];
                if ((fixedBits & 2) != 0) bits |= 1 << rest[1];
                int v00 = bits;
                int v10 = bits | (1 << da);
                int v01 = bits | (1 << db);
                int v11 = bits | (1 << da) | (1 << db);
                faces[n++] = new int[] { v00, v10, v11, v01 };
            }
        }
        return faces;
    }

    static Edge[] Edges = BuildEdges();
    static int[][] Faces = BuildFaces();

    static double Clamp(double v, double lo, double hi) { return v < lo ? lo : (v > hi ? hi : v); }
    static double Frac(double v) { return v - Math.Floor(v); }
    static int ClampI(int v, int lo, int hi) { return v < lo ? lo : (v > hi ? hi : v); }

    static void ProjectRaw(int frame, double[] ox, double[] oy, double[] oz)
    {
        double p = (double)frame / Frames;
        // All angular rates are integer harmonics of the 20s loop so frame 120 == frame 0.
        double a1 = Tau * 1.0 * p;
        double a2 = Tau * 2.0 * p + 0.8;
        double a3 = Tau * 1.0 * p + 0.35;
        double a4 = Tau * 1.0 * p;
        double yaw = Tau * 1.0 * p + 0.55;
        double tilt = 0.42;
        double c1 = Math.Cos(a1), s1 = Math.Sin(a1);
        double c2 = Math.Cos(a2), s2 = Math.Sin(a2);
        double c3 = Math.Cos(a3), s3 = Math.Sin(a3);
        double c4 = Math.Cos(a4), s4 = Math.Sin(a4);
        double cy = Math.Cos(yaw), sy = Math.Sin(yaw);
        double ct = Math.Cos(tilt), st = Math.Sin(tilt);

        for (int i = 0; i < 16; i++)
        {
            double px = (i & 1) != 0 ? 1.0 : -1.0;
            double py = (i & 2) != 0 ? 1.0 : -1.0;
            double pz = (i & 4) != 0 ? 1.0 : -1.0;
            double pw = (i & 8) != 0 ? 1.0 : -1.0;

            double t;
            t = px * c1 - py * s1; py = px * s1 + py * c1; px = t;
            t = pz * c2 - pw * s2; pw = pz * s2 + pw * c2; pz = t;
            t = px * c3 - pw * s3; pw = px * s3 + pw * c3; px = t;
            t = py * c4 - pz * s4; pz = py * s4 + pz * c4; py = t;

            double wScale = 1.75 / (3.4 - pw);
            double x3 = px * wScale;
            double y3 = py * wScale;
            double z3 = pz * wScale;

            t = x3 * cy + z3 * sy; z3 = -x3 * sy + z3 * cy; x3 = t;
            t = y3 * ct - z3 * st; z3 = y3 * st + z3 * ct; y3 = t;

            double perspective = 3.9 / (4.4 - z3);
            ox[i] = x3 * perspective;
            oy[i] = y3 * perspective;
            oz[i] = z3;
        }
    }

    static void Put(byte[] atlas, int frame, int x, int y, double r, double g, double b, double a)
    {
        int col = frame % Cols;
        int row = frame / Cols;
        int ax = col * Cell + x;
        int ay = row * Cell + y;
        int idx = (ay * AtlasW + ax) * 4;
        atlas[idx + 0] = (byte)Math.Round(Clamp(b, 0, 255));
        atlas[idx + 1] = (byte)Math.Round(Clamp(g, 0, 255));
        atlas[idx + 2] = (byte)Math.Round(Clamp(r, 0, 255));
        atlas[idx + 3] = (byte)Math.Round(Clamp(a, 0, 255));
    }

    static bool InTri(double px, double py, double ax, double ay, double bx, double by, double cx, double cy)
    {
        double area = (bx - ax) * (cy - ay) - (by - ay) * (cx - ax);
        if (area > -0.25 && area < 0.25) return false;
        double d1 = (px - bx) * (ay - by) - (ax - bx) * (py - by);
        double d2 = (px - cx) * (by - cy) - (bx - cx) * (py - cy);
        double d3 = (px - ax) * (cy - ay) - (cx - ax) * (py - ay);
        bool hasNeg = (d1 < 0) || (d2 < 0) || (d3 < 0);
        bool hasPos = (d1 > 0) || (d2 > 0) || (d3 > 0);
        return !(hasNeg && hasPos);
    }

    static double[] Blur(double[] src, double sigma)
    {
        int radius = (int)Math.Ceiling(sigma * 2.6);
        double[] kernel = new double[radius * 2 + 1];
        double sum = 0;
        for (int k = -radius; k <= radius; k++)
        {
            double w = Math.Exp(-(k * k) / (2 * sigma * sigma));
            kernel[k + radius] = w;
            sum += w;
        }
        for (int k = 0; k < kernel.Length; k++) kernel[k] /= sum;

        double[] tmp = new double[src.Length];
        double[] dst = new double[src.Length];
        for (int y = 0; y < Cell; y++)
        {
            for (int x = 0; x < Cell; x++)
            {
                double acc = 0;
                for (int k = -radius; k <= radius; k++)
                {
                    int sx = x + k;
                    if (sx < 0 || sx >= Cell) continue;
                    acc += src[y * Cell + sx] * kernel[k + radius];
                }
                tmp[y * Cell + x] = acc;
            }
        }
        for (int y = 0; y < Cell; y++)
        {
            for (int x = 0; x < Cell; x++)
            {
                double acc = 0;
                for (int k = -radius; k <= radius; k++)
                {
                    int sy = y + k;
                    if (sy < 0 || sy >= Cell) continue;
                    acc += tmp[sy * Cell + x] * kernel[k + radius];
                }
                dst[y * Cell + x] = acc;
            }
        }
        return dst;
    }

    static double SmoothStep(double a, double b, double v)
    {
        double t = Clamp((v - a) / (b - a), 0, 1);
        return t * t * (3 - 2 * t);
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

    static double NodeFromT(double t)
    {
        double nt = Math.Min(t, 1 - t);
        if (nt >= 0.32) return 0;
        double v = 1 - nt / 0.32;
        return v * v;
    }

    public static void Build(string repoRoot, string previewPath)
    {
        Edge[] edges = Edges;
        int[][] faces = Faces;

        double[] rx = new double[16], ry = new double[16], rz = new double[16];
        double maxExt = 1e-6, minZ = 1e9, maxZ = -1e9;
        for (int f = 0; f < Frames; f++)
        {
            ProjectRaw(f, rx, ry, rz);
            for (int i = 0; i < 16; i++)
            {
                maxExt = Math.Max(maxExt, Math.Max(Math.Abs(rx[i]), Math.Abs(ry[i])));
                minZ = Math.Min(minZ, rz[i]);
                maxZ = Math.Max(maxZ, rz[i]);
            }
        }
        double scale = (Cell * 0.5 - Margin) / maxExt;
        double zRange = Math.Max(1e-6, maxZ - minZ);

        byte[] bedAtlas = new byte[AtlasW * AtlasH * 4];
        byte[] strokesAtlas = new byte[AtlasW * AtlasH * 4];
        byte[] flowAtlas = new byte[AtlasW * AtlasH * 4];
        byte[] glowAtlas = new byte[AtlasW * AtlasH * 4];

        int frameArea = Cell * Cell;
        double[] glowRawNear = new double[Frames * frameArea];
        double[] glowRawWide = new double[Frames * frameArea];
        double[] glowRawBloom = new double[Frames * frameArea];
        double maxNear = 1e-6, maxWide = 1e-6, maxBloom = 1e-6;

        double subW = 1.0 / (SS * SS);
        double cx = Cell * 0.5;
        double cy = Cell * 0.5;

        for (int f = 0; f < Frames; f++)
        {
            ProjectRaw(f, rx, ry, rz);
            double[] vx = new double[16], vy = new double[16], vd = new double[16];
            for (int i = 0; i < 16; i++)
            {
                vx[i] = cx + rx[i] * scale;
                vy[i] = cy + ry[i] * scale;
                vd[i] = Clamp((rz[i] - minZ) / zRange, 0, 1);
            }

            double[] sCov = new double[frameArea], sDep = new double[frameArea], sNode = new double[frameArea], sStr = new double[frameArea];
            double[] fCov = new double[frameArea], fPath = new double[frameArea], fStr = new double[frameArea];

            for (int subY = 0; subY < Cell * SS; subY++)
            {
                double py = (subY + 0.5) / SS;
                int pixY = subY / SS;
                for (int subX = 0; subX < Cell * SS; subX++)
                {
                    double px = (subX + 0.5) / SS;
                    int pi = pixY * Cell + (subX / SS);

                    double bestScore = 1e9;
                    int bestEdge = -1;
                    double bestT = 0, bestDepth = 0;
                    for (int e = 0; e < edges.Length; e++)
                    {
                        int a = edges[e].A, b = edges[e].B;
                        double ax = vx[a], ay = vy[a];
                        double bx = vx[b] - ax, by = vy[b] - ay;
                        double len2 = bx * bx + by * by;
                        if (len2 < 1e-9) continue;
                        double t = Clamp(((px - ax) * bx + (py - ay) * by) / len2, 0, 1);
                        double qx = ax + bx * t, qy = ay + by * t;
                        double dx = px - qx, dy = py - qy;
                        double dist = Math.Sqrt(dx * dx + dy * dy);
                        double depth = (vd[a] + vd[b]) * 0.5;
                        double halfW = 1.05 + 0.95 * depth;
                        if (dist <= halfW)
                        {
                            double score = dist / halfW;
                            if (score < bestScore)
                            {
                                bestScore = score;
                                bestEdge = e;
                                bestT = t;
                                bestDepth = depth;
                            }
                        }
                    }

                    int bestVert = -1;
                    double bestVertScore = 1e9;
                    for (int v = 0; v < 16; v++)
                    {
                        double dx = px - vx[v], dy = py - vy[v];
                        double dist = Math.Sqrt(dx * dx + dy * dy);
                        double dotR = 0.95 + 0.85 * vd[v];
                        if (dist <= dotR)
                        {
                            double score = dist / dotR;
                            if (score < bestVertScore)
                            {
                                bestVertScore = score;
                                bestVert = v;
                            }
                        }
                    }

                    if (bestEdge >= 0)
                    {
                        double strand = Frac((bestEdge + 1) * 0.6180339 + bestDepth * 0.17);
                        double path = (bestEdge % 2 == 0) ? bestT : 1.0 - bestT;
                        fCov[pi] += subW;
                        fPath[pi] += subW * path;
                        fStr[pi] += subW * strand;
                    }

                    bool vertexWin = bestVert >= 0 && (bestEdge < 0 || bestVertScore <= bestScore + 0.2);
                    if (vertexWin || bestEdge >= 0)
                    {
                        double depth = vertexWin ? vd[bestVert] : bestDepth;
                        double node = vertexWin ? 1.0 : NodeFromT(bestT);
                        double strand = vertexWin
                            ? Frac((bestVert + 1) * 0.6180339)
                            : Frac((bestEdge + 1) * 0.6180339 + bestDepth * 0.17);
                        sCov[pi] += subW;
                        sDep[pi] += subW * depth;
                        sNode[pi] += subW * node;
                        sStr[pi] += subW * strand;
                    }
                }
            }

            double[] strokeEnergy = new double[frameArea];
            for (int y = 0; y < Cell; y++)
            {
                for (int x = 0; x < Cell; x++)
                {
                    int i = y * Cell + x;
                    double cov = Clamp(sCov[i], 0, 1);
                    if (cov > 1e-5)
                    {
                        double depth = Clamp(sDep[i] / sCov[i], 0, 1);
                        double node = Clamp(sNode[i] / sCov[i], 0, 1);
                        double strand = Clamp(sStr[i] / sCov[i], 0, 1);
                        Put(strokesAtlas, f, x, y, depth * 255.0, node * 255.0, strand * 255.0, cov * 255.0);
                        strokeEnergy[i] = cov * (0.55 + 0.55 * depth + 0.35 * node);
                    }
                    else
                    {
                        Put(strokesAtlas, f, x, y, 0, 0, 0, 0);
                    }

                    double fcov = Clamp(fCov[i], 0, 1);
                    if (fcov > 1e-5)
                    {
                        double path = Clamp(fPath[i] / fCov[i], 0, 1);
                        int code = (int)Math.Round(path * 65535.0);
                        double hi = (code >> 8) & 255;
                        double lo = code & 255;
                        double strand = Clamp(fStr[i] / fCov[i], 0, 1);
                        Put(flowAtlas, f, x, y, hi, lo, strand * 255.0, fcov * 255.0);
                    }
                    else
                    {
                        Put(flowAtlas, f, x, y, 0, 0, 0, 0);
                    }
                }
            }

            // Glow layers from the crisp stroke energy.
            double[] near = Blur(strokeEnergy, 1.75);
            double[] wide = Blur(strokeEnergy, 4.5);
            double[] bloom = Blur(strokeEnergy, 1.10);
            int baseIdx = f * frameArea;
            for (int y = 0; y < Cell; y++)
            {
                for (int x = 0; x < Cell; x++)
                {
                    int i = y * Cell + x;
                    double dx = x + 0.5 - cx, dy = y + 0.5 - cy;
                    double r2 = dx * dx + dy * dy;
                    double core = Math.Exp(-r2 / (2.0 * 7.5 * 7.5)) * 0.30;
                    double edge = Math.Min(Math.Min(x, Cell - 1 - x), Math.Min(y, Cell - 1 - y));
                    double fade = SmoothStep(1.0, 6.0, edge);
                    double nr = near[i] * fade;
                    double wr = wide[i] * fade;
                    double br = (bloom[i] * 0.85 + core * SmoothStep(2.0, 10.0, edge)) * SmoothStep(1.0, 5.0, edge);
                    glowRawNear[baseIdx + i] = nr;
                    glowRawWide[baseIdx + i] = wr;
                    glowRawBloom[baseIdx + i] = br;
                    if (nr > maxNear) maxNear = nr;
                    if (wr > maxWide) maxWide = wr;
                    if (br > maxBloom) maxBloom = br;
                }
            }

            // Translucent 4D facet bed, far faces first.
            int[] order = new int[faces.Length];
            double[] faceDepth = new double[faces.Length];
            for (int fi = 0; fi < faces.Length; fi++)
            {
                order[fi] = fi;
                int[] q = faces[fi];
                faceDepth[fi] = (vd[q[0]] + vd[q[1]] + vd[q[2]] + vd[q[3]]) * 0.25;
            }
            Array.Sort(order, delegate(int p, int q) { return faceDepth[p].CompareTo(faceDepth[q]); });

            double[] bedA = new double[frameArea];
            double[] bedC = new double[frameArea];
            for (int oi = 0; oi < order.Length; oi++)
            {
                int fi = order[oi];
                int[] q = faces[fi];
                double x0 = vx[q[0]], y0 = vy[q[0]];
                double x1 = vx[q[1]], y1 = vy[q[1]];
                double x2 = vx[q[2]], y2 = vy[q[2]];
                double x3 = vx[q[3]], y3 = vy[q[3]];
                double depth = faceDepth[fi];
                double bright = Clamp(0.30 + 0.70 * depth + 0.10 * (Frac((fi + 1) * 0.6180339) - 0.5), 0, 1);
                double faceAlpha = 0.050 + 0.080 * depth + 0.035 * Frac((fi + 1) * 0.7548776);
                for (int y = 0; y < Cell; y++)
                {
                    double py = y + 0.5;
                    for (int x = 0; x < Cell; x++)
                    {
                        double px = x + 0.5;
                        if (!InTri(px, py, x0, y0, x1, y1, x2, y2) && !InTri(px, py, x0, y0, x2, y2, x3, y3))
                            continue;
                        int i = y * Cell + x;
                        double oldA = bedA[i];
                        double newA = faceAlpha + oldA * (1 - faceAlpha);
                        if (newA > 1e-6)
                            bedC[i] = (bright * faceAlpha + bedC[i] * oldA * (1 - faceAlpha)) / newA;
                        bedA[i] = newA;
                    }
                }
            }
            for (int y = 0; y < Cell; y++)
            {
                for (int x = 0; x < Cell; x++)
                {
                    int i = y * Cell + x;
                    double a = Clamp(bedA[i], 0, 1);
                    double shade = Clamp(bedC[i], 0, 1) * 255.0;
                    Put(bedAtlas, f, x, y, shade, shade, shade, a * 255.0);
                }
            }
        }

        // Normalize and write glow atlas.
        for (int f = 0; f < Frames; f++)
        {
            int baseIdx = f * frameArea;
            for (int y = 0; y < Cell; y++)
            {
                for (int x = 0; x < Cell; x++)
                {
                    int i = y * Cell + x;
                    double nr = Clamp(glowRawNear[baseIdx + i] / maxNear * 0.98, 0, 1);
                    double wr = Clamp(glowRawWide[baseIdx + i] / maxWide * 0.88, 0, 1);
                    double br = Clamp(glowRawBloom[baseIdx + i] / maxBloom * 0.96, 0, 1);
                    Put(glowAtlas, f, x, y, nr * 255.0, wr * 255.0, br * 255.0, 255);
                }
            }
        }

        SaveBgra(bedAtlas, AtlasW, AtlasH, Path.Combine(repoRoot, "Content", "Menu", "LuxSRBadge", "HypercubeBed.png"));
        SaveBgra(strokesAtlas, AtlasW, AtlasH, Path.Combine(repoRoot, "Content", "Menu", "LuxSRBadge", "HypercubeStrokes.png"));
        SaveBgra(flowAtlas, AtlasW, AtlasH, Path.Combine(repoRoot, "Content", "Menu", "LuxSRBadge", "HypercubeFlow.png"));
        SaveBgra(glowAtlas, AtlasW, AtlasH, Path.Combine(repoRoot, "Content", "Menu", "LuxSRBadge", "HypercubeGlow.png"));

        RenderPreview(bedAtlas, strokesAtlas, flowAtlas, glowAtlas, previewPath);
    }

    static double SampleAtlas(byte[] atlas, int frame, double u, double v, int channel)
    {
        int col = frame % Cols;
        int row = frame / Cols;
        double fx = Clamp(u, 0, 0.9999) * Cell;
        double fy = Clamp(v, 0, 0.9999) * Cell;
        int x0 = (int)Math.Floor(fx), y0 = (int)Math.Floor(fy);
        int x1 = Math.Min(Cell - 1, x0 + 1), y1 = Math.Min(Cell - 1, y0 + 1);
        double tx = fx - x0, ty = fy - y0;
        double v00 = AtlasPixel(atlas, col, row, x0, y0, channel);
        double v10 = AtlasPixel(atlas, col, row, x1, y0, channel);
        double v01 = AtlasPixel(atlas, col, row, x0, y1, channel);
        double v11 = AtlasPixel(atlas, col, row, x1, y1, channel);
        double a = v00 + (v10 - v00) * tx;
        double b = v01 + (v11 - v01) * tx;
        return (a + (b - a) * ty) / 255.0;
    }

    static double AtlasPixel(byte[] atlas, int col, int row, int x, int y, int channel)
    {
        int ax = col * Cell + x;
        int ay = row * Cell + y;
        int idx = (ay * AtlasW + ax) * 4;
        if (channel == 0) return atlas[idx + 2];
        if (channel == 1) return atlas[idx + 1];
        if (channel == 2) return atlas[idx + 0];
        return atlas[idx + 3];
    }

    static void RenderPreview(byte[] bedAtlas, byte[] strokesAtlas, byte[] flowAtlas, byte[] glowAtlas, string previewPath)
    {
        int framesToShow = 4;
        int[] frameList = new int[] { 0, 20, 45, 75 };
        int iconSize = 192;
        Color[][] palettes = new Color[][]
        {
            new Color[] { Color.FromArgb(144, 162, 199), Color.FromArgb(247, 202, 148), Color.FromArgb(30, 38, 62) },
            new Color[] { Color.FromArgb(136, 175, 199), Color.FromArgb(119, 214, 248), Color.FromArgb(20, 40, 66) }
        };
        using (Bitmap sheet = new Bitmap(framesToShow * iconSize, palettes.Length * iconSize, PixelFormat.Format32bppArgb))
        {
            using (Graphics g = Graphics.FromImage(sheet))
            {
                g.Clear(Color.FromArgb(12, 16, 26));
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                for (int row = 0; row < palettes.Length; row++)
                {
                    Color accent = palettes[row][0], highlight = palettes[row][1], deep = palettes[row][2];
                    for (int col = 0; col < framesToShow; col++)
                    {
                        int frame = frameList[col];
                        using (Bitmap icon = new Bitmap(Cell, Cell, PixelFormat.Format32bppArgb))
                        {
                            BitmapData d = icon.LockBits(new Rectangle(0, 0, Cell, Cell), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
                            byte[] buf = new byte[Cell * Cell * 4];
                            for (int y = 0; y < Cell; y++)
                            {
                                for (int x = 0; x < Cell; x++)
                                {
                                    double u = (x + 0.5) / Cell, v = (y + 0.5) / Cell;
                                    double bedR = SampleAtlas(bedAtlas, frame, u, v, 0);
                                    double bedA = SampleAtlas(bedAtlas, frame, u, v, 3);
                                    double sR = SampleAtlas(strokesAtlas, frame, u, v, 0);
                                    double sG = SampleAtlas(strokesAtlas, frame, u, v, 1);
                                    double sA = SampleAtlas(strokesAtlas, frame, u, v, 3);
                                    double gR = SampleAtlas(glowAtlas, frame, u, v, 0);
                                    double gG = SampleAtlas(glowAtlas, frame, u, v, 1);
                                    double gB = SampleAtlas(glowAtlas, frame, u, v, 2);
                                    double fR = SampleAtlas(flowAtlas, frame, u, v, 0);
                                    double fG = SampleAtlas(flowAtlas, frame, u, v, 1);
                                    double fB = SampleAtlas(flowAtlas, frame, u, v, 2);
                                    double fA = SampleAtlas(flowAtlas, frame, u, v, 3);
                                    double path = (fR * 255.0 * 65280.0 + fG * 255.0 * 255.0) / 65535.0;
                                    double phase = Frac(path - 0.13 + fB * 0.37);
                                    double packet = Math.Pow(Clamp(Math.Sin(phase * Math.PI), 0, 1), 7.0);

                                    double lr = 0, lg = 0, lb = 0;
                                    ScreenAdd(ref lr, ref lg, ref lb, deep, bedA * 0.42);
                                    ScreenAdd(ref lr, ref lg, ref lb, accent, bedA * 0.12);
                                    ScreenAdd(ref lr, ref lg, ref lb, accent, gG * 0.42);
                                    double hr = (accent.R * 0.45 + highlight.R * 0.55) / 255.0;
                                    double hg = (accent.G * 0.45 + highlight.G * 0.55) / 255.0;
                                    double hb = (accent.B * 0.45 + highlight.B * 0.55) / 255.0;
                                    ScreenAdd(ref lr, ref lg, ref lb, hr, hg, hb, gR * 0.68);
                                    ScreenAdd(ref lr, ref lg, ref lb, highlight.R / 255.0, highlight.G / 255.0, highlight.B / 255.0,
                                        fA * packet * 0.55);
                                    double lineR = (accent.R * (1 - sG) + highlight.R * sG) / 255.0 * (0.35 + 0.65 * sR);
                                    double lineG = (accent.G * (1 - sG) + highlight.G * sG) / 255.0 * (0.35 + 0.65 * sR);
                                    double lineB = (accent.B * (1 - sG) + highlight.B * sG) / 255.0 * (0.35 + 0.65 * sR);
                                    ScreenAdd(ref lr, ref lg, ref lb, lineR, lineG, lineB, sA * (0.45 + 0.55 * sR));
                                    ScreenAdd(ref lr, ref lg, ref lb, highlight.R / 255.0, highlight.G / 255.0, highlight.B / 255.0,
                                        sA * (sG * 0.35 + packet * 0.5));
                                    ScreenAdd(ref lr, ref lg, ref lb, highlight.R / 255.0, highlight.G / 255.0, highlight.B / 255.0,
                                        gB * 0.25);

                                    double bg = 0.04;
                                    double outR = Clamp(bg + lr, 0, 1);
                                    double outG = Clamp(bg + lg, 0, 1);
                                    double outB = Clamp(bg + lb, 0, 1);
                                    int idx = (y * Cell + x) * 4;
                                    buf[idx + 0] = (byte)Math.Round(Clamp(outB * 255, 0, 255));
                                    buf[idx + 1] = (byte)Math.Round(Clamp(outG * 255, 0, 255));
                                    buf[idx + 2] = (byte)Math.Round(Clamp(outR * 255, 0, 255));
                                    buf[idx + 3] = 255;
                                }
                            }
                            Marshal.Copy(buf, 0, d.Scan0, buf.Length);
                            icon.UnlockBits(d);
                            g.DrawImage(icon, new Rectangle(col * iconSize, row * iconSize, iconSize, iconSize));
                        }
                    }
                }
            }
            sheet.Save(previewPath, ImageFormat.Png);
        }
    }

    static void ScreenAdd(ref double r, ref double g, ref double b, Color c, double amount)
    {
        ScreenAdd(ref r, ref g, ref b, c.R / 255.0, c.G / 255.0, c.B / 255.0, amount);
    }

    static void ScreenAdd(ref double r, ref double g, ref double b, double cr, double cg, double cb, double amount)
    {
        amount = Clamp(amount, 0, 1);
        r += (1 - r) * cr * amount;
        g += (1 - g) * cg * amount;
        b += (1 - b) * cb * amount;
    }
}
'@
Add-Type -TypeDefinition $src -ReferencedAssemblies System.Drawing
[LuxSRBadgeHypercubeBake]::Build($RepoRoot, $PreviewPath)
Write-Output "Baked maps: $outDir"
Write-Output "Preview: $PreviewPath"
