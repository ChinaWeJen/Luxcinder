using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Reflection;
using Terraria;
using Terraria.GameContent;
using Terraria.GameContent.UI.Elements;
using Terraria.ModLoader;
using Terraria.UI;

namespace Luxcinder.Content.Menu
{
    public sealed class ModListIconGlowSystem : ModSystem
    {
        private const string TargetModName = "Luxcinder";
        private const float TimeScale = 0.5f;

        private const int DustCount = 160;
        private const int StarCount = 34;
        private const int GalaxyCount = 10;

        private const int NebulaTextureWidth = 384;
        private const int NebulaTextureHeight = 192;

        private static bool _installed;

        private static Type _uiModItemType;
        private static FieldInfo _uiModItemModIconField;
        private static PropertyInfo _uiModItemModNameProperty;
        private static FieldInfo _uiModItemLocalModField;
        private static PropertyInfo _localModNameProperty;
        private static FieldInfo _localModNameField;

        private static Type _uiModDownloadItemType;
        private static FieldInfo _uiModDownloadItemModIconField;
        private static FieldInfo _uiModDownloadItemModDownloadField;
        private static FieldInfo _modDownloadItemModNameField;

        private static Texture2D _softParticleTexture;
        private static Texture2D _nebulaTexture;
        private static Texture2D _galaxyTexture;

        public override void OnModLoad()
        {
            if (Main.dedServ || _installed)
                return;

            _uiModItemType = typeof(ModLoader).Assembly.GetType("Terraria.ModLoader.UI.UIModItem", throwOnError: false);
            _uiModItemModIconField = _uiModItemType?.GetField("_modIcon", BindingFlags.Instance | BindingFlags.NonPublic);
            _uiModItemModNameProperty = _uiModItemType?.GetProperty("ModName", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            _uiModItemLocalModField = _uiModItemType?.GetField("_mod", BindingFlags.Instance | BindingFlags.NonPublic);

            Type localModType = typeof(ModLoader).Assembly.GetType("Terraria.ModLoader.Core.LocalMod", throwOnError: false);
            _localModNameProperty = localModType?.GetProperty("Name", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            _localModNameField = localModType?.GetField("Name", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

            _uiModDownloadItemType = typeof(ModLoader).Assembly.GetType("Terraria.ModLoader.UI.ModBrowser.UIModDownloadItem", throwOnError: false);
            Type modDownloadItemType = typeof(ModLoader).Assembly.GetType("Terraria.ModLoader.UI.ModBrowser.ModDownloadItem", throwOnError: false);

            _uiModDownloadItemModIconField = _uiModDownloadItemType?.GetField("_modIcon", BindingFlags.Instance | BindingFlags.NonPublic);
            _uiModDownloadItemModDownloadField = _uiModDownloadItemType?.GetField("ModDownload", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            _modDownloadItemModNameField = modDownloadItemType?.GetField("ModName", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

            MethodInfo uiImageDrawSelf = typeof(UIImage).GetMethod("DrawSelf", BindingFlags.Instance | BindingFlags.NonPublic);
            if (uiImageDrawSelf != null)
            {
                MonoModHooks.Add(
                    uiImageDrawSelf,
                    (Action<Action<UIImage, SpriteBatch>, UIImage, SpriteBatch>)HookUIImageDrawSelf);
            }
            else
            {
                Mod.Logger.Warn("[ModListIconGlow] hook skipped: UIImage.DrawSelf not found.");
            }

            _installed = true;
        }

        public override void OnModUnload()
        {
            _installed = false;

            _uiModItemType = null;
            _uiModItemModIconField = null;
            _uiModItemModNameProperty = null;
            _uiModItemLocalModField = null;
            _localModNameProperty = null;
            _localModNameField = null;

            _uiModDownloadItemType = null;
            _uiModDownloadItemModIconField = null;
            _uiModDownloadItemModDownloadField = null;
            _modDownloadItemModNameField = null;

            TryDispose(ref _softParticleTexture);
            TryDispose(ref _nebulaTexture);
            TryDispose(ref _galaxyTexture);
        }

        private static void HookUIImageDrawSelf(Action<UIImage, SpriteBatch> orig, UIImage self, SpriteBatch spriteBatch)
        {
            if (spriteBatch != null && TryGetLuxcinderModIconOwner(self, out UIElement ownerItem, out float extraIntensity))
            {
                EnsureTextures();
                if (_softParticleTexture != null)
                    DrawCosmicBackdrop(spriteBatch, ownerItem.GetDimensions(), extraIntensity);
            }

            orig?.Invoke(self, spriteBatch);
        }

        private static bool TryGetLuxcinderModIconOwner(UIImage icon, out UIElement ownerItem, out float extraIntensity)
        {
            ownerItem = null;
            extraIntensity = 1f;
            if (icon == null)
                return false;

            for (UIElement parent = icon.Parent; parent != null; parent = parent.Parent)
            {
                if (_uiModItemType != null && _uiModItemType.IsInstanceOfType(parent))
                {
                    if (!ReferenceEquals(icon, GetModIconViaReflection(parent, _uiModItemModIconField)))
                        return false;

                    string modName = GetModNameFromModItem(parent);
                    if (!string.Equals(modName, TargetModName, StringComparison.OrdinalIgnoreCase))
                        return false;

                    ownerItem = parent;
                    extraIntensity = (icon.IsMouseHovering || parent.IsMouseHovering) ? 1.25f : 1f;
                    return true;
                }

                if (_uiModDownloadItemType != null && _uiModDownloadItemType.IsInstanceOfType(parent))
                {
                    if (!ReferenceEquals(icon, GetModIconViaReflection(parent, _uiModDownloadItemModIconField)))
                        return false;

                    string modName = GetModNameFromDownloadItem(parent);
                    if (!string.Equals(modName, TargetModName, StringComparison.OrdinalIgnoreCase))
                        return false;

                    ownerItem = parent;
                    extraIntensity = (icon.IsMouseHovering || parent.IsMouseHovering) ? 1.25f : 1f;
                    return true;
                }
            }

            return false;
        }

        private static UIImage GetModIconViaReflection(object owner, FieldInfo field)
        {
            try
            {
                return (UIImage)field?.GetValue(owner);
            }
            catch
            {
                return null;
            }
        }

        private static string GetModNameFromModItem(object modItem)
        {
            try
            {
                string modName = (string)_uiModItemModNameProperty?.GetValue(modItem);
                if (!string.IsNullOrWhiteSpace(modName))
                    return modName;

                object localMod = _uiModItemLocalModField?.GetValue(modItem);
                if (localMod == null)
                    return null;

                modName = (string)_localModNameProperty?.GetValue(localMod);
                if (!string.IsNullOrWhiteSpace(modName))
                    return modName;

                return (string)_localModNameField?.GetValue(localMod);
            }
            catch
            {
                return null;
            }
        }

        private static string GetModNameFromDownloadItem(object downloadItem)
        {
            try
            {
                object modDownload = _uiModDownloadItemModDownloadField?.GetValue(downloadItem);
                return (string)_modDownloadItemModNameField?.GetValue(modDownload);
            }
            catch
            {
                return null;
            }
        }

        private static void DrawCosmicBackdrop(SpriteBatch sb, CalculatedStyle itemStyle, float intensityScale)
        {
            float time = Main.GlobalTimeWrappedHourly * TimeScale;

            Color gold = new Color(255, 214, 90);
            Color lavender = new Color(210, 175, 255);

            Rectangle itemRect = ToInsetRectangle(itemStyle, inset: 0);
            if (itemRect.Width <= 2 || itemRect.Height <= 2)
                return;

            Rectangle baseRect = itemRect;
            int radius = Math.Clamp((int)MathF.Round(baseRect.Height * 0.22f), 10, 18);
            radius = Math.Min(radius, Math.Min(baseRect.Width / 2, baseRect.Height / 2));

            float baseAlpha = MathHelper.Clamp(0.92f * intensityScale, 0f, 1f);
            DrawRoundedRectFill(sb, baseRect, radius, new Color(0, 0, 0) * baseAlpha);

            int contentInset = Math.Max(3, (int)MathF.Ceiling(radius * 0.34f));
            Rectangle contentRect = InsetRectangle(baseRect, contentInset);
            if (contentRect.Width <= 2 || contentRect.Height <= 2)
                return;

            float hue = 0.5f + 0.5f * MathF.Sin(time * 0.65f);
            Color nebulaA = Color.Lerp(lavender, gold, hue);
            Color nebulaB = Color.Lerp(new Color(110, 80, 190), new Color(255, 180, 90), 0.35f + 0.65f * hue);

            DrawNebula(sb, contentRect, time, nebulaA, nebulaB, intensityScale);
            DrawGalaxies(sb, contentRect, time, intensityScale);
            DrawStardust(sb, contentRect, time, gold, lavender, intensityScale);
            DrawStars(sb, contentRect, time, gold, lavender, intensityScale);
            DrawHorizontalFade(sb, contentRect, intensityScale);
            DrawVerticalFade(sb, contentRect, intensityScale);
        }

        private static void DrawNebula(SpriteBatch sb, Rectangle rect, float time, Color colorA, Color colorB, float intensityScale)
        {
            if (_nebulaTexture == null || _nebulaTexture.IsDisposed)
                return;

            float speedFarPx = 7.5f;
            float speedNearPx = 14f;
            float speedWispPx = 20f;

            float scrollFar = time * speedFarPx;
            float scrollNear = time * speedNearPx;
            float scrollWisp = time * speedWispPx;

            float hScale = rect.Height / (float)_nebulaTexture.Height;
            float farScale = hScale * 1.65f;
            float nearScale = hScale * 1.10f;
            float wispScale = hScale * 0.80f;

            Color farColor = Color.Lerp(colorA, colorB, 0.20f) * (0.10f * intensityScale);
            Color nearColor = Color.Lerp(colorA, colorB, 0.75f) * (0.14f * intensityScale);
            Color wispColor = Color.Lerp(colorA, colorB, 0.55f) * (0.06f * intensityScale);

            DrawTiledClipped(sb, _nebulaTexture, rect, new Vector2(scrollFar, 0f), farScale, farColor);
            DrawTiledClipped(sb, _nebulaTexture, rect, new Vector2(scrollNear, 0f), nearScale, nearColor);
            DrawTiledClipped(sb, _nebulaTexture, rect, new Vector2(scrollWisp, 0f), wispScale, wispColor);

            DrawGalaxyBand(sb, rect, time, Color.Lerp(colorA, colorB, 0.55f) * (0.12f * intensityScale));
        }

        private static void DrawStardust(SpriteBatch sb, Rectangle rect, float time, Color gold, Color lavender, float intensityScale)
        {
            float baseAlpha = 0.22f * intensityScale;

            for (int i = 0; i < DustCount; i++)
            {
                float x01 = Hash01(10f + i * 1.71f);
                float y01 = Hash01(20f + i * 2.13f);

                float layer = Hash01(30f + i * 7.1f);

                float speedPx = MathHelper.Lerp(10f, 26f, layer);
                float scroll01 = (time * speedPx) / Math.Max(1f, rect.Width);
                float x = rect.X + rect.Width * Frac(x01 + scroll01);
                float y = rect.Y + rect.Height * y01;

                if (x < rect.X + 2 || x > rect.Right - 2 || y < rect.Y + 2 || y > rect.Bottom - 2)
                    continue;

                float twinkle = 0.55f + 0.45f * (0.5f + 0.5f * MathF.Sin(time * (0.9f + 0.6f * layer) + i * 1.9f));
                float a = baseAlpha * twinkle * (0.55f + 0.45f * layer);

                float colorMix = Hash01(40f + i * 3.77f + time * 0.03f);
                Color c = Color.Lerp(lavender, gold, colorMix) * a;

                float sizePx = MathHelper.Lerp(0.7f, 1.9f, Hash01(50f + i * 5.11f));
                DrawSoftDot(sb, new Vector2(x, y), sizePx, c);
            }
        }

        private static void DrawGalaxies(SpriteBatch sb, Rectangle rect, float time, float intensityScale)
        {
            if (_galaxyTexture == null || _galaxyTexture.IsDisposed)
                return;

            float baseAlpha = 0.26f * intensityScale;

            for (int i = 0; i < GalaxyCount; i++)
            {
                float u = Halton01(i + 1, 2);
                float v = Halton01(i + 1, 3);
                float layer = Hash01(3100f + i * 7.13f);

                float speedPx = MathHelper.Lerp(4.5f, 11.5f, layer);
                float scroll01 = (time * speedPx) / Math.Max(1f, rect.Width);

                float x = rect.X + rect.Width * Frac(u + scroll01);
                float y = rect.Y + rect.Height * MathHelper.Lerp(0.12f, 0.88f, v);

                if (x < rect.X + 6 || x > rect.Right - 6 || y < rect.Y + 6 || y > rect.Bottom - 6)
                    continue;

                float sizePx = MathHelper.Lerp(rect.Height * 0.16f, rect.Height * 0.36f, Hash01(3200f + i * 3.77f));
                float aspect = MathHelper.Lerp(1.20f, 2.10f, Hash01(3300f + i * 5.17f));
                float rot = HashSigned(3400f + i * 9.31f) * 0.55f;

                float flicker = 0.86f + 0.14f * StarFlicker01(time * 0.35f, i, layer);

                Color c = Desaturate(GetGalaxyColor(i), 0.42f) * (baseAlpha * (0.60f + 0.40f * (1f - layer)) * flicker);

                float sx = (sizePx * aspect) / Math.Max(1f, _galaxyTexture.Width);
                float sy = sizePx / Math.Max(1f, _galaxyTexture.Height);

                DrawCentered(sb, _galaxyTexture, new Vector2(x, y), rot, new Vector2(sx, sy), c);
                DrawCentered(sb, _galaxyTexture, new Vector2(x, y), rot, new Vector2(sx * 0.55f, sy * 0.55f), Color.White * (c.A / 255f * 0.08f));
            }
        }

        private static void DrawStars(SpriteBatch sb, Rectangle rect, float time, Color gold, Color lavender, float intensityScale)
        {
            float baseAlpha = 0.55f * intensityScale;

            for (int i = 0; i < StarCount; i++)
            {
                float x01 = Hash01(110f + i * 9.17f);
                float y01 = Hash01(120f + i * 8.33f);
                float layer = Hash01(130f + i * 2.29f);

                float speedPx = MathHelper.Lerp(6f, 16f, layer);
                float scroll01 = (time * speedPx) / Math.Max(1f, rect.Width);

                float x = rect.X + rect.Width * Frac(x01 + scroll01);
                float y = rect.Y + rect.Height * y01;

                if (x < rect.X + 2 || x > rect.Right - 2 || y < rect.Y + 2 || y > rect.Bottom - 2)
                    continue;

                float flicker = StarFlicker01(time, i, layer);
                float a = baseAlpha * (0.30f + 0.70f * flicker) * (0.75f + 0.25f * layer);

                float colorMix = Hash01(140f + i * 4.77f + time * 0.04f);
                Color c = Color.Lerp(gold, lavender, colorMix) * a;

                float sizePx = MathHelper.Lerp(1.4f, 3.6f, Hash01(150f + i * 5.97f)) * (0.75f + 0.55f * flicker);
                DrawSoftDot(sb, new Vector2(x, y), sizePx, c);
                DrawSoftDot(sb, new Vector2(x, y), sizePx * 0.55f, Color.White * (a * 0.30f * (0.55f + 0.45f * flicker)));
            }

        }

        private static void DrawCentered(SpriteBatch sb, Texture2D texture, Vector2 center, float rotation, Vector2 scale, Color color)
        {
            Vector2 origin = new Vector2(texture.Width * 0.5f, texture.Height * 0.5f);
            sb.Draw(texture, center, null, color, rotation, origin, scale, SpriteEffects.None, 0f);
        }

        private static void EnsureTextures()
        {
            if (_softParticleTexture != null && !_softParticleTexture.IsDisposed &&
                _nebulaTexture != null && !_nebulaTexture.IsDisposed &&
                _galaxyTexture != null && !_galaxyTexture.IsDisposed)
                return;

            GraphicsDevice gd = Main.instance?.GraphicsDevice;
            if (gd == null)
                return;

            if (_softParticleTexture == null || _softParticleTexture.IsDisposed)
            {
                TryDispose(ref _softParticleTexture);
                _softParticleTexture = CreateSoftParticleTexture(gd, 96);
            }

            if (_nebulaTexture == null || _nebulaTexture.IsDisposed)
            {
                TryDispose(ref _nebulaTexture);
                _nebulaTexture = CreateNebulaNoiseTexture(gd, NebulaTextureWidth, NebulaTextureHeight);
            }

            if (_galaxyTexture == null || _galaxyTexture.IsDisposed)
            {
                TryDispose(ref _galaxyTexture);
                _galaxyTexture = CreateGalaxyTexture(gd, 256);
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

            texture.SetData(data);
            return texture;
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

            texture.SetData(data);
            return texture;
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

                    float outer = SmoothStep01((1.05f - r) / 0.18f);
                    brightness *= outer;

                    brightness = MathHelper.Clamp(brightness, 0f, 1f);
                    byte v = (byte)(brightness * 255f);
                    data[y * size + x] = new Color(v, v, v, v);
                }
            }

            texture.SetData(data);
            return texture;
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

            float u = SmoothStep01(fx);
            float v = SmoothStep01(fy);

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

            float u = SmoothStep01(fx);
            float v = SmoothStep01(fy);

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

        private static float SmoothStep01(float t)
        {
            t = MathHelper.Clamp(t, 0f, 1f);
            return t * t * (3f - 2f * t);
        }

        private static int PositiveMod(int x, int m)
        {
            int r = x % m;
            return r < 0 ? r + m : r;
        }

        private static float HashSigned(float v)
        {
            return Hash01(v) * 2f - 1f;
        }

        private static float Noise1D01(float t, int seed)
        {
            float x = t;
            int x0 = (int)MathF.Floor(x);
            int x1 = x0 + 1;
            float f = x - x0;

            float n0 = Hash2To01(x0, 0, seed);
            float n1 = Hash2To01(x1, 0, seed);
            return MathHelper.Lerp(n0, n1, SmoothStep01(f));
        }

        private static float StarFlicker01(float time, int i, float layer)
        {
            float freq = MathHelper.Lerp(1.1f, 2.9f, layer);
            float phase = Hash01(6000f + i * 9.31f) * MathHelper.TwoPi;

            float baseWave = 0.5f + 0.5f * MathF.Sin(time * freq + phase);
            float noise = Noise1D01(time * (0.45f + 0.70f * layer) + i * 0.17f, 8000 + i * 13);

            float burst = SmoothStep01(MathHelper.Clamp((noise - 0.55f) / 0.35f, 0f, 1f));
            float flicker = MathHelper.Lerp(baseWave, 1f, burst * 0.65f);
            return MathHelper.Clamp(flicker, 0f, 1f);
        }

        private static float Gaussian(float x, float mean, float sigma)
        {
            float d = (x - mean) / (sigma + 0.000001f);
            return MathF.Exp(-0.5f * d * d);
        }

        private static Color Desaturate(Color c, float amount01)
        {
            float a = MathHelper.Clamp(amount01, 0f, 1f);
            byte lum = (byte)((c.R * 0.299f) + (c.G * 0.587f) + (c.B * 0.114f));
            var gray = new Color(lum, lum, lum, c.A);
            return Color.Lerp(c, gray, a);
        }

        private static Color GetGalaxyColor(int i)
        {
            int idx = (int)(Hash01(5000f + i * 3.77f) * 4f) & 3;
            return idx switch
            {
                0 => new Color(140, 180, 255),
                1 => new Color(205, 165, 255),
                2 => new Color(255, 212, 150),
                _ => new Color(255, 165, 150),
            };
        }

        private static void DrawSoftDot(SpriteBatch sb, Vector2 pos, float sizePx, Color color)
        {
            float scale = sizePx / Math.Max(1f, _softParticleTexture.Width);
            Vector2 origin = new Vector2(_softParticleTexture.Width * 0.5f, _softParticleTexture.Height * 0.5f);
            sb.Draw(_softParticleTexture, pos, null, color, 0f, origin, scale, SpriteEffects.None, 0f);
        }

        private static void DrawRect(SpriteBatch sb, Rectangle rect, Color color)
        {
            Texture2D pixel = TextureAssets.MagicPixel.Value;
            sb.Draw(pixel, rect, color);
        }

        private static void DrawRoundedRectFill(SpriteBatch sb, Rectangle rect, int radius, Color color)
        {
            if (rect.Width <= 0 || rect.Height <= 0)
                return;

            radius = Math.Max(0, Math.Min(radius, Math.Min(rect.Width / 2, rect.Height / 2)));
            if (radius <= 0)
            {
                DrawRect(sb, rect, color);
                return;
            }

            Texture2D pixel = TextureAssets.MagicPixel.Value;

            float r = radius - 0.5f;
            float rr = r * r;

            for (int y = 0; y < rect.Height; y++)
            {
                int insetX = 0;

                if (y < radius)
                {
                    float dy = (radius - y - 0.5f);
                    insetX = (int)MathF.Ceiling(radius - MathF.Sqrt(MathF.Max(0f, rr - dy * dy)));
                }
                else if (y >= rect.Height - radius)
                {
                    float dy = (y - (rect.Height - radius) + 0.5f);
                    insetX = (int)MathF.Ceiling(radius - MathF.Sqrt(MathF.Max(0f, rr - dy * dy)));
                }

                int w = rect.Width - insetX * 2;
                if (w <= 0)
                    continue;

                sb.Draw(pixel, new Rectangle(rect.X + insetX, rect.Y + y, w, 1), color);
            }
        }

        private static void DrawHorizontalFade(SpriteBatch sb, Rectangle rect, float intensityScale)
        {
            Texture2D pixel = TextureAssets.MagicPixel.Value;
            float fadeWidth = MathHelper.Clamp(rect.Width * 0.18f, 12f, 72f);
            fadeWidth = MathF.Min(fadeWidth, rect.Width * 0.30f);
            int steps = Math.Max(1, Math.Min(14, (int)MathF.Ceiling(fadeWidth)));

            float maxA = 0.62f * MathHelper.Clamp(intensityScale, 0f, 1.25f);
            if (maxA <= 0f || fadeWidth <= 0f)
                return;

            int w = Math.Max(1, (int)MathF.Ceiling(fadeWidth / steps));
            for (int s = 0; s < steps; s++)
            {
                float t = steps <= 1 ? 1f : s / (float)(steps - 1);
                float a = maxA * MathF.Pow(1f - SmoothStep01(t), 1.55f);
                if (a <= 0f)
                    continue;

                var c = new Color(0, 0, 0) * a;
                sb.Draw(pixel, new Rectangle(rect.X + s * w, rect.Y, w, rect.Height), c);
                sb.Draw(pixel, new Rectangle(rect.Right - (s + 1) * w, rect.Y, w, rect.Height), c);
            }
        }

        private static void DrawVerticalFade(SpriteBatch sb, Rectangle rect, float intensityScale)
        {
            Texture2D pixel = TextureAssets.MagicPixel.Value;
            float fadeHeight = MathHelper.Clamp(rect.Height * 0.22f, 10f, 30f);
            fadeHeight = MathF.Min(fadeHeight, rect.Height * 0.34f);
            int steps = Math.Max(1, Math.Min(12, (int)MathF.Ceiling(fadeHeight)));

            float maxA = 0.52f * MathHelper.Clamp(intensityScale, 0f, 1.25f);
            if (maxA <= 0f || fadeHeight <= 0f)
                return;

            int h = Math.Max(1, (int)MathF.Ceiling(fadeHeight / steps));
            for (int s = 0; s < steps; s++)
            {
                float t = steps <= 1 ? 1f : s / (float)(steps - 1);
                float a = maxA * MathF.Pow(1f - SmoothStep01(t), 1.55f);
                if (a <= 0f)
                    continue;

                var c = new Color(0, 0, 0) * a;
                sb.Draw(pixel, new Rectangle(rect.X, rect.Y + s * h, rect.Width, h), c);
                sb.Draw(pixel, new Rectangle(rect.X, rect.Bottom - (s + 1) * h, rect.Width, h), c);
            }
        }

        private static void DrawTiledClipped(SpriteBatch sb, Texture2D texture, Rectangle dest, Vector2 scrollPx, float scale, Color color)
        {
            if (dest.Width <= 0 || dest.Height <= 0)
                return;

            int tileW = Math.Max(1, (int)MathF.Ceiling(texture.Width * scale));
            int tileH = Math.Max(1, (int)MathF.Ceiling(texture.Height * scale));

            float sx = scrollPx.X % tileW;
            float sy = scrollPx.Y % tileH;
            if (sx < 0) sx += tileW;
            if (sy < 0) sy += tileH;

            int startX = dest.X - (int)sx;
            int startY = dest.Y - (int)sy;

            for (int y = startY; y < dest.Bottom; y += tileH)
            {
                for (int x = startX; x < dest.Right; x += tileW)
                {
                    Rectangle tileRect = new Rectangle(x, y, tileW, tileH);
                    Rectangle drawRect = Rectangle.Intersect(dest, tileRect);
                    if (drawRect.Width <= 0 || drawRect.Height <= 0)
                        continue;

                    int srcX = (int)MathF.Floor((drawRect.X - tileRect.X) / scale);
                    int srcY = (int)MathF.Floor((drawRect.Y - tileRect.Y) / scale);
                    int srcW = (int)MathF.Ceiling(drawRect.Width / scale);
                    int srcH = (int)MathF.Ceiling(drawRect.Height / scale);

                    if (srcW <= 0 || srcH <= 0)
                        continue;

                    if (srcX < 0) { srcW += srcX; srcX = 0; }
                    if (srcY < 0) { srcH += srcY; srcY = 0; }
                    if (srcX + srcW > texture.Width) srcW = texture.Width - srcX;
                    if (srcY + srcH > texture.Height) srcH = texture.Height - srcY;
                    if (srcW <= 0 || srcH <= 0)
                        continue;

                    sb.Draw(texture, drawRect, new Rectangle(srcX, srcY, srcW, srcH), color);
                }
            }
        }

        private static void DrawGalaxyBand(SpriteBatch sb, Rectangle rect, float time, Color color)
        {
            if (_softParticleTexture == null || _softParticleTexture.IsDisposed)
                return;

            float speedPx = 10f;
            float scroll01 = (time * speedPx) / Math.Max(1f, rect.Width);
            float centerX = rect.X + rect.Width * Frac(0.35f + scroll01);
            float centerY = rect.Y + rect.Height * 0.52f;

            float bandLength = rect.Width * 0.95f;
            float bandThickness = rect.Height * 0.85f;
            float scaleX = bandLength / Math.Max(1f, _softParticleTexture.Width);
            float scaleY = bandThickness / Math.Max(1f, _softParticleTexture.Height);

            float rot = -0.11f;
            DrawCentered(sb, _softParticleTexture, new Vector2(centerX, centerY), rot, new Vector2(scaleX, scaleY), color);
            DrawCentered(sb, _softParticleTexture, new Vector2(centerX, centerY), rot, new Vector2(scaleX * 0.78f, scaleY * 0.62f), Color.White * (color.A / 255f * 0.12f));
        }

        private static Rectangle InsetRectangle(Rectangle rect, int inset)
        {
            inset = Math.Max(0, inset);
            int x = rect.X + inset;
            int y = rect.Y + inset;
            int w = rect.Width - inset * 2;
            int h = rect.Height - inset * 2;
            if (w < 0) w = 0;
            if (h < 0) h = 0;
            return new Rectangle(x, y, w, h);
        }

        private static Rectangle ToInsetRectangle(CalculatedStyle style, int inset)
        {
            int x = (int)MathF.Round(style.X) + inset;
            int y = (int)MathF.Round(style.Y) + inset;
            int w = (int)MathF.Round(style.Width) - inset * 2;
            int h = (int)MathF.Round(style.Height) - inset * 2;
            if (w < 0) w = 0;
            if (h < 0) h = 0;
            return new Rectangle(x, y, w, h);
        }

        private static void TryDispose(ref Texture2D texture)
        {
            try
            {
                if (texture != null && !texture.IsDisposed)
                    texture.Dispose();
            }
            catch
            {
            }
            finally
            {
                texture = null;
            }
        }
    }
}
