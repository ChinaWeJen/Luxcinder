using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using Luxcinder.Content.Menu;

namespace Luxcinder.Content.World.OlympusRange
{
    internal sealed class OlympusRangeSceneEffect : ModSceneEffect
    {
        internal static float BackgroundBlend { get; private set; }
        private const float HorizontalFadeRatio = 0.10f;
        private const float BottomHeightCutRatio = 0.00f;
        private const float VerticalFadeRatio = 0.06f;
        private const float BlendSnapOut = 0.05f;
        private const float BlendSnapIn = 0.95f;

        public override SceneEffectPriority Priority => SceneEffectPriority.BiomeHigh;
        public override int Music => OlympusRangeMusicSystem.GetCurrentMusicSlot();

        public override ModSurfaceBackgroundStyle SurfaceBackgroundStyle
            => BackgroundBlend > 0.001f ? ModContent.GetInstance<NullSurfaceBackground>() : null;

        public override bool IsSceneEffectActive(Player player)
        {
            BackgroundBlend = 0f;

            if (player == null || Main.gameMenu)
                return false;
            if (IsPlayerInTempleRange(player))
            {
                BackgroundBlend = 1f;
                return true;
            }
            if (!OlympusRangeWorldSystem.TryGetRegion(out int startX, out int endX))
                return false;

            int leftBound = startX;
            int rightBound = endX;
            if (OlympusRangeWorldSystem.TryGetPeakSpan(out int peakLeft, out int peakRight))
            {
                leftBound = peakLeft;
                rightBound = peakRight;
            }

            int regionWidth = Math.Max(1, rightBound - leftBound + 1);
            float outerLeft = leftBound;
            float outerRight = rightBound;
            float fadeBand = Math.Max(6f, regionWidth * HorizontalFadeRatio);
            float innerLeft = outerLeft + fadeBand;
            float innerRight = outerRight - fadeBand;
            if (innerLeft > innerRight)
            {
                float mid = (outerLeft + outerRight) * 0.5f;
                innerLeft = mid;
                innerRight = mid;
            }

            float playerX = player.Center.X / 16f;
            if (playerX < outerLeft || playerX > outerRight)
                return false;

            float horizontalBlend;
            if (playerX < innerLeft)
            {
                float t = (playerX - outerLeft) / Math.Max(1f, innerLeft - outerLeft);
                horizontalBlend = SmoothStep(MathHelper.Clamp(t, 0f, 1f));
            }
            else if (playerX > innerRight)
            {
                float t = (outerRight - playerX) / Math.Max(1f, outerRight - innerRight);
                horizontalBlend = SmoothStep(MathHelper.Clamp(t, 0f, 1f));
            }
            else
            {
                horizontalBlend = 1f;
            }

            float playerY = player.Center.Y / 16f;
            int peakY;
            int pitMouthTopY;
            if (!OlympusRangeWorldSystem.TryGetVerticalBounds(out peakY, out pitMouthTopY))
            {
                peakY = ClampInt((int)(Main.worldSurface * 0.35f), 20, (int)Main.worldSurface);
                pitMouthTopY = ClampInt((int)Main.worldSurface, peakY + 10, Main.maxTilesY - 10);
            }

            int mountainHeight = Math.Max(10, pitMouthTopY - peakY);
            float extraDown = mountainHeight * 0.70f;
            float bottomLimitY = pitMouthTopY + extraDown;
            if (bottomLimitY > Main.maxTilesY - 10)
                bottomLimitY = Main.maxTilesY - 10;
            if (bottomLimitY < peakY + 8)
                bottomLimitY = peakY + 8;

            float fadeRange = Math.Max(12f, mountainHeight * VerticalFadeRatio);
            float maxFade = Math.Max(10f, (bottomLimitY - peakY) * 0.35f);
            if (fadeRange > maxFade)
                fadeRange = maxFade;

            float verticalBlend;
            if (playerY >= bottomLimitY)
            {
                verticalBlend = 0f;
            }
            else if (playerY > bottomLimitY - fadeRange)
            {
                float t = (bottomLimitY - playerY) / Math.Max(1f, fadeRange);
                verticalBlend = SmoothStep(MathHelper.Clamp(t, 0f, 1f));
            }
            else
            {
                verticalBlend = 1f;
            }

            BackgroundBlend = MathHelper.Clamp(horizontalBlend * verticalBlend, 0f, 1f);
            if (BackgroundBlend <= BlendSnapOut)
                BackgroundBlend = 0f;
            else if (BackgroundBlend >= BlendSnapIn)
                BackgroundBlend = 1f;

            return BackgroundBlend > 0.001f;
        }

        private static bool IsPlayerInTempleRange(Player player)
        {
            if (!OlympusRangeWorldSystem.TryGetTempleBounds(out int left, out int right, out int top, out int bottom))
                return false;

            const int ExpandX = 40;
            const int ExpandY = 30;
            float playerX = player.Center.X / 16f;
            float playerY = player.Center.Y / 16f;
            return playerX >= left - ExpandX &&
                   playerX <= right + ExpandX &&
                   playerY >= top - ExpandY &&
                   playerY <= bottom + ExpandY;
        }

        private static float SmoothStep(float t)
        {
            if (t <= 0f)
                return 0f;
            if (t >= 1f)
                return 1f;
            return t * t * (3f - 2f * t);
        }

        private static int ClampInt(int value, int min, int max)
        {
            if (value < min)
                return min;
            if (value > max)
                return max;
            return value;
        }
    }
}
