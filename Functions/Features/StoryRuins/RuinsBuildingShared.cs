#nullable enable
using Terraria.ObjectData;
using Terraria.ID;
using Terraria.DataStructures;
using Luxcinder.Content.Items.Mission.One;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Content.Tiles.Building.StoryRuins;

public enum RuinsSiteId : byte
{
    AncientRomanGate,
    FateEntrustedStatue,
    SpeechlessSeaRuins,
}

public readonly record struct RuinsSiteInfo(
    RuinsSiteId Id,
    int TileType,
    int Width,
    int Height,
    int RewardItemType,
    Vector2 RewardOffsetTiles);

public static class RuinsBuildingShared
{
    public static readonly RuinsSiteId[] RestorationSites = { RuinsSiteId.AncientRomanGate, RuinsSiteId.FateEntrustedStatue, RuinsSiteId.SpeechlessSeaRuins };

    public const int FrameStep = 18;
    public const float InteractionRangePixels = 240f;

    public static RuinsSiteInfo GetInfo(RuinsSiteId id) => id switch
    {
        RuinsSiteId.AncientRomanGate => new RuinsSiteInfo(
            id,
            ModContent.TileType<AncientRomanGate>(),
            AncientRomanGate.TileWidth,
            AncientRomanGate.TileHeight,
            ModContent.ItemType<EndlessFairytale>(),
            new Vector2(9.5f, 5.4f)),
        RuinsSiteId.FateEntrustedStatue => new RuinsSiteInfo(
            id,
            ModContent.TileType<FateEntrustedStatue>(),
            FateEntrustedStatue.TileWidth,
            FateEntrustedStatue.TileHeight,
            ModContent.ItemType<ReversedPrayer>(),
            new Vector2(14.1f, 2.7f)),
        RuinsSiteId.SpeechlessSeaRuins => new RuinsSiteInfo(
            id, ModContent.TileType<SpeechlessSeaRuins>(),
            SpeechlessSeaRuins.TileWidth, SpeechlessSeaRuins.TileHeight, ModContent.ItemType<StrandedLogbook>(), Vector2.Zero),
        _ => throw new System.ArgumentOutOfRangeException(nameof(id)),
    };

    public static bool TryGetSiteId(int tileType, out RuinsSiteId id)
    {
        if (tileType == ModContent.TileType<AncientRomanGate>())
        {
            id = RuinsSiteId.AncientRomanGate;
            return true;
        }

        if (tileType == ModContent.TileType<FateEntrustedStatue>())
        {
            id = RuinsSiteId.FateEntrustedStatue;
            return true;
        }

        if (tileType == ModContent.TileType<SpeechlessSeaRuins>())
        {
            id = RuinsSiteId.SpeechlessSeaRuins;
            return true;
        }

        id = default;
        return false;
    }

    public static bool TryGetTopLeft(int tileX, int tileY, RuinsSiteInfo info, out Point topLeft)
    {
        topLeft = default;
        if (!WorldGen.InWorld(tileX, tileY, 1))
            return false;

        Tile tile = Main.tile[tileX, tileY];
        if (tile is not { HasTile: true } || tile.TileType != info.TileType)
            return false;

        int frameWidth = info.Width * FrameStep;
        int frameHeight = info.Height * FrameStep;
        int localFrameX = PositiveModulo(tile.TileFrameX, frameWidth);
        int localFrameY = PositiveModulo(tile.TileFrameY, frameHeight);
        topLeft = new Point(tileX - localFrameX / FrameStep, tileY - localFrameY / FrameStep);
        return topLeft.X >= 0 && topLeft.Y >= 0 &&
            topLeft.X + info.Width <= Main.maxTilesX &&
            topLeft.Y + info.Height <= Main.maxTilesY;
    }

    public static Rectangle GetWorldBounds(Point topLeft, RuinsSiteInfo info)
        => RuinsCoordinates.WorldBounds(topLeft, info.Width, info.Height);

    public static Vector2 GetGroundImpactPosition(Point topLeft, RuinsSiteInfo info)
        => RuinsCoordinates.GroundCenter(topLeft, info.Width, info.Height);

    public static Vector2 GetRewardLandingPosition(Point topLeft, RuinsSiteInfo info)
        => GetGroundImpactPosition(topLeft, info) - new Vector2(0, 16);

    public static Vector2 GetRewardWorldPosition(Point topLeft, RuinsSiteInfo info)
        => new Vector2(topLeft.X + info.RewardOffsetTiles.X, topLeft.Y + info.RewardOffsetTiles.Y) * 16f;

    private static int PositiveModulo(int value, int divisor)
    {
        int result = value % divisor;
        return result < 0 ? result + divisor : result;
    }
}

public static class RuinsBuildingPlacement
{
    public static bool TryPlacePreparedSite(RuinsSiteId id, Point topLeft) => TryPlacePreparedSite(id, topLeft, register: true);

    internal static bool TryPlacePreparedSite(RuinsSiteId id, Point topLeft, bool register)
    {
        RuinsSiteInfo info = RuinsBuildingShared.GetInfo(id);
        if (!FitsInWorld(topLeft, info))
            return false;

        Point origin = RuinsCoordinates.PlacementOrigin(info.Width, info.Height);
        int originX = topLeft.X + origin.X;
        int originY = topLeft.Y + origin.Y;
        if (!WorldGen.PlaceObject(originX, originY, info.TileType) && !PlaceDirectly(info, topLeft))
            return false;

        if (!IsCompleteSite(info, topLeft))
            return false;
        global::Luxcinder.Content.World.BuildingStudioIntegrations.Apply(id.ToString(), new(topLeft.X - 3, topLeft.Y - 3, info.Width + 6, info.Height + 6));

        if (register)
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

    internal static bool IsCompleteSite(RuinsSiteInfo info, Point topLeft)
    {
        if (!WorldGen.InWorld(topLeft.X, topLeft.Y, 1) ||
            !WorldGen.InWorld(topLeft.X + info.Width - 1, topLeft.Y + info.Height - 1, 1))
            return false;

        for (int x = 0; x < info.Width; x++)
        for (int y = 0; y < info.Height; y++)
        {
            Tile tile = Main.tile[topLeft.X + x, topLeft.Y + y];
            if (tile is not { HasTile: true } || tile.TileType != info.TileType ||
                !RuinsCoordinates.MatchesFrame(tile.TileFrameX, tile.TileFrameY, x, y, info.Width, info.Height))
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
