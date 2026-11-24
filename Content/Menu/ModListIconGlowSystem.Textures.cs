using Luxcinder.VFXLibrary.UIsEffect.Animation;

namespace Luxcinder.Content.Menu
{
    public sealed partial class ModListIconGlowSystem
    {
        private const int NebulaTextureWidth = 384;
        private const int NebulaTextureHeight = 192;

        private static Texture2D _softParticleTexture;
        private static Texture2D _nebulaTexture;
        private static Texture2D _galaxyTexture;
        private static Texture2D[] _cornerMaskTextures;
        private static GraphicsDevice _generatedTextureDevice;

        private static void EnsureTextures()
        {
            GraphicsDevice gd = Main.instance?.GraphicsDevice;
            if (gd == null)
                return;

            if (!ReferenceEquals(_generatedTextureDevice, gd))
            {
                DisposeGeneratedTextures();
                _generatedTextureDevice = gd;
            }

            if (IsTextureUsable(_softParticleTexture, gd) &&
                IsTextureUsable(_nebulaTexture, gd) &&
                IsTextureUsable(_galaxyTexture, gd))
                return;

            try
            {
                if (!IsTextureUsable(_softParticleTexture, gd))
                {
                    TryDispose(ref _softParticleTexture);
                    _softParticleTexture = CreateSoftParticleTexture(gd, 96);
                }

                if (!IsTextureUsable(_nebulaTexture, gd))
                {
                    TryDispose(ref _nebulaTexture);
                    _nebulaTexture = CreateNebulaNoiseTexture(gd, NebulaTextureWidth, NebulaTextureHeight);
                }

                if (!IsTextureUsable(_galaxyTexture, gd))
                {
                    TryDispose(ref _galaxyTexture);
                    _galaxyTexture = CreateGalaxyTexture(gd, 256);
                }
            }
            catch
            {
                DisposeGeneratedTextures();
            }

            _cornerMaskTextures ??= new Texture2D[64];
        }

        private static bool IsTextureUsable(Texture2D texture, GraphicsDevice device)
        {
            if (texture == null || device == null)
                return false;

            try
            {
                return !texture.IsDisposed && ReferenceEquals(texture.GraphicsDevice, device);
            }
            catch
            {
                return false;
            }
        }

        private static Texture2D CreateSoftParticleTexture(GraphicsDevice gd, int size)
        {
            var texture = new Texture2D(gd, size, size, false, SurfaceFormat.Color);
            var data = new Color[size * size];

            float cx = (size - 1) * 0.5f;
            float cy = (size - 1) * 0.5f;
            float invR = 1f / (MathF.Min(cx, cy) + 0.0001f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - cx) * invR;
                    float dy = (y - cy) * invR;
                    float r = MathF.Sqrt(dx * dx + dy * dy);

                    float core = Gaussian(r, mean: 0.0f, sigma: 0.23f);
                    float halo = 0.75f * Gaussian(r, mean: 0.45f, sigma: 0.20f);
                    float outer = 0.35f * Gaussian(r, mean: 0.78f, sigma: 0.17f);
                    float a = MathF.Min(1f, core + halo + outer);

                    byte v = (byte)(a * 255f);
                    data[y * size + x] = new Color(v, v, v, v);
                }
            }

            return UploadTexture(texture, data);
        }

        private static Texture2D CreateNebulaNoiseTexture(GraphicsDevice gd, int width, int height)
        {
            var texture = new Texture2D(gd, width, height, false, SurfaceFormat.Color);
            var data = new Color[width * height];

            const int seed = 9311;

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float u = x / (float)width;
                    float v = y / (float)height;

                    float warpX = (FbmPeriodic01(u, v, octaves: 3, seed: seed + 17) - 0.5f) * 0.20f;
                    float warpY = (FbmPeriodic01(u, v, octaves: 3, seed: seed + 29) - 0.5f) * 0.18f;

                    float n = FbmPeriodic01(Frac(u + warpX), Frac(v + warpY), octaves: 5, seed: seed);
                    float ridged = 1f - MathF.Abs(2f * n - 1f);

                    float clouds = MathF.Pow(MathF.Max(0f, ridged), 1.55f);
                    float wisps = 0.55f * MathF.Pow(MathF.Max(0f, n), 2.35f);

                    float a = MathHelper.Clamp(clouds * 0.90f + wisps, 0f, 1f);
                    a *= a;

                    byte b = (byte)(a * 255f);
                    data[y * width + x] = new Color(b, b, b, b);
                }
            }

            return UploadTexture(texture, data);
        }

        private static Texture2D CreateGalaxyTexture(GraphicsDevice gd, int size)
        {
            var texture = new Texture2D(gd, size, size, false, SurfaceFormat.Color);
            var data = new Color[size * size];

            float cx = (size - 1) * 0.5f;
            float cy = (size - 1) * 0.5f;
            float invCx = 1f / (cx + 0.0001f);
            float invCy = 1f / (cy + 0.0001f);

            const int seed = 17713;
            const float arms = 3.0f;
            const float twist = 8.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float px = (x - cx) * invCx;
                    float py = (y - cy) * invCy;

                    float r = MathF.Sqrt(px * px + py * py);
                    if (r >= 1.18f)
                    {
                        data[y * size + x] = Color.Transparent;
                        continue;
                    }

                    float theta = MathF.Atan2(py, px);

                    float warp = (Fbm01(px * 1.65f, py * 1.65f, octaves: 3, seed: seed + 11) - 0.5f) * 0.55f;
                    float rr = MathF.Max(0.0001f, r);
                    float armPhase = arms * (theta + warp * 0.45f) + twist * MathF.Log(rr + 0.055f);
                    float arm = 0.5f + 0.5f * MathF.Cos(armPhase);
                    arm = MathF.Pow(MathHelper.Clamp(arm, 0f, 1f), 7.0f);

                    float core = MathF.Exp(-r * r * 11.5f);
                    float bulge = MathF.Exp(-r * 6.2f);
                    float disk = MathF.Exp(-r * 2.35f);

                    float mottle = 0.75f + 0.35f * (Fbm01(px * 2.6f, py * 2.6f, octaves: 4, seed: seed + 29) - 0.5f);
                    float dustN = Fbm01(px * 3.6f, py * 3.6f, octaves: 3, seed: seed + 47);
                    float dust = MathF.Pow(MathHelper.Clamp(dustN, 0f, 1f), 2.2f) * disk;
                    dust *= 0.30f + 0.70f * (1f - arm);

                    float armsBright = disk * (0.08f + 0.62f * arm) * mottle;
                    float brightness = core * 1.05f + bulge * 0.55f + armsBright;
                    brightness -= dust * 0.55f;

                    float outer = UIEasing.SmoothStep((1.05f - r) / 0.18f);
                    brightness *= outer;

                    brightness = MathHelper.Clamp(brightness, 0f, 1f);
                    byte v = (byte)(brightness * 255f);
                    data[y * size + x] = new Color(v, v, v, v);
                }
            }

            return UploadTexture(texture, data);
        }

        private static float Frac(float v)
        {
            return v - MathF.Floor(v);
        }

        private static float Hash01(float v)
        {
            float s = MathF.Sin(v * 12.9898f) * 43758.5453f;
            return Frac(s);
        }

        private static float ValueNoise01(float x, float y, int seed)
        {
            int x0 = (int)MathF.Floor(x);
            int y0 = (int)MathF.Floor(y);
            int x1 = x0 + 1;
            int y1 = y0 + 1;

            float fx = x - x0;
            float fy = y - y0;

            float v00 = Hash2To01(x0, y0, seed);
            float v10 = Hash2To01(x1, y0, seed);
            float v01 = Hash2To01(x0, y1, seed);
            float v11 = Hash2To01(x1, y1, seed);

            float u = UIEasing.SmoothStep(fx);
            float v = UIEasing.SmoothStep(fy);

            float a = MathHelper.Lerp(v00, v10, u);
            float b = MathHelper.Lerp(v01, v11, u);
            return MathHelper.Lerp(a, b, v);
        }

        private static float Fbm01(float x, float y, int octaves, int seed)
        {
            float sum = 0f;
            float amp = 0.52f;
            float norm = 0f;

            int maxOctaves = Math.Max(1, Math.Min(8, octaves));
            for (int o = 0; o < maxOctaves; o++)
            {
                float freq = 1 << o;
                float n = ValueNoise01(x * freq, y * freq, seed + o * 1013);
                sum += n * amp;
                norm += amp;
                amp *= 0.58f;
            }

            return norm > 0f ? sum / norm : 0f;
        }

        private static float Halton01(int index, int b)
        {
            float f = 1f;
            float r = 0f;
            int i = Math.Max(1, index);

            while (i > 0)
            {
                f /= b;
                r += f * (i % b);
                i /= b;
            }

            return r;
        }

        private static float ValueNoisePeriodic01(float x01, float y01, int frequency, int seed)
        {
            if (frequency <= 0)
                return 0f;

            float x = x01 * frequency;
            float y = y01 * frequency;

            int x0 = (int)MathF.Floor(x);
            int y0 = (int)MathF.Floor(y);
            int x1 = x0 + 1;
            int y1 = y0 + 1;

            float fx = x - x0;
            float fy = y - y0;

            x0 = PositiveMod(x0, frequency);
            y0 = PositiveMod(y0, frequency);
            x1 = PositiveMod(x1, frequency);
            y1 = PositiveMod(y1, frequency);

            float v00 = Hash2To01(x0, y0, seed);
            float v10 = Hash2To01(x1, y0, seed);
            float v01 = Hash2To01(x0, y1, seed);
            float v11 = Hash2To01(x1, y1, seed);

            float u = UIEasing.SmoothStep(fx);
            float v = UIEasing.SmoothStep(fy);

            float a = MathHelper.Lerp(v00, v10, u);
            float b = MathHelper.Lerp(v01, v11, u);
            return MathHelper.Lerp(a, b, v);
        }

        private static float FbmPeriodic01(float x01, float y01, int octaves, int seed)
        {
            float sum = 0f;
            float amp = 0.55f;
            float norm = 0f;

            int maxOctaves = Math.Max(1, Math.Min(8, octaves));
            for (int o = 0; o < maxOctaves; o++)
            {
                int freq = 1 << o;
                float n = ValueNoisePeriodic01(x01, y01, freq, seed + o * 1013);
                sum += n * amp;
                norm += amp;
                amp *= 0.58f;
            }

            return norm > 0f ? sum / norm : 0f;
        }

        private static float Hash2To01(int x, int y, int seed)
        {
            unchecked
            {
                int h = seed;
                h ^= x * 374761393;
                h = (h << 13) ^ h;
                h ^= y * 668265263;
                h = (h << 15) ^ h;
                h *= 1274126177;
                return (h & 0x7fffffff) / 2147483647f;
            }
        }

        private static int PositiveMod(int x, int m)
        {
            int r = x % m;
            return r < 0 ? r + m : r;
        }

        private static Texture2D GetCornerMaskTexture(int radius)
        {
            if (radius <= 0)
                return null;

            _cornerMaskTextures ??= new Texture2D[64];
            if (radius >= _cornerMaskTextures.Length)
                return null;

            Texture2D existing = _cornerMaskTextures[radius];
            GraphicsDevice gd = Main.instance?.GraphicsDevice;
            if (gd == null)
                return null;

            if (IsTextureUsable(existing, gd))
                return existing;

            TryDispose(ref existing);
            try
            {
                existing = CreateCornerMaskTexture(gd, radius);
            }
            catch
            {
                existing = null;
            }

            _cornerMaskTextures[radius] = existing;
            return existing;
        }

        private static Texture2D CreateCornerMaskTexture(GraphicsDevice gd, int radius)
        {
            int size = Math.Max(2, radius);
            var texture = new Texture2D(gd, size, size, false, SurfaceFormat.Color);
            var data = new Color[size * size];

            // 生成左上角 1/4 圆的覆盖率 mask：圆内 alpha=1，圆外 alpha=0，边界 1px 平滑
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = radius - (x + 0.5f);
                    float dy = radius - (y + 0.5f);
                    float dist = MathF.Sqrt(dx * dx + dy * dy);

                    float edge = radius - dist;
                    // 稍微“向外吃”一点，减少 1px 级半透明带导致的露底（穿帮）观感
                    float a = MathHelper.Clamp(edge + 0.85f, 0f, 1f);
                    a = a * a * (3f - 2f * a);

                    byte alpha = (byte)(a * 255f);
                    data[y * size + x] = new Color(255, 255, 255, alpha);
                }
            }

            return UploadTexture(texture, data);
        }

        private static Texture2D UploadTexture(Texture2D texture, Color[] data)
        {
            try
            {
                texture.SetData(data);
                return texture;
            }
            catch
            {
                TryDispose(ref texture);
                throw;
            }
        }

        private static void DisposeGeneratedTextures()
        {
            _generatedTextureDevice = null;
            var textures = new List<Texture2D>();
            CollectTexture(ref _softParticleTexture, textures);
            CollectTexture(ref _nebulaTexture, textures);
            CollectTexture(ref _galaxyTexture, textures);

            if (_cornerMaskTextures != null)
            {
                for (int i = 0; i < _cornerMaskTextures.Length; i++)
                    CollectTexture(ref _cornerMaskTextures[i], textures);
            }

            _cornerMaskTextures = null;
            if (textures.Count == 0)
                return;

            try
            {
                Main.RunOnMainThread(() => DisposeTextures(textures)).GetAwaiter().GetResult();
            }
            catch
            {
                // 图形设备不可用时交由进程回收；禁止在工作线程强行释放 FNA 资源。
            }
        }

        private static void CollectTexture(ref Texture2D texture, List<Texture2D> textures)
        {
            Texture2D value = texture;
            texture = null;
            if (value != null)
                textures.Add(value);
        }

        private static void DisposeTextures(List<Texture2D> textures)
        {
            foreach (Texture2D texture in textures)
            {
                try
                {
                    if (!texture.IsDisposed)
                        texture.Dispose();
                }
                catch
                {
                }
            }
        }

        private static void TryDispose(ref Texture2D texture)
        {
            Texture2D value = texture;
            texture = null;
            if (value == null)
                return;

            try
            {
                if (!value.IsDisposed)
                    value.Dispose();
            }
            catch
            {
            }
        }
    }
}
