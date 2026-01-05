using Luxcinder.Content.Items.Placement;
using Terraria;
using Terraria.Audio;
using Terraria.Graphics.Shaders;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ObjectData;
using Terraria.ID;
using Terraria.DataStructures;
using Terraria.Enums;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Luxcinder.Content.Tiles.Building
{
    /// <summary>
    /// 灰烬传送门（非激活状态）
    /// 这是传送门的初始阶段，表现为灰色的石质结构
    /// </summary>
    public class AshPortalInactive : ModTile
    {
        /// <summary>
        /// 设置瓦片的基础属性
        /// 这个方法在游戏加载时运行一次，定义传送门的基本特征
        /// </summary>
        public override void SetStaticDefaults()
        {
            // 告诉游戏这个瓦片需要关注框架，用于动画
            Main.tileFrameImportant[Type] = true;

            // 禁止其他瓦片附着在这个传送门上
            Main.tileNoAttach[Type] = true;

            // 传送门会被岩浆摧毁
            Main.tileLavaDeath[Type] = true;

            // 设置建筑尺寸为 22x12 格子
            // 这是一个中等大小的建筑结构
            TileObjectData.newTile.Width = 22;
            TileObjectData.newTile.Height = 12;

            // 设置每行的高度为16像素（标准瓦片高度）
            TileObjectData.newTile.CoordinateHeights = new int[12];
            for (int i = 0; i < 12; i++)
            {
                TileObjectData.newTile.CoordinateHeights[i] = 16;
            }

            // 启用自定义放置逻辑，允许精确控制传送门的位置
            TileObjectData.newTile.UsesCustomCanPlace = true;

            // 设置每个瓦片的宽度和间距
            TileObjectData.newTile.CoordinateWidth = 16;
            TileObjectData.newTile.CoordinatePadding = 2; // 瓦片间留2像素间距

            // 设置建筑的原点（锚点）为(11,11)，即建筑中心位置
            TileObjectData.newTile.Origin = new Point16(11, 11);

            // 设置底部锚点，要求建筑下方必须有实心方块支撑（不允许浮空建造）
            TileObjectData.newTile.AnchorBottom = new AnchorData(
                AnchorType.SolidTile | AnchorType.SolidWithTop,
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
    /// 灰烬传送门（激活状态）
    /// 继承自非激活状态，但添加了视觉效果和光效
    /// </summary>
    public class AshPortal : AshPortalInactive
    {
        /// <summary>
        /// 重写纹理路径，使其与非激活状态使用相同的纹理
        /// </summary>
        public override string Texture => typeof(AshPortalInactive).FullName.Replace('.', '/');

        /// <summary>
        /// 绘制传送门的特效
        /// 这个方法在每次绘制传送门时被调用，用于添加动画和光效
        /// </summary>
        public override void PostDraw(int i, int j, SpriteBatch spriteBatch)
        {
            // 获取当前瓦片
            Tile tile = Main.tile[i, j];

            // 只在传送门的中心瓦片（帧坐标为0,0）上绘制特效
            if (tile.TileFrameX == 0 && tile.TileFrameY == 0)
            {
                // 计算瓦片在屏幕上的位置
                Vector2 position = new Vector2(i * 16, j * 16) - Main.screenPosition;

                // 检查是否有特效纹理资源
                if (ModContent.HasAsset("Luxcinder/Assets/Textures/Tiles/PortalEffect"))
                {
                    // 获取传送门特效纹理
                    Texture2D portalEffect = ModContent.Request<Texture2D>("Luxcinder/Assets/Textures/Tiles/PortalEffect").Value;

                    // 计算传送门中心位置
                    // 以TileObjectData原点(11,11)为基础，向右下偏移一定距离
                    Vector2 baseCenter = position + new Vector2(11 * 16, 11 * 16);
                    Vector2 portalCenter = baseCenter + new Vector2(12 * 16, 7 * 16 + 8); // X偏移12tile，Y偏移7tile-8像素

                    // 设置动画参数（垂直4帧动画）
                    int frameCount = 4;
                    int frameHeight = portalEffect.Height / frameCount;
                    int frame = (int)(Main.GameUpdateCount / 9 % frameCount); // 每9帧切换一次

                    // 计算当前帧的矩形区域
                    Rectangle frameRect = new Rectangle(0, frame * frameHeight, portalEffect.Width, frameHeight);

                    // 绘制传送门特效
                    spriteBatch.Draw(
                        portalEffect,
                        portalCenter,
                        frameRect, // 使用动画帧区域
                        Color.White * 0.9f, // 90%不透明度
                        0f, // 不旋转
                        new Vector2(portalEffect.Width / 2f, frameHeight / 2f), // 纹理中心点
                        1f, // 原始大小
                        SpriteEffects.None,
                        0f);

                    // 添加发光扩散效果
                    float lightIntensity = 1.2f; // 光照强度
                    int radius = 8; // 光照半径为8格

                    // 在传送门中心添加强光点
                    Lighting.AddLight(portalCenter,
                        0.7f * lightIntensity, // 红色分量
                        0.5f * lightIntensity, // 绿色分量
                        1.0f * lightIntensity); // 蓝色分量（整体呈现紫色光）

                    // 创建向外扩散的渐变光照效果
                    for (int x = -radius; x <= radius; x++)
                    {
                        for (int y = -radius; y <= radius; y++)
                        {
                            // 计算当前点到中心的距离
                            float distance = (float)Math.Sqrt(x * x + y * y);

                            // 只在半径范围内添加光照
                            if (distance <= radius)
                            {
                                // 计算光照衰减，距离越远光照越弱
                                float decay = 1f - (distance / radius);
                                Vector2 lightPos = portalCenter + new Vector2(x * 16, y * 16);

                                // 添加扩散光照点
                                Lighting.AddLight(lightPos,
                                    0.5f * decay * lightIntensity, // 红色分量
                                    0.3f * decay * lightIntensity, // 绿色分量
                                    0.8f * decay * lightIntensity); // 蓝色分量
                            }
                        }
                    }
                }
            }
        }
    }
}
