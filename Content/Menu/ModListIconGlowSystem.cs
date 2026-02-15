using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Reflection;
using Terraria;
using Terraria.GameContent.UI.Elements;
using Terraria.ModLoader;
using Terraria.UI;

namespace Luxcinder.Content.Menu
{
    public sealed class ModListIconGlowSystem : ModSystem
    {
        private const string TargetModName = "Luxcinder";
        private const int ParticleCount = 56;
        private const float TimeScale = 0.5f;
        private const float StreamLengthCapPixels = 520f;
        private const float StreamLengthFromIconSize = 9.5f;
        private const int TrailSteps = 7;
        private const float TrailStepS = 0.035f;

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

        private static Texture2D _particleTexture;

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

            TryDispose(ref _particleTexture);
        }

        private static void HookUIImageDrawSelf(Action<UIImage, SpriteBatch> orig, UIImage self, SpriteBatch spriteBatch)
        {
            if (spriteBatch != null && TryGetLuxcinderModIconOwner(self, out float extraIntensity))
            {
                EnsureTextures();
                if (_particleTexture != null)
                    DrawChaosStream(spriteBatch, self.GetDimensions(), extraIntensity);
            }

            orig?.Invoke(self, spriteBatch);
        }

        private static bool TryGetLuxcinderModIconOwner(UIImage icon, out float extraIntensity)
        {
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

                    extraIntensity = icon.IsMouseHovering ? 1.25f : 1f;
                    return true;
                }

                if (_uiModDownloadItemType != null && _uiModDownloadItemType.IsInstanceOfType(parent))
                {
                    if (!ReferenceEquals(icon, GetModIconViaReflection(parent, _uiModDownloadItemModIconField)))
                        return false;

                    string modName = GetModNameFromDownloadItem(parent);
                    if (!string.Equals(modName, TargetModName, StringComparison.OrdinalIgnoreCase))
                        return false;

                    extraIntensity = icon.IsMouseHovering ? 1.25f : 1f;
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

        private static void DrawChaosStream(SpriteBatch sb, CalculatedStyle iconStyle, float intensityScale)
        {
            float width = Math.Max(1f, iconStyle.Width);
            float height = Math.Max(1f, iconStyle.Height);
            float iconSize = MathF.Min(width, height);

            float left = iconStyle.X;
            float top = iconStyle.Y;
            float right = left + width;
            float centerY = top + height * 0.5f;

            float time = Main.GlobalTimeWrappedHourly * TimeScale;

            Color gold = new Color(255, 214, 90);
            Color lavender = new Color(210, 175, 255);

            float streamLength = MathF.Min(StreamLengthCapPixels, iconSize * StreamLengthFromIconSize);
            float amp = iconSize * 0.22f;

            float startX = right - width * 0.06f;

            float baseAlpha = 0.70f * intensityScale;
            float hueSwitch = 0.5f + 0.5f * MathF.Sin(time * 1.45f);
            Color baseColorA = Color.Lerp(gold, lavender, hueSwitch);
            Color baseColorB = Color.Lerp(lavender, gold, 0.35f + 0.65f * hueSwitch);

            for (int i = 0; i < ParticleCount; i++)
            {
                float speed = 0.22f + 0.16f * Hash01(i * 19.7f);
                float u = Frac(time * speed + i * 0.131f);
                float s = u;

                DrawStreamParticle(sb, i, time, startX, centerY, streamLength, amp, s, baseAlpha, baseColorA, baseColorB);

                for (int k = 1; k <= TrailSteps; k++)
                {
                    float st = s - k * TrailStepS;
                    if (st < 0f)
                        break;

                    float trailMul = MathF.Exp(-k * 0.65f);
                    DrawStreamParticle(sb, i, time, startX, centerY, streamLength, amp, st, baseAlpha * trailMul, baseColorA, baseColorB, isTrail: true);
                }
            }
        }

        private static void DrawStreamParticle(
            SpriteBatch sb,
            int i,
            float time,
            float startX,
            float centerY,
            float streamLength,
            float amp,
            float s,
            float baseAlpha,
            Color baseColorA,
            Color baseColorB,
            bool isTrail = false)
        {
            Vector2 pos = ComputeStreamPosition(time, i, startX, centerY, streamLength, amp, s);
            Vector2 tangent = ComputeStreamTangent(time, i, startX, centerY, streamLength, amp, s);
            float rot = MathF.Atan2(tangent.Y, tangent.X);

            float endFade = 1f - MathHelper.Clamp((s - 0.93f) / 0.07f, 0f, 1f);
            float headFade = 0.55f + 0.45f * (0.5f + 0.5f * MathF.Sin(time * 2.35f + i * 1.6f + s * 4.0f));
            float chaos = 0.85f + 0.15f * Hash01(i * 3.7f + time * 0.4f + s * 9.0f);

            float alpha = baseAlpha * (0.25f + 0.75f * (1f - 0.35f * s)) * endFade * headFade * chaos;
            if (isTrail)
                alpha *= 0.78f;

            float localSwitch = 0.5f + 0.5f * MathF.Sin(time * 1.25f + i * 1.9f + s * 5.5f);
            Color color = Color.Lerp(baseColorA, baseColorB, localSwitch) * alpha;

            float thicknessPx = MathHelper.Lerp(1.8f, 3.6f, Hash01(i * 2.1f)) * (isTrail ? 0.85f : 1f);
            float lengthMul = MathHelper.Lerp(10.0f, 18.0f, 1f - s) * (isTrail ? 0.80f : 1f);

            float scaleY = thicknessPx / Math.Max(1f, _particleTexture.Width);
            float scaleX = scaleY * lengthMul;
            Vector2 scale = new Vector2(scaleX, scaleY);

            DrawCentered(sb, _particleTexture, pos, rot, scale, color);

            Color core = Color.Lerp(new Color(255, 235, 170), new Color(236, 214, 255), localSwitch) * (alpha * 0.45f);
            DrawCentered(sb, _particleTexture, pos, rot, scale * 0.55f, core);
        }

        private static Vector2 ComputeStreamPosition(float time, int i, float startX, float centerY, float streamLength, float amp, float s)
        {
            float x = startX + streamLength * s;

            float curvePhase = time * 2.05f + i * 0.85f;
            float wave1 = MathF.Sin(s * MathF.PI * 2.0f * 0.95f + curvePhase);
            float wave2 = 0.58f * MathF.Sin(s * MathF.PI * 2.0f * 2.35f - time * 1.10f + i * 1.30f);
            float wave3 = 0.32f * MathF.Sin(s * MathF.PI * 2.0f * 3.65f + time * 0.55f + i * 0.22f);

            float soften = 1f - 0.55f * s;
            float y = centerY + (wave1 + wave2 + wave3) * amp * soften;

            float bend = s - 0.5f;
            y += bend * bend * bend * amp * 0.55f;

            float jitterX = HashSigned(time * 1.15f + i * 11.3f + s * 6.0f) * 1.9f * (1f - s);
            float jitterY = HashSigned(time * 1.25f + i * 7.1f + s * 7.0f) * 2.4f * (1f - s);
            x += jitterX;
            y += jitterY;

            return new Vector2(x, y);
        }

        private static Vector2 ComputeStreamTangent(float time, int i, float startX, float centerY, float streamLength, float amp, float s)
        {
            const float ds = 0.012f;
            float s2 = MathHelper.Clamp(s + ds, 0f, 1f);

            Vector2 p1 = ComputeStreamPosition(time, i, startX, centerY, streamLength, amp, s);
            Vector2 p2 = ComputeStreamPosition(time, i, startX, centerY, streamLength, amp, s2);

            Vector2 d = p2 - p1;
            if (d.LengthSquared() < 0.0001f)
                return Vector2.UnitX;
            d.Normalize();
            return d;
        }

        private static void DrawCentered(SpriteBatch sb, Texture2D texture, Vector2 center, float rotation, Vector2 scale, Color color)
        {
            Vector2 origin = new Vector2(texture.Width * 0.5f, texture.Height * 0.5f);
            sb.Draw(texture, center, null, color, rotation, origin, scale, SpriteEffects.None, 0f);
        }

        private static void EnsureTextures()
        {
            if (_particleTexture != null && !_particleTexture.IsDisposed)
                return;

            GraphicsDevice gd = Main.instance?.GraphicsDevice;
            if (gd == null)
                return;

            TryDispose(ref _particleTexture);
            _particleTexture = CreateSoftParticleTexture(gd, 96);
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

                    float core = Gaussian(r, mean: 0.0f, sigma: 0.26f);
                    float halo = 0.65f * Gaussian(r, mean: 0.42f, sigma: 0.18f);
                    float a = MathF.Min(1f, core + halo);

                    byte v = (byte)(a * 255f);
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

        private static float HashSigned(float v)
        {
            return Hash01(v) * 2f - 1f;
        }

        private static float Gaussian(float x, float mean, float sigma)
        {
            float d = (x - mean) / (sigma + 0.000001f);
            return MathF.Exp(-0.5f * d * d);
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
