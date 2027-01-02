using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Content.World.OlympusRange
{
    internal sealed class OlympusRangeSky
    {
        private const string TexPath1 = "Content/Backgrounds/MountOlympus/MountOlympusBackground1";
        private const string TexPath2 = "Content/Backgrounds/MountOlympus/MountOlympusBackground2";
        private const string TexPath3 = "Content/Backgrounds/MountOlympus/MountOlympusBackground3";
        private const string TexPath4 = "Content/Backgrounds/MountOlympus/MountOlympusBackground4";
        private const string TexPath5 = "Content/Backgrounds/MountOlympus/MountOlympusBackground5";

        private const int TransitionTicks = 24;
        private const float TwilightFraction = 0.12f;
        private const float DeepNightBrightness = 0.52f;
        private const float MoonlitNightBrightness = 0.68f;
        private const float CloudScrollSpeed = 2.875f;
        private const float CloudJitterAmplitude = 3f;
        private const float CloudJitterSpeed = 0.55f;
        private const float HeightLerp = 0.20f;
        private const float Layer5DownshiftMaxRatio = 0.28f;
        private const float PeakDownshiftMaxRatio = 0.22f;
        private const float Layer3DownshiftMaxRatio = 0.26f;
        private const float PeakDownshiftStartHeightT = 0.58f;
        private const float PeakDownshiftEndHeightT = 0.98f;
        private const float LayerDownshiftStartHeightT = 0.40f;
        private const float LayerDownshiftEndHeightT = 0.90f;
        private const float Layer2DownshiftMaxRatio = 0.28f;
        private const float Layer1DownshiftMaxRatio = 0.32f;
        private const float DistantMountainTiles = 240f;
        private const float BackgroundReachTiles = 420f;
        private const float DistantLayer5Opacity = 0.30f;
        private const float NearLayer5Opacity = 0.76f;
        private const float Layer5RidgeHeightRatio = 0.80f;
        private const float DistantLayer4Opacity = 0.38f;
        private const float ForegroundFadeStart = 0.50f;

        private Asset<Texture2D> _layer1Asset;
        private Asset<Texture2D> _layer2Asset;
        private Asset<Texture2D> _layer3Asset;
        private Asset<Texture2D> _layer4Asset;
        private Asset<Texture2D> _layer5Asset;
        private float _heightRatio;
        private float _approach;
        private float _horizonOpacity;
        private float _coast;
        private float _inland;
        private float _snowTint;
        private int _blendTicks;
        private bool _inView;

        private float Blend => _blendTicks / (float)TransitionTicks;
        private float MountainOpacity => Blend * _horizonOpacity;
        private float CoastOpacity => Blend * _coast;
        private float MountainForegroundOpacity =>
            MountainOpacity * SmoothStep01((_approach - ForegroundFadeStart) / (1f - ForegroundFadeStart));
        private float CoastalLayout => _coast * (1f - _approach);
        private float Layer2Fade => 1f - SmoothStep01((_heightRatio - 0.70f) / (0.94f - 0.70f));

        internal float Opacity => Math.Max(MountainOpacity, CoastOpacity);
        internal float ForegroundOpacity => Math.Max(MountainForegroundOpacity, CoastOpacity * Layer2Fade);
        internal float SnowTint => _snowTint * Blend;
        internal bool IsFadingOut => !_inView && Opacity > 0f;

        internal static float MidnightDarkness
        {
            get
            {
                if (Main.dayTime)
                    return 0f;

                float nightT = MathHelper.Clamp((float)(Main.time / 32400.0), 0f, 1f);
                float midnight = 1f - MathF.Abs(nightT - 0.5f) * 2f;
                return SmoothStep01(midnight);
            }
        }

        internal void Reset()
        {
            _blendTicks = 0;
            _inView = false;
            _heightRatio = 0f;
            _approach = 0f;
            _horizonOpacity = 0f;
            _coast = 0f;
            _inland = 0f;
            _snowTint = 0f;
        }

        internal void Update(Player player)
        {
            (float distance, float coast, float inland) = !Main.gameMenu && player is { active: true }
                ? OlympusRangeSceneEffect.GetBackgroundLocation(player)
                : (float.PositiveInfinity, 0f, 0f);
            _inView = coast > 0f || distance < BackgroundReachTiles;

            if (_inView)
            {
                float heightRatio = GetMountainHeightRatio(player);
                _heightRatio = _blendTicks == 0
                    ? heightRatio
                    : MathHelper.Lerp(_heightRatio, heightRatio, HeightLerp);
                _approach = 1f - SmoothStep01(distance / DistantMountainTiles);
                _horizonOpacity = 1f - SmoothStep01(
                    (distance - DistantMountainTiles) / (BackgroundReachTiles - DistantMountainTiles));
                _coast = coast;
                _inland = inland;
                float snowTint = 0f;
                if (OlympusRangeWorldSystem.TryGetRegion(out int start, out int end))
                {
                    float x = player.Center.X / 16f;
                    float edge = Math.Min(x - start, end - x);
                    snowTint = SmoothStep01(edge / 70f) * SmoothStep01((heightRatio - .26f) / .19f);
                }
                _snowTint = MathHelper.Lerp(_snowTint, snowTint, HeightLerp);
            }

            _blendTicks = Math.Clamp(_blendTicks + (_inView ? 1 : -1), 0, TransitionTicks);
        }

        internal void Draw(SpriteBatch spriteBatch, bool pixelPerfect, float landOpacity)
        {
            if (!pixelPerfect)
            {
                DrawLayers(spriteBatch, Main.screenWidth, Main.screenHeight, pixelPerfect: false, landOpacity);
                return;
            }

            // Main.DrawBG uses this matrix for its linear-filtered background batch.
            Matrix transform = Main.CurrentFrameFlags.Hacks.CurrentBackgroundMatrixForCreditsRoll;
            Viewport viewport = spriteBatch.GraphicsDevice.Viewport;
            spriteBatch.End();
            try
            {
                spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
                    DepthStencilState.None, Main.Rasterizer, null, Main.BackgroundViewMatrix.EffectMatrix);
                try
                {
                    DrawLayers(spriteBatch, viewport.Width, viewport.Height, pixelPerfect: true, landOpacity);
                }
                finally
                {
                    spriteBatch.End();
                }

                ModContent.GetInstance<OlympusMountainCloudSystem>().DrawBackground(spriteBatch, MountainOpacity * landOpacity);
            }
            finally
            {
                spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                    DepthStencilState.None, Main.Rasterizer, null, transform);
            }
        }

        private void DrawLayers(SpriteBatch spriteBatch, int width, int height, bool pixelPerfect, float landOpacity)
        {
            Color sceneTint = GetSceneTint();
            float mountainOpacity = MountainOpacity * landOpacity;
            float coastOpacity = Math.Min(CoastOpacity, landOpacity);
            Color snowTint = Main.dayTime ? new Color(177, 208, 237) : new Color(62, 84, 126);
            float storm = ModContent.GetInstance<OlympusMountainCloudSystem>().BlizzardStrength;
            sceneTint = OlympusRangeSkySystem.DarkenForBlizzard(sceneTint, storm);
            snowTint = OlympusRangeSkySystem.DarkenForBlizzard(snowTint, storm);
            if (Opacity > 0f)
                DrawMountainLayers(spriteBatch, width, height, pixelPerfect,
                    Color.Lerp(sceneTint, snowTint, _snowTint * .72f), mountainOpacity, coastOpacity);

            float foregroundOpacity = Math.Max(MountainForegroundOpacity * landOpacity, coastOpacity) * (1f - _snowTint * .92f);
            if (foregroundOpacity <= 0f)
                return;

            float layer1Fade = _inland * (1f - SmoothStep01((_heightRatio - 0.50f) / (0.72f - 0.50f)));
            float layer2Fade = Layer2Fade;
            float layerShiftT = SmoothStep01(
                (_heightRatio - LayerDownshiftStartHeightT) /
                (LayerDownshiftEndHeightT - LayerDownshiftStartHeightT));
            float foregroundY = height * layerShiftT;

            if (layer2Fade > 0.001f)
            {
                DrawLayer(
                    spriteBatch,
                    _layer2Asset.Value,
                    GetLayerTint(sceneTint, 2, foregroundOpacity * layer2Fade),
                    width, height, pixelPerfect,
                    foregroundY * Layer2DownshiftMaxRatio + height * 0.18f * CoastalLayout);
            }
            if (layer1Fade > 0.001f)
            {
                DrawLayer(
                    spriteBatch,
                    _layer1Asset.Value,
                    GetLayerTint(sceneTint, 1, foregroundOpacity * layer1Fade),
                    width, height, pixelPerfect,
                    foregroundY * Layer1DownshiftMaxRatio + height * 0.05f * CoastalLayout);
            }
        }

        private void DrawMountainLayers(
            SpriteBatch spriteBatch, int width, int height, bool pixelPerfect, Color sceneTint, float mountainOpacity, float coastOpacity)
        {
            float peakShiftT = SmoothStep01(
                (_heightRatio - PeakDownshiftStartHeightT) /
                (PeakDownshiftEndHeightT - PeakDownshiftStartHeightT));
            float mountainY = height * peakShiftT;
            float coastalY = height * CoastalLayout;

            float ridgeOpacity = Math.Max(mountainOpacity, coastOpacity);
            if (_inland > 0f)
            {
                DrawLayer(
                    spriteBatch,
                    _layer5Asset.Value,
                    GetLayerTint(sceneTint, 5, ridgeOpacity * _inland *
                        MathHelper.Lerp(DistantLayer5Opacity, NearLayer5Opacity, _approach)),
                    width, height, pixelPerfect,
                    mountainY * Layer5DownshiftMaxRatio - coastalY * 0.08f,
                    ridgeTextureHeight: 226f, distantRidgeScreenRatio: 0.50f, ridgeHeightRatio: Layer5RidgeHeightRatio);
            }
            DrawLayer(
                spriteBatch,
                _layer4Asset.Value,
                GetLayerTint(sceneTint, 4, ridgeOpacity * MathHelper.Lerp(DistantLayer4Opacity, 1f, _approach)),
                width, height, pixelPerfect,
                mountainY * PeakDownshiftMaxRatio - coastalY * 0.06f,
                ridgeTextureHeight: 325f, distantRidgeScreenRatio: 0.57f);

            float cloudOpacity = Math.Max(mountainOpacity * _approach, coastOpacity * 0.65f);
            if (cloudOpacity <= 0f)
                return;

            double time = Main.GameUpdateCount / 60.0;
            float cloudDrift = (float)(time * CloudScrollSpeed +
                Math.Sin(time * CloudJitterSpeed) * CloudJitterAmplitude) * (width / (float)Main.screenWidth);
            DrawLayer(
                spriteBatch,
                _layer3Asset.Value,
                GetLayerTint(sceneTint, 3, cloudOpacity),
                width, height, pixelPerfect,
                mountainY * Layer3DownshiftMaxRatio + coastalY * 0.13f,
                xOffset: cloudDrift);
        }

        private void DrawLayer(
            SpriteBatch spriteBatch,
            Texture2D texture,
            Color tint,
            int width,
            int height,
            bool pixelPerfect,
            float yOffset,
            float xOffset = 0f,
            float ridgeTextureHeight = 0f,
            float distantRidgeScreenRatio = 0f,
            float ridgeHeightRatio = 1f)
        {
            float scale = Math.Max(
                width / (float)texture.Width,
                height / (float)texture.Height);
            if (pixelPerfect)
                scale = MathF.Ceiling(scale);

            int scaledWidth = (int)MathF.Round(texture.Width * scale);
            int scaledHeight = (int)MathF.Round(texture.Height * scale);
            if (scaledWidth <= 1 || scaledHeight <= 1)
                return;

            int startX = (int)MathF.Round((width - scaledWidth) * 0.5f + xOffset) % scaledWidth;
            if (startX > 0)
                startX -= scaledWidth;

            // Use the height of the ridge above the texture's bottom to account for viewport cropping.
            float ridgeHeight = ridgeTextureHeight * scale;
            float distantDownshift = Math.Max(0f, ridgeHeight - height * distantRidgeScreenRatio);
            yOffset += distantDownshift * (1f - _approach);
            if (ridgeHeightRatio < 1f)
            {
                float ridgeHeightAboveBottom = ridgeHeight - yOffset;
                float targetHeight = Math.Clamp(ridgeHeightAboveBottom, 0f, height) * ridgeHeightRatio;
                yOffset += Math.Max(0f, ridgeHeightAboveBottom - targetHeight);
            }

            int startY = height - scaledHeight + (int)MathF.Round(yOffset);

            for (int x = startX; x < width; x += scaledWidth)
                spriteBatch.Draw(texture, new Rectangle(x, startY, scaledWidth, scaledHeight), tint);
        }

        internal bool TryLoadTextures()
        {
            try
            {
                _layer1Asset ??= ModContent.Request<Texture2D>($"Luxcinder/{TexPath1}", AssetRequestMode.ImmediateLoad);
                _layer2Asset ??= ModContent.Request<Texture2D>($"Luxcinder/{TexPath2}", AssetRequestMode.ImmediateLoad);
                _layer3Asset ??= ModContent.Request<Texture2D>($"Luxcinder/{TexPath3}", AssetRequestMode.ImmediateLoad);
                _layer4Asset ??= ModContent.Request<Texture2D>($"Luxcinder/{TexPath4}", AssetRequestMode.ImmediateLoad);
                _layer5Asset ??= ModContent.Request<Texture2D>($"Luxcinder/{TexPath5}", AssetRequestMode.ImmediateLoad);
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static float GetMountainHeightRatio(Player player)
        {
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
            float vanillaInfluence = Main.dayTime ? 0.45f : 0.40f;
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
            float moonlight = GetMoonlightRatio(nightT);
            Color nightTint = Color.Lerp(deepNightTint, moonlitTint, moonlight);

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
                5 => Color.Lerp(sceneTint, Color.White, Main.dayTime ? 0.10f : 0.04f),
                4 => ScaleRgb(sceneTint, 0.96f),
                3 => Color.Lerp(
                    sceneTint,
                    Main.dayTime ? new Color(220, 235, 249) : new Color(145, 169, 205),
                    Main.dayTime ? 0.12f : 0.10f),
                2 => ScaleRgb(sceneTint, Main.dayTime ? 0.86f : 0.72f),
                1 => ScaleRgb(sceneTint, Main.dayTime ? 0.74f : 0.58f),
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
            float moonlight = GetMoonlightRatio(nightT);
            float moonBrightness = MathHelper.Lerp(DeepNightBrightness, MoonlitNightBrightness, moonlight);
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

            return MathHelper.Lerp(1f, moonBrightness, darknessProgress);
        }

        internal static float Moonlight => Main.dayTime ? 0f :
            GetMoonlightRatio(MathHelper.Clamp((float)(Main.time / Main.nightLength), 0f, 1f));

        private static float GetMoonlightRatio(float nightT)
        {
            float moonHeight = MathF.Pow(Math.Max(0f, MathF.Sin(MathHelper.Pi * nightT)), 0.75f);
            float phaseAngle = MathHelper.Clamp(Main.moonPhase, 0, 7) * (MathHelper.Pi / 4f);
            float phaseIllumination = 0.5f + 0.5f * MathF.Cos(phaseAngle);
            return moonHeight * phaseIllumination;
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

        private static float SmoothStep01(float value)
        {
            value = MathHelper.Clamp(value, 0f, 1f);
            return value * value * (3f - 2f * value);
        }
    }
}
