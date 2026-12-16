using Microsoft.Xna.Framework;
using Terraria;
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

        internal static bool IsPlayerInBackgroundRange(Player player) =>
            CalculateTargetBlend(player, fadeAtEdges: false) > 0f;

        internal static float CalculateTargetBlend(Player player) =>
            CalculateTargetBlend(player, fadeAtEdges: true);

        private static float CalculateTargetBlend(Player player, bool fadeAtEdges)
        {
            if (player == null || Main.gameMenu)
                return 0f;
            if (OlympusRangeCaveEcology.IsPlayerInCave(player))
                return 1f;
            if (IsPlayerInTempleRange(player))
                return 1f;
            if (!OlympusRangeWorldSystem.TryGetRegion(out int startX, out int endX))
                return 0f;

            float playerX = player.Center.X / 16f;
            if (playerX < startX || playerX > endX)
                return 0f;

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
            if (playerY >= bottomLimitY)
                return 0f;
            if (!fadeAtEdges)
                return 1f;

            float halfWidth = (endX - startX) * 0.5f;
            float fadeBand = Math.Min(halfWidth, Math.Max(6f, (endX - startX + 1) * HorizontalFadeRatio));
            float distanceFromEdge = Math.Min(playerX - startX, endX - playerX);
            float horizontalBlend = distanceFromEdge >= fadeBand
                ? 1f
                : SmoothStep(distanceFromEdge / Math.Max(1f, fadeBand));

            float fadeRange = Math.Max(12f, mountainHeight * VerticalFadeRatio);
            float maxFade = Math.Max(10f, (bottomLimitY - peakY) * 0.35f);
            if (fadeRange > maxFade)
                fadeRange = maxFade;

            float verticalBlend;
            if (playerY > bottomLimitY - fadeRange)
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
