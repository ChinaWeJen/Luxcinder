using Terraria;
using Terraria.ModLoader;
using Terraria.ID;
using Terraria.ObjectData;
using Terraria.DataStructures;
using Terraria.Enums;
using Microsoft.Xna.Framework;

namespace Luxcinder.Content.Tiles.Building.DimLightStoneTabletA
{
    /// <summary>
    /// 暗光石碑
    /// 一个标准的泰拉瑞亚建筑，类似原版熔炉和工作台
    /// 尺寸：宽15格，高26格
    /// </summary>
    public class DimLightStoneTablet : ModTile
    {
        public override void SetStaticDefaults()
        {
            // 基础属性设置
            Main.tileFrameImportant[Type] = true;  // 需要关注帧
            Main.tileNoAttach[Type] = true;        // 禁止其他块附着
            Main.tileLavaDeath[Type] = false;       // 岩浆会摧毁

            // 复制基础样式（类似原版3x3样式）
            TileObjectData.newTile.CopyFrom(TileObjectData.Style3x3);

            // 设置建筑尺寸：宽15格，高26格
            TileObjectData.newTile.Width = 15;
            TileObjectData.newTile.Height = 26;

            // 设置每行的高度（26行，每行16像素）
            TileObjectData.newTile.CoordinateHeights = new int[26];
            for (int i = 0; i < 26; i++)
            {
                TileObjectData.newTile.CoordinateHeights[i] = 16;
            }

            // 设置每个瓦片的宽度和间距
            TileObjectData.newTile.CoordinateWidth = 16;
            TileObjectData.newTile.CoordinatePadding = 2;

            // 设置原点（锚点）- 建筑中心偏下的位置
            // X=7表示从左边开始的第8格为中心（15格的中间）
            // Y=23表示从顶部开始的第24行为原点（接近底部）
            TileObjectData.newTile.Origin = new Point16(7, 23);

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

            // 在地图上显示为暗灰色，名称为"暗光石碑"
            AddMapEntry(new Color(120, 120, 130), CreateMapEntryName());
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
