using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Graphics.Effects;
using Terraria.ModLoader;

namespace Luxcinder.Content.World.OlympusRange
{
    internal sealed class OlympusRangeSceneEffect : ModSceneEffect
    {
        private const float HorizontalFadeRatio = 0.18f;
        private const float VerticalFadeRatio = 0.12f;
        private const float ActivationThreshold = 0.01f;

        public override SceneEffectPriority Priority => SceneEffectPriority.Environment;
        public override int Music => OlympusRangeMusicSystem.GetCurrentMusicSlot();

        public override bool IsSceneEffectActive(Player player)
        {
            return CalculateTargetBlend(player) >= ActivationThreshold;
        }

        public override float GetWeight(Player player) => CalculateTargetBlend(player);

        public override void SpecialVisuals(Player player, bool isActive)
        {
            if (Main.dedServ || player == null || player.whoAmI != Main.myPlayer)
                return;

            if (SkyManager.Instance[OlympusRangeSky.SkyKey] is not OlympusRangeSky sky ||
                sky.IsRequested == isActive)
            {
                return;
            }

            if (isActive)
                SkyManager.Instance.Activate(OlympusRangeSky.SkyKey, player.Center);
            else
                SkyManager.Instance.Deactivate(OlympusRangeSky.SkyKey);
        }

        internal static float CalculateTargetBlend(Player player)
        {
            if (player == null || Main.gameMenu)
                return 0f;
            if (OlympusRangeCaveEcology.IsPlayerInCave(player))
                return 1f;
            if (IsPlayerInTempleRange(player))
                return 1f;
            if (!OlympusRangeWorldSystem.TryGetRegion(out int startX, out int endX))
                return 0f;

            int leftBound = startX;
            int rightBound = endX;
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
                return 0f;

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
            int rangeBaseY;
            if (!OlympusRangeWorldSystem.TryGetVerticalBounds(out peakY, out rangeBaseY))
            {
                peakY = ClampInt((int)(Main.worldSurface * 0.35f), 20, (int)Main.worldSurface);
                rangeBaseY = ClampInt((int)Main.worldSurface, peakY + 10, Main.maxTilesY - 10);
            }

            int mountainHeight = Math.Max(10, rangeBaseY - peakY);
            float extraDown = mountainHeight * 0.70f;
            float bottomLimitY = rangeBaseY + extraDown;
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

            return MathHelper.Clamp(horizontalBlend * verticalBlend, 0f, 1f);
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
