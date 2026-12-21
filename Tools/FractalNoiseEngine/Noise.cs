using System;

namespace FractalNoiseEngine;

/// <summary>三维梯度噪声（Perlin），带种子，可选平铺。</summary>
public sealed class PerlinNoise
{
    private readonly int[] _p = new int[512];

    public PerlinNoise(int seed)
    {
        var perm = new int[256];
        for (int i = 0; i < 256; i++) perm[i] = i;
        var rng = new Random(seed);
        for (int i = 255; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (perm[i], perm[j]) = (perm[j], perm[i]);
        }
        for (int i = 0; i < 512; i++) _p[i] = perm[i & 255];
    }

    private static float Fade(float t) => t * t * t * (t * (t * 6f - 15f) + 10f);
    private static float Lerp(float a, float b, float t) => a + t * (b - a);

    private static float Grad(int hash, float x, float y, float z)
    {
        int h = hash & 15;
        float u = h < 8 ? x : y;
        float v = h < 4 ? y : (h == 12 || h == 14 ? x : z);
        return ((h & 1) == 0 ? u : -u) + ((h & 2) == 0 ? v : -v);
    }

    private static int Wrap(int v, int period) => period > 0 ? ((v % period) + period) % period : (v & 255);

    private int Hash(int x, int y, int z, int px, int py, int pz)
    {
        int X = Wrap(x, px) & 255, Y = Wrap(y, py) & 255, Z = Wrap(z, pz) & 255;
        return _p[(_p[(_p[X] + Y) & 255] + Z) & 255];
    }

    /// <summary>返回大致 -1..1 的连续噪声。</summary>
    public float Noise(float x, float y, float z, int px = 0, int py = 0, int pz = 0)
    {
        int xi = (int)MathF.Floor(x), yi = (int)MathF.Floor(y), zi = (int)MathF.Floor(z);
        float xf = x - xi, yf = y - yi, zf = z - zi;

        float u = Fade(xf), v = Fade(yf), w = Fade(zf);

        float n000 = Grad(Hash(xi, yi, zi, px, py, pz), xf, yf, zf);
        float n100 = Grad(Hash(xi + 1, yi, zi, px, py, pz), xf - 1, yf, zf);
        float n010 = Grad(Hash(xi, yi + 1, zi, px, py, pz), xf, yf - 1, zf);
        float n110 = Grad(Hash(xi + 1, yi + 1, zi, px, py, pz), xf - 1, yf - 1, zf);
        float n001 = Grad(Hash(xi, yi, zi + 1, px, py, pz), xf, yf, zf - 1);
        float n101 = Grad(Hash(xi + 1, yi, zi + 1, px, py, pz), xf - 1, yf, zf - 1);
        float n011 = Grad(Hash(xi, yi + 1, zi + 1, px, py, pz), xf, yf - 1, zf - 1);
        float n111 = Grad(Hash(xi + 1, yi + 1, zi + 1, px, py, pz), xf - 1, yf - 1, zf - 1);

        float x00 = Lerp(n000, n100, u);
        float x10 = Lerp(n010, n110, u);
        float x01 = Lerp(n001, n101, u);
        float x11 = Lerp(n011, n111, u);

        return Lerp(Lerp(x00, x10, v), Lerp(x01, x11, v), w);
    }
}

public enum FractalType
{
    Linear,
    TurbulentSmooth,
    TurbulentBasic,
    TurbulentSharp,
    Ridged,
}

/// <summary>与 AE「分形杂色」对应的参数集。</summary>
public sealed class FractalNoiseOptions
{
    /// <summary>AE 的「缩放」：越大特征越大。单位是像素。</summary>
    public float Scale { get; set; } = 100f;
    /// <summary>横向拉伸倍数（1 = 不变形）。</summary>
    public float ScaleX { get; set; } = 1f;
    public float ScaleY { get; set; } = 1f;
    /// <summary>AE 的「复杂度」：叠加的倍频层数，1..20。</summary>
    public int Complexity { get; set; } = 6;
    /// <summary>AE 的「子影响」：每层振幅的衰减比，默认 0.5。</summary>
    public float SubInfluence { get; set; } = 0.5f;
    /// <summary>AE 的「子缩放」：每层频率的变化比，默认 0.5（即频率翻倍）。</summary>
    public float SubScaling { get; set; } = 0.5f;
    public FractalType Type { get; set; } = FractalType.TurbulentSmooth;
    /// <summary>AE 的「对比度」，100 = 不变。</summary>
    public float Contrast { get; set; } = 100f;
    /// <summary>AE 的「亮度」，0 = 不变（-100..100）。</summary>
    public float Brightness { get; set; } = 0f;
    public int Seed { get; set; } = 0;
    /// <summary>演化：z 轴偏移。噪声在 z 方向以 256 为周期，0→256 循环无缝。</summary>
    public float Evolution { get; set; } = 0f;
    public float OffsetX { get; set; } = 0f;
    public float OffsetY { get; set; } = 0f;
}

/// <summary>fBm 分形噪声采样器。</summary>
public sealed class FractalNoise
{
    private readonly PerlinNoise _noise;

    public FractalNoiseOptions Options { get; }

    public FractalNoise(FractalNoiseOptions options)
    {
        Options = options ?? new FractalNoiseOptions();
        _noise = new PerlinNoise(Options.Seed);
    }

    public FractalNoise(int seed) : this(new FractalNoiseOptions { Seed = seed }) { }

    /// <summary>Evolution 取 Options 里的值。</summary>
    public float Sample(float x, float y) => Sample(x, y, Options.Evolution);

    /// <summary>返回 0..1。</summary>
    public float Sample(float x, float y, float evolution)
    {
        var o = Options;
        float scale = MathF.Max(1e-4f, o.Scale);
        float invSub = o.SubScaling <= 0.0001f ? 2f : 1f / o.SubScaling;

        float f = 1f, amp = 1f, sum = 0f, norm = 0f;
        int complexity = Math.Clamp(o.Complexity, 1, 20);
        for (int i = 0; i < complexity; i++)
        {
            float n = _noise.Noise(
                (x + o.OffsetX) * f / scale * o.ScaleX,
                (y + o.OffsetY) * f / scale * o.ScaleY,
                evolution * f + i * 17.31f);

            float v;
            switch (o.Type)
            {
                case FractalType.TurbulentSharp:
                    v = MathF.Abs(n);
                    break;
                case FractalType.Ridged:
                    v = 1f - MathF.Abs(n);
                    v *= v;
                    break;
                default:
                    v = n;
                    break;
            }
            sum += v * amp;
            norm += amp;
            amp *= o.SubInfluence;
            f *= invSub;
        }

        float r = norm > 0 ? sum / norm : 0f;
        if (o.Type != FractalType.TurbulentSharp && o.Type != FractalType.Ridged)
            r = r * 0.5f + 0.5f;

        r = (r - 0.5f) * (o.Contrast / 100f) + 0.5f + o.Brightness / 100f;
        return Math.Clamp(r, 0f, 1f);
    }

    /// <summary>在 width×height 像素范围内左右上下无缝平铺采样，返回 0..1。</summary>
    public float SampleTileable(float x, float y, int width, int height, float evolution)
    {
        var o = Options;
        float scale = MathF.Max(1e-4f, o.Scale);
        int basePx = Math.Max(1, (int)MathF.Round(width / scale * o.ScaleX));
        int basePy = Math.Max(1, (int)MathF.Round(height / scale * o.ScaleY));
        float invSub = o.SubScaling <= 0.0001f ? 2f : 1f / o.SubScaling;

        float f = 1f, amp = 1f, sum = 0f, norm = 0f;
        int complexity = Math.Clamp(o.Complexity, 1, 20);
        for (int i = 0; i < complexity; i++)
        {
            int fi = Math.Max(1, (int)MathF.Round(f));
            float n = _noise.Noise(
                x * f / scale * o.ScaleX,
                y * f / scale * o.ScaleY,
                evolution * f + i * 17.31f,
                basePx * fi, basePy * fi);

            float v;
            switch (o.Type)
            {
                case FractalType.TurbulentSharp:
                    v = MathF.Abs(n);
                    break;
                case FractalType.Ridged:
                    v = 1f - MathF.Abs(n);
                    v *= v;
                    break;
                default:
                    v = n;
                    break;
            }
            sum += v * amp;
            norm += amp;
            amp *= o.SubInfluence;
            f *= invSub;
        }

        float r = norm > 0 ? sum / norm : 0f;
        if (o.Type != FractalType.TurbulentSharp && o.Type != FractalType.Ridged)
            r = r * 0.5f + 0.5f;

        r = (r - 0.5f) * (o.Contrast / 100f) + 0.5f + o.Brightness / 100f;
        return Math.Clamp(r, 0f, 1f);
    }
}
