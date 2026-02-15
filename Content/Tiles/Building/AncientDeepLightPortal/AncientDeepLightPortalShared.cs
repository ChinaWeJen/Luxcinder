#nullable enable
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Content.Tiles.Building.AncientDeepLightPortal;

internal static class AncientDeepLightPortalShared
{
    // ========= 建筑尺寸（格）=========
    // 这两个值必须与贴图/TileObjectData 的多格结构一致，否则 TryGetTopLeft 与放置/清空会错位。
    public const int Width = 48;
    public const int Height = 25;

    // ========= 多格建筑原点（格坐标）=========
    // Origin 通常用于 WorldGen.PlaceObject 的锚点。这里采用“底部居中”，更符合摆放与交互直觉。
    public const int OriginX = Width / 2;      // Bottom-center origin
    public const int OriginY = Height - 1;     // Bottom row

    // CoordinateWidth(16) + CoordinatePadding(2)
    public const int FrameStep = 18;

    // ========= 交互距离（像素）=========
    // 240px ≈ 15 格左右（1 格 = 16px）。调大更容易点到，但也更容易误触/隔空交互。
    public const float InteractionRangePixels = 240f;

    // ========= 修复材料（可调）=========
    // 建议：只在这里改数值，避免 UI 提示、修复逻辑、文案三处不一致。
    public const int RequiredStone = 50;
    public const int RequiredWood = 30;

    public static bool TryGetTopLeft(int tileX, int tileY, int expectedTileType, out Point topLeft)
    {
        topLeft = default;

        if (tileX < 0 || tileX >= Main.maxTilesX || tileY < 0 || tileY >= Main.maxTilesY)
            return false;

        Tile tile = Main.tile[tileX, tileY];
        if (tile == null || !tile.HasTile || tile.TileType != expectedTileType)
            return false;

        int startX = tileX - (tile.TileFrameX / FrameStep);
        int startY = tileY - (tile.TileFrameY / FrameStep);

        if (startX < 0 || startX + Width > Main.maxTilesX || startY < 0 || startY + Height > Main.maxTilesY)
            return false;

        Tile tl = Main.tile[startX, startY];
        if (tl == null || !tl.HasTile || tl.TileType != expectedTileType)
            return false;
        if (tl.TileFrameX != 0 || tl.TileFrameY != 0)
            return false;

        topLeft = new Point(startX, startY);
        return true;
    }

    public static Vector2 GetWorldCenterFromTopLeft(Point topLeft)
    {
        return new Vector2(
            (topLeft.X + Width * 0.5f) * 16f,
            (topLeft.Y + Height * 0.5f) * 16f
        );
    }

    public static int BrokenTileType => ModContent.TileType<AncientDeepLightPortal_Broken>();
    public static int RepairedTileType => ModContent.TileType<AncientDeepLightPortal>();
}
