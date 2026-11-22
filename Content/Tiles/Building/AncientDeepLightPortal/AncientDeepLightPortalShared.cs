#nullable enable
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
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

    public const int InteriorOffsetX = 438;
    public const int InteriorOffsetY = 55;
    public const int InteriorWidth = 198;
    public const int InteriorHeight = 282;

    public const string SpaceMaskTexturePath =
        "Luxcinder/Content/Tiles/Building/AncientDeepLightPortal/SpaceBasicGreenScreen";

    public const string SpaceTexturePath =
        "Luxcinder/Content/Tiles/Building/AncientDeepLightPortal/SpaceRift";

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

        // 注意：TileFrameX/Y 可能包含“样式/动画”的整体偏移（例如多套贴图、竖向帧动画）。
        // 之前直接 /FrameStep 会把偏移也算进去，导致 startX/startY 错位，从而让鼠标 hover 判定失效（图标不显示）。
        //
        // 这里用 “对整张多格贴图取模” 的方式得到局部坐标（0..Width-1 / 0..Height-1），
        // 兼容：多样式、多帧动画、多套贴图。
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
        // 左上角的局部 frame 必须为 (0,0)，但允许存在样式/动画的整体偏移。
        if (tl.TileFrameX % frameWidthPixels != 0 || tl.TileFrameY % frameHeightPixels != 0)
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

    public static Vector2 GetApertureWorldCenter(Point topLeft)
    {
        return new Vector2(
            topLeft.X * 16f + InteriorOffsetX + InteriorWidth * 0.5f,
            topLeft.Y * 16f + InteriorOffsetY + InteriorHeight * 0.5f);
    }

    public static float DistanceToBounds(Point topLeft, Vector2 worldPos)
    {
        float left = topLeft.X * 16f;
        float top = topLeft.Y * 16f;
        float right = left + Width * 16f;
        float bottom = top + Height * 16f;

        float closestX = MathHelper.Clamp(worldPos.X, left, right);
        float closestY = MathHelper.Clamp(worldPos.Y, top, bottom);
        return Vector2.Distance(worldPos, new Vector2(closestX, closestY));
    }

    public static int BrokenTileType => ModContent.TileType<AncientDeepLightPortal_Broken>();
    public static int RepairedTileType => ModContent.TileType<AncientDeepLightPortal>();

    public static void DrawStructure(
        int topLeftI,
        int topLeftJ,
        int tileType,
        Texture2D tileTexture,
        SpriteBatch spriteBatch,
        Vector2 tileDrawOffset,
        int frameOffsetX,
        int frameOffsetY,
        Color? drawColor = null)
    {
        int w = Width;
        int h = Height;
        for (int dx = 0; dx < w; dx++)
        {
            int x = topLeftI + dx;
            if (x < 0 || x >= Main.maxTilesX)
                continue;

            for (int dy = 0; dy < h; dy++)
            {
                int y = topLeftJ + dy;
                if (y < 0 || y >= Main.maxTilesY)
                    continue;

                Tile t = Main.tile[x, y];
                if (t == null || !t.HasTile || t.TileType != tileType)
                    continue;

                Vector2 drawPos = new Vector2(x * 16f, y * 16f)
                    - Main.screenPosition
                    + tileDrawOffset;
                int localFrameX = dx * FrameStep;
                int localFrameY = dy * FrameStep;
                Rectangle sourceRect = new Rectangle(localFrameX + frameOffsetX, localFrameY + frameOffsetY, 16, 16);
                Color color = drawColor ?? Lighting.GetColor(x, y);
                spriteBatch.Draw(tileTexture, drawPos, sourceRect, color);
            }
        }
    }
}
