using FractalNoiseEngine;
using System;
using System.IO;
using Microsoft.Xna.Framework;

namespace Luxcinder.Assets.Register;

// The baker uses the same Vowrose band constants as the runtime renderer.
// From the repository root:
// dotnet run --project Tools/ProceduralNoiseBaker -c Release -p:TmlInstall="<tModLoader directory>" -- Assets/Textures/Procedural/Baked
public partial class ProceduralNoises
{
    public static void Main(string[] args)
    {
        if (args.Length < 1 || args.Length > 2)
            throw new ArgumentException("Pass the output directory for the baked .rawimg textures (optional second directory receives FractalNoiseAtlas.rawimg).");

        string output = args[0];
        Directory.CreateDirectory(output);
        WriteTexture(output, "PixelationNoise", 1, 1, CreatePixelationNoise());
        WriteTexture(output, "MetaballEdgeNoise", 512, 512, CreateDendriticNoise(512, 12345));
        WriteTexture(output, "ChromaticBurstNoise", 1024, 1024, CreateChromaticBurst(1024));
        WriteTexture(output, "ShineFlareNoise", 512, 512, CreateShineFlare(512));
        WriteTexture(output, "DendriticNoise", 512, 512, CreateDendriticNoise(512, 54321));
        WriteTexture(output, "TurbulentNoise", 512, 512, CreateTurbulentNoise(512, 99999));
        WriteTexture(output, "WavyBlotchNoise", 512, 512, CreateWavyBlotchNoise(512));
        WriteTexture(output, "SoftCloudNoise", 512, 512, CreateSoftCloudNoise(512, 88888));
        WriteTexture(output, "SoftGasStrip", 512, 64, CreateSoftGasStrip(512, 64));
        WriteTexture(output, "SoftStripPremultiplied", 512, 64, CreateSoftStripPremultiplied(512, 64));
        WriteTexture(output, "SoftBloomCircle", 512, 512, CreateSoftBloomCircle(512));
        WriteTexture(output, "SoftBloomCircleAdditive", 512, 512, CreateSoftBloomCirclePremultiplied(512));
        WriteTexture(output, "VowroseDiscOuter", 512, 512, CreateVowroseDisc(512, 2f, VowroseBandOuter));
        WriteTexture(output, "VowroseDiscInner", 512, 512, CreateVowroseDisc(512, 2f, VowroseBandInner));
        WriteTexture(output, "TooltipMistStreak", 256, 64, CreateTooltipMistStreak(256, 64));
        WriteTexture(output, "TooltipSparkle", 64, 64, CreateTooltipSparkle(64));
        WriteTexture(output, "CrtStaticNoise", 256, 256, CreateCrtStaticNoise(256, 77777));
        WriteTexture(output, "EldritchNoise", 512, 512, CreateEldritchNoise(512, 4242));
        WriteTexture(output, "FractalNoise", 512, 512, CreateFractalNoise(512, 20261220));
        if (args.Length == 2)
        {
            Directory.CreateDirectory(args[1]);
            WriteTexture(args[1], "FractalNoiseAtlas", 512 * 8, 512, CreateFractalNoiseAtlas(512, 8, 20261220));
        }
    }

    private static void WriteTexture(string directory, string name, int width, int height, Color[] pixels)
    {
        if (pixels.Length != width * height)
            throw new ArgumentException($"Unexpected pixel count for {name}.");

        // Match tModLoader's RawImgReader and preserve RGB even where alpha is zero.
        using var writer = new BinaryWriter(File.Create(Path.Combine(directory, name + ".rawimg")));
        writer.Write(1);
        writer.Write(width);
        writer.Write(height);
        foreach (Color pixel in pixels)
            writer.Write(pixel.PackedValue);
    }

    private static Color[] CreatePixelationNoise()
    {
        return [Color.White];
    }

    private static Color[] CreateChromaticBurst(int size)
    {
        var data = new Color[size * size];
        float cx = size * 0.5f, cy = size * 0.5f;
        var rng = new Random(11111);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x - cx, dy = y - cy;
                float dist = MathF.Sqrt(dx * dx + dy * dy) / (size * 0.5f);
                float ang = MathF.Atan2(dy, dx);
                float burst = MathF.Pow(MathHelper.Clamp(1f - dist, 0f, 1f), 1.2f);
                float rays = MathF.Abs(MathF.Sin(ang * 8f + dist * 6f)) * 0.5f + 0.5f;
                rays = MathF.Pow(rays, 1.5f) * 0.6f + 0.4f;
                float a = burst * rays * (0.9f + (float)rng.NextDouble() * 0.1f);
                a = MathHelper.Clamp(a, 0f, 1f);
                byte alpha = (byte)(a * 255);
                data[y * size + x] = new Color(255, 255, 255, alpha);
            }
        }
        return data;
    }

    private static Color[] CreateShineFlare(int size)
    {
        var data = new Color[size * size];
        float cx = size * 0.5f, cy = size * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x - cx, dy = y - cy;
                float dist = MathF.Sqrt(dx * dx + dy * dy) / (size * 0.5f);
                float ang = MathF.Atan2(dy, dx);
                float star = MathF.Pow(MathF.Abs(MathF.Cos(ang * 2f)) * MathF.Abs(MathF.Sin(ang * 2f)) * 4f, 0.7f);
                float a = MathF.Pow(MathHelper.Clamp(1f - dist, 0f, 1f), 2f) * star;
                a = MathHelper.Clamp(a * 1.5f, 0f, 1f);
                byte alpha = (byte)(a * 255);
                data[y * size + x] = new Color(255, 255, 255, alpha);
            }
        }
        return data;
    }

    private static Color[] CreateDendriticNoise(int size, int seed)
    {
        var data = new Color[size * size];
        var rng = new Random(seed);
        const int points = 64;
        var pts = new Vector2[points];
        for (int i = 0; i < points; i++) pts[i] = new Vector2((float)rng.NextDouble() * size, (float)rng.NextDouble() * size);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float minDist = float.MaxValue, second = float.MaxValue;
                for (int i = 0; i < points; i++)
                {
                    float dx = pts[i].X - x, dy = pts[i].Y - y;
                    float d = MathF.Sqrt(dx * dx + dy * dy);
                    if (d < minDist) { second = minDist; minDist = d; }
                    else if (d < second) second = d;
                }
                float worley = MathHelper.Clamp((second - minDist) / 32f, 0f, 1f);
                float nx = x / 64f, ny = y / 64f;
                float perlin = (MathF.Sin(nx * 6.28f) * MathF.Cos(ny * 6.28f) * 0.5f + 0.5f);
                float a = worley * 0.7f + perlin * 0.3f;
                a = MathF.Pow(a, 1.2f);
                byte alpha = (byte)(MathHelper.Clamp(a, 0f, 1f) * 255);
                data[y * size + x] = new Color(255, 255, 255, alpha);
            }
        }
        return data;
    }

    /// <summary>
    /// 精神污染纹理：域扭曲 fBm 打底，叠同心环 + 螺旋 + 脊状"血管"，再挖 7×7 网格的眼窝
    /// （黑洞瞳 + 亮虹膜）。RGB 灰度、A=255（shader 读 .r 必须能拿到变化）。
    /// </summary>
    private static Color[] CreateEldritchNoise(int size, int seed)
    {
        var data = new Color[size * size];
        var rng = new Random(seed);

        const int Lattice = 32;
        float[,] lattice = new float[Lattice, Lattice];
        for (int y = 0; y < Lattice; y++)
            for (int x = 0; x < Lattice; x++)
                lattice[x, y] = (float)rng.NextDouble();

        float Sample(float fx, float fy)
        {
            int x0 = (int)MathF.Floor(fx), y0 = (int)MathF.Floor(fy);
            float tx = fx - x0, ty = fy - y0;
            tx = tx * tx * (3f - 2f * tx);
            ty = ty * ty * (3f - 2f * ty);

            int x1 = ((x0 + 1) % Lattice + Lattice) % Lattice;
            int y1 = ((y0 + 1) % Lattice + Lattice) % Lattice;
            x0 = (x0 % Lattice + Lattice) % Lattice;
            y0 = (y0 % Lattice + Lattice) % Lattice;

            float a = MathHelper.Lerp(lattice[x0, y0], lattice[x1, y0], tx);
            float b = MathHelper.Lerp(lattice[x0, y1], lattice[x1, y1], tx);
            return MathHelper.Lerp(a, b, ty);
        }

        float Fbm(float fx, float fy, int octaves)
        {
            float sum = 0f, amp = 1f, norm = 0f, f = 1f;
            for (int o = 0; o < octaves; o++)
            {
                sum += Sample(fx * f, fy * f) * amp;
                norm += amp;
                amp *= 0.5f;
                f *= 2f;
            }
            return sum / norm;
        }

        static float Hash01(float x, float y, int salt)
        {
            float h = MathF.Sin(x * 127.1f + y * 311.7f + salt * 74.7f) * 43758.5453f;
            return h - MathF.Floor(h);
        }

        const int Cells = 7;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float u = x / (float)size;
                float v = y / (float)size;
                float px = (u - 0.5f) * 2f;
                float py = (v - 0.5f) * 2f;
                float r = MathF.Sqrt(px * px + py * py);
                float ang = MathF.Atan2(py, px);

                // 域扭曲：让所有图案都"长歪"，不像机械图案
                float wx = Fbm(u * 6f + 1.7f, v * 6f + 5.3f, 4) - 0.5f;
                float wy = Fbm(u * 6f + 9.1f, v * 6f + 2.9f, 4) - 0.5f;
                float qx = u + wx * 0.18f;
                float qy = v + wy * 0.18f;

                // 同心环 + 五臂螺旋（催眠感）
                float rings = 0.5f + 0.5f * MathF.Sin(r * 42f + Fbm(qx * 8f, qy * 8f, 3) * 12f);
                float spiral = 0.5f + 0.5f * MathF.Sin(ang * 5f + r * 26f - Fbm(qx * 5f, qy * 5f, 3) * 9f);

                // 脊状"血管/触须"
                float ridge = 1f - MathF.Abs(Fbm(qx * 9f + 3.1f, qy * 9f + 7.7f, 4) * 2f - 1f);
                ridge = MathF.Pow(MathHelper.Clamp(ridge, 0f, 1f), 3f);

                float value = 0.28f + 0.44f * ridge + 0.18f * rings * spiral;

                // 眼窝：每格一只，随机位置与大小；亮虹膜 + 黑洞瞳
                float cx = MathF.Floor(u * Cells);
                float cy = MathF.Floor(v * Cells);
                float h1 = Hash01(cx, cy, 1);
                float h2 = Hash01(cx, cy, 2);
                float h3 = Hash01(cx, cy, 3);

                float ex = (cx + 0.25f + 0.5f * h1) / Cells;
                float ey = (cy + 0.25f + 0.5f * h2) / Cells;
                float er = 0.014f + 0.020f * h3;

                float dx = u - ex;
                float dy = v - ey;
                float d = MathF.Sqrt(dx * dx + dy * dy);

                float iris = MathHelper.Clamp(1f - MathF.Abs(d - er) / (er * 0.55f), 0f, 1f);
                float pupil = MathHelper.Clamp(1f - d / (er * 0.85f), 0f, 1f);

                value += iris * iris * 0.60f;
                value *= 1f - pupil * 0.85f;

                value = MathHelper.Clamp(value * 1.18f - 0.06f, 0f, 1f);
                byte b = (byte)(value * 255f);
                data[y * size + x] = new Color(b, b, b);
            }
        }

        return data;
    }

    /// <summary>
    /// 通用无缝分形杂色（512×512，四方连续，RGB 灰度、A=255），改用 Downloads/fractal-noise.zip 的 FractalNoiseEngine
    /// （AE 分形杂色同参数：3D Perlin + fBm + SampleTileable 无缝采样）：
    ///   R = TurbulentSmooth fBm（Scale=128, Complexity=6, SubInfluence=0.5, Contrast=120），
    ///   G = Ridged（(1-|n|)^2，山脊 / 裂纹），
    ///   B = TurbulentSharp（|n| billow，烟云 / 火舌）。
    /// 三个通道独立种子；Scale=128 整除 512 保证 SampleTileable 的整数周期与画面宽度对齐，无缝平铺。
    /// </summary>
    private static Color[] CreateFractalNoise(int size, int seed)
    {
        var fbmOpts = new FractalNoiseOptions
        {
            Seed = seed,
            Scale = 128f,
            Complexity = 6,
            SubInfluence = 0.5f,
            SubScaling = 0.5f,
            Type = FractalType.TurbulentSmooth,
            Contrast = 200f,
            Brightness = 0f,
        };
        var ridgedOpts = new FractalNoiseOptions
        {
            Seed = seed + 101,
            Scale = 128f,
            Complexity = 6,
            SubInfluence = 0.5f,
            SubScaling = 0.5f,
            Type = FractalType.Ridged,
            Contrast = 130f,
            Brightness = -18f,
        };
        var sharpOpts = new FractalNoiseOptions
        {
            Seed = seed + 203,
            Scale = 128f,
            Complexity = 6,
            SubInfluence = 0.55f,
            SubScaling = 0.5f,
            Type = FractalType.TurbulentSharp,
            Contrast = 180f,
            Brightness = 48f,
        };
        var fbm = new FractalNoise(fbmOpts);
        var ridged = new FractalNoise(ridgedOpts);
        var sharp = new FractalNoise(sharpOpts);

        Color[] data = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float fr = fbm.SampleTileable(x, y, size, size, fbmOpts.Evolution);
                float gr = ridged.SampleTileable(x, y, size, size, ridgedOpts.Evolution);
                float br = sharp.SampleTileable(x, y, size, size, sharpOpts.Evolution);
                data[y * size + x] = new Color(
                    (byte)(MathHelper.Clamp(fr, 0f, 1f) * 255f + 0.5f),
                    (byte)(MathHelper.Clamp(gr, 0f, 1f) * 255f + 0.5f),
                    (byte)(MathHelper.Clamp(br, 0f, 1f) * 255f + 0.5f),
                    (byte)255);
            }
        }
        return data;
    }
    /// <summary>
    /// 演化版分形杂色图集：8 帧横向排列（4096×512，每帧 512²），每帧 RGB 语义同 FractalNoise；
    /// 帧间 Evolution = 256 * f / frames，0→256 无缝循环（FractalNoiseEngine 的 z 轴周期）。
    /// </summary>
    private static Color[] CreateFractalNoiseAtlas(int size, int frames, int seed)
    {
        var fbm = new FractalNoise(new FractalNoiseOptions
        {
            Seed = seed, Scale = 128f, Complexity = 6, SubInfluence = 0.5f, SubScaling = 0.5f,
            Type = FractalType.TurbulentSmooth, Contrast = 200f, Brightness = 0f,
        });
        var ridged = new FractalNoise(new FractalNoiseOptions
        {
            Seed = seed + 101, Scale = 128f, Complexity = 6, SubInfluence = 0.5f, SubScaling = 0.5f,
            Type = FractalType.Ridged, Contrast = 130f, Brightness = -18f,
        });
        var sharp = new FractalNoise(new FractalNoiseOptions
        {
            Seed = seed + 203, Scale = 128f, Complexity = 6, SubInfluence = 0.55f, SubScaling = 0.5f,
            Type = FractalType.TurbulentSharp, Contrast = 180f, Brightness = 48f,
        });

        int width = size * frames;
        Color[] data = new Color[width * size];
        for (int f = 0; f < frames; f++)
        {
            float evolution = 256f * f / frames;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float fr = fbm.SampleTileable(x, y, size, size, evolution);
                    float gr = ridged.SampleTileable(x, y, size, size, evolution);
                    float br = sharp.SampleTileable(x, y, size, size, evolution);
                    data[y * width + f * size + x] = new Color(
                        (byte)(MathHelper.Clamp(fr, 0f, 1f) * 255f + 0.5f),
                        (byte)(MathHelper.Clamp(gr, 0f, 1f) * 255f + 0.5f),
                        (byte)(MathHelper.Clamp(br, 0f, 1f) * 255f + 0.5f),
                        (byte)255);
                }
            }
        }
        return data;
    }

    private static byte NormalizeToByte(float value, float min, float max)
    {
        float t = MathHelper.Clamp((value - min) / MathF.Max(max - min, 1e-5f), 0f, 1f);
        return (byte)(t * 255f + 0.5f);
    }

    private static Color[] CreateTurbulentNoise(int size, int seed)
    {
        var data = new Color[size * size];
        var rng = new Random(seed);
        float[,] noise = new float[size, size];
        for (int y = 0; y < size; y++) for (int x = 0; x < size; x++) noise[x, y] = (float)rng.NextDouble();
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float amp = 1f, freq = 1f, sum = 0f, norm = 0f;
                for (int o = 0; o < 5; o++)
                {
                    int sx = (int)(x * freq) % size, sy = (int)(y * freq) % size;
                    if (sx < 0) sx += size; if (sy < 0) sy += size;
                    float n = noise[sx, sy] * 2f - 1f;
                    sum += MathF.Abs(n) * amp;
                    norm += amp;
                    amp *= 0.5f; freq *= 2f;
                }
                float a = sum / norm;
                a = MathHelper.Clamp(a, 0f, 1f);
                byte alpha = (byte)(a * 255);
                data[y * size + x] = new Color(255, 255, 255, alpha);
            }
        }
        return data;
    }

    private static Color[] CreateWavyBlotchNoise(int size)
    {
        Color[] data = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float nx = x / (float)size, ny = y / (float)size;
                float wave = MathF.Sin(nx * 12f * MathF.PI + ny * 8f * MathF.PI) * 0.25f + MathF.Sin(ny * 18f * MathF.PI) * 0.25f;
                float dx = nx + wave * 0.05f;
                float dy = ny + wave * 0.05f;
                float blotch = MathF.Sin(dx * 10f * MathF.PI) * MathF.Cos(dy * 10f * MathF.PI);
                blotch = blotch * 0.5f + 0.5f;
                blotch = MathF.Pow(blotch, 1.5f);
                float a = MathHelper.Clamp(blotch, 0f, 1f);
                byte alpha = (byte)(a * 255);
                data[y * size + x] = new Color(255, 255, 255, alpha);
            }
        }
        return data;
    }

    private static Color[] CreateSoftCloudNoise(int size, int seed)
    {
        var data = new Color[size * size];
        var rng = new Random(seed);
        float[,] noise = new float[size, size];
        for (int y = 0; y < size; y++) for (int x = 0; x < size; x++) noise[x, y] = (float)rng.NextDouble();
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float amp = 1f, freq = 1f, sum = 0f, norm = 0f;
                for (int o = 0; o < 4; o++)
                {
                    int sx = Math.Clamp((int)(x * freq), 0, size - 1);
                    int sy = Math.Clamp((int)(y * freq), 0, size - 1);
                    float n = noise[sx, sy];
                    sum += n * amp;
                    norm += amp;
                    amp *= 0.5f; freq *= 2f;
                }
                float a = sum / norm;
                a = MathHelper.SmoothStep(0.25f, 0.75f, a);
                a = MathF.Pow(a, 1.4f);
                a = MathHelper.Clamp(a, 0f, 1f);
                byte alpha = (byte)(a * 255);
                data[y * size + x] = new Color(255, 255, 255, alpha);
            }
        }
        return data;
    }

    private static Color[] CreateSoftGasStrip(int width, int height)
    {
        var data = new Color[width * height];
        var rng = new Random(42424);
        const int latW = 32, latH = 4;
        float[,] lattice = new float[latW, latH];
        for (int y = 0; y < latH; y++)
            for (int x = 0; x < latW; x++)
                lattice[x, y] = (float)rng.NextDouble();

        static float SmoothInterp(float a, float b, float t)
        {
            t = t * t * (3f - 2f * t);
            return a + (b - a) * t;
        }

        float ValueAt(float fx, float fy)
        {
            fx -= MathF.Floor(fx);
            fy -= MathF.Floor(fy);
            float gx = fx * latW;
            float gy = fy * latH;
            int x0 = (int)gx % latW;
            int y0 = (int)gy % latH;
            int x1 = (x0 + 1) % latW;
            int y1 = (y0 + 1) % latH;
            float tx = gx - (int)gx;
            float ty = gy - (int)gy;
            float c00 = lattice[x0, y0];
            float c10 = lattice[x1, y0];
            float c01 = lattice[x0, y1];
            float c11 = lattice[x1, y1];
            float top = SmoothInterp(c00, c10, tx);
            float bottom = SmoothInterp(c01, c11, tx);
            return SmoothInterp(top, bottom, ty);
        }

        float Fbm(float px, float py)
        {
            float amp = 1f, freq = 1f, sum = 0f, norm = 0f;
            for (int o = 0; o < 3; o++)
            {
                sum += ValueAt(px * freq, py * freq) * amp;
                norm += amp;
                amp *= 0.5f;
                freq *= 2f;
            }
            return sum / norm;
        }

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                float u = x / (float)width;
                float v = y / (float)height;
                float edgeX = MathHelper.Clamp(u, 0f, 1f) * (1f - MathHelper.Clamp(u, 0f, 1f));
                float edgeY = MathHelper.Clamp(v, 0f, 1f) * (1f - MathHelper.Clamp(v, 0f, 1f));
                float fade = MathF.Pow(edgeX * 4f, 0.7f) * MathF.Pow(edgeY * 4f, 0.7f);
                float n = Fbm(u * 0.5f + 0.35f, v * 1.5f + 0.2f);
                n = MathHelper.SmoothStep(0.25f, 0.75f, n);
                float a = MathHelper.Clamp(fade * n, 0f, 1f);
                var alpha = (byte)(a * 255);
                data[y * width + x] = new Color(255, 255, 255, alpha);
            }
        }
        return data;
    }

    /// <summary>
    /// 无缝软带（premultiplied）：横截面按 sin 曲线衰减到 0，长度方向只叠噪声、**不衰减**。
    /// 多段拼接无缝、也不会像 straight-alpha 那样把整块 quad 铺成硬方块。
    /// </summary>
    private static Color[] CreateSoftStripPremultiplied(int width, int height)
    {
        var data = new Color[width * height];
        var rng = new Random(91827);
        const int latW = 48, latH = 8;
        float[,] lattice = new float[latW, latH];
        for (int y = 0; y < latH; y++)
            for (int x = 0; x < latW; x++)
                lattice[x, y] = (float)rng.NextDouble();

        static float SmoothInterp(float a, float b, float t)
        {
            t = t * t * (3f - 2f * t);
            return a + (b - a) * t;
        }

        float ValueAt(float fx, float fy)
        {
            fx -= MathF.Floor(fx);
            fy -= MathF.Floor(fy);
            float gx = fx * latW;
            float gy = fy * latH;
            int x0 = (int)gx % latW;
            int y0 = (int)gy % latH;
            int x1 = (x0 + 1) % latW;
            int y1 = (y0 + 1) % latH;
            float tx = gx - (int)gx;
            float ty = gy - (int)gy;
            float top = SmoothInterp(lattice[x0, y0], lattice[x1, y0], tx);
            float bottom = SmoothInterp(lattice[x0, y1], lattice[x1, y1], tx);
            return SmoothInterp(top, bottom, ty);
        }

        for (int y = 0; y < height; y++)
        {
            float v = y / (float)(height - 1);
            float profile = MathF.Pow(MathF.Sin(v * MathF.PI), 1.35f);
            for (int x = 0; x < width; x++)
            {
                float u = x / (float)width;
                float n = ValueAt(u * 2f, v * 1.6f) * 0.65f + ValueAt(u * 5f, v * 2.4f) * 0.35f;
                float a = MathHelper.Clamp(profile * (0.55f + 0.75f * n), 0f, 1f);
                byte value = (byte)(a * 255f);
                data[y * width + x] = new Color(value, value, value, value);
            }
        }

        return data;
    }

    private static Color[] CreateTooltipMistStreak(int width, int height)
    {
        Color[] data = new Color[width * height];
        Random rng = new Random(20261010);
        const int latW = 24, latH = 6;
        float[,] lattice = new float[latW, latH];
        for (int y = 0; y < latH; y++)
            for (int x = 0; x < latW; x++)
                lattice[x, y] = (float)rng.NextDouble();

        static float SmoothInterp(float a, float b, float t)
        {
            t = t * t * (3f - 2f * t);
            return a + (b - a) * t;
        }

        float ValueAt(float fx, float fy)
        {
            fx -= MathF.Floor(fx);
            float gx = fx * latW;
            float gy = MathHelper.Clamp(fy, 0f, 0.999f) * latH;
            int x0 = (int)gx % latW;
            int y0 = (int)gy % latH;
            int x1 = (x0 + 1) % latW;
            int y1 = Math.Min(y0 + 1, latH - 1);
            float tx = gx - (int)gx;
            float ty = gy - (int)gy;
            float top = SmoothInterp(lattice[x0, y0], lattice[x1, y0], tx);
            float bottom = SmoothInterp(lattice[x0, y1], lattice[x1, y1], tx);
            return SmoothInterp(top, bottom, ty);
        }

        float Fbm(float px, float py)
        {
            float amp = 1f, freq = 1f, sum = 0f, norm = 0f;
            for (int o = 0; o < 3; o++)
            {
                sum += ValueAt(px * freq, py * freq) * amp;
                norm += amp;
                amp *= 0.5f;
                freq *= 2f;
            }
            return sum / norm;
        }

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                float u = x / (float)width;
                float v = y / (float)height;
                float dx = (u - 0.5f) * 2f;
                float dy = (v - 0.5f) * 2f;
                float fall = MathF.Exp(-dx * dx * 4.8f) * MathF.Exp(-dy * dy * 6.8f);
                float n = Fbm(u * 1.0f, v * 0.7f);
                n = MathHelper.SmoothStep(0.25f, 0.75f, n);
                float band = 0.8f + 0.2f * MathF.Sin((v * 2f + 0.15f) * MathF.PI);
                float a = MathHelper.Clamp(fall * (0.4f + 0.6f * n) * band, 0f, 1f);
                data[y * width + x] = new Color(255, 255, 255, (byte)(a * 255));
            }
        }
        return data;
    }

    private static Color[] CreateTooltipSparkle(int size)
    {
        var data = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x / (float)size - 0.5f) * 2f;
                float dy = (y / (float)size - 0.5f) * 2f;
                float r2 = dx * dx + dy * dy;
                float core = MathF.Exp(-r2 * 18f);
                float rayH = MathF.Pow(Math.Max(0f, 1f - Math.Abs(dy) * 6f), 3f) * MathF.Pow(Math.Max(0f, 1f - Math.Abs(dx) * 1.2f), 2f);
                float rayV = MathF.Pow(Math.Max(0f, 1f - Math.Abs(dx) * 6f), 3f) * MathF.Pow(Math.Max(0f, 1f - Math.Abs(dy) * 1.2f), 2f);
                float dd = (Math.Abs(dx) - Math.Abs(dy)) * 2f;
                float rayD = MathF.Pow(Math.Max(0f, 1f - Math.Abs(dd) * 4f), 3f) * MathF.Pow(Math.Max(0f, 1f - r2 * 1.5f), 2f) * 0.5f;
                float a = MathHelper.Clamp(core + rayH + rayV + rayD, 0f, 1f);
                data[y * size + x] = new Color(255, 255, 255, (byte)(a * 255));
            }
        }
        return data;
    }

    private static Color[] CreateSoftBloomCircle(int size)
    {
        var data = new Color[size * size];
        float cx = size * 0.5f, cy = size * 0.5f;
        float r = size * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x - cx, dy = y - cy;
                float dist = MathF.Sqrt(dx * dx + dy * dy) / r;
                float a = MathHelper.Clamp(1f - dist, 0f, 1f);
                a = MathF.Pow(a, 2.2f);
                a = MathHelper.SmoothStep(0f, 1f, a);
                a = MathHelper.Clamp(a, 0f, 1f);
                // premultiplied：RGB 也存衰减（rgb = a*255）。
                // 用 Color(255,255,255,alpha) 在 premultiplied AlphaBlend 下会留硬边方块（2026-09-06 已踩过）。
                byte value = (byte)(a * 255);
                data[y * size + x] = new Color(value, value, value, value);
            }
        }
        return data;
    }

    /// <summary>加法混合专用版本：RGB 也存径向衰减，避免 Additive 下整张方形纹理变成白方块。</summary>
    private static Color[] CreateSoftBloomCirclePremultiplied(int size)
    {
        var data = new Color[size * size];
        float cx = size * 0.5f, cy = size * 0.5f;
        float r = size * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x - cx, dy = y - cy;
                float dist = MathF.Sqrt(dx * dx + dy * dy) / r;
                float a = MathHelper.Clamp(1f - dist, 0f, 1f);
                a = MathF.Pow(a, 2.2f);
                a = MathHelper.SmoothStep(0f, 1f, a);
                byte value = (byte)(MathHelper.Clamp(a, 0f, 1f) * 255);
                data[y * size + x] = new Color(value, value, value, value);
            }
        }
        return data;
    }

    /// <summary>
    /// Vowrose 纯色渐变盘面贴图：贴圈光带——alpha 在 ρ∈[1-bandFrac, 1] 内由 1 渐灭到 0（pow curvePow），
    /// 带外全透，径向对称。流动感不在贴图里（角向亮斑方案已弃），由 DrawBandWaves 的行波细环承担。
    /// 边缘 1.5% 羽化（ρ 0.985→1.0 smoothstep），straight alpha（RGB=255）。
    /// 与 TintForAdditive 配套：贡献 = tint × tex.a。
    /// </summary>
    private static Color[] CreateVowroseDisc(int size, float curvePow, float bandFrac)
    {
        Color[] data = new Color[size * size];
        float half = size * 0.5f;
        float stop = 1f - bandFrac;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x - half, dy = y - half;
                float dist = MathF.Sqrt(dx * dx + dy * dy) / half;
                float bt = MathHelper.Clamp((dist - stop) / bandFrac, 0f, 1f);
                float a = MathF.Pow(bt, curvePow);
                if (dist > 0.985f)
                {
                    float t = (dist - 0.985f) / 0.015f;
                    t = MathHelper.Clamp(t, 0f, 1f);
                    a *= 1f - t * t * (3f - 2f * t);
                }
                byte alpha = (byte)(MathHelper.Clamp(a, 0f, 1f) * 255);
                data[y * size + x] = new Color(255, 255, 255, alpha);
            }
        }
        return data;
    }

    private static Color[] CreateCrtStaticNoise(int size, int seed)
    {
        var data = new Color[size * size];
        var rng = new Random(seed);
        var rowBase = new float[size];
        for (int y = 0; y < size; y++)
            rowBase[y] = (float)rng.NextDouble();
        var rowPhase = new float[size];
        for (int y = 0; y < size; y++)
            rowPhase[y] = (float)rng.NextDouble() * 6.28f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float nx = x / (float)size;
                float band = rowBase[y];
                float wave = 0.5f + 0.5f * MathF.Sin(nx * 9.0f * MathF.PI + rowPhase[y]);
                float wiggle = 0.5f + 0.5f * MathF.Sin(nx * 37.0f + rowPhase[y] * 2.0f);
                float a = MathHelper.Clamp(band * 0.55f + wave * 0.3f + wiggle * 0.15f, 0f, 1f);
                a = MathF.Pow(a, 1.6f);
                byte alpha = (byte)(a * 255);
                data[y * size + x] = new Color(alpha, alpha, alpha, alpha);
            }
        }
        return data;
    }
}
