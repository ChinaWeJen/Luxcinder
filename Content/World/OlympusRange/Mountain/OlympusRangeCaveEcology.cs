using Terraria;
using Terraria.ID;

namespace Luxcinder.Content.World.OlympusRange;

internal enum OlympusRootCaveDepthBand
{
    Upper,
    Middle,
    Deep
}

internal static class OlympusRangeCaveEcology
{
    private const int CaveWallSearchRadius = 3;
    private const float MiddleDepthStart = 0.34f;
    private const float DeepDepthStart = 0.68f;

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
        if (!OlympusRangeWorldSystem.TryGetRootCaveBounds(
                out int caveLeft,
                out int caveRight,
                out int caveTop,
                out int caveBottom) ||
            centerX < caveLeft || centerX > caveRight ||
            centerY < caveTop || centerY > caveBottom ||
            centerY <= 10 || centerY >= Main.maxTilesY - 10)
        {
            return false;
        }

        int left = Utils.Clamp(centerX - CaveWallSearchRadius, 10, Main.maxTilesX - 10);
        int right = Utils.Clamp(centerX + CaveWallSearchRadius, 10, Main.maxTilesX - 10);
        int top = Utils.Clamp(centerY - CaveWallSearchRadius, 10, Main.maxTilesY - 10);
        int bottom = Utils.Clamp(centerY + CaveWallSearchRadius, 10, Main.maxTilesY - 10);

        // Masonry only identifies a chamber when the generated cave surrounds it.
        ushort wall = Framing.GetTileSafely(centerX, centerY).WallType;
        if (wall is WallID.StoneSlab or WallID.GrayBrick or WallID.LivingWood)
        {
            for (int offset = 1; offset <= 20 && centerY - offset >= caveTop; offset++)
            {
                Tile tile = Main.tile[centerX, centerY - offset];
                if (tile.HasTile && Main.tileSolid[tile.TileType])
                    break;
                if (IsRootCaveWall(tile.WallType))
                    return true;
            }
        }

        for (int x = left; x <= right; x++)
        {
            for (int y = top; y <= bottom; y++)
            {
                ushort wallType = Framing.GetTileSafely(x, y).WallType;
                if (IsRootCaveWall(wallType))
                    return true;
            }
        }

        return false;
    }

    internal static bool IsRootCaveWall(ushort wallType)
    {
        return wallType == WallID.GrassUnsafe ||
            wallType == WallID.DirtUnsafe ||
            wallType == WallID.CaveUnsafe ||
            wallType == WallID.Cave2Unsafe;
    }

    internal static bool TryGetDepthBand(int centerX, int centerY, out OlympusRootCaveDepthBand band)
    {
        band = OlympusRootCaveDepthBand.Upper;
        if (!IsCaveLocation(centerX, centerY) ||
            !OlympusRangeWorldSystem.TryGetRootCaveBounds(
                out _,
                out _,
                out int top,
                out int bottom))
        {
            return false;
        }

        band = ClassifyDepth(centerY, top, bottom);
        return true;
    }

    internal static OlympusRootCaveDepthBand ClassifyDepth(int tileY, int top, int bottom)
    {
        float depth = Utils.GetLerpValue(top, bottom, tileY, clamped: true);
        if (depth >= DeepDepthStart)
            return OlympusRootCaveDepthBand.Deep;
        if (depth >= MiddleDepthStart)
            return OlympusRootCaveDepthBand.Middle;

        return OlympusRootCaveDepthBand.Upper;
    }
}
