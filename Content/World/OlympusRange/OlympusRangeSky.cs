using System;
using System.Reflection;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.Graphics.Effects;
using Terraria.ModLoader;

namespace Luxcinder.Content.World.OlympusRange
{
    internal sealed class OlympusRangeSky : CustomSky
    {
        private const string TexPath1 = "Content/Backgrounds/MountOlympus/MountOlympusBackground1";
        private const string TexPath2 = "Content/Backgrounds/MountOlympus/MountOlympusBackground2";
        private const string TexPath3 = "Content/Backgrounds/MountOlympus/MountOlympusBackground3";
        private const string TexPath4 = "Content/Backgrounds/MountOlympus/MountOlympusBackground4";
        private const string TexPath5 = "Content/Backgrounds/MountOlympus/MountOlympusBackground5";
        private const float BlendLerp = 0.48f;
        private const float BlendSnapOut = 0.05f;
        private const float BlendSnapIn = 0.95f;
        private const float SkyScrollSpeed = 7.2f;
        private const float CloudScrollSpeed = 2.875f;
        private const float CloudJitterAmplitude = 3f;
        private const float CloudJitterSpeed = 0.55f;
        private const float CloudDownshiftMaxRatio = 0.22f;
        private const float CloudDownshiftStartHeightT = 0.70f;
        private const float CloudDownshiftEndHeightT = 1.00f;
        private const float CloudDownshiftLerp = 0.20f;
        private const float Layer4DownshiftMaxRatio = 0.14f;
        private const float Layer4DownshiftLerp = 0.16f;
        private const float LayerDownshiftStartHeightT = 0.45f;
        private const float LayerDownshiftEndHeightT = 0.90f;
        private const float Layer2DownshiftMaxRatio = 0.28f;
        private const float Layer1DownshiftMaxRatio = 0.32f;
        private const float LayerDownshiftLerp = 0.28f;

        private static Asset<Texture2D> _layer1Asset;
        private static Asset<Texture2D> _layer2Asset;
        private static Asset<Texture2D> _layer3Asset;
        private static Asset<Texture2D> _layer4Asset;
        private static Asset<Texture2D> _layer5Asset;
        private static float _cloudDownshift;
        private static float _layer4Downshift;
        private static float _layer2Downshift;
        private static float _layer1Downshift;
        private static float _blend;

        public override void Reset()
        {
            _blend = 0f;
            _cloudDownshift = 0f;
            _layer4Downshift = 0f;
            _layer2Downshift = 0f;
            _layer1Downshift = 0f;
        }

        public override void Activate(Vector2 position, params object[] args)
        {
        }

        public override void Deactivate(params object[] args)
        {
            _blend = 0f;
        }

        public override bool IsActive()
        {
            return _blend > 0.001f;
        }

        public override void Update(GameTime gameTime)
        {
            float target = MathHelper.Clamp(OlympusRangeSceneEffect.BackgroundBlend, 0f, 1f);
            if (target <= BlendSnapOut)
            {
                _blend = 0f;
                return;
            }
            if (target >= BlendSnapIn)
            {
                _blend = 1f;
                return;
            }

            _blend = MathHelper.Lerp(_blend, target, BlendLerp);
            if (Math.Abs(_blend - target) < 0.01f)
                _blend = target;
        }

        public override void Draw(SpriteBatch spriteBatch, float minDepth, float maxDepth)
        {
            if (Main.gameMenu || Main.dedServ)
                return;
            // 仅在背景层绘制一次，避免与 SurfaceBackgroundStyle 重复叠加
            if (maxDepth < 0f || minDepth >= 0f)
                return;

            Texture2D layer5 = GetLayerTexture(5);
            Texture2D layer4 = GetLayerTexture(4);
            Texture2D layer3 = GetLayerTexture(3);
            Texture2D layer2 = GetLayerTexture(2);
            Texture2D layer1 = GetLayerTexture(1);

            if (layer5 == null || layer4 == null || layer3 == null || layer2 == null || layer1 == null)
                return;

            float blend = MathHelper.Clamp(_blend, 0f, 1f);
            if (blend <= 0.001f)
                return;

            Color tint = GetBackgroundTint();
            GetTimeOfDayState(out float brightness, out float warmth);
            Color baseTint = ApplyLightingTint(tint, brightness, warmth, 1f);
            tint = ApplyLightingTint(tint, brightness, warmth, blend);

            DrawFullScreen(spriteBatch, baseTint);

            float heightT = GetMountainHeightRatio();
            float layer1Fade = 1f - SmoothStep01((heightT - 0.50f) / 0.15f);
            float layer2Fade = 1f - SmoothStep01((heightT - 0.80f) / 0.10f);
            float cloudShiftT = SmoothStep01((heightT - CloudDownshiftStartHeightT) / Math.Max(0.0001f, CloudDownshiftEndHeightT - CloudDownshiftStartHeightT));
            float layerShiftT = SmoothStep01((heightT - LayerDownshiftStartHeightT) / Math.Max(0.0001f, LayerDownshiftEndHeightT - LayerDownshiftStartHeightT));
            float targetShift = Main.screenHeight * CloudDownshiftMaxRatio * MathHelper.Clamp(cloudShiftT, 0f, 1f);
            _cloudDownshift = MathHelper.Lerp(_cloudDownshift, targetShift, CloudDownshiftLerp);
            float targetLayer4Shift = Main.screenHeight * Layer4DownshiftMaxRatio * MathHelper.Clamp(cloudShiftT, 0f, 1f);
            if (targetLayer4Shift > targetShift)
                targetLayer4Shift = targetShift;
            _layer4Downshift = MathHelper.Lerp(_layer4Downshift, targetLayer4Shift, Math.Min(Layer4DownshiftLerp, CloudDownshiftLerp));
            float targetLayer2Shift = Main.screenHeight * Layer2DownshiftMaxRatio * MathHelper.Clamp(layerShiftT, 0f, 1f);
            float targetLayer1Shift = Main.screenHeight * Layer1DownshiftMaxRatio * MathHelper.Clamp(layerShiftT, 0f, 1f);
            _layer2Downshift = MathHelper.Lerp(_layer2Downshift, targetLayer2Shift, LayerDownshiftLerp);
            _layer1Downshift = MathHelper.Lerp(_layer1Downshift, targetLayer1Shift, LayerDownshiftLerp);

            float skyLayerAlpha = Main.dayTime ? 0.20f : 0.12f;
            DrawLayer(spriteBatch, layer5, ApplyAlpha(tint, skyLayerAlpha), 0.03f, 0f, 1.00f, SkyScrollSpeed, 0f, 0f);
            DrawLayer(spriteBatch, layer4, tint, 0.06f, _layer4Downshift, 1.00f, 0f, 0f, 0f);
            DrawLayer(spriteBatch, layer3, tint, 0.10f, _cloudDownshift, 1.00f, CloudScrollSpeed, CloudJitterAmplitude, CloudJitterSpeed);
            if (layer2Fade > 0.001f)
                DrawLayer(spriteBatch, layer2, ApplyAlpha(tint, layer2Fade), 0.16f, _layer2Downshift, 1.00f, 0f, 0f, 0f);
            if (layer1Fade > 0.001f)
                DrawLayer(spriteBatch, layer1, ApplyAlpha(tint, layer1Fade), 0.22f, _layer1Downshift, 1.00f, 0f, 0f, 0f);
        }

        private void DrawLayer(SpriteBatch spriteBatch, Texture2D texture, Color tint, float parallax, float yOffset, float scaleMul, float scrollSpeed, float jitterAmplitude, float jitterSpeed)
        {
            int textureWidth = texture.Width;
            int textureHeight = texture.Height;
            float coverScale = Math.Max(Main.screenWidth / (float)textureWidth, Main.screenHeight / (float)textureHeight);
            float scale = coverScale * scaleMul;
            float scaledWidth = textureWidth * scale;
            float scaledHeight = textureHeight * scale;
            if (scaledWidth <= 1f || scaledHeight <= 1f)
                return;

            float scrollOffset = 0f;
            if (Math.Abs(scrollSpeed) > 0.001f)
                scrollOffset = (float)(Main.GlobalTimeWrappedHourly * scrollSpeed);

            float jitterX = 0f;
            float jitterY = 0f;
            if (Math.Abs(jitterAmplitude) > 0.001f && Math.Abs(jitterSpeed) > 0.001f)
            {
                double time = Main.GlobalTimeWrappedHourly * jitterSpeed;
                jitterX = (float)Math.Sin(time) * jitterAmplitude;
                jitterY = (float)Math.Cos(time * 0.9f) * jitterAmplitude * 0.6f;
            }

            float startX = ((float)(-Main.screenPosition.X * parallax) + scrollOffset + jitterX) % scaledWidth;
            if (startX > 0f)
                startX -= scaledWidth;

            float startY = Main.screenHeight - scaledHeight + yOffset + jitterY;

            int loops = (int)Math.Ceiling(Main.screenWidth / scaledWidth) + 2;
            for (int k = 0; k < loops; k++)
            {
                float x = startX + scaledWidth * k;
                spriteBatch.Draw(
                    texture,
                    new Vector2(x, startY),
                    null,
                    tint,
                    0f,
                    Vector2.Zero,
                    scale,
                    SpriteEffects.None,
                    0f);
            }
        }

        private static void DrawFullScreen(SpriteBatch spriteBatch, Color tint)
        {
            Texture2D pixel = TextureAssets.MagicPixel.Value;
            if (pixel == null)
                return;

            spriteBatch.Draw(pixel, new Rectangle(0, 0, Main.screenWidth, Main.screenHeight), tint);
        }

        private static float GetMountainHeightRatio()
        {
            Player player = Main.LocalPlayer;
            if (player == null)
                return 0f;

            float playerY = player.Center.Y / 16f;
            int peakY;
            int pitMouthTopY;
            if (!OlympusRangeWorldSystem.TryGetVerticalBounds(out peakY, out pitMouthTopY))
            {
                float surfaceY = (float)Main.worldSurface;
                float denom = Math.Max(1f, surfaceY - 10f);
                float fallback = (surfaceY - playerY) / denom;
                return MathHelper.Clamp(fallback, 0f, 1f);
            }

            float height = Math.Max(1f, pitMouthTopY - peakY);
            float t = (pitMouthTopY - playerY) / height;
            return MathHelper.Clamp(t, 0f, 1f);
        }

        private static float SmoothStep01(float t)
        {
            if (t <= 0f)
                return 0f;
            if (t >= 1f)
                return 1f;
            return t * t * (3f - 2f * t);
        }

        private static void GetTimeOfDayState(out float brightness, out float warmth)
        {
            float hour = GetWorldHour();
            const float DayBright = 1.00f;
            const float DuskStart = 16f;
            const float DuskMid = 18f;
            const float DuskEnd = 20f;
            const float NightBright = 0.05f;
            const float DawnStart = 5f;
            const float DawnMid = 6f;
            const float DawnEnd = 7f;
            const float DuskSoft = 0.90f;
            const float DawnSoft = 0.32f;

            if (hour >= DuskStart && hour < DuskMid)
            {
                float t = SmoothStep01((hour - DuskStart) / (DuskMid - DuskStart));
                brightness = MathHelper.Lerp(DayBright, DuskSoft, t);
                warmth = MathHelper.Lerp(0f, 0.35f, t);
                return;
            }
            if (hour >= DuskMid && hour < DuskEnd)
            {
                float t = SmoothStep01((hour - DuskMid) / (DuskEnd - DuskMid));
                brightness = MathHelper.Lerp(DuskSoft, NightBright, t);
                warmth = MathHelper.Lerp(0.35f, 0.65f, t);
                return;
            }
            if (hour >= DuskEnd || hour < DawnStart)
            {
                brightness = NightBright;
                warmth = 0f;
                return;
            }
            if (hour >= DawnStart && hour < DawnMid)
            {
                float t = SmoothStep01((hour - DawnStart) / (DawnMid - DawnStart));
                brightness = MathHelper.Lerp(NightBright, DawnSoft, t);
                warmth = MathHelper.Lerp(0f, 0.15f, t);
                return;
            }
            if (hour >= DawnMid && hour < DawnEnd)
            {
                float t = SmoothStep01((hour - DawnMid) / (DawnEnd - DawnMid));
                brightness = MathHelper.Lerp(DawnSoft, DayBright, t);
                warmth = MathHelper.Lerp(0.15f, 0f, t);
                return;
            }

            brightness = DayBright;
            warmth = 0f;
        }

        private static float GetWorldHour()
        {
            if (Main.dayTime)
            {
                float t = (float)(Main.time / 54000.0);
                return 4.5f + t * 15f;
            }

            float nightT = (float)(Main.time / 32400.0);
            float hour = 19.5f + nightT * 9f;
            return hour >= 24f ? hour - 24f : hour;
        }

        private static Color ApplyLightingTint(Color baseColor, float brightness, float warmth, float alpha)
        {
            Vector3 color = baseColor.ToVector3();
            Vector3 warmMul = new Vector3(1.18f, 0.98f, 0.75f);
            Vector3 mul = Vector3.Lerp(Vector3.One, warmMul, MathHelper.Clamp(warmth, 0f, 1f));
            color *= mul * MathHelper.Clamp(brightness, 0f, 1f);
            color = Vector3.Clamp(color, Vector3.Zero, Vector3.One);
            Color result = new Color(color);
            result.A = (byte)(255 * MathHelper.Clamp(alpha, 0f, 1f));
            return result;
        }

        private static Color ApplyAlpha(Color c, float factor)
        {
            factor = MathHelper.Clamp(factor, 0f, 1f);
            return new Color(
                (byte)(c.R * factor),
                (byte)(c.G * factor),
                (byte)(c.B * factor),
                (byte)(c.A * factor));
        }

        private static Texture2D GetLayerTexture(int layerIndex)
        {
            try
            {
                switch (layerIndex)
                {
                    case 1:
                        if (_layer1Asset == null)
                            _layer1Asset = ModContent.Request<Texture2D>($"Luxcinder/{TexPath1}", AssetRequestMode.ImmediateLoad);
                        return _layer1Asset.Value;
                    case 2:
                        if (_layer2Asset == null)
                            _layer2Asset = ModContent.Request<Texture2D>($"Luxcinder/{TexPath2}", AssetRequestMode.ImmediateLoad);
                        return _layer2Asset.Value;
                    case 3:
                        if (_layer3Asset == null)
                            _layer3Asset = ModContent.Request<Texture2D>($"Luxcinder/{TexPath3}", AssetRequestMode.ImmediateLoad);
                        return _layer3Asset.Value;
                    case 4:
                        if (_layer4Asset == null)
                            _layer4Asset = ModContent.Request<Texture2D>($"Luxcinder/{TexPath4}", AssetRequestMode.ImmediateLoad);
                        return _layer4Asset.Value;
                    case 5:
                        if (_layer5Asset == null)
                            _layer5Asset = ModContent.Request<Texture2D>($"Luxcinder/{TexPath5}", AssetRequestMode.ImmediateLoad);
                        return _layer5Asset.Value;
                    default:
                        return null;
                }
            }
            catch
            {
                return null;
            }
        }

        private Color GetBackgroundTint()
        {
            Color color;
            if (TryGetColorField("trueBackColor", out color))
                return color;
            if (TryGetColorField("bgColor", out color))
                return color;
            if (TryGetColorField("backColor", out color))
                return color;

            return Color.White;
        }

        private static bool TryGetColorField(string fieldName, out Color color)
        {
            color = Color.White;
            try
            {
                FieldInfo field = typeof(Main).GetField(fieldName, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                if (field?.GetValue(null) is Color c)
                {
                    color = c;
                    return true;
                }
            }
            catch
            {
            }

            return false;
        }
    }
}
