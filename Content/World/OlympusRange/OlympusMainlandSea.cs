using Luxcinder.Configs;
using SubworldLibrary;

namespace Luxcinder.Content.World.OlympusRange;

internal static class OlympusMainlandSea
{
    private const int ApproachTiles = 220;
    private const int TileSize = 16;
    private const int BoardingReach = 96;
    private const int HullHalfWidth = 64;
    private const int LaunchClearance = 96;
    private const int DeckMotionClearance = 5;

    private static bool MainlandEnabled =>
        SubworldSystem.Current == null && LuxcinderWorldGenConfig.Instance.EnableOlympusRange;

    internal static bool IsEastOcean(int tileX) => MainlandEnabled && tileX >= Main.maxTilesX - ApproachTiles;

    internal static bool CanUseBoat => Main.netMode == NetmodeID.SinglePlayer && MainlandEnabled;

    internal static bool TryFindLaunch(Player player, out Vector2 launch)
    {
        launch = default;
        Point feet = player.Bottom.ToTileCoordinates();
        if (Main.gameMenu || player.dead || !CanUseBoat || !IsEastOcean(feet.X))
            return false;

        for (int offset = 0; offset <= BoardingReach; offset += TileSize)
        {
            if (TryLaunchAt(player, player.Center.X + offset, feet.Y, out launch) ||
                (offset != 0 && TryLaunchAt(player, player.Center.X - offset, feet.Y, out launch)))
                return true;
        }
        return false;
    }

    internal static bool TryFollowSurface(Player player, float centerX, float previousSurface, out float waterline)
    {
        int previousRow = (int)(previousSurface / TileSize);
        return TryGetSurface(centerX, previousRow - 1, previousRow + 1, out waterline) &&
            Math.Abs(waterline - previousSurface) <= TileSize &&
            IsHullAfloat(player, centerX, waterline);
    }

    private static bool TryLaunchAt(Player player, float centerX, int feetRow, out Vector2 launch)
    {
        launch = default;
        if (centerX + player.width * .5f > OlympusVoyage.EastBoundary ||
            !TryGetSurface(centerX, feetRow - 5, feetRow + 5, out float waterline) ||
            !HasClearLaunch(player, centerX, waterline))
            return false;

        launch = new Vector2(centerX, waterline);
        return true;
    }

    private static bool HasClearLaunch(Player player, float centerX, float waterline)
    {
        float end = Math.Min(centerX + LaunchClearance, OlympusVoyage.EastBoundary - player.width * .5f);
        for (float x = centerX; x <= end; x += TileSize)
        {
            if (!IsHullAfloat(player, x, waterline))
                return false;
        }
        return HasOpenWaterToEast(centerX, waterline);
    }

    private static bool HasOpenWaterToEast(float fromX, float waterline)
    {
        int keelRow = (int)(waterline / TileSize) + 1;
        int eastEdge = (int)(OlympusVoyage.EastBoundary / TileSize);
        for (int x = (int)(fromX / TileSize); x <= eastEdge; x++)
        {
            if (!IsOpenWater(Main.tile[x, keelRow]))
                return false;
        }
        return true;
    }

    private static bool TryGetSurface(float worldX, int firstRow, int lastRow, out float waterline)
    {
        waterline = 0f;
        int x = (int)(worldX / TileSize);
        if (!IsEastOcean(x) || !WorldGen.InWorld(x, firstRow, 2) || !WorldGen.InWorld(x, lastRow, 2))
            return false;

        for (int y = firstRow; y <= lastRow; y++)
        {
            Tile tile = Main.tile[x, y];
            if (!IsOpenWater(tile) || Main.tile[x, y - 1].LiquidAmount != 0 ||
                !IsOpenWater(Main.tile[x, y + 1]))
                continue;

            waterline = y * TileSize + (byte.MaxValue - tile.LiquidAmount) * (TileSize / 255f);
            return true;
        }
        return false;
    }

    private static bool IsHullAfloat(Player player, float centerX, float waterline)
    {
        int port = (int)((centerX - HullHalfWidth) / TileSize);
        int starboard = (int)((centerX + HullHalfWidth) / TileSize);
        int keelRow = (int)(waterline / TileSize) + 1;
        if (!WorldGen.InWorld(port, keelRow, 2) || !WorldGen.InWorld(starboard, keelRow, 2) ||
            !IsOpenWater(Main.tile[port, keelRow]) || !IsOpenWater(Main.tile[starboard, keelRow]))
            return false;

        float deckY = waterline - TileSize;
        Vector2 rider = new(centerX - player.width * .5f, deckY - Player.defaultHeight - DeckMotionClearance);
        Vector2 hull = new(centerX - HullHalfWidth, waterline - TileSize);
        return !Collision.SolidCollision(rider, player.width, Player.defaultHeight + DeckMotionClearance * 2) &&
            !Collision.SolidCollision(hull, HullHalfWidth * 2, TileSize * 2);
    }

    private static bool IsOpenWater(Tile tile) =>
        tile.LiquidType == LiquidID.Water && tile.LiquidAmount > 0 &&
        (!tile.HasUnactuatedTile || !Main.tileSolid[tile.TileType] || Main.tileSolidTop[tile.TileType]);
}
