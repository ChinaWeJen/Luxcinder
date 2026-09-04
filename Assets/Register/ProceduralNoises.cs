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
        public static Texture2D ScreenShatterNoise { get; private set; }
        public static Texture2D SoftCloudNoise { get; private set; }
        public static Texture2D SoftBloomCircle { get; private set; }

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
                ScreenShatterNoise = CreateVoronoiNoise(512, 77777);
                SoftCloudNoise = CreateSoftCloudNoise(512, 88888);
                SoftBloomCircle = CreateSoftBloomCircle(512);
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
                    SaveAsPng(ScreenShatterNoise, Path.Combine(dir, "ScreenShatterNoise.png"));
                    SaveAsPng(SoftCloudNoise, Path.Combine(dir, "SoftCloudNoise.png"));
                    SaveAsPng(SoftBloomCircle, Path.Combine(dir, "SoftBloomCircle.png"));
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
            ScreenShatterNoise = null;
            SoftCloudNoise = null;
            SoftBloomCircle = null;
        }

        private static Texture2D CreatePixelationNoise()
        {
            Texture2D tex = new Texture2D(Main.graphics.GraphicsDevice, 1, 1);
            tex.SetData(new[] { Color.White });
            return tex;
        }

        private static Texture2D CreateChromaticBurst(int size)
        {
            Texture2D tex = new Texture2D(Main.graphics.GraphicsDevice, size, size);
            Color[] data = new Color[size * size];
            float cx = size * 0.5f, cy = size * 0.5f;
            Random rng = new Random(11111);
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
            Texture2D tex = new Texture2D(Main.graphics.GraphicsDevice, size, size);
            Color[] data = new Color[size * size];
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
            Texture2D tex = new Texture2D(Main.graphics.GraphicsDevice, size, size);
            Color[] data = new Color[size * size];
            Random rng = new Random(seed);
            const int points = 64;
            Vector2[] pts = new Vector2[points];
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

        private static Texture2D CreateTurbulentNoise(int size, int seed)
        {
            Texture2D tex = new Texture2D(Main.graphics.GraphicsDevice, size, size);
            Color[] data = new Color[size * size];
            Random rng = new Random(seed);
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
            Texture2D tex = new Texture2D(Main.graphics.GraphicsDevice, size, size);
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
            Texture2D tex = new Texture2D(Main.graphics.GraphicsDevice, size, size);
            Color[] data = new Color[size * size];
            Random rng = new Random(seed);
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

        private static Texture2D CreateSoftBloomCircle(int size)
        {
            Texture2D tex = new Texture2D(Main.graphics.GraphicsDevice, size, size);
            Color[] data = new Color[size * size];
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
                    byte alpha = (byte)(a * 255);
                    data[y * size + x] = new Color(255, 255, 255, alpha);
                }
            }
            tex.SetData(data);
            return tex;
        }

        private static Texture2D CreateVoronoiNoise(int size, int seed)
        {
            Texture2D tex = new Texture2D(Main.graphics.GraphicsDevice, size, size);
            Color[] data = new Color[size * size];
            Random rng = new Random(seed);
            const int cells = 32;
            Vector2[] pts = new Vector2[cells];
            for (int i = 0; i < cells; i++) pts[i] = new Vector2((float)rng.NextDouble() * size, (float)rng.NextDouble() * size);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float minDist = float.MaxValue;
                    for (int i = 0; i < cells; i++)
                    {
                        float dx = pts[i].X - x, dy = pts[i].Y - y;
                        float d = dx * dx + dy * dy;
                        if (d < minDist) minDist = d;
                    }
                    float dNorm = MathF.Sqrt(minDist) / (size * 0.25f);
                    float edge = MathHelper.Clamp(1f - MathF.Abs(dNorm - 0.5f) * 2f, 0f, 1f);
                    float a = MathHelper.SmoothStep(0f, 1f, edge);
                    byte alpha = (byte)(MathHelper.Clamp(a, 0f, 1f) * 255);
                    data[y * size + x] = new Color(255, 255, 255, alpha);
                }
            }
            tex.SetData(data);
            return tex;
        }
    }
}
