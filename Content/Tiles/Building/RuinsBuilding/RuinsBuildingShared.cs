#nullable enable
using Luxcinder.Content.Items.Mission.One;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Content.Tiles.Building.RuinsBuilding;

public enum RuinsSiteId : byte
{
    AncientRomanGate,
    FateEntrustedStatue,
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
        => new(topLeft.X * 16, topLeft.Y * 16, info.Width * 16, info.Height * 16);

    public static Vector2 GetRewardWorldPosition(Point topLeft, RuinsSiteInfo info)
        => new Vector2(topLeft.X + info.RewardOffsetTiles.X, topLeft.Y + info.RewardOffsetTiles.Y) * 16f;

    private static int PositiveModulo(int value, int divisor)
    {
        int result = value % divisor;
        return result < 0 ? result + divisor : result;
    }
}
