#nullable enable
using Microsoft.Xna.Framework;
using Terraria;

namespace Luxcinder.Content.Tiles.Building.DeepLightTowerA;

internal static class DeepLightTowerShared
{
    // ========= 建筑尺寸（格）=========
    public const int Width = 36;
    public const int Height = 27;

    // CoordinateWidth(16) + CoordinatePadding(2)
    public const int FrameStep = 18;

    // 与旧交互提示保持一致：约 300px
    public const float InteractionRangePixels = 300f;

    public static bool TryGetTopLeft(int tileX, int tileY, int expectedTileType, out Point topLeft)
    {
        topLeft = default;

        if (tileX < 0 || tileX >= Main.maxTilesX || tileY < 0 || tileY >= Main.maxTilesY)
            return false;

        Tile tile = Main.tile[tileX, tileY];
        if (tile == null || !tile.HasTile || tile.TileType != expectedTileType)
            return false;

        int frameWidthPixels = Width * FrameStep;
        int frameHeightPixels = Height * FrameStep;

        int localFrameX = tile.TileFrameX % frameWidthPixels;
        if (localFrameX < 0)
            localFrameX += frameWidthPixels;
        int localFrameY = tile.TileFrameY % frameHeightPixels;
        if (localFrameY < 0)
            localFrameY += frameHeightPixels;

        int startX = tileX - (localFrameX / FrameStep);
        int startY = tileY - (localFrameY / FrameStep);

        if (startX < 0 || startX + Width > Main.maxTilesX || startY < 0 || startY + Height > Main.maxTilesY)
            return false;

        Tile tl = Main.tile[startX, startY];
        if (tl == null || !tl.HasTile || tl.TileType != expectedTileType)
            return false;
        if (tl.TileFrameX % frameWidthPixels != 0 || tl.TileFrameY % frameHeightPixels != 0)
            return false;

        topLeft = new Point(startX, startY);
        return true;
    }
}

