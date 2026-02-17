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

        // 阻止移除其下方方块（避免建筑“骑空”导致错位）
        TileID.Sets.PreventsTileRemovalIfOnTopOfIt[Type] = true;

        TileObjectData.addTile(Type);

        // 竖帧动画：每帧高度 468 像素（贴图总高 = 468 * 6）
        AnimationFrameHeight = 468;

        AddMapEntry(new Color(100, 100, 150), CreateMapEntryName());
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

    public override void PlaceInWorld(int i, int j, Item item)
    {
        // 任务2条件：世界中放置“幽光庇护所”
        LuxcinderWorld.dimLightSanctuaryPlaced = true;

        // 多人：推送世界数据，确保客户端 UI 立即看到最新 Flag（放置频率极低，允许重一点）
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.WorldData);
    }

    public override void KillMultiTile(int i, int j, int frameX, int frameY)
    {
        // 若仍存在其它庇护所，则不要把 flag 清掉
        LuxcinderWorld.dimLightSanctuaryPlaced = ScanWorldForSelf();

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
}

