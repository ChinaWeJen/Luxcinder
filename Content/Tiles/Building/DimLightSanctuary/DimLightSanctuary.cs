using Terraria;
using Terraria.ModLoader;
using Terraria.ID;
using Terraria.ObjectData;
using Terraria.DataStructures;
using Terraria.Enums;
using Microsoft.Xna.Framework;

namespace Luxcinder.Content.Tiles.Building.DimLightSanctuary
{
    /// <summary>
    /// 暗光圣所
    /// 一个大型建筑，带有6帧垂直序列动画
    /// 每帧尺寸：612×468像素
    /// 游戏尺寸：宽34格，高26格
    /// </summary>
    public class DimLightSanctuary : ModTile
    {
        // 定义建筑尺寸
        private const int TileWidth = 34;
        private const int TileHeight = 26;

        // 定义动画帧数
        private const int AnimationFrames = 6;

        public override void SetStaticDefaults()
        {
            // 基础属性设置
            Main.tileFrameImportant[Type] = true;  // 需要关注帧（启用动画）
            Main.tileNoAttach[Type] = true;        // 禁止其他块附着
            Main.tileLavaDeath[Type] = true;       // 岩浆会摧毁

            // 复制基础样式（类似原版3x3样式）
            TileObjectData.newTile.CopyFrom(TileObjectData.Style3x3);

            // 设置建筑尺寸：宽34格，高26格
            TileObjectData.newTile.Width = TileWidth;
            TileObjectData.newTile.Height = TileHeight;

            // 设置每行的高度（26行，每行16像素）
            TileObjectData.newTile.CoordinateHeights = new int[TileHeight];
            for (int i = 0; i < TileHeight; i++)
            {
                TileObjectData.newTile.CoordinateHeights[i] = 16;
            }

            // 设置每个瓦片的宽度和间距
            TileObjectData.newTile.CoordinateWidth = 16;
            TileObjectData.newTile.CoordinatePadding = 2;

            // 设置原点（锚点）- 建筑中心偏下的位置
            // X=17表示从左边开始的第18格为中心（34格的中间）
            // Y=23表示从顶部开始的第24行为原点（接近底部）
            TileObjectData.newTile.Origin = new Point16(17, 23);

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

            // 设置垂直帧动画：每帧高度为468像素
            AnimationFrameHeight = 468;
            // 贴图应为垂直排列的6帧，每帧尺寸为612×468像素，总高度为2808像素（468×6）

            // 在地图上显示为深蓝色，名称为"暗光圣所"
            AddMapEntry(new Color(100, 100, 150), CreateMapEntryName());
        }

        /// <summary>
        /// 控制动画帧的切换
        /// 垂直序列帧，6帧循环
        /// </summary>
        public override void AnimateTile(ref int frame, ref int frameCounter)
        {
            // 每8帧切换一次动画（可以根据需要调整速度）
            if (++frameCounter >= 8)
            {
                frameCounter = 0;
                frame = (frame + 1) % AnimationFrames; // 6帧循环
            }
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
