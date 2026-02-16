using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ObjectData;
using Terraria.ID;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.Enums;
using Luxcinder;

namespace Luxcinder.Content.Tiles.Building.ExchangeA
{
    /// <summary>
    /// 交换台基础类
    /// 包含所有阶段的公共逻辑，减少代码重复
    /// </summary>
    public abstract class ExchangeABase : ModTile
    {
        // 定义建筑尺寸：宽13格，高10格
        protected const int TileWidth = 13;
        protected const int TileHeight = 10;

        /// <summary>
        /// 设置瓦片的基础属性
        /// </summary>
        public override void SetStaticDefaults()
        {
            // 告诉游戏这个瓦片需要关注框架
            Main.tileFrameImportant[Type] = true;

            // 禁止其他瓦片附着
            Main.tileNoAttach[Type] = true;

            // 建筑会被岩浆摧毁
            Main.tileLavaDeath[Type] = true;

            // 设置建筑尺寸 - 13x10格，每格16像素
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
            TileObjectData.newTile.CoordinatePadding = 2; // 瓦片间留2像素间距

            // 设置建筑的原点（锚点）为(6,9)，即建筑中心位置
            TileObjectData.newTile.Origin = new Point16(6, 9);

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

            // 在地图上显示为指定颜色，名称为传送门的本地化名称
            AddMapEntry(GetMapColor(), CreateMapEntryName());

            // 指定贴图
            string className = GetType().Name;
            string texturePath = $"Luxcinder/Content/Tiles/Building/ExchangeA/{className}";

            // 确保在模组加载时请求纹理
            ModContent.Request<Texture2D>(texturePath);
        }

        /// <summary>
        /// 获取地图标记颜色（由子类重写）
        /// </summary>
        protected abstract Color GetMapColor();

        /// <summary>
        /// 控制破坏瓦片时产生的灰尘粒子数量
        /// </summary>
        public override void NumDust(int i, int j, bool fail, ref int num)
        {
            // 如果放置失败则产生1个粒子，成功则产生3个粒子
            num = fail ? 1 : 3;
        }

        /// <summary>
        /// 创建升级粒子效果的辅助方法
        /// </summary>
        protected void CreateUpgradeParticles(int startX, int startY, int width, int height)
        {
            // 计算建筑的中心位置
            int centerX = startX + width / 2;
            int centerY = startY + height / 2;

            // 创建木屑效果
            for (int i = 0; i < 30; i++)
            {
                float x = startX * 16f + Main.rand.NextFloat(width * 16f);
                float y = startY * 16f + Main.rand.NextFloat(height * 16f);

                Dust dust = Dust.NewDustPerfect(new Vector2(x, y),
                    DustID.WoodFurniture, // 木屑粒子
                    new Vector2(Main.rand.NextFloat(-2f, 2f), Main.rand.NextFloat(-2f, 2f)),
                    100,
                    Color.SaddleBrown, // 棕色
                    Main.rand.NextFloat(1.0f, 2.0f));

                dust.noGravity = true;
                dust.fadeIn = 1.0f;
                dust.velocity *= 0.05f;
                dust.scale *= 1.1f;
                dust.noLight = false;
            }

            // 创建向上飞升的灰尘效果
            for (int i = 0; i < 20; i++)
            {
                float x = centerX * 16f + Main.rand.NextFloat(-width * 2f, width * 2f);
                float y = centerY * 16f;

                Dust dust = Dust.NewDustPerfect(new Vector2(x, y),
                    DustID.Smoke, // 烟雾粒子
                    new Vector2(0, -Main.rand.NextFloat(1f, 3f)), // 向上飞
                    100,
                    Color.LightGray, // 浅灰色
                    Main.rand.NextFloat(1.0f, 1.8f));

                dust.noGravity = true;
                dust.velocity *= 0.05f;
                dust.scale *= 1.0f;
                dust.noLight = false;
            }
        }

        /// <summary>
        /// 获取建筑左上角的辅助方法
        /// </summary>
        protected void FindTopLeftCorner(int i, int j, int tileType, out int startX, out int startY)
        {
            startX = i;
            startY = j;

            // 向左搜索找到建筑的左边界
            while (startX > 0 && Main.tile[startX - 1, j].HasTile && Main.tile[startX - 1, j].TileType == tileType)
                startX--;

            // 向上搜索找到建筑的上边界
            while (startY > 0 && Main.tile[startX, startY - 1].HasTile && Main.tile[startX, startY - 1].TileType == tileType)
                startY--;
        }

        /// <summary>
        /// 清除旧建筑的辅助方法
        /// </summary>
        protected void ClearOldBuilding(int startX, int startY)
        {
            for (int x = startX; x < startX + TileWidth; x++)
            {
                for (int y = startY; y < startY + TileHeight; y++)
                {
                    if (x >= 0 && x < Main.maxTilesX && y >= 0 && y < Main.maxTilesY)
                    {
                        Main.tile[x, y].ClearTile();
                    }
                }
            }
        }

        /// <summary>
        /// 放置新建筑的辅助方法
        /// </summary>
        protected void PlaceNewBuilding(int newTileType, int startX, int startY)
        {
            int placeX = startX + 6; // Origin.X
            int placeY = startY + 9; // Origin.Y

            bool placed = TileObject.CanPlace(placeX, placeY, newTileType, 0, 0, out TileObject objectData, false);
            if (placed)
            {
                TileObject.Place(objectData);
            }
            else
            {
                WorldGen.PlaceTile(placeX, placeY, newTileType, true, true);
            }
        }

        /// <summary>
        /// 消耗材料的辅助方法
        /// </summary>
        protected int ConsumeItem(Player player, int itemType, int requiredAmount)
        {
            int consumed = 0;
            int need = requiredAmount;

            for (int idx = 0; idx < player.inventory.Length && need > 0; idx++)
            {
                var it = player.inventory[idx];
                if (it != null && it.type == itemType && it.stack > 0)
                {
                    int take = System.Math.Min(it.stack, need);
                    player.inventory[idx].stack -= take;
                    need -= take;
                    consumed += take;

                    if (player.inventory[idx].stack <= 0)
                        player.inventory[idx].TurnToAir();
                }
            }

            return consumed;
        }

        /// <summary>
        /// 同步网络的辅助方法
        /// </summary>
        protected void SyncNetwork(int startX, int startY)
        {
            if (Main.netMode != NetmodeID.SinglePlayer)
            {
                NetMessage.SendTileSquare(-1, startX, startY, TileWidth + 2, TileHeight + 2);
            }
        }
    }

    /// <summary>
    /// 交换台第一阶段 - 基础阶段
    /// 这是交换台的初始形态，玩家需要先放置这个基础版本才能进行升级
    /// 外观为简单的木制结构
    /// </summary>
    public class ExchangeA01 : ExchangeABase
    {
        protected override Color GetMapColor()
        {
            return new Color(150, 100, 50); // 棕色
        }

        /// <summary>
        /// 处理玩家右键点击建筑的逻辑
        /// </summary>
        public override bool RightClick(int i, int j)
        {
            Player player = Main.LocalPlayer;

            // 找到建筑的左上角
            FindTopLeftCorner(i, j, Type, out int startX, out int startY);

            // 检查升级材料（20个木材）
            const int requiredWood = 20;
            int haveWood = player.CountItem(ItemID.Wood);

            if (haveWood < requiredWood)
            {
                return true; // 材料不够，不升级
            }

            // 消耗木材
            ConsumeItem(player, ItemID.Wood, requiredWood);

            // 移除旧建筑
            ClearOldBuilding(startX, startY);

            // 创建升级粒子效果
            CreateUpgradeParticles(startX, startY, TileWidth, TileHeight);

            // 放置新建筑（ExchangeA02）
            int newTileType = ModContent.TileType<ExchangeA02>();
            PlaceNewBuilding(newTileType, startX, startY);

            // 播放音效
            SoundEngine.PlaySound(new SoundStyle("Luxcinder/Assets/Sounds/Building/WoodenStructureConstruction"), player.Center);

            // 同步网络
            SyncNetwork(startX, startY);

            return true;
        }
    }

    /// <summary>
    /// 交换台第二阶段
    /// </summary>
    public class ExchangeA02 : ExchangeABase
    {
        protected override Color GetMapColor()
        {
            return new Color(100, 150, 50); // 绿色
        }

        public override bool RightClick(int i, int j)
        {
            Player player = Main.LocalPlayer;

            FindTopLeftCorner(i, j, Type, out int startX, out int startY);

            const int requiredWood = 20;
            int haveWood = player.CountItem(ItemID.Wood);

            if (haveWood < requiredWood)
            {
                return true;
            }

            ConsumeItem(player, ItemID.Wood, requiredWood);
            ClearOldBuilding(startX, startY);
            CreateUpgradeParticles(startX, startY, TileWidth, TileHeight);

            int newTileType = ModContent.TileType<ExchangeA03>();
            PlaceNewBuilding(newTileType, startX, startY);

            SoundEngine.PlaySound(new SoundStyle("Luxcinder/Assets/Sounds/Building/WoodenStructureConstruction"), player.Center);
            SyncNetwork(startX, startY);

            return true;
        }
    }

    /// <summary>
    /// 交换台第三阶段
    /// </summary>
    public class ExchangeA03 : ExchangeABase
    {
        protected override Color GetMapColor()
        {
            return new Color(50, 150, 100); // 青绿色
        }

        public override bool RightClick(int i, int j)
        {
            Player player = Main.LocalPlayer;

            FindTopLeftCorner(i, j, Type, out int startX, out int startY);

            const int requiredWood = 20;
            int haveWood = player.CountItem(ItemID.Wood);

            if (haveWood < requiredWood)
            {
                return true;
            }

            ConsumeItem(player, ItemID.Wood, requiredWood);
            ClearOldBuilding(startX, startY);
            CreateUpgradeParticles(startX, startY, TileWidth, TileHeight);

            // 添加金属光泽效果
            CreateMetalParticles(startX, startY, TileWidth, TileHeight);

            int newTileType = ModContent.TileType<ExchangeA04>();
            PlaceNewBuilding(newTileType, startX, startY);

            SoundEngine.PlaySound(new SoundStyle("Luxcinder/Assets/Sounds/Building/BuildingCompletionSound") with { Volume = 1.25f, Pitch = 0.2f }, player.Center);
            SyncNetwork(startX, startY);

            return true;
        }

        /// <summary>
        /// 创建金属光泽效果
        /// </summary>
        private void CreateMetalParticles(int startX, int startY, int width, int height)
        {
            int centerX = startX + width / 2;
            int centerY = startY + height / 2;

            for (int i = 0; i < 15; i++)
            {
                float x = centerX * 16f + Main.rand.NextFloat(-width * 3f, width * 3f);
                float y = centerY * 16f + Main.rand.NextFloat(-height * 2f, height * 2f);

                Dust dust = Dust.NewDustPerfect(new Vector2(x, y),
                    DustID.SilverFlame, // 银色火焰粒子
                    new Vector2(Main.rand.NextFloat(-1f, 1f), Main.rand.NextFloat(-1f, 1f)),
                    150,
                    Color.Silver, // 银色
                    Main.rand.NextFloat(1.0f, 1.5f));

                dust.noGravity = true;
                dust.fadeIn = 0.6f;
                dust.velocity *= 0.05f;
                dust.scale *= 1.1f;
                dust.noLight = false;
            }
        }
    }

    /// <summary>
    /// 交换台第四阶段 - 最终阶段
    /// </summary>
    public class ExchangeA04 : ExchangeABase
    {
        protected override Color GetMapColor()
        {
            return new Color(50, 100, 150); // 蓝紫色
        }

        public override bool RightClick(int i, int j)
        {
            // 最终阶段，不进行升级
            return true;
        }

        public override void PlaceInWorld(int i, int j, Item item)
        {
            // 可以在这里添加最终阶段放置时的特殊效果
        }

        public override void KillMultiTile(int i, int j, int frameX, int frameY)
        {
            // 可以在这里添加摧毁时的特殊效果
        }
    }
}
