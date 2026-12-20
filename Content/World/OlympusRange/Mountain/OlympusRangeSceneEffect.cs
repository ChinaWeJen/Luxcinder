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
        private const float PlainLayerFadeTiles = 96f;

        public override SceneEffectPriority Priority => SceneEffectPriority.Environment;
        public override int Music => OlympusRangeMusicSystem.GetCurrentMusicSlot();

        public override bool IsSceneEffectActive(Player player)
        {
            return CalculateTargetBlend(player) >= ActivationThreshold;
        }

        public override float GetWeight(Player player) => CalculateTargetBlend(player);

        internal static (float MountainDistance, float Coast, float Inland) GetBackgroundLocation(Player player)
        {
            if (IsPlayerInCaveOrTemple(player))
                return (0f, 0f, 1f);
            if (!OlympusRangeWorldSystem.TryGetRegion(out int startX, out int endX) ||
                player.Center.Y / 16f >= GetBottomLimitY(out _, out _))
                return (float.PositiveInfinity, 0f, 0f);

            float playerX = player.Center.X / 16f;
            float mountainDistance = Math.Max(0f, Math.Max(startX - playerX, playerX - endX));
            if (!OlympusIsland.Present || playerX > endX)
                return (mountainDistance, 0f, 1f);

            float coast = SmoothStep((player.Center.X - OlympusIsland.HarborApproachX) /
                (OlympusIsland.PierWestX - OlympusIsland.HarborApproachX));
            if (coast <= 0f && playerX < startX)
                return (float.PositiveInfinity, 0f, 0f);

            float midpoint = OlympusIsland.WestPlainMidpoint(startX);
            float fadeStart = midpoint - PlainLayerFadeTiles * 0.5f;
            float fadeEnd = Math.Min(startX, midpoint + PlainLayerFadeTiles * 0.5f);
            float inland = SmoothStep((playerX - fadeStart) / (fadeEnd - fadeStart));
            return (mountainDistance, coast, inland);
        }

        internal static float CalculateTargetBlend(Player player)
        {
            if (player == null || Main.gameMenu)
                return 0f;
            if (IsPlayerInCaveOrTemple(player))
                return 1f;
            if (!OlympusRangeWorldSystem.TryGetRegion(out int startX, out int endX))
                return 0f;

            float playerX = player.Center.X / 16f;
            if (playerX < startX || playerX > endX)
                return 0f;

            float playerY = player.Center.Y / 16f;
            float bottomLimitY = GetBottomLimitY(out int peakY, out int mountainHeight);
            if (playerY >= bottomLimitY)
                return 0f;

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

        private static float GetBottomLimitY(out int peakY, out int mountainHeight)
        {
            if (!OlympusRangeWorldSystem.TryGetVerticalBounds(out peakY, out int rangeBaseY))
            {
                peakY = ClampInt((int)(Main.worldSurface * 0.35f), 20, (int)Main.worldSurface);
                rangeBaseY = ClampInt((int)Main.worldSurface, peakY + 10, Main.maxTilesY - 10);
            }

            mountainHeight = Math.Max(10, rangeBaseY - peakY);
            float bottomLimitY = Math.Min(rangeBaseY + mountainHeight * 0.70f, Main.maxTilesY - 10);
            return Math.Max(bottomLimitY, peakY + 8);
        }

        private static bool IsPlayerInCaveOrTemple(Player player) =>
            OlympusRangeCaveEcology.IsPlayerInCave(player) || IsPlayerInTempleRange(player);

        internal static bool IsPlayerInTempleRange(Player player, bool includeApproach = true)
        {
            if (player == null || !OlympusRangeWorldSystem.TryGetTempleBounds(out int left, out int right, out int top, out int bottom))
                return false;

            int paddingX = includeApproach ? 40 : 0;
            int paddingY = includeApproach ? 30 : 0;
            float playerX = player.Center.X / 16f;
            float playerY = player.Center.Y / 16f;
            return playerX >= left - paddingX &&
                   playerX <= right + paddingX &&
                   playerY >= top - paddingY &&
                   playerY <= bottom + paddingY;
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
