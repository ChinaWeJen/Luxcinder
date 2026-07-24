using Terraria;
using Terraria.ID;

namespace Luxcinder.Content.World.OlympusRange;

internal static class OlympusRangeCaveEcology
{
    private const int CaveWallSearchRadius = 3;

    internal static bool IsPlayerInCave(Player player)
    {
        if (player == null || !player.active)
            return false;

        int tileX = (int)(player.Center.X / 16f);
        int tileY = (int)(player.Center.Y / 16f);
        return IsCaveLocation(tileX, tileY);
    }

    internal static bool IsCaveLocation(int centerX, int centerY)
    {
        if (!OlympusRangeWorldSystem.TryGetRegion(out int startX, out int endX) ||
            centerX < startX || centerX > endX ||
            centerY <= 10 || centerY >= Main.maxTilesY - 10)
        {
            return false;
        }

        int left = Utils.Clamp(centerX - CaveWallSearchRadius, 10, Main.maxTilesX - 10);
        int right = Utils.Clamp(centerX + CaveWallSearchRadius, 10, Main.maxTilesX - 10);
        int top = Utils.Clamp(centerY - CaveWallSearchRadius, 10, Main.maxTilesY - 10);
        int bottom = Utils.Clamp(centerY + CaveWallSearchRadius, 10, Main.maxTilesY - 10);

        for (int x = left; x <= right; x++)
        {
            for (int y = top; y <= bottom; y++)
            {
                ushort wallType = Framing.GetTileSafely(x, y).WallType;
                if (wallType == WallID.GrassUnsafe ||
                    wallType == WallID.DirtUnsafe ||
                    wallType == WallID.Stone)
                {
                    return true;
                }
            }
        }

        return false;
    }
}
