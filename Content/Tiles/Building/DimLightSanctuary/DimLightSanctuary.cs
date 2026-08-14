using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.Enums;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ObjectData;

namespace Luxcinder.Content.Tiles.Building.DimLightSanctuary;

/// <summary>
/// 幽光庇护所：大型多格建筑（34×26 tiles），6 帧竖向动画。
/// </summary>
public class DimLightSanctuary : ModTile
{
    private const int TileWidth = 34;
    private const int TileHeight = 26;
    private const int AnimationFrames = 6;

    private const int TileFrameStridePixels = 18; // 16px tile + 2px padding
    private const int AnimationFrameHeightPixels = TileHeight * TileFrameStridePixels; // 468

    // 发光区域：水平“半宽”且居中；垂直为每帧贴图最底部 1~4 格
    private const int LightRegionWidthTiles = TileWidth / 2; // 17
    private const int LightRegionStartX = (TileWidth - LightRegionWidthTiles) / 2; // 8
    private const int LightRegionEndXExclusive = LightRegionStartX + LightRegionWidthTiles; // 25
    private const int LightRegionEndYExclusive = TileHeight; // 26
    private const int LightRegionStartY = TileHeight - 4; // 22

    // 暖黄光（偏“篝火黄”）
    private const float LightColorR = 1.00f;
    private const float LightColorG = 0.86f;
    private const float LightColorB = 0.44f;

    // 夜晚明显；白天也有但很弱，并在黎明/黄昏做渐变
    private const float NightStrength = 0.70f;
    private const float DayStrength = 0.12f;
    private const float DawnDuskFadeTicks = 3600f; // 1 in-game hour

    public override void SetStaticDefaults()
    {
        Main.tileFrameImportant[Type] = true;
        Main.tileNoAttach[Type] = true;
        Main.tileLavaDeath[Type] = true;

        TileObjectData.newTile.CopyFrom(TileObjectData.Style3x3);
        TileObjectData.newTile.Width = TileWidth;
        TileObjectData.newTile.Height = TileHeight;

        TileObjectData.newTile.CoordinateHeights = new int[TileHeight];
        for (int i = 0; i < TileHeight; i++)
            TileObjectData.newTile.CoordinateHeights[i] = 16;

        TileObjectData.newTile.CoordinateWidth = 16;
        TileObjectData.newTile.CoordinatePadding = 2;

        // 以贴图设计为准的锚点（原文件：Point16(17, 23)）
        TileObjectData.newTile.Origin = new Point16(17, 23);

        TileObjectData.newTile.AnchorBottom = new AnchorData(
            AnchorType.SolidTile | AnchorType.SolidWithTop | AnchorType.SolidSide,
            TileObjectData.newTile.Width,
            0);

        Main.tileSolid[Type] = false;
        Main.tileSolidTop[Type] = false;
        Main.tileBlockLight[Type] = false;
        Main.tileLighted[Type] = true;

        // 阻止移除其下方方块（避免建筑“骑空”导致错位）
        TileID.Sets.PreventsTileRemovalIfOnTopOfIt[Type] = true;

        TileObjectData.addTile(Type);

        // 竖帧动画：每帧高度 468 像素（贴图总高 = 468 * 6）
        AnimationFrameHeight = 468;

        AddMapEntry(new Color(100, 100, 150), CreateMapEntryName());
    }

    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        Tile tile = Main.tile[i, j];
        if (tile == null || !tile.HasTile || tile.TileType != Type)
            return;

        if (!TryGetLocalTileCoords(tile, out int localX, out int localY))
            return;

        if (localX < LightRegionStartX || localX >= LightRegionEndXExclusive)
            return;
        if (localY < LightRegionStartY || localY >= LightRegionEndYExclusive)
            return;

        float ambient = GetAmbientStrength();

        float pulse = (float)System.Math.Sin(Main.GlobalTimeWrappedHourly * 3.0 + (localX * 0.35) + (localY * 0.55)) * 0.08f + 0.92f;

        float xCenter = (LightRegionStartX + LightRegionEndXExclusive - 1) * 0.5f;
        float xHalf = (LightRegionWidthTiles - 1) * 0.5f;
        float xDist01 = xHalf <= 0.001f ? 0f : (float)(System.Math.Abs(localX - xCenter) / xHalf);
        float xWeight = MathHelper.Lerp(1.0f, 0.70f, MathHelper.Clamp(xDist01, 0f, 1f));

        float y01 = (localY - LightRegionStartY) / 3f; // 0..1 (4 rows)
        float yWeight = MathHelper.Lerp(0.75f, 1.00f, MathHelper.Clamp(y01, 0f, 1f));

        float strength = ambient * pulse * xWeight * yWeight;
        r = LightColorR * strength;
        g = LightColorG * strength;
        b = LightColorB * strength;
    }

    public override void AnimateTile(ref int frame, ref int frameCounter)
    {
        if (++frameCounter >= 8)
        {
            frameCounter = 0;
            frame = (frame + 1) % AnimationFrames;
        }
    }

    public override void NumDust(int i, int j, bool fail, ref int num)
    {
        num = fail ? 1 : 3;
    }

    public override bool CanPlace(int i, int j)
    {
        return !LuxcinderWorld.dimLightSanctuaryPlaced;
    }

    public override void PlaceInWorld(int i, int j, Item item)
    {
        // 任务2条件：世界中放置“幽光庇护所”
        LuxcinderWorld.dimLightSanctuaryPlaced = true;
        LuxcinderWorld.NotifyDimLightSanctuaryPlacedAt(i, j);

        // 多人：推送世界数据，确保客户端 UI 立即看到最新 Flag（放置频率极低，允许重一点）
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.WorldData);
    }

    public override void KillMultiTile(int i, int j, int frameX, int frameY)
    {
        // 若仍存在其它庇护所，则不要把 flag 清掉
        LuxcinderWorld.dimLightSanctuaryPlaced = ScanWorldForSelf();
        LuxcinderWorld.RebuildDimLightSanctuaryAnchor();

        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.WorldData);
    }

    private static bool ScanWorldForSelf()
    {
        int type = ModContent.TileType<DimLightSanctuary>();
        if (type <= 0)
            return false;

        for (int x = 0; x < Main.maxTilesX; x++)
        {
            for (int y = 0; y < Main.maxTilesY; y++)
            {
                Tile t = Main.tile[x, y];
                if (t != null && t.HasTile && t.TileType == type)
                    return true;
            }
        }

        return false;
    }

    private static bool TryGetLocalTileCoords(Tile tile, out int localX, out int localY)
    {
        localX = tile.TileFrameX / TileFrameStridePixels;

        int frameY = tile.TileFrameY;
        if (AnimationFrameHeightPixels > 0)
            frameY %= AnimationFrameHeightPixels;

        localY = frameY / TileFrameStridePixels;

        if (localX < 0 || localX >= TileWidth || localY < 0 || localY >= TileHeight)
            return false;

        return true;
    }

    private static float GetAmbientStrength()
    {
        if (!Main.dayTime)
            return NightStrength;

        float t = (float)Main.time; // 0..54000
        const float DayLength = 54000f;

        if (t < DawnDuskFadeTicks)
            return MathHelper.Lerp(NightStrength, DayStrength, t / DawnDuskFadeTicks);

        if (t > DayLength - DawnDuskFadeTicks)
            return MathHelper.Lerp(DayStrength, NightStrength, (t - (DayLength - DawnDuskFadeTicks)) / DawnDuskFadeTicks);

        return DayStrength;
    }
}
