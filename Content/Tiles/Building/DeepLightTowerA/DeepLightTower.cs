using Terraria;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ObjectData;
using Terraria.ID;
using Terraria.Audio;
using Luxcinder;
using Terraria.DataStructures;
using Terraria.Enums;

namespace Luxcinder.Content.Tiles.Building.DeepLightTowerA
{
    /// <summary>
    /// 深光之塔第一阶段 - 选址阶段
    /// 这是深光之塔的初始形态，玩家需要先放置这个基础版本才能进行升级
    /// 外观为灰色，代表未完成的初始状态
    /// </summary>
    public class DeepLightTowerPhase01 : ModTile
    {
        // 定义塔的尺寸：宽36格，高27格（这是一个相当大的建筑）
        private const int TileWidth = 36;
        private const int TileHeight = 27;

        /// <summary>
        /// 设置瓷砖的基础属性
        /// 这个方法只在游戏加载时运行一次，用来定义塔的基本特征
        /// </summary>
        public override void SetStaticDefaults()
        {
            // 【重要】告诉游戏这个瓷砖需要关注框架，这样动画才能正常工作
            Main.tileFrameImportant[Type] = true;

            // 禁止其他瓷砖附着在这个塔上（防止玩家在建筑上放其他方块）
            Main.tileNoAttach[Type] = true;

            // 塔会被岩浆摧毁（符合泰拉瑞亚的物理规则）
            Main.tileLavaDeath[Type] = true;

            // ========== 设置建筑数据 ==========
            // 设置建筑占用的格子大小
            TileObjectData.newTile.Width = TileWidth;      // 宽度36格
            TileObjectData.newTile.Height = TileHeight;    // 高度27格

            // 设置每行的高度（每行都是标准的16像素高）
            TileObjectData.newTile.CoordinateHeights = new int[TileHeight];
            for (int i = 0; i < TileHeight; i++)
            {
                TileObjectData.newTile.CoordinateHeights[i] = 16;  // 每行16像素
            }

            // 启用自定义放置逻辑（允许我们精确控制塔的放置位置）
            TileObjectData.newTile.UsesCustomCanPlace = true;

            // 设置每个瓷砖的宽度和间距
            TileObjectData.newTile.CoordinateWidth = 16;     // 每个瓷砖16像素宽
            TileObjectData.newTile.CoordinatePadding = 2;    // 瓷砖间留2像素间距

            // 设置建筑的原点（锚点），这里是建筑的中心偏下的位置
            // X=18表示从左边开始的第19格为中心，Y=22表示从顶部开始的第23行
            TileObjectData.newTile.Origin = new Terraria.DataStructures.Point16(18, 22);

            // 设置底部锚点，要求建筑下方必须有实心方块支撑（不允许浮空建造）
            TileObjectData.newTile.AnchorBottom = new AnchorData(
                AnchorType.SolidTile | AnchorType.SolidWithTop,
                TileObjectData.newTile.Width, // 整个宽度都需要支撑
                0);

            // ========== 设置物理属性 ==========
            Main.tileSolid[Type] = false;       // 不是实心方块（玩家可以穿过）
            Main.tileSolidTop[Type] = false;    // 顶部不是实心的（雨可以穿透）
            Main.tileBlockLight[Type] = false;  // 不阻挡光线（不会造成阴影）

            // 阻止破坏此建筑下方的方块
            TileID.Sets.PreventsTileRemovalIfOnTopOfIt[Type] = true;

            // 将建筑数据添加到游戏中
            TileObjectData.addTile(Type);

            // 在地图上显示为灰色，名称为"深光之塔"
            AddMapEntry(new Microsoft.Xna.Framework.Color(150, 150, 150), CreateMapEntryName()); // 灰色 - 阶段1
        }

        /// <summary>
        /// 处理玩家右键点击塔的逻辑 - 这是升级的核心方法
        /// 当玩家右键点击塔时，会尝试进行升级（如果材料足够）
        /// </summary>
        /// <param name="i">玩家点击的瓷砖的X坐标</param>
        /// <param name="j">玩家点击的瓷砖的Y坐标</param>
        /// <returns>返回true表示处理了这次点击</returns>
        public override bool RightClick(int i, int j)
        {
            // 获取本地玩家（正在操作的玩家）
            Player player = Main.LocalPlayer;

            // ========== 第一步：找到塔的完整区域 ==========
            // 因为玩家可能点击塔的任意部位，我们需要找到整个塔的左上角起点
            int towerTileType = Type;  // 当前塔的类型
            int startX = i;           // 从左上角开始搜索
            int startY = j;

            // 向左搜索，直到找到塔的最左边界
            // 只要左边的格子存在且是同一种塔的瓷砖，就继续向左
            while (startX > 0 && Main.tile[startX - 1, j].HasTile && Main.tile[startX - 1, j].TileType == towerTileType)
                startX--;

            // 向上搜索，直到找到塔的最上边界
            while (startY > 0 && Main.tile[startX, startY - 1].HasTile && Main.tile[startX, startY - 1].TileType == towerTileType)
                startY--;

            // ========== 第二步：检查升级材料 ==========
            // 阶段1升级到阶段2需要：20个石块 + 10个木材
            const int requiredStone = 20;   // 需要20个石块
            const int requiredWood = 10;    // 需要10个木材

            // 检查玩家背包里有多少这些材料
            int haveStone = player.CountItem(ItemID.StoneBlock);  // 统计石块数量
            int haveWood = player.CountItem(ItemID.Wood);        // 统计木材数量

            // 如果材料不够，直接返回（不升级，但允许继续显示界面）
            if (haveStone < requiredStone || haveWood < requiredWood)
            {
                return true;  // 返回true告诉游戏我们已经处理了这次点击
            }

            // ========== 第三步：消耗玩家的材料 ==========
            // 从玩家背包中扣除石块
            int needStone = requiredStone;  // 还需要扣除多少个石块
            for (int idx = 0; idx < player.inventory.Length && needStone > 0; idx++)
            {
                var it = player.inventory[idx];  // 获取背包第idx个格子
                // 如果这个格子有石块且数量大于0
                if (it != null && it.type == ItemID.StoneBlock && it.stack > 0)
                {
                    // 计算这次要拿走多少个石块（不能超过剩余需要的数量）
                    int take = System.Math.Min(it.stack, needStone);
                    player.inventory[idx].stack -= take;  // 减少背包里的石块数量
                    needStone -= take;                    // 减少还需要扣除的数量

                    // 如果这个格子的石块用完了，清空这个格子
                    if (player.inventory[idx].stack <= 0)
                        player.inventory[idx].TurnToAir();
                }
            }

            // 从玩家背包中扣除木材（逻辑同上）
            int needWood_amount = requiredWood;  // 重命名变量避免冲突
            for (int idx = 0; idx < player.inventory.Length && needWood_amount > 0; idx++)
            {
                var it = player.inventory[idx];
                if (it != null && it.type == ItemID.Wood && it.stack > 0)
                {
                    int take = System.Math.Min(it.stack, needWood_amount);
                    player.inventory[idx].stack -= take;
                    needWood_amount -= take;
                    if (player.inventory[idx].stack <= 0)
                        player.inventory[idx].TurnToAir();
                }
            }

            // ========== 第四步：拆除旧塔 ==========
            // 把当前这个塔的所有瓷砖都清除掉
            for (int x = startX; x < startX + TileWidth; x++)
            {
                for (int y = startY; y < startY + TileHeight; y++)
                {
                    // 确保坐标在有效范围内再清除
                    if (x >= 0 && x < Main.maxTilesX && y >= 0 && y < Main.maxTilesY)
                    {
                        Main.tile[x, y].ClearTile();  // 清除这个位置的瓷砖
                    }
                }
            }

            // ========== 第五步：播放升级特效 ==========
            CreateUpgradeParticles(startX, startY, TileWidth, TileHeight);

            // ========== 第六步：建造新塔 ==========
            // 获取下一阶段塔的类型（阶段2）
            int newTowerType = ModContent.TileType<DeepLightTowerPhase02>();

            // 计算新塔的放置位置（基于之前找到的原点）
            int placeX = startX + 18; // Origin.X - 使用之前定义的原点X坐标
            int placeY = startY + 22; // Origin.Y - 使用之前定义的原点Y坐标

            // 尝试放置新的塔建筑
            bool placed = TileObject.CanPlace(placeX, placeY, newTowerType, 0, 0, out TileObject objectData, false);
            if (placed)
            {
                // 如果可以精确放置，就用高级方式放置
                TileObject.Place(objectData);
            }
            else
            {
                // 如果无法精确放置，就用简单方式强制放置
                WorldGen.PlaceTile(placeX, placeY, newTowerType, true, true);
            }

            // ========== 第七步：播放音效 ==========
            // 在玩家位置播放建造音效
            SoundEngine.PlaySound(new SoundStyle("Luxcinder/Assets/Sounds/Building/WoodenStructureConstruction"), player.Center);

            // ========== 第八步：多人游戏同步 ==========
            // 如果不是单人游戏，需要通知其他玩家这个塔已经升级了
            if (Main.netMode != NetmodeID.SinglePlayer)
            {
                // 发送网络消息，告诉所有玩家这个区域的瓷砖发生了变化
                NetMessage.SendTileSquare(-1, startX, startY, TileWidth + 2, TileHeight + 2);
            }

            return true;  // 成功处理了升级
        }

        public override void NumDust(int i, int j, bool fail, ref int num)
        {
            num = fail ? 1 : 3;
        }

        public override void PlaceInWorld(int i, int j, Item item)
        {
            // 阶段 2 任务（建造深光之塔）只要求“放置第一阶段”，因此 Flag 必须在 Phase01 就置为 true。
            LuxcinderWorld.deepLightTowerPlaced = true;
        }

        public override void KillMultiTile(int i, int j, int frameX, int frameY)
        {
            LuxcinderWorld.deepLightTowerPlaced = false;
        }

        // 创建升级粒子效果的辅助方法
        private void CreateUpgradeParticles(int startX, int startY, int width, int height)
        {
            // 计算建筑的中心位置（世界坐标）
            int centerX = startX + width / 2;
            int centerY = startY + height / 2;

            // 创建石头碎片粒子效果
            for (int i = 0; i < 75; i++) // 增加粒子数量到75个
            {
                // 随机粒子位置，围绕建筑区域
                float x = startX * 16f + Main.rand.NextFloat(width * 16f);
                float y = startY * 16f + Main.rand.NextFloat(height * 16f);

                // 粒子速度（向外扩散）
                float speedX = Main.rand.NextFloat(-3f, 3f);
                float speedY = Main.rand.NextFloat(-3f, 3f);

                // 创建石头碎片粒子
                Dust dust = Dust.NewDustPerfect(new Microsoft.Xna.Framework.Vector2(x, y),
                    DustID.Stone, // 石头粒子
                    new Microsoft.Xna.Framework.Vector2(speedX, speedY),
                    100, // alpha
                    Microsoft.Xna.Framework.Color.Gray, // 灰色
                    Main.rand.NextFloat(2.5f, 4.0f)); // 增大尺寸到2.5-4.0

                dust.noGravity = true;
                dust.fadeIn = 1.2f;
                dust.velocity *= 0.05f; // 再次降低速度以延长持续时间2倍（总共6倍）
                dust.scale *= 1.2f; // 增大尺寸
                dust.noLight = false; // 允许发光
            }

            // 创建向上飞升的灰尘粒子效果
            for (int i = 0; i < 45; i++) // 增加粒子数量到45个
            {
                float x = centerX * 16f + Main.rand.NextFloat(-width * 4f, width * 4f);
                float y = centerY * 16f;

                Dust dust = Dust.NewDustPerfect(new Microsoft.Xna.Framework.Vector2(x, y),
                    DustID.Smoke, // 烟雾粒子
                    new Microsoft.Xna.Framework.Vector2(0, -Main.rand.NextFloat(2f, 5f)), // 向上飞
                    100,
                    Microsoft.Xna.Framework.Color.LightGray, // 浅灰色
                    Main.rand.NextFloat(1.5f, 2.7f)); // 增大尺寸到1.5-2.7

                dust.noGravity = true;
                dust.velocity *= 0.05f; // 再次降低速度以延长持续时间2倍（总共6倍）
                dust.scale *= 1.2f; // 增大尺寸
                dust.noLight = false; // 允许发光
            }

            // 创建从建筑下方飞起的浓郁灰尘效果
            for (int i = 0; i < 60; i++) // 增加粒子数量到60个
            {
                // 在建筑底部区域生成粒子
                float x = startX * 16f + Main.rand.NextFloat(width * 16f);
                float y = (startY + height) * 16f + Main.rand.NextFloat(-10f, 10f); // 建筑底部

                // 粒子向上飞起，带有随机水平偏移
                float speedX = Main.rand.NextFloat(-2f, 2f);
                float speedY = -Main.rand.NextFloat(3f, 8f); // 向上飞起

                Dust dust = Dust.NewDustPerfect(new Microsoft.Xna.Framework.Vector2(x, y),
                    DustID.Smoke, // 烟雾粒子
                    new Microsoft.Xna.Framework.Vector2(speedX, speedY),
                    180, // 更高的alpha值，更浓郁
                    Microsoft.Xna.Framework.Color.DarkGray, // 深灰色
                    Main.rand.NextFloat(2.0f, 3.5f)); // 增大尺寸到2.0-3.5

                dust.noGravity = true;
                dust.fadeIn = 1.5f;
                dust.velocity *= 0.05f; // 再次降低速度以延长持续时间2倍（总共6倍）
                dust.scale *= 1.2f; // 增大尺寸
                dust.noLight = false; // 允许发光
            }

            // 添加木屑效果（仅在第一阶段升级时）
            for (int i = 0; i < 30; i++) // 增加木屑粒子数量
            {
                float x = centerX * 16f + Main.rand.NextFloat(-width * 4f, width * 4f);
                float y = centerY * 16f + Main.rand.NextFloat(-height * 2f, height * 2f);

                Dust dust = Dust.NewDustPerfect(new Microsoft.Xna.Framework.Vector2(x, y),
                    DustID.WoodFurniture, // 木屑粒子
                    new Microsoft.Xna.Framework.Vector2(Main.rand.NextFloat(-2f, 2f), Main.rand.NextFloat(-2f, 2f)),
                    100,
                    Microsoft.Xna.Framework.Color.SaddleBrown, // 棕色
                    Main.rand.NextFloat(1.0f, 2.0f)); // 木屑尺寸

                dust.noGravity = true;
                dust.fadeIn = 1.0f;
                dust.velocity *= 0.05f;
                dust.scale *= 1.1f;
                dust.noLight = false;
            }
        }
    }

    public class DeepLightTowerPhase02 : ModTile
    {
        private const int TileWidth = 36;
        private const int TileHeight = 27;

        public override void SetStaticDefaults()
        {
            Main.tileFrameImportant[Type] = true;
            Main.tileNoAttach[Type] = true;
            Main.tileLavaDeath[Type] = true;

            // 设置建筑尺寸
            TileObjectData.newTile.Width = TileWidth;
            TileObjectData.newTile.Height = TileHeight;
            TileObjectData.newTile.CoordinateHeights = new int[TileHeight];
            for (int i = 0; i < TileHeight; i++)
            {
                TileObjectData.newTile.CoordinateHeights[i] = 16;
            }

            TileObjectData.newTile.UsesCustomCanPlace = true;
            TileObjectData.newTile.CoordinateWidth = 16;
            TileObjectData.newTile.CoordinatePadding = 2;
            TileObjectData.newTile.Origin = new Terraria.DataStructures.Point16(18, 22);

            // 设置底部锚点，要求建筑下方必须有实心方块支撑（不允许浮空建造）
            TileObjectData.newTile.AnchorBottom = new AnchorData(
                AnchorType.SolidTile | AnchorType.SolidWithTop,
                TileObjectData.newTile.Width, // 整个宽度都需要支撑
                0);

            Main.tileSolid[Type] = false;
            Main.tileSolidTop[Type] = false;
            Main.tileBlockLight[Type] = false;

            // 阻止破坏此建筑下方的方块
            TileID.Sets.PreventsTileRemovalIfOnTopOfIt[Type] = true;

            TileObjectData.addTile(Type);

            AddMapEntry(new Microsoft.Xna.Framework.Color(100, 180, 220), CreateMapEntryName()); // 浅蓝色 - 阶段2
        }

        public override bool RightClick(int i, int j)
        {
            Player player = Main.LocalPlayer;

            // 搜索塔的左上角
            int towerTileType = Type;
            int startX = i;
            int startY = j;

            while (startX > 0 && Main.tile[startX - 1, j].HasTile && Main.tile[startX - 1, j].TileType == towerTileType)
                startX--;
            while (startY > 0 && Main.tile[startX, startY - 1].HasTile && Main.tile[startX, startY - 1].TileType == towerTileType)
                startY--;

            // Phase02 -> Phase03: 30石块 + 10铁锭 + 50木材
            const int requiredStone = 30;
            const int requiredIronBar = 10;
            const int requiredWood = 50;
            int haveStone = player.CountItem(ItemID.StoneBlock);
            int haveIronBar = player.CountItem(ItemID.IronBar) + player.CountItem(ItemID.LeadBar);
            int haveWood = player.CountItem(ItemID.Wood);

            if (haveStone < requiredStone || haveIronBar < requiredIronBar || haveWood < requiredWood)
            {
                return true;
            }

            // 消耗石块
            int needStone = requiredStone;
            for (int idx = 0; idx < player.inventory.Length && needStone > 0; idx++)
            {
                var it = player.inventory[idx];
                if (it != null && it.type == ItemID.StoneBlock && it.stack > 0)
                {
                    int take = System.Math.Min(it.stack, needStone);
                    player.inventory[idx].stack -= take;
                    needStone -= take;
                    if (player.inventory[idx].stack <= 0)
                        player.inventory[idx].TurnToAir();
                }
            }

            // 消耗铁锭（铅锭）
            int needIronBar = requiredIronBar;
            for (int idx = 0; idx < player.inventory.Length && needIronBar > 0; idx++)
            {
                var it = player.inventory[idx];
                if (it != null && (it.type == ItemID.IronBar || it.type == ItemID.LeadBar) && it.stack > 0)
                {
                    int take = System.Math.Min(it.stack, needIronBar);
                    player.inventory[idx].stack -= take;
                    needIronBar -= take;
                    if (player.inventory[idx].stack <= 0)
                        player.inventory[idx].TurnToAir();
                }
            }

            // 消耗木材
            int needWood = requiredWood;
            for (int idx = 0; idx < player.inventory.Length && needWood > 0; idx++)
            {
                var it = player.inventory[idx];
                if (it != null && it.type == ItemID.Wood && it.stack > 0)
                {
                    int take = System.Math.Min(it.stack, needWood);
                    player.inventory[idx].stack -= take;
                    needWood -= take;
                    if (player.inventory[idx].stack <= 0)
                        player.inventory[idx].TurnToAir();
                }
            }

            // 移除旧的塔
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

            // 创建升级粒子效果
            CreateUpgradeParticles(startX, startY, TileWidth, TileHeight);

            // 放置新的塔（DeepLightTowerPhase03）
            int newTowerType = ModContent.TileType<DeepLightTowerPhase03>();
            int placeX = startX + 18; // Origin.X
            int placeY = startY + 22; // Origin.Y

            bool placed = TileObject.CanPlace(placeX, placeY, newTowerType, 0, 0, out TileObject objectData, false);
            if (placed)
            {
                TileObject.Place(objectData);
            }
            else
            {
                WorldGen.PlaceTile(placeX, placeY, newTowerType, true, true);
            }

            SoundEngine.PlaySound(new SoundStyle("Luxcinder/Assets/Sounds/Building/WoodenStructureConstruction"), player.Center);

            // 同步网络
            if (Main.netMode != NetmodeID.SinglePlayer)
            {
                NetMessage.SendTileSquare(-1, startX, startY, TileWidth + 2, TileHeight + 2);
            }

            return true;
        }

        public override void NumDust(int i, int j, bool fail, ref int num)
        {
            num = fail ? 1 : 3;
        }

        // 创建升级粒子效果的辅助方法
        private void CreateUpgradeParticles(int startX, int startY, int width, int height)
        {
            // 计算建筑的中心位置（世界坐标）
            int centerX = startX + width / 2;
            int centerY = startY + height / 2;

            // 创建石头碎片粒子效果
            for (int i = 0; i < 75; i++) // 增加粒子数量到75个
            {
                // 随机粒子位置，围绕建筑区域
                float x = startX * 16f + Main.rand.NextFloat(width * 16f);
                float y = startY * 16f + Main.rand.NextFloat(height * 16f);

                // 粒子速度（向外扩散）
                float speedX = Main.rand.NextFloat(-3f, 3f);
                float speedY = Main.rand.NextFloat(-3f, 3f);

                // 创建石头碎片粒子
                Dust dust = Dust.NewDustPerfect(new Microsoft.Xna.Framework.Vector2(x, y),
                    DustID.Stone, // 石头粒子
                    new Microsoft.Xna.Framework.Vector2(speedX, speedY),
                    100, // alpha
                    Microsoft.Xna.Framework.Color.Gray, // 灰色
                    Main.rand.NextFloat(2.5f, 4.0f)); // 增大尺寸到2.5-4.0

                dust.noGravity = true;
                dust.fadeIn = 1.2f;
                dust.velocity *= 0.05f; // 再次降低速度以延长持续时间2倍（总共6倍）
                dust.scale *= 1.2f; // 增大尺寸
                dust.noLight = false; // 允许发光
            }

            // 创建向上飞升的灰尘粒子效果
            for (int i = 0; i < 45; i++) // 增加粒子数量到45个
            {
                float x = centerX * 16f + Main.rand.NextFloat(-width * 4f, width * 4f);
                float y = centerY * 16f;

                Dust dust = Dust.NewDustPerfect(new Microsoft.Xna.Framework.Vector2(x, y),
                    DustID.Smoke, // 烟雾粒子
                    new Microsoft.Xna.Framework.Vector2(0, -Main.rand.NextFloat(2f, 5f)), // 向上飞
                    100,
                    Microsoft.Xna.Framework.Color.LightGray, // 浅灰色
                    Main.rand.NextFloat(1.5f, 2.7f)); // 增大尺寸到1.5-2.7

                dust.noGravity = true;
                dust.velocity *= 0.05f; // 再次降低速度以延长持续时间2倍（总共6倍）
                dust.scale *= 1.2f; // 增大尺寸
                dust.noLight = false; // 允许发光
            }

            // 创建从建筑下方飞起的浓郁灰尘效果
            for (int i = 0; i < 60; i++) // 增加粒子数量到60个
            {
                // 在建筑底部区域生成粒子
                float x = startX * 16f + Main.rand.NextFloat(width * 16f);
                float y = (startY + height) * 16f + Main.rand.NextFloat(-10f, 10f); // 建筑底部

                // 粒子向上飞起，带有随机水平偏移
                float speedX = Main.rand.NextFloat(-2f, 2f);
                float speedY = -Main.rand.NextFloat(3f, 8f); // 向上飞起

                Dust dust = Dust.NewDustPerfect(new Microsoft.Xna.Framework.Vector2(x, y),
                    DustID.Smoke, // 烟雾粒子
                    new Microsoft.Xna.Framework.Vector2(speedX, speedY),
                    180, // 更高的alpha值，更浓郁
                    Microsoft.Xna.Framework.Color.DarkGray, // 深灰色
                    Main.rand.NextFloat(2.0f, 3.5f)); // 增大尺寸到2.0-3.5

                dust.noGravity = true;
                dust.fadeIn = 1.5f;
                dust.velocity *= 0.05f; // 再次降低速度以延长持续时间2倍（总共6倍）
                dust.scale *= 1.2f; // 增大尺寸
                dust.noLight = false; // 允许发光
            }

            // 添加金属光泽效果
            for (int i = 0; i < 20; i++) // 金属光泽粒子
            {
                float x = centerX * 16f + Main.rand.NextFloat(-width * 6f, width * 6f);
                float y = centerY * 16f + Main.rand.NextFloat(-height * 3f, height * 3f);

                Dust dust = Dust.NewDustPerfect(new Microsoft.Xna.Framework.Vector2(x, y),
                    DustID.SilverFlame, // 银色火焰粒子
                    new Microsoft.Xna.Framework.Vector2(Main.rand.NextFloat(-1f, 1f), Main.rand.NextFloat(-1f, 1f)),
                    150,
                    Microsoft.Xna.Framework.Color.Silver, // 银色
                    Main.rand.NextFloat(1.2f, 1.8f)); // 光泽尺寸

                dust.noGravity = true;
                dust.fadeIn = 0.6f;
                dust.velocity *= 0.05f;
                dust.scale *= 1.1f;
                dust.noLight = false;
            }
        }

        public override void PlaceInWorld(int i, int j, Item item)
        {
            LuxcinderWorld.deepLightTowerPlaced = true;
        }

        public override void KillMultiTile(int i, int j, int frameX, int frameY)
        {
            LuxcinderWorld.deepLightTowerPlaced = false;
        }
    }

    public class DeepLightTowerPhase03 : ModTile
    {
        private const int TileWidth = 36;
        private const int TileHeight = 27;

        public override void SetStaticDefaults()
        {
            Main.tileFrameImportant[Type] = true;
            Main.tileNoAttach[Type] = true;
            Main.tileLavaDeath[Type] = true;

            // 设置建筑尺寸
            TileObjectData.newTile.Width = TileWidth;
            TileObjectData.newTile.Height = TileHeight;
            TileObjectData.newTile.CoordinateHeights = new int[TileHeight];
            for (int i = 0; i < TileHeight; i++)
            {
                TileObjectData.newTile.CoordinateHeights[i] = 16;
            }

            TileObjectData.newTile.UsesCustomCanPlace = true;
            TileObjectData.newTile.CoordinateWidth = 16;
            TileObjectData.newTile.CoordinatePadding = 2;
            TileObjectData.newTile.Origin = new Terraria.DataStructures.Point16(18, 22);

            // 设置底部锚点，要求建筑下方必须有实心方块支撑（不允许浮空建造）
            TileObjectData.newTile.AnchorBottom = new AnchorData(
                AnchorType.SolidTile | AnchorType.SolidWithTop,
                TileObjectData.newTile.Width, // 整个宽度都需要支撑
                0);

            Main.tileSolid[Type] = false;
            Main.tileSolidTop[Type] = false;
            Main.tileBlockLight[Type] = false;

            // 阻止破坏此建筑下方的方块
            TileID.Sets.PreventsTileRemovalIfOnTopOfIt[Type] = true;

            TileObjectData.addTile(Type);

            AddMapEntry(new Microsoft.Xna.Framework.Color(80, 160, 200), CreateMapEntryName()); // 中等蓝色 - 阶段3
        }

        public override bool RightClick(int i, int j)
        {
            Player player = Main.LocalPlayer;

            // 搜索塔的左上角
            int towerTileType = Type;
            int startX = i;
            int startY = j;

            while (startX > 0 && Main.tile[startX - 1, j].HasTile && Main.tile[startX - 1, j].TileType == towerTileType)
                startX--;
            while (startY > 0 && Main.tile[startX, startY - 1].HasTile && Main.tile[startX, startY - 1].TileType == towerTileType)
                startY--;

            // Phase03 -> Phase04: 50石块 + 10金锭（铂金锭）- 圣光之塔竣工阶段
            const int requiredStone = 50;      // 需要50个石块（比之前减少了！）
            const int requiredGoldBar = 10;    // 需要10个金锭（不再是铜锭了）
            int haveStone = player.CountItem(ItemID.StoneBlock);                    // 统计石块数量
            int haveGoldBar = player.CountItem(ItemID.GoldBar) + player.CountItem(ItemID.PlatinumBar);  // 统计金锭+铂金锭数量

            // 检查材料是否足够（注意：不再需要生命水晶了）
            if (haveStone < requiredStone || haveGoldBar < requiredGoldBar)
            {
                return true;  // 材料不够，不升级
            }

            // 消耗石块（逻辑同前两个阶段）
            int needStone = requiredStone;
            for (int idx = 0; idx < player.inventory.Length && needStone > 0; idx++)
            {
                var it = player.inventory[idx];
                if (it != null && it.type == ItemID.StoneBlock && it.stack > 0)
                {
                    int take = System.Math.Min(it.stack, needStone);
                    player.inventory[idx].stack -= take;
                    needStone -= take;
                    if (player.inventory[idx].stack <= 0)
                        player.inventory[idx].TurnToAir();
                }
            }

            // 消耗金锭（铂金锭）- 这里铂金锭可以替代金锭使用
            int needGoldBar = requiredGoldBar;
            for (int idx = 0; idx < player.inventory.Length && needGoldBar > 0; idx++)
            {
                var it = player.inventory[idx];
                // 检查是否是金锭或铂金锭（铂金锭是高品质替代）
                if (it != null && (it.type == ItemID.GoldBar || it.type == ItemID.PlatinumBar) && it.stack > 0)
                {
                    int take = System.Math.Min(it.stack, needGoldBar);
                    player.inventory[idx].stack -= take;
                    needGoldBar -= take;
                    if (player.inventory[idx].stack <= 0)
                        player.inventory[idx].TurnToAir();
                }
            }

            // 移除旧的塔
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

            // 创建升级粒子效果
            CreateUpgradeParticles(startX, startY, TileWidth, TileHeight);

            // 放置新的塔（DeepLightTowerPhase04 - 最终阶段）
            int newTowerType = ModContent.TileType<DeepLightTowerPhase04>();
            int placeX = startX + 18; // Origin.X
            int placeY = startY + 22; // Origin.Y

            bool placed = TileObject.CanPlace(placeX, placeY, newTowerType, 0, 0, out TileObject objectData, false);
            if (placed)
            {
                TileObject.Place(objectData);
            }
            else
            {
                WorldGen.PlaceTile(placeX, placeY, newTowerType, true, true);
            }

            SoundEngine.PlaySound(new SoundStyle("Luxcinder/Assets/Sounds/Building/BuildingCompletionSound") with { Volume = 1.25f, Pitch = 0.2f }, player.Center);

            // 添加屏幕震动效果
            Main.screenPosition += new Microsoft.Xna.Framework.Vector2(Main.rand.Next(-5, 5), Main.rand.Next(-5, 5));

            // 同步网络
            if (Main.netMode != NetmodeID.SinglePlayer)
            {
                NetMessage.SendTileSquare(-1, startX, startY, TileWidth + 2, TileHeight + 2);
            }

            return true;
        }

        public override void NumDust(int i, int j, bool fail, ref int num)
        {
            num = fail ? 1 : 3;
        }

        // 创建升级粒子效果的辅助方法
        private void CreateUpgradeParticles(int startX, int startY, int width, int height)
        {
            // 计算建筑的中心位置（世界坐标）
            int centerX = startX + width / 2;
            int centerY = startY + height / 2;

            // 创建石头碎片粒子效果
            for (int i = 0; i < 75; i++) // 增加粒子数量到75个
            {
                // 随机粒子位置，围绕建筑区域
                float x = startX * 16f + Main.rand.NextFloat(width * 16f);
                float y = startY * 16f + Main.rand.NextFloat(height * 16f);

                // 粒子速度（向外扩散）
                float speedX = Main.rand.NextFloat(-3f, 3f);
                float speedY = Main.rand.NextFloat(-3f, 3f);

                // 创建石头碎片粒子
                Dust dust = Dust.NewDustPerfect(new Microsoft.Xna.Framework.Vector2(x, y),
                    DustID.Stone, // 石头粒子
                    new Microsoft.Xna.Framework.Vector2(speedX, speedY),
                    100, // alpha
                    Microsoft.Xna.Framework.Color.Gray, // 灰色
                    Main.rand.NextFloat(2.5f, 4.0f)); // 增大尺寸到2.5-4.0

                dust.noGravity = true;
                dust.fadeIn = 1.2f;
                dust.velocity *= 0.05f; // 再次降低速度以延长持续时间2倍（总共6倍）
                dust.scale *= 1.2f; // 增大尺寸
                dust.noLight = false; // 允许发光
            }

            // 创建向上飞升的灰尘粒子效果
            for (int i = 0; i < 45; i++) // 增加粒子数量到45个
            {
                float x = centerX * 16f + Main.rand.NextFloat(-width * 4f, width * 4f);
                float y = centerY * 16f;

                Dust dust = Dust.NewDustPerfect(new Microsoft.Xna.Framework.Vector2(x, y),
                    DustID.Smoke, // 烟雾粒子
                    new Microsoft.Xna.Framework.Vector2(0, -Main.rand.NextFloat(2f, 5f)), // 向上飞
                    100,
                    Microsoft.Xna.Framework.Color.LightGray, // 浅灰色
                    Main.rand.NextFloat(1.5f, 2.7f)); // 增大尺寸到1.5-2.7

                dust.noGravity = true;
                dust.velocity *= 0.05f; // 再次降低速度以延长持续时间2倍（总共6倍）
                dust.scale *= 1.2f; // 增大尺寸
                dust.noLight = false; // 允许发光
            }

            // 创建从建筑下方飞起的浓郁灰尘效果
            for (int i = 0; i < 60; i++) // 增加粒子数量到60个
            {
                // 在建筑底部区域生成粒子
                float x = startX * 16f + Main.rand.NextFloat(width * 16f);
                float y = (startY + height) * 16f + Main.rand.NextFloat(-10f, 10f); // 建筑底部

                // 粒子向上飞起，带有随机水平偏移
                float speedX = Main.rand.NextFloat(-2f, 2f);
                float speedY = -Main.rand.NextFloat(3f, 8f); // 向上飞起

                Dust dust = Dust.NewDustPerfect(new Microsoft.Xna.Framework.Vector2(x, y),
                    DustID.Smoke, // 烟雾粒子
                    new Microsoft.Xna.Framework.Vector2(speedX, speedY),
                    180, // 更高的alpha值，更浓郁
                    Microsoft.Xna.Framework.Color.DarkGray, // 深灰色
                    Main.rand.NextFloat(2.0f, 3.5f)); // 增大尺寸到2.0-3.5

                dust.noGravity = true;
                dust.fadeIn = 1.5f;
                dust.velocity *= 0.05f; // 再次降低速度以延长持续时间2倍（总共6倍）
                dust.scale *= 1.2f; // 增大尺寸
                dust.noLight = false; // 允许发光
            }

            // 添加生命水晶粒子效果
            for (int i = 0; i < 25; i++) // 生命水晶粒子
            {
                float x = centerX * 16f + Main.rand.NextFloat(-width * 8f, width * 8f);
                float y = centerY * 16f + Main.rand.NextFloat(-height * 4f, height * 4f);

                Dust dust = Dust.NewDustPerfect(new Microsoft.Xna.Framework.Vector2(x, y),
                    DustID.PinkCrystalShard, // 粉色水晶粒子
                    new Microsoft.Xna.Framework.Vector2(Main.rand.NextFloat(-1.5f, 1.5f), Main.rand.NextFloat(-1.5f, 1.5f)),
                    200,
                    Microsoft.Xna.Framework.Color.Pink, // 粉色
                    Main.rand.NextFloat(1.5f, 2.5f)); // 水晶尺寸

                dust.noGravity = true;
                dust.fadeIn = 0.8f;
                dust.velocity *= 0.05f;
                dust.scale *= 1.1f;
                dust.noLight = false;
            }

            // 添加金色光束效果（仅在最后一次升级时）
            for (int i = 0; i < 25; i++) // 增加光束粒子数量
            {
                // 在建筑上方生成光束
                float x = centerX * 16f + Main.rand.NextFloat(-width * 8f, width * 8f);
                float y = (startY - 20) * 16f; // 建筑上方

                // 光束向下移动
                float speedX = Main.rand.NextFloat(-0.5f, 0.5f);
                float speedY = Main.rand.NextFloat(2f, 6f); // 向下移动

                Dust dust = Dust.NewDustPerfect(new Microsoft.Xna.Framework.Vector2(x, y),
                    DustID.GoldFlame, // 金色火焰粒子
                    new Microsoft.Xna.Framework.Vector2(speedX, speedY),
                    200, // 高alpha值
                    Microsoft.Xna.Framework.Color.Gold, // 金色
                    Main.rand.NextFloat(1.8f, 3.0f)); // 光束尺寸

                dust.noGravity = true;
                dust.fadeIn = 0.8f;
                dust.velocity *= 0.05f; // 降低速度延长持续时间
                dust.scale *= 1.1f;
                dust.noLight = false;
            }
        }

        public override void PlaceInWorld(int i, int j, Item item)
        {
            LuxcinderWorld.deepLightTowerPlaced = true;
        }

        public override void KillMultiTile(int i, int j, int frameX, int frameY)
        {
            LuxcinderWorld.deepLightTowerPlaced = false;
        }
    }

    public class DeepLightTowerPhase04 : ModTile
    {
        private const int TileWidth = 36;
        private const int TileHeight = 27;

        public override void SetStaticDefaults()
        {
            Main.tileFrameImportant[Type] = true;
            Main.tileNoAttach[Type] = true;
            Main.tileLavaDeath[Type] = true;

            // 设置建筑尺寸
            TileObjectData.newTile.Width = TileWidth;
            TileObjectData.newTile.Height = TileHeight;
            TileObjectData.newTile.CoordinateHeights = new int[TileHeight];
            for (int i = 0; i < TileHeight; i++)
            {
                TileObjectData.newTile.CoordinateHeights[i] = 16;
            }

            TileObjectData.newTile.UsesCustomCanPlace = true;
            TileObjectData.newTile.CoordinateWidth = 16;
            TileObjectData.newTile.CoordinatePadding = 2;
            TileObjectData.newTile.Origin = new Terraria.DataStructures.Point16(18, 22);

            // 设置底部锚点，要求建筑下方必须有实心方块支撑（不允许浮空建造）
            TileObjectData.newTile.AnchorBottom = new AnchorData(
                AnchorType.SolidTile | AnchorType.SolidWithTop,
                TileObjectData.newTile.Width, // 整个宽度都需要支撑
                0);

            Main.tileSolid[Type] = false;
            Main.tileSolidTop[Type] = false;
            Main.tileBlockLight[Type] = false;

            // 阻止破坏此建筑下方的方块
            TileID.Sets.PreventsTileRemovalIfOnTopOfIt[Type] = true;

            TileObjectData.addTile(Type);

            AddMapEntry(new Microsoft.Xna.Framework.Color(50, 120, 200), CreateMapEntryName()); // 深蓝色 - 最终阶段
        }

        public override bool RightClick(int i, int j)
        {
            // 最终阶段，不进行升级
            return true;
        }

        public override void PlaceInWorld(int i, int j, Item item)
        {
            LuxcinderWorld.deepLightTowerPlaced = true;
        }

        public override void NumDust(int i, int j, bool fail, ref int num)
        {
            num = fail ? 1 : 3;
        }

        public override void KillMultiTile(int i, int j, int frameX, int frameY)
        {
            LuxcinderWorld.deepLightTowerPlaced = false;
        }
    }
}
