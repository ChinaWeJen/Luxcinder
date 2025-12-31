using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ObjectData;

namespace Luxcinder.Content.Tiles.Building
{
    /// <summary>
    /// 传送门遗迹 - 20x11 格的装饰性建筑砖块
    /// </summary>
    public class AshPortalRuins : ModTile
    {
        // 砖块尺寸常量
        private const int TileWidth = 20;
        private const int TileHeight = 11;
        private const int TileSize = 16; // 每格像素大小

        public override void SetStaticDefaults()
        {
            // 基础砖块属性
            Main.tileFrameImportant[Type] = true;
            Main.tileNoAttach[Type] = true;
            Main.tileLavaDeath[Type] = false; // 遗迹不会被岩浆摧毁
            Main.tileMergeDirt[Type] = true;  // 与土地纹理连接

            // 与各种自然物块纹理连接
            Main.tileMerge[Type][TileID.Stone] = true;
            Main.tileMerge[TileID.Stone][Type] = true;
            Main.tileMerge[Type][TileID.Grass] = true;
            Main.tileMerge[TileID.Grass][Type] = true;
            Main.tileMerge[Type][TileID.Dirt] = true;
            Main.tileMerge[TileID.Dirt][Type] = true;
            Main.tileMerge[Type][TileID.ClayBlock] = true;
            Main.tileMerge[TileID.ClayBlock][Type] = true;
            Main.tileMerge[Type][TileID.Sand] = true;
            Main.tileMerge[TileID.Sand][Type] = true;
            Main.tileMerge[Type][TileID.Mud] = true;
            Main.tileMerge[TileID.Mud][Type] = true;

            // 设置建筑尺寸 (20x11 tiles)
            TileObjectData.newTile.Width = TileWidth;
            TileObjectData.newTile.Height = TileHeight;
            TileObjectData.newTile.CoordinateHeights = new int[TileHeight];
            for (int i = 0; i < TileHeight; i++)
            {
                TileObjectData.newTile.CoordinateHeights[i] = TileSize;
            }

            TileObjectData.newTile.UsesCustomCanPlace = true;
            TileObjectData.newTile.CoordinateWidth = TileSize;
            TileObjectData.newTile.CoordinatePadding = 2;
            // 原点设置在底部中心
            TileObjectData.newTile.Origin = new Terraria.DataStructures.Point16(TileWidth / 2, TileHeight - 1);

            // 允许玩家穿过建筑
            Main.tileSolid[Type] = false;
            Main.tileSolidTop[Type] = false;
            Main.tileBlockLight[Type] = false;

            // 阻止破坏此砖块下方的物块
            TileID.Sets.PreventsTileRemovalIfOnTopOfIt[Type] = true;

            // 放置时会压没植物（草、花等）
            TileID.Sets.BreakableWhenPlacing[TileID.Plants] = true;
            TileID.Sets.BreakableWhenPlacing[TileID.Plants2] = true;

            TileObjectData.addTile(Type);

            // 地图显示设置 - 石灰色
            AddMapEntry(new Color(128, 128, 140), CreateMapEntryName());
        }

        public override void NumDust(int i, int j, bool fail, ref int num)
        {
            num = fail ? 1 : 3;
        }

        /// <summary>
        /// 阻止玩家破坏此砖块
        /// </summary>
        public override bool CanKillTile(int i, int j, ref bool blockDamaged)
        {
            return false;
        }

        public override void KillMultiTile(int i, int j, int frameX, int frameY)
        {
            // 可在此添加掉落物品逻辑
        }
    }
}
