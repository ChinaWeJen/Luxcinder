using Terraria;
using Terraria.ModLoader;
using Terraria.ID;
using Terraria.ObjectData;
using Terraria.DataStructures;
using Terraria.Enums;
using Terraria.Audio;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Luxcinder.Content.Tiles.Building.AncientDeepLightTeleportationGateA
{
    /// <summary>
    /// 古代暗光传送门（非激活状态）
    /// 这是传送门的初始阶段，表现为灰色的石质结构
    /// </summary>
    public class AncientDeepLightTeleportationGate : ModTile
    {
        // 定义建筑尺寸
        private const int TileWidth = 48;
        private const int TileHeight = 25;

        public override void SetStaticDefaults()
        {
            // 告诉游戏这个瓦片需要关注框架，用于动画
            Main.tileFrameImportant[Type] = true;

            // 禁止其他瓦片附着在这个传送门上
            Main.tileNoAttach[Type] = true;

            // 传送门会被岩浆摧毁
            Main.tileLavaDeath[Type] = true;

            // 设置建筑尺寸
            TileObjectData.newTile.Width = TileWidth;
            TileObjectData.newTile.Height = TileHeight;

            // 设置每行的高度为16像素（标准瓦片高度）
            TileObjectData.newTile.CoordinateHeights = new int[TileHeight];
            for (int i = 0; i < TileHeight; i++)
            {
                TileObjectData.newTile.CoordinateHeights[i] = 16;
            }

            // 启用自定义放置逻辑，允许精确控制传送门的位置
            TileObjectData.newTile.UsesCustomCanPlace = true;

            // 设置每个瓦片的宽度和间距
            TileObjectData.newTile.CoordinateWidth = 16;
            TileObjectData.newTile.CoordinatePadding = 2;

            // 设置建筑的原点（锚点）为(24,22)，即建筑中心偏下位置
            TileObjectData.newTile.Origin = new Point16(24, 22);

            // 设置底部锚点，要求建筑下方必须有实心方块支撑（不允许浮空建造）
            TileObjectData.newTile.AnchorBottom = new AnchorData(
                AnchorType.SolidTile | AnchorType.SolidWithTop | AnchorType.SolidSide,
                TileObjectData.newTile.Width, // 整个宽度都需要支撑
                0);

            // 设置物理属性
            Main.tileFrameImportant[Type] = true;  // 需要关注帧
            Main.tileNoAttach[Type] = true;        // 禁止其他块附着
            Main.tileLavaDeath[Type] = false;       // 岩浆会摧毁
            Main.tileSolid[Type] = false;       // 不是实心方块（玩家可以穿过）
            Main.tileSolidTop[Type] = false;    // 顶部不是实心的
            Main.tileBlockLight[Type] = false;  // 不阻挡光线

            // 阻止破坏此建筑下方的方块
            TileID.Sets.PreventsTileRemovalIfOnTopOfIt[Type] = true;

            // 将建筑数据添加到游戏中
            TileObjectData.addTile(Type);

            // 在地图上显示为灰色，名称为传送门的本地化名称
            AddMapEntry(new Microsoft.Xna.Framework.Color(150, 150, 150), CreateMapEntryName());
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

    /// <summary>
    /// 古代暗光传送门（激活状态）
    /// 继承自非激活状态，但添加了视觉效果和光效
    /// </summary
}
