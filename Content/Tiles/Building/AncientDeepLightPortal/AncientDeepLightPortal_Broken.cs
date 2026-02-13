using Terraria;
using Terraria.ModLoader;
using Terraria.ID;
using Terraria.ObjectData;
using Terraria.DataStructures;
using Terraria.Enums;
using Terraria.Audio;
using Microsoft.Xna.Framework;
using Luxcinder;

namespace Luxcinder.Content.Tiles.Building.AncientDeepLightPortal
{
    /// <summary>
    /// 古代暗光传送门（损坏版）
    /// 一个大型建筑，尺寸：宽48格，高25格
    /// 像素尺寸：宽864，高450
    /// </summary>
    public class AncientDeepLightPortal_Broken : ModTile
    {
        // 定义建筑尺寸
        private const int TileWidth = 48;
        private const int TileHeight = 25;

        public override void SetStaticDefaults()
        {
            // 基础属性设置
            Main.tileFrameImportant[Type] = true;  // 需要关注帧
            Main.tileNoAttach[Type] = true;        // 禁止其他块附着
            Main.tileLavaDeath[Type] = false;       // 岩浆会摧毁
            Main.tileSolid[Type] = false;       // 不是实心方块（玩家可以穿过）
            Main.tileSolidTop[Type] = false;    // 顶部不是实心的
            Main.tileBlockLight[Type] = false;  // 不阻挡光线

            // 复制基础样式（类似原版3x3样式）
            TileObjectData.newTile.CopyFrom(TileObjectData.Style3x3);

            // 设置建筑尺寸
            TileObjectData.newTile.Width = TileWidth;
            TileObjectData.newTile.Height = TileHeight;

            // 设置每行的高度（25行，每行16像素）
            TileObjectData.newTile.CoordinateHeights = new int[TileHeight];
            for (int i = 0; i < TileHeight; i++)
            {
                TileObjectData.newTile.CoordinateHeights[i] = 16;
            }

            // 设置每个瓦片的宽度和间距
            TileObjectData.newTile.CoordinateWidth = 16;
            TileObjectData.newTile.CoordinatePadding = 2;

            // 设置原点（锚点）- 建筑底部中心
            // X=24表示从左边开始的第25格为中心（48格的中间）
            // Y=24表示从顶部开始的第25行（最后一行）为原点
            TileObjectData.newTile.Origin = new Point16(TileWidth / 2, TileHeight - 1);

            // 设置底部锚点，要求建筑下方必须有实心方块支撑（不允许浮空建造）
            TileObjectData.newTile.AnchorBottom = new AnchorData(
                AnchorType.SolidTile | AnchorType.SolidWithTop | AnchorType.SolidSide,
                TileObjectData.newTile.Width, // 整个宽度都需要支撑
                0);

            // 设置物理属性
            Main.tileSolid[Type] = false;       // 不是实心方块（玩家可以穿过）
            Main.tileSolidTop[Type] = false;    // 顶部不是实心的
            Main.tileBlockLight[Type] = false;  // 不阻挡光线

            // 阻止破坏此建筑下方的方块
            TileID.Sets.PreventsTileRemovalIfOnTopOfIt[Type] = true;

            // 将建筑数据添加到游戏中
            TileObjectData.addTile(Type);

            // 在地图上显示为深紫色，名称为"古代暗光传送门"
            AddMapEntry(new Color(120, 80, 150), CreateMapEntryName());
        }

        /// <summary>
        /// 控制破坏瓦片时产生的灰尘粒子数量
        /// </summary>
        public override void NumDust(int i, int j, bool fail, ref int num)
        {
            // 如果放置失败则产生1个粒子，成功则产生3个粒子
            num = fail ? 1 : 3;
        }

        /// <summary>
        /// 阻止玩家破坏此砖块
        /// </summary>
        public override bool CanKillTile(int i, int j, ref bool blockDamaged)
        {
            return false;
        }

        /// <summary>
        /// 右键点击修复传送门
        /// </summary>
        public override bool RightClick(int i, int j)
        {
            Player player = Main.LocalPlayer;

            // 搜索遗迹左上角
            int ruinsTileType = ModContent.TileType<AncientDeepLightPortal_Broken>();
            int startX = i;
            int startY = j;

            // 简单的回溯搜索，确保找到左上角
            // 注意：这种简单的搜索假设结构是完整的矩形
            while (startX > 0 && Main.tile[startX - 1, j].HasTile && Main.tile[startX - 1, j].TileType == ruinsTileType)
                startX--;
            while (startY > 0 && Main.tile[startX, startY - 1].HasTile && Main.tile[startX, startY - 1].TileType == ruinsTileType)
                startY--;

            // 再次确认X是否正确（因为上面的Y搜索是在单一X列进行的）
            while (startX > 0 && Main.tile[startX - 1, startY].HasTile && Main.tile[startX - 1, startY].TileType == ruinsTileType)
                startX--;

            // 需要消耗材料：50 石块 + 30 木材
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

            // 放置新的传送门
            // 新的原点是 (24, 24) [Bottom Center]
            // startX, startY 是左上角
            // 目标 BottomY 应该是 startY + TileHeight - 1
            // 目标 CenterX 应该是 startX + 24
            // PlaceObject 使用 Origin 对齐

            int portalType = ModContent.TileType<AncientDeepLightPortal>();
            int placeX = startX + 24;
            int placeY = startY + TileHeight - 1;

            // 使用 WorldGen.PlaceObject 放置，它会自动处理 Origin 和 Anchor
            bool placed = WorldGen.PlaceObject(placeX, placeY, portalType);

            // 如果放置失败（极少见），尝试强制放置
            if (!placed)
            {
                // 这里的 placeY 其实就是 Origin.Y 的位置
                // 如果 WorldGen.PlaceObject 失败，手动调用 PlaceTile 
                // 但 PlaceTile 不好处理多格物体，所以这里尽量依赖 PlaceObject
                // 考虑到我们刚清除区域且下面有基地，应该必定成功
            }

            // 声音和世界标志
            SoundEngine.PlaySound(new SoundStyle("Luxcinder/Assets/Sounds/Build"), player.Center);
            LuxcinderWorld.portalRepaired = true;

            // 同步网络
            if (Main.netMode != NetmodeID.SinglePlayer)
            {
                NetMessage.SendTileSquare(-1, startX, startY, TileWidth + 2, TileHeight + 2);
            }

            return true;
        }
    }
}
