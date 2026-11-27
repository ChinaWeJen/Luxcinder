using System;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria.ModLoader;

namespace Luxcinder.Assets.Register
{
    public class ProceduralNoises : ModSystem
    {
        public static Texture2D PixelationNoise { get; private set; }
        public static Texture2D MetaballEdgeNoise { get; private set; }
        public static Texture2D ChromaticBurstNoise { get; private set; }
        public static Texture2D ShineFlareNoise { get; private set; }
        public static Texture2D DendriticNoise { get; private set; }
        public static Texture2D TurbulentNoise { get; private set; }
        public static Texture2D WavyBlotchNoise { get; private set; }
        public static Texture2D SoftCloudNoise { get; private set; }
        public static Texture2D SoftGasStrip { get; private set; }
        /// <summary>
        /// 沿长度**无缝**、只做横截面衰减的软带（premultiplied：RGB = 255*a）。
        /// <see cref="SoftGasStrip"/> 是 straight alpha 且两头也衰减，拿去做光束焦痕会出现
        /// "硬方块 / 段间空隙"，所以灼烧带一律用这张。
        /// </summary>
        public static Texture2D SoftStripPremultiplied { get; private set; }
        public static Texture2D SoftBloomCircle { get; private set; }
        /// <summary>加法（BlendState.Additive）专用：RGB = 径向衰减，A = 同一衰减（premultiplied）。</summary>
        public static Texture2D SoftBloomCircleAdditive { get; private set; }
        public static Texture2D VowroseDiscOuter { get; private set; }
        public static Texture2D VowroseDiscInner { get; private set; }

        /// <summary>Vowrose 贴圈光带占半径比例（外/内），贴图烘焙与行波绘制共用这一个定义点
        /// （2026-11-13 加大：30%→40%、25%→32%）</summary>
        public const float VowroseBandOuter = 0.40f;
        public const float VowroseBandInner = 0.32f;
        public static Texture2D TooltipMistStreak { get; private set; }
        public static Texture2D TooltipSparkle { get; private set; }
        public static Texture2D CrtStaticNoise { get; private set; }
        /// <summary>精神污染纹理：同心环 + 螺旋 + 血管脊 + 眼窝暗斑（RGB 灰度，A=255）。</summary>
        public static Texture2D EldritchNoise { get; private set; }

        public override void Load()
        {
            if (Main.dedServ) return;
            Main.QueueMainThreadAction(() =>
            {
                PixelationNoise = CreatePixelationNoise();
                MetaballEdgeNoise = CreateDendriticNoise(512, 12345);
                ChromaticBurstNoise = CreateChromaticBurst(1024);
                ShineFlareNoise = CreateShineFlare(512);
                DendriticNoise = CreateDendriticNoise(512, 54321);
                TurbulentNoise = CreateTurbulentNoise(512, 99999);
                WavyBlotchNoise = CreateWavyBlotchNoise(512);
                SoftCloudNoise = CreateSoftCloudNoise(512, 88888);
                SoftGasStrip = CreateSoftGasStrip(512, 64);
                SoftStripPremultiplied = CreateSoftStripPremultiplied(512, 64);
                SoftBloomCircle = CreateSoftBloomCircle(512);
                SoftBloomCircleAdditive = CreateSoftBloomCirclePremultiplied(512);                VowroseDiscOuter = CreateVowroseDisc(512, 2f, VowroseBandOuter);
                VowroseDiscInner = CreateVowroseDisc(512, 2f, VowroseBandInner);
                TooltipMistStreak = CreateTooltipMistStreak(256, 64);
                TooltipSparkle = CreateTooltipSparkle(64);
                CrtStaticNoise = CreateCrtStaticNoise(256, 77777);
                EldritchNoise = CreateEldritchNoise(512, 4242);
                try
                {
                    string dir = Path.Combine(ModLoader.ModPath, "..", "ModSources", "Luxcinder", "Assets", "Textures", "Procedural");
                    Directory.CreateDirectory(dir);
                    SaveAsPng(PixelationNoise, Path.Combine(dir, "PixelationNoise.png"));
                    SaveAsPng(MetaballEdgeNoise, Path.Combine(dir, "MetaballEdgeNoise.png"));
                    SaveAsPng(ChromaticBurstNoise, Path.Combine(dir, "ChromaticBurstNoise.png"));
                    SaveAsPng(ShineFlareNoise, Path.Combine(dir, "ShineFlareNoise.png"));
                    SaveAsPng(DendriticNoise, Path.Combine(dir, "DendriticNoise.png"));
                    SaveAsPng(TurbulentNoise, Path.Combine(dir, "TurbulentNoise.png"));
                    SaveAsPng(WavyBlotchNoise, Path.Combine(dir, "WavyBlotchNoise.png"));
                    SaveAsPng(SoftCloudNoise, Path.Combine(dir, "SoftCloudNoise.png"));
                    SaveAsPng(SoftGasStrip, Path.Combine(dir, "SoftGasStrip.png"));
                    SaveAsPng(SoftBloomCircle, Path.Combine(dir, "SoftBloomCircle.png"));
                    SaveAsPng(VowroseDiscOuter, Path.Combine(dir, "VowroseDiscOuter.png"));
                    SaveAsPng(VowroseDiscInner, Path.Combine(dir, "VowroseDiscInner.png"));
                    SaveAsPng(TooltipMistStreak, Path.Combine(dir, "TooltipMistStreak.png"));
                    SaveAsPng(EldritchNoise, Path.Combine(dir, "EldritchNoise.png"));
                    SaveAsPng(TooltipSparkle, Path.Combine(dir, "TooltipSparkle.png"));
                    SaveAsPng(CrtStaticNoise, Path.Combine(dir, "CrtStaticNoise.png"));
                }
                catch { }
            });
        }

        private static void SaveAsPng(Texture2D tex, string path)
        {
            try
            {
                using FileStream fs = new FileStream(path, FileMode.Create, FileAccess.Write);
                tex.SaveAsPng(fs, tex.Width, tex.Height);
            }
            catch { }
        }

        public override void Unload()
        {
            PixelationNoise = null;
            MetaballEdgeNoise = null;
            ChromaticBurstNoise = null;
            ShineFlareNoise = null;
            DendriticNoise = null;
            TurbulentNoise = null;
            WavyBlotchNoise = null;
            SoftCloudNoise = null;
            SoftGasStrip = null;
            SoftStripPremultiplied = null;
            SoftBloomCircle = null;
            SoftBloomCircleAdditive = null;
            VowroseDiscOuter = null;
            VowroseDiscInner = null;
            TooltipMistStreak = null;
            TooltipSparkle = null;
            CrtStaticNoise = null;
            EldritchNoise = null;
        }

        private static Texture2D CreatePixelationNoise()
        {
            var tex = new Texture2D(Main.graphics.GraphicsDevice, 1, 1);
            tex.SetData(new[] { Color.White });
            return tex;
        }

        private static Texture2D CreateChromaticBurst(int size)
        {
            var tex = new Texture2D(Main.graphics.GraphicsDevice, size, size);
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
            tex.SetData(data);
            return tex;
        }

        private static Texture2D CreateShineFlare(int size)
        {
            var tex = new Texture2D(Main.graphics.GraphicsDevice, size, size);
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
            tex.SetData(data);
            return tex;
        }

        private static Texture2D CreateDendriticNoise(int size, int seed)
        {
            var tex = new Texture2D(Main.graphics.GraphicsDevice, size, size);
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
            tex.SetData(data);
            return tex;
        }

        /// <summary>
        /// 精神污染纹理：域扭曲 fBm 打底，叠同心环 + 螺旋 + 脊状"血管"，再挖 7×7 网格的眼窝
        /// （黑洞瞳 + 亮虹膜）。RGB 灰度、A=255（shader 读 .r 必须能拿到变化）。
        /// </summary>
        private static Texture2D CreateEldritchNoise(int size, int seed)
        {
            var tex = new Texture2D(Main.graphics.GraphicsDevice, size, size);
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

            tex.SetData(data);
            return tex;
        }

        private static Texture2D CreateTurbulentNoise(int size, int seed)
        {
            var tex = new Texture2D(Main.graphics.GraphicsDevice, size, size);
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
            tex.SetData(data);
            return tex;
        }

        private static Texture2D CreateWavyBlotchNoise(int size)
        {
            var tex = new Texture2D(Main.graphics.GraphicsDevice, size, size);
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
            tex.SetData(data);
            return tex;
        }

        private static Texture2D CreateSoftCloudNoise(int size, int seed)
        {
            var tex = new Texture2D(Main.graphics.GraphicsDevice, size, size);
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
            tex.SetData(data);
            return tex;
        }

        private static Texture2D CreateSoftGasStrip(int width, int height)
        {
            var tex = new Texture2D(Main.graphics.GraphicsDevice, width, height);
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
            tex.SetData(data);
            return tex;
        }

        /// <summary>
        /// 无缝软带（premultiplied）：横截面按 sin 曲线衰减到 0，长度方向只叠噪声、**不衰减**。
        /// 多段拼接无缝、也不会像 straight-alpha 那样把整块 quad 铺成硬方块。
        /// </summary>
        private static Texture2D CreateSoftStripPremultiplied(int width, int height)
        {
            var tex = new Texture2D(Main.graphics.GraphicsDevice, width, height);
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

            tex.SetData(data);
            return tex;
        }

        private static Texture2D CreateTooltipMistStreak(int width, int height)
        {
            var tex = new Texture2D(Main.graphics.GraphicsDevice, width, height);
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
            tex.SetData(data);
            return tex;
        }

        private static Texture2D CreateTooltipSparkle(int size)
        {
            var tex = new Texture2D(Main.graphics.GraphicsDevice, size, size);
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
            tex.SetData(data);
            return tex;
        }

        private static Texture2D CreateSoftBloomCircle(int size)
        {
            var tex = new Texture2D(Main.graphics.GraphicsDevice, size, size);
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
            tex.SetData(data);
            return tex;
        }

        /// <summary>加法混合专用版本：RGB 也存径向衰减，避免 Additive 下整张方形纹理变成白方块。</summary>
        private static Texture2D CreateSoftBloomCirclePremultiplied(int size)
        {
            var tex = new Texture2D(Main.graphics.GraphicsDevice, size, size);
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
            tex.SetData(data);
            return tex;
        }

        /// <summary>
        /// Vowrose 纯色渐变盘面贴图：贴圈光带——alpha 在 ρ∈[1-bandFrac, 1] 内由 1 渐灭到 0（pow curvePow），
        /// 带外全透，径向对称。流动感不在贴图里（角向亮斑方案已弃），由 DrawBandWaves 的行波细环承担。
        /// 边缘 1.5% 羽化（ρ 0.985→1.0 smoothstep），straight alpha（RGB=255）。
        /// 与 TintForAdditive 配套：贡献 = tint × tex.a。
        /// </summary>
        private static Texture2D CreateVowroseDisc(int size, float curvePow, float bandFrac)
        {
            var tex = new Texture2D(Main.graphics.GraphicsDevice, size, size);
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
            tex.SetData(data);
            return tex;
        }

        private static Texture2D CreateCrtStaticNoise(int size, int seed)
        {
            var tex = new Texture2D(Main.graphics.GraphicsDevice, size, size);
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
            tex.SetData(data);
            return tex;
        }

        }
}
