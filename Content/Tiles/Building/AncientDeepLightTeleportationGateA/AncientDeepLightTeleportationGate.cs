using Terraria;
using Terraria.ModLoader;
using Terraria.ID;
using Terraria.ObjectData;
using Terraria.DataStructures;
using Terraria.Enums;
using Microsoft.Xna.Framework;

namespace Luxcinder.Content.Tiles.Building.AncientDeepLightTeleportationGateA
{
    /// <summary>
    /// 古代暗光传送门
    /// 一个大型建筑，尺寸：宽48格，高25格
    /// 像素尺寸：宽864，高450
    /// </summary>
    public class AncientDeepLightTeleportationGate : ModTile
    {
        // 定义建筑尺寸
        private const int TileWidth = 48;
        private const int TileHeight = 25;

        public override void SetStaticDefaults()
        {
            // 基础属性设置
            Main.tileFrameImportant[Type] = true;  // 需要关注帧
            Main.tileNoAttach[Type] = true;        // 禁止其他块附着
            Main.tileLavaDeath[Type] = true;       // 岩浆会摧毁

            // 复制基础样式（类似原版3x3样式）
            TileObjectData.newTile.CopyFrom(TileObjectData.Style3x3);

            // 设置建筑尺寸：宽48格，高25格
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

            // 设置原点（锚点）- 建筑中心偏下的位置
            // X=24表示从左边开始的第25格为中心（48格的中间）
            // Y=22表示从顶部开始的第23行为原点（接近底部）
            TileObjectData.newTile.Origin = new Point16(24, 22);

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
    }
}
