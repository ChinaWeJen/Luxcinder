using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ObjectData;
using Terraria.Audio;
using Luxcinder.Content.Items.Mission;

namespace Luxcinder.Content.Tiles.Building
{
    /// <summary>
    /// 传送门遗迹 - 20x11 格的装饰性建筑砖块
    /// </summary>
    public class AshPortalRuins : ModTile
    {
        // 砖块尺寸常量
        private const int TileWidth = 22;
        private const int TileHeight = 12;
        private const int TileSize = 16; // 每格像素大小

        public override void SetStaticDefaults()
        {
            // 基础砖块属性
            Main.tileFrameImportant[Type] = true;
            Main.tileNoAttach[Type] = true;
            Main.tileLavaDeath[Type] = false; // 遗迹不会被岩浆摧毁
            Main.tileMergeDirt[Type] = true;  // 与土地纹理连接

            // 与各种自然物块纹理连接
            Main.tileMerge[Type][TileID.StoneSlab] = true;
            Main.tileMerge[TileID.StoneSlab][Type] = true;

            // 设置建筑尺寸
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

            // 设置底部锚点，要求建筑下方必须有实心方块支撑（不允许浮空建造）
            TileObjectData.newTile.AnchorBottom = new Terraria.Enums.AnchorData(
                Terraria.Enums.AnchorType.SolidTile | Terraria.Enums.AnchorType.SolidWithTop,
                TileObjectData.newTile.Width, // 整个宽度都需要支撑
                0);

            // 允许玩家穿过建筑
            Main.tileSolid[Type] = false;
            Main.tileSolidTop[Type] = false;
            Main.tileBlockLight[Type] = false;

            // 阻止破坏此砖块下方的物块
            TileID.Sets.PreventsTileRemovalIfOnTopOfIt[Type] = true;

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



        public override bool RightClick(int i, int j)
        {
            Player player = Main.LocalPlayer;

            // 搜索遗迹左上角
            int ruinsTileType = ModContent.TileType<AshPortalRuins>();
            int startX = i;
            int startY = j;

            while (startX > 0 && Main.tile[startX - 1, j].HasTile && Main.tile[startX - 1, j].TileType == ruinsTileType)
                startX--;
            while (startY > 0 && Main.tile[startX, startY - 1].HasTile && Main.tile[startX, startY - 1].TileType == ruinsTileType)
                startY--;

            // 现在改为需要消耗材料：50 石块 + 30 木材
            const int requiredStone = 50;
            const int requiredWood = 30;
            int haveStone = player.CountItem(ItemID.StoneBlock);
            int haveWood = player.CountItem(ItemID.Wood);

            if (haveStone < requiredStone || haveWood < requiredWood)
            {
                return true;
            }

            // 消耗石块
            int need = requiredStone;
            for (int idx = 0; idx < player.inventory.Length && need > 0; idx++)
            {
                var it = player.inventory[idx];
                if (it != null && it.type == ItemID.StoneBlock && it.stack > 0)
                {
                    int take = System.Math.Min(it.stack, need);
                    player.inventory[idx].stack -= take;
                    need -= take;
                    if (player.inventory[idx].stack <= 0)
                        player.inventory[idx].TurnToAir();
                }
            }

            // 消耗木材
            need = requiredWood;
            for (int idx = 0; idx < player.inventory.Length && need > 0; idx++)
            {
                var it = player.inventory[idx];
                if (it != null && it.type == ItemID.Wood && it.stack > 0)
                {
                    int take = System.Math.Min(it.stack, need);
                    player.inventory[idx].stack -= take;
                    need -= take;
                    if (player.inventory[idx].stack <= 0)
                        player.inventory[idx].TurnToAir();
                }
            }

            // 移除旧的遗迹区域（不产生掉落物）
            for (int x = startX; x < startX + TileWidth; x++)
            {
                for (int y = startY; y < startY + TileHeight; y++)
                {
                    if (x >= 0 && x < Main.maxTilesX && y >= 0 && y < Main.maxTilesY)
                    {
                        // 直接清除砖块而不产生掉落物
                        Main.tile[x, y].ClearTile();
                    }
                }
            }

            // 放置新的传送门（中心 Origin = (11,11)）
            int portalType = ModContent.TileType<AshPortalInactive>();
            int placeX = startX + 11;
            int placeY = startY + 11;

            bool placed = TileObject.CanPlace(placeX, placeY, portalType, 0, 0, out TileObject objectData, false);
            if (placed)
            {
                TileObject.Place(objectData);
            }
            else
            {
                WorldGen.PlaceTile(placeX, placeY, portalType, true, true);
            }



            // 声音和世界标志
            SoundEngine.PlaySound(new SoundStyle("Luxcinder/Assets/Sounds/Build"), player.Center);
            LuxcinderWorld.portalRepaired = true;

            // 同步网络
            if (Main.netMode != NetmodeID.SinglePlayer)
            {
                NetMessage.SendTileSquare(-1, startX, startY, TileWidth + 2, TileHeight + 2);
            }

            // 不再显示文本提示，UI 由光标提示处理
            return true;
        }
    }
}
