#nullable enable
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ObjectData;

namespace Luxcinder.Content.Tiles.Building.RuinsBuilding;

public static class RuinsBuildingPlacement
{
    public static bool TryPlacePreparedSite(RuinsSiteId id, Point topLeft)
    {
        RuinsSiteInfo info = RuinsBuildingShared.GetInfo(id);
        if (!FitsInWorld(topLeft, info))
            return false;

        int originX = topLeft.X + info.Width / 2;
        int originY = topLeft.Y + info.Height - 1;
        if (!WorldGen.PlaceObject(originX, originY, info.TileType) && !PlaceDirectly(info, topLeft))
            return false;

        RuinsRestorationWorldSystem.RegisterGeneratedSite(id, topLeft);
        WorldGen.RangeFrame(
            topLeft.X - 2,
            topLeft.Y - 2,
            topLeft.X + info.Width + 1,
            topLeft.Y + info.Height + 1);
        return true;
    }

    public static void RegisterPlayerPlacedSite(RuinsSiteId id, int tileX, int tileY)
    {
        RuinsSiteInfo info = RuinsBuildingShared.GetInfo(id);
        if (!TryResolvePlacedTopLeft(tileX, tileY, info, out Point topLeft))
        {
            ModContent.GetInstance<Luxcinder>().Logger.Warn(
                $"Failed to register placed ruin {id}: tile=({tileX},{tileY}), type={info.TileType}.");
            return;
        }

        RuinsRestorationWorldSystem.RegisterGeneratedSite(id, topLeft);
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.WorldData);
    }

    public static bool TryFindNearbySite(RuinsSiteId id, Point center, int searchRadius, out Point topLeft)
    {
        topLeft = default;
        RuinsSiteInfo info = RuinsBuildingShared.GetInfo(id);
        int left = System.Math.Max(2, center.X - searchRadius);
        int right = System.Math.Min(Main.maxTilesX - 3, center.X + searchRadius);
        int top = System.Math.Max(2, center.Y - searchRadius);
        int bottom = System.Math.Min(Main.maxTilesY - 3, center.Y + searchRadius);

        float bestDistance = float.MaxValue;
        bool found = false;
        for (int x = left; x <= right; x++)
        {
            for (int y = top; y <= bottom; y++)
            {
                Tile tile = Main.tile[x, y];
                if (tile is { HasTile: true } && tile.TileType == info.TileType &&
                    tile.TileFrameX == 0 && tile.TileFrameY == 0 &&
                    IsCompleteSite(info, new Point(x, y)))
                {
                    float distance = Vector2.DistanceSquared(center.ToVector2(), new Vector2(x, y));
                    if (distance < bestDistance)
                    {
                        bestDistance = distance;
                        topLeft = new Point(x, y);
                        found = true;
                    }
                }
            }
        }

        if (found)
            return true;

        topLeft = default;
        return false;
    }

    private static bool TryResolvePlacedTopLeft(int tileX, int tileY, RuinsSiteInfo info, out Point topLeft)
    {
        topLeft = default;
        if (RuinsBuildingShared.TryGetTopLeft(tileX, tileY, info, out topLeft) &&
            IsCompleteSite(info, topLeft))
            return true;

        TileObjectData data = TileObjectData.GetTileData(info.TileType, 0);
        Point16 origin = data?.Origin ?? new Point16(info.Width / 2, info.Height - 1);
        Point originCandidate = new(tileX - origin.X, tileY - origin.Y);
        if (IsTopLeft(info, originCandidate) && IsCompleteSite(info, originCandidate))
        {
            topLeft = originCandidate;
            return true;
        }

        return TryFindNearbySite(info.Id, new Point(tileX, tileY), System.Math.Max(info.Width, info.Height), out topLeft);
    }

    private static bool IsTopLeft(RuinsSiteInfo info, Point point)
    {
        if (!WorldGen.InWorld(point.X, point.Y, 1))
            return false;

        Tile tile = Main.tile[point.X, point.Y];
        return tile is { HasTile: true } && tile.TileType == info.TileType &&
            tile.TileFrameX == 0 && tile.TileFrameY == 0;
    }

    private static bool IsCompleteSite(RuinsSiteInfo info, Point topLeft)
    {
        if (!WorldGen.InWorld(topLeft.X, topLeft.Y, 1) ||
            !WorldGen.InWorld(topLeft.X + info.Width - 1, topLeft.Y + info.Height - 1, 1))
            return false;

        for (int x = 0; x < info.Width; x++)
        for (int y = 0; y < info.Height; y++)
        {
            Tile tile = Main.tile[topLeft.X + x, topLeft.Y + y];
            if (tile is not { HasTile: true } || tile.TileType != info.TileType)
                return false;
        }

        return true;
    }

    private static bool PlaceDirectly(RuinsSiteInfo info, Point topLeft)
    {
        for (int x = 0; x < info.Width; x++)
        {
            for (int y = 0; y < info.Height; y++)
            {
                Tile tile = Framing.GetTileSafely(topLeft.X + x, topLeft.Y + y);
                if (tile.HasTile)
                    return false;
            }
        }

        for (int x = 0; x < info.Width; x++)
        {
            for (int y = 0; y < info.Height; y++)
            {
                Tile tile = Framing.GetTileSafely(topLeft.X + x, topLeft.Y + y);
                tile.HasTile = true;
                tile.TileType = (ushort)info.TileType;
                tile.TileFrameX = (short)(x * RuinsBuildingShared.FrameStep);
                tile.TileFrameY = (short)(y * RuinsBuildingShared.FrameStep);
                tile.IsHalfBlock = false;
                tile.Slope = SlopeType.Solid;
                tile.LiquidAmount = 0;
            }
        }

        return true;
    }

    private static bool FitsInWorld(Point topLeft, RuinsSiteInfo info)
        => topLeft.X >= 2 && topLeft.Y >= 2 &&
            topLeft.X + info.Width + 2 < Main.maxTilesX &&
            topLeft.Y + info.Height + 2 < Main.maxTilesY;
}
