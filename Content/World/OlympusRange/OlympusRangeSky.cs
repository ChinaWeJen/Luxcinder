using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Graphics.Effects;
using Terraria.ModLoader;

namespace Luxcinder.Content.World.OlympusRange
{
    internal sealed class OlympusRangeSky : CustomSky
    {
        internal const string SkyKey = "Luxcinder:OlympusRangeSky";

        private const string TexPath1 = "Content/Backgrounds/MountOlympus/MountOlympusBackground1";
        private const string TexPath2 = "Content/Backgrounds/MountOlympus/MountOlympusBackground2";
        private const string TexPath3 = "Content/Backgrounds/MountOlympus/MountOlympusBackground3";
        private const string TexPath4 = "Content/Backgrounds/MountOlympus/MountOlympusBackground4";
        private const string TexPath5 = "Content/Backgrounds/MountOlympus/MountOlympusBackground5";

        private const float FadeInStep = 0.022f;
        private const float FadeOutStep = 0.016f;
        private const float TwilightFraction = 0.12f;
        private const float DeepNightBrightness = 0.72f;
        private const float SkyScrollSpeed = 7.2f;
        private const float CloudScrollSpeed = 2.875f;
        private const float CloudJitterAmplitude = 3f;
        private const float CloudJitterSpeed = 0.55f;
        private const float CloudDownshiftMaxRatio = 0.22f;
        private const float CloudDownshiftStartHeightT = 0.70f;
        private const float CloudDownshiftEndHeightT = 1.00f;
        private const float CloudDownshiftLerp = 0.20f;
        private const float LayerDownshiftStartHeightT = 0.45f;
        private const float LayerDownshiftEndHeightT = 0.90f;
        private const float Layer2DownshiftMaxRatio = 0.28f;
        private const float Layer1DownshiftMaxRatio = 0.32f;
        private const float LayerDownshiftLerp = 0.28f;
        private const float Layer2Parallax = 0.12f;
        private const float Layer1Parallax = 0.16f;

        private Asset<Texture2D> _layer1Asset;
        private Asset<Texture2D> _layer2Asset;
        private Asset<Texture2D> _layer3Asset;
        private Asset<Texture2D> _layer4Asset;
        private Asset<Texture2D> _layer5Asset;
        private float _cloudDownshift;
        private float _layer2Downshift;
        private float _layer1Downshift;
        private float _opacity;
        private bool _requested;

        internal bool IsRequested => _requested;

        public override void Reset()
        {
            _opacity = 0f;
            _requested = false;
            _cloudDownshift = 0f;
            _layer2Downshift = 0f;
            _layer1Downshift = 0f;
        }

        public override void Activate(Vector2 position, params object[] args)
        {
            _requested = true;
        }

        public override void Deactivate(params object[] args)
        {
            _requested = false;
        }

        public override bool IsActive() => _requested || _opacity > 0.001f;

        public override void Update(GameTime gameTime)
        {
            float target = 0f;
            if (_requested && !Main.gameMenu && Main.LocalPlayer != null && Main.LocalPlayer.active)
                target = OlympusRangeSceneEffect.CalculateTargetBlend(Main.LocalPlayer);

            float step = target > _opacity ? FadeInStep : FadeOutStep;
            _opacity = MoveTowards(_opacity, target, step);
        }

        public override void Draw(SpriteBatch spriteBatch, float minDepth, float maxDepth)
        {
            if (Main.gameMenu || Main.dedServ || _opacity <= 0.001f)
                return;
            if (maxDepth < 0f || minDepth >= 0f)
                return;

            Texture2D layer5 = GetLayerTexture(5);
            Texture2D layer4 = GetLayerTexture(4);
            Texture2D layer3 = GetLayerTexture(3);
            Texture2D layer2 = GetLayerTexture(2);
            Texture2D layer1 = GetLayerTexture(1);
            if (layer5 == null || layer4 == null || layer3 == null || layer2 == null || layer1 == null)
                return;

            Color sceneTint = GetSceneTint();

            float heightT = GetMountainHeightRatio();
            float layer1Fade = 1f - SmoothStep01((heightT - 0.50f) / 0.15f);
            float layer2Fade = 1f - SmoothStep01((heightT - 0.80f) / 0.10f);
            float cloudShiftT = SmoothStep01(
                (heightT - CloudDownshiftStartHeightT) /
                Math.Max(0.0001f, CloudDownshiftEndHeightT - CloudDownshiftStartHeightT));
            float layerShiftT = SmoothStep01(
                (heightT - LayerDownshiftStartHeightT) /
                Math.Max(0.0001f, LayerDownshiftEndHeightT - LayerDownshiftStartHeightT));

            float targetCloudShift = Main.screenHeight * CloudDownshiftMaxRatio * cloudShiftT;
            float targetLayer2Shift = Main.screenHeight * Layer2DownshiftMaxRatio * layerShiftT;
            float targetLayer1Shift = Main.screenHeight * Layer1DownshiftMaxRatio * layerShiftT;
            _cloudDownshift = MathHelper.Lerp(_cloudDownshift, targetCloudShift, CloudDownshiftLerp);
            _layer2Downshift = MathHelper.Lerp(_layer2Downshift, targetLayer2Shift, LayerDownshiftLerp);
            _layer1Downshift = MathHelper.Lerp(_layer1Downshift, targetLayer1Shift, LayerDownshiftLerp);

            DrawLayer(
                spriteBatch,
                layer5,
                GetLayerTint(sceneTint, 5, _opacity),
                0.03f,
                0f,
                SkyScrollSpeed,
                0f,
                0f);
            DrawLayer(
                spriteBatch,
                layer4,
                GetLayerTint(sceneTint, 4, _opacity),
                0.06f,
                0f,
                0f,
                0f,
                0f);
            DrawLayer(
                spriteBatch,
                layer3,
                GetLayerTint(sceneTint, 3, _opacity),
                0.10f,
                _cloudDownshift,
                CloudScrollSpeed,
                CloudJitterAmplitude,
                CloudJitterSpeed);
            if (layer2Fade > 0.001f)
            {
                DrawLayer(
                    spriteBatch,
                    layer2,
                    GetLayerTint(sceneTint, 2, _opacity * layer2Fade),
                    Layer2Parallax,
                    _layer2Downshift,
                    0f,
                    0f,
                    0f);
            }
            if (layer1Fade > 0.001f)
            {
                DrawLayer(
                    spriteBatch,
                    layer1,
                    GetLayerTint(sceneTint, 1, _opacity * layer1Fade),
                    Layer1Parallax,
                    _layer1Downshift,
                    0f,
                    0f,
                    0f);
            }
        }

        private static void DrawLayer(
            SpriteBatch spriteBatch,
            Texture2D texture,
            Color tint,
            float parallax,
            float yOffset,
            float scrollSpeed,
            float jitterAmplitude,
            float jitterSpeed)
        {
            float scale = Math.Max(
                Main.screenWidth / (float)texture.Width,
                Main.screenHeight / (float)texture.Height);
            float scaledWidth = texture.Width * scale;
            float scaledHeight = texture.Height * scale;
            if (scaledWidth <= 1f || scaledHeight <= 1f)
                return;

            float scrollOffset = Math.Abs(scrollSpeed) > 0.001f
                ? (float)(Main.GlobalTimeWrappedHourly * scrollSpeed)
                : 0f;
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
            for (int i = 0; i < loops; i++)
            {
                spriteBatch.Draw(
                    texture,
                    new Vector2(startX + scaledWidth * i, startY),
                    null,
                    tint,
                    0f,
                    Vector2.Zero,
                    scale,
                    SpriteEffects.None,
                    0f);
            }
        }

        private Texture2D GetLayerTexture(int layerIndex)
        {
            try
            {
                switch (layerIndex)
                {
                    case 1:
                        _layer1Asset ??= ModContent.Request<Texture2D>($"Luxcinder/{TexPath1}", AssetRequestMode.ImmediateLoad);
                        return _layer1Asset.Value;
                    case 2:
                        _layer2Asset ??= ModContent.Request<Texture2D>($"Luxcinder/{TexPath2}", AssetRequestMode.ImmediateLoad);
                        return _layer2Asset.Value;
                    case 3:
                        _layer3Asset ??= ModContent.Request<Texture2D>($"Luxcinder/{TexPath3}", AssetRequestMode.ImmediateLoad);
                        return _layer3Asset.Value;
                    case 4:
                        _layer4Asset ??= ModContent.Request<Texture2D>($"Luxcinder/{TexPath4}", AssetRequestMode.ImmediateLoad);
                        return _layer4Asset.Value;
                    case 5:
                        _layer5Asset ??= ModContent.Request<Texture2D>($"Luxcinder/{TexPath5}", AssetRequestMode.ImmediateLoad);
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

        private static float GetMountainHeightRatio()
        {
            Player player = Main.LocalPlayer;
            if (player == null)
                return 0f;

            float playerY = player.Center.Y / 16f;
            if (!OlympusRangeWorldSystem.TryGetVerticalBounds(out int peakY, out int rangeBaseY))
            {
                float surfaceY = (float)Main.worldSurface;
                return MathHelper.Clamp((surfaceY - playerY) / Math.Max(1f, surfaceY - 10f), 0f, 1f);
            }

            return MathHelper.Clamp(
                (rangeBaseY - playerY) / Math.Max(1f, rangeBaseY - peakY),
                0f,
                1f);
        }

        private static Color GetSceneTint()
        {
            Color timeTint = GetTimePaletteTint();
            Color vanillaTint = Main.ColorOfTheSkies;
            float vanillaInfluence = Main.dayTime ? 0.28f : 0.18f;
            return Color.Lerp(timeTint, vanillaTint, vanillaInfluence);
        }

        private static Color GetTimePaletteTint()
        {
            Color dawnTint = new(132, 135, 167);
            Color duskTint = new(145, 119, 151);
            Color daylightTint = new(242, 249, 255);
            Color deepNightTint = new(58, 72, 108);
            Color moonlitTint = new(82, 103, 148);

            if (Main.dayTime)
            {
                float t = MathHelper.Clamp((float)(Main.time / 54000.0), 0f, 1f);
                float sunHeight = MathF.Pow(Math.Max(0f, MathF.Sin(MathHelper.Pi * t)), 0.65f);
                Color twilight = Color.Lerp(dawnTint, duskTint, SmoothStep01(t));
                return Color.Lerp(twilight, daylightTint, sunHeight);
            }

            float nightT = MathHelper.Clamp((float)(Main.time / 32400.0), 0f, 1f);
            float moonHeight = MathF.Pow(Math.Max(0f, MathF.Sin(MathHelper.Pi * nightT)), 0.75f);
            Color nightTint = Color.Lerp(deepNightTint, moonlitTint, moonHeight);

            if (nightT < TwilightFraction)
            {
                float leaveDusk = SmoothStep01(nightT / TwilightFraction);
                return Color.Lerp(duskTint, nightTint, leaveDusk);
            }

            if (nightT > 1f - TwilightFraction)
            {
                float enterDawn = SmoothStep01((nightT - (1f - TwilightFraction)) / TwilightFraction);
                return Color.Lerp(nightTint, dawnTint, enterDawn);
            }

            return nightTint;
        }

        private static Color GetLayerTint(Color sceneTint, int layerIndex, float opacity)
        {
            Color layerTint = layerIndex switch
            {
                5 => Color.Lerp(sceneTint, Color.White, Main.dayTime ? 0.10f : 0.18f),
                4 => ScaleRgb(sceneTint, 0.96f),
                3 => Color.Lerp(sceneTint, new Color(220, 235, 249), Main.dayTime ? 0.12f : 0.30f),
                2 => ScaleRgb(sceneTint, Main.dayTime ? 0.86f : 0.82f),
                1 => ScaleRgb(sceneTint, Main.dayTime ? 0.74f : 0.68f),
                _ => sceneTint
            };

            if (!Main.dayTime)
                layerTint = ScaleRgb(layerTint, GetNightBrightness());

            return ApplyAlpha(layerTint, opacity);
        }

        private static float GetNightBrightness()
        {
            if (Main.dayTime)
                return 1f;

            float nightT = MathHelper.Clamp((float)(Main.time / 32400.0), 0f, 1f);
            float darknessProgress;
            if (nightT < TwilightFraction)
            {
                darknessProgress = SmoothStep01(nightT / TwilightFraction);
            }
            else if (nightT > 1f - TwilightFraction)
            {
                darknessProgress = 1f - SmoothStep01((nightT - (1f - TwilightFraction)) / TwilightFraction);
            }
            else
            {
                darknessProgress = 1f;
            }

            return MathHelper.Lerp(1f, DeepNightBrightness, darknessProgress);
        }

        private static Color ScaleRgb(Color color, float factor)
        {
            return new Color(
                (byte)MathHelper.Clamp(color.R * factor, 0f, 255f),
                (byte)MathHelper.Clamp(color.G * factor, 0f, 255f),
                (byte)MathHelper.Clamp(color.B * factor, 0f, 255f),
                255);
        }

        private static Color ApplyAlpha(Color color, float factor)
        {
            factor = MathHelper.Clamp(factor, 0f, 1f);
            return new Color(
                (byte)(color.R * factor),
                (byte)(color.G * factor),
                (byte)(color.B * factor),
                (byte)(color.A * factor));
        }

        private static float MoveTowards(float current, float target, float maxDelta)
        {
            if (Math.Abs(target - current) <= maxDelta)
                return target;
            return current + Math.Sign(target - current) * maxDelta;
        }

        private static float SmoothStep01(float value)
        {
            value = MathHelper.Clamp(value, 0f, 1f);
            return value * value * (3f - 2f * value);
        }
    }
}
