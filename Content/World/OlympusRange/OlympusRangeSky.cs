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
        private const float Layer5HorizontalRatio = 0.05f;
        private const float Layer4HorizontalRatio = 0.09f;
        private const float Layer2HorizontalRatio = 0.18f;
        private const float Layer1HorizontalRatio = 0.24f;

        private Asset<Texture2D> _layer1Asset;
        private Asset<Texture2D> _layer2Asset;
        private Asset<Texture2D> _layer3Asset;
        private Asset<Texture2D> _layer4Asset;
        private Asset<Texture2D> _layer5Asset;
        private float _heightRatio;
        private float _horizontalRatio;
        private int _blendTicks;
        private bool _insideRange;

        internal float Opacity => _blendTicks / (float)TransitionTicks;
        internal bool IsFadingOut => !_insideRange && _blendTicks > 0;

        internal void Reset()
        {
            _blendTicks = 0;
            _insideRange = false;
            _heightRatio = 0f;
            _horizontalRatio = 0f;
        }

        internal void Update(Player player)
        {
            bool hasPlayer = !Main.gameMenu && player is { active: true };
            _insideRange = hasPlayer && OlympusRangeSceneEffect.IsPlayerInBackgroundRange(player);

            if (hasPlayer)
            {
                float heightRatio = GetMountainHeightRatio(player);
                _heightRatio = _blendTicks == 0
                    ? heightRatio
                    : MathHelper.Lerp(_heightRatio, heightRatio, HeightLerp);
                _horizontalRatio = GetMountainHorizontalRatio(player);
            }

            _blendTicks = Math.Clamp(_blendTicks + (_insideRange ? 1 : -1), 0, TransitionTicks);
        }

        internal void Draw(SpriteBatch spriteBatch, bool pixelPerfect)
        {
            if (!pixelPerfect)
            {
                DrawLayers(spriteBatch, Main.screenWidth, Main.screenHeight, pixelPerfect: false);
                return;
            }

            // Main.DrawBG uses this matrix for its linear-filtered background batch.
            Matrix transform = Main.CurrentFrameFlags.Hacks.CurrentBackgroundMatrixForCreditsRoll;
            Viewport viewport = spriteBatch.GraphicsDevice.Viewport;
            spriteBatch.End();
            spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
                DepthStencilState.None, Main.Rasterizer, null, Main.BackgroundViewMatrix.EffectMatrix);
            try
            {
                DrawLayers(spriteBatch, viewport.Width, viewport.Height, pixelPerfect: true);
            }
            finally
            {
                spriteBatch.End();
                spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                    DepthStencilState.None, Main.Rasterizer, null, transform);
            }
        }

        private void DrawLayers(SpriteBatch spriteBatch, int width, int height, bool pixelPerfect)
        {
            float opacity = Opacity;
            Color sceneTint = GetSceneTint();

            float layer1Fade = 1f - SmoothStep01((_heightRatio - 0.50f) / (0.72f - 0.50f));
            float layer2Fade = 1f - SmoothStep01((_heightRatio - 0.70f) / (0.94f - 0.70f));
            float peakShiftT = SmoothStep01(
                (_heightRatio - PeakDownshiftStartHeightT) /
                (PeakDownshiftEndHeightT - PeakDownshiftStartHeightT));
            float layerShiftT = SmoothStep01(
                (_heightRatio - LayerDownshiftStartHeightT) /
                (LayerDownshiftEndHeightT - LayerDownshiftStartHeightT));

            float horizontalShift = -_horizontalRatio * width;
            float peakX = horizontalShift * Layer4HorizontalRatio;
            float mountainY = height * peakShiftT;
            float foregroundY = height * layerShiftT;
            double time = Main.GameUpdateCount / 60.0;
            float cloudDrift = (float)(time * CloudScrollSpeed +
                Math.Sin(time * CloudJitterSpeed) * CloudJitterAmplitude) * (width / (float)Main.screenWidth);

            DrawLayer(
                spriteBatch,
                _layer5Asset.Value,
                GetLayerTint(sceneTint, 5, opacity),
                width, height, pixelPerfect,
                horizontalShift * Layer5HorizontalRatio,
                mountainY * Layer5DownshiftMaxRatio);
            DrawLayer(
                spriteBatch,
                _layer4Asset.Value,
                GetLayerTint(sceneTint, 4, opacity),
                width, height, pixelPerfect,
                peakX,
                mountainY * PeakDownshiftMaxRatio);
            DrawLayer(
                spriteBatch,
                _layer3Asset.Value,
                GetLayerTint(sceneTint, 3, opacity),
                width, height, pixelPerfect,
                peakX + cloudDrift,
                mountainY * Layer3DownshiftMaxRatio);
            if (layer2Fade > 0.001f)
            {
                DrawLayer(
                    spriteBatch,
                    _layer2Asset.Value,
                    GetLayerTint(sceneTint, 2, opacity * layer2Fade),
                    width, height, pixelPerfect,
                    horizontalShift * Layer2HorizontalRatio,
                    foregroundY * Layer2DownshiftMaxRatio);
            }
            if (layer1Fade > 0.001f)
            {
                DrawLayer(
                    spriteBatch,
                    _layer1Asset.Value,
                    GetLayerTint(sceneTint, 1, opacity * layer1Fade),
                    width, height, pixelPerfect,
                    horizontalShift * Layer1HorizontalRatio,
                    foregroundY * Layer1DownshiftMaxRatio);
            }
        }

        private static void DrawLayer(
            SpriteBatch spriteBatch,
            Texture2D texture,
            Color tint,
            int width,
            int height,
            bool pixelPerfect,
            float xOffset,
            float yOffset)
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

        private static float GetMountainHorizontalRatio(Player player)
        {
            if (!OlympusRangeWorldSystem.TryGetRegion(out int startX, out int endX))
                return 0f;

            float halfWidth = (endX - startX) * 0.5f;
            float centerX = startX + halfWidth;
            return MathHelper.Clamp((player.Center.X / 16f - centerX) / halfWidth, -1f, 1f);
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
