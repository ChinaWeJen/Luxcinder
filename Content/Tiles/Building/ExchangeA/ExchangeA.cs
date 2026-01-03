using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ObjectData;
using Terraria.ID;
using Terraria.Audio;
using Luxcinder;

namespace Luxcinder.Content.Tiles.Building.ExchangeA
{
    /// <summary>
    /// 交换台第一阶段 - 基础阶段
    /// 这是交换台的初始形态，玩家需要先放置这个基础版本才能进行升级
    /// 外观为简单的木制结构
    /// </summary>
    public class ExchangeA01 : ModTile
    {
        // 定义建筑尺寸：宽13格，高10格（每格16像素）
        private const int TileWidth = 13;
        private const int TileHeight = 10;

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
            TileObjectData.newTile.Width = 13;
            TileObjectData.newTile.Height = 10;
            
            // 设置每行的高度
            TileObjectData.newTile.CoordinateHeights = new int[10];
            for (int i = 0; i < 10; i++)
            {
                TileObjectData.newTile.CoordinateHeights[i] = 16;
            }
            
            // 启用自定义放置逻辑
            TileObjectData.newTile.UsesCustomCanPlace = true;
            
            // 设置瓦片宽度和间距
            TileObjectData.newTile.CoordinateWidth = 16;
            TileObjectData.newTile.CoordinatePadding = 2;
            
            // 添加额外的样式设置以确保贴图正确显示
            TileObjectData.newTile.StyleHorizontal = true;
            TileObjectData.newTile.StyleMultiplier = 1;
            TileObjectData.newTile.StyleWrapLimit = 1;
            TileObjectData.newTile.StyleLineSkip = 0;
            
            // 设置建筑的原点（基于13x10格计算）
            // 13格宽的建筑，中心在第6格（从0开始计数）
            // 10格高的建筑，底部中心在第9格
            TileObjectData.newTile.Origin = new Terraria.DataStructures.Point16(6, 9);
            
            // 设置物理属性
            Main.tileSolid[Type] = false;
            Main.tileSolidTop[Type] = false;
            Main.tileBlockLight[Type] = false;
            
            // 将建筑数据添加到游戏中
            TileObjectData.addTile(Type);
            
            // 在地图上显示为棕色
            AddMapEntry(new Microsoft.Xna.Framework.Color(150, 100, 50), CreateMapEntryName());
            
            // 指定贴图
            string className = GetType().Name;
            string texturePath = $"Luxcinder/Content/Tiles/Building/ExchangeA/{className}";
            
            // 确保在模组加载时请求纹理
            ModContent.Request<Texture2D>(texturePath);
        }

        /// <summary>
        /// 处理玩家右键点击建筑的逻辑
        /// </summary>
        public override bool RightClick(int i, int j)
        {
            Player player = Main.LocalPlayer;
            
            // 找到建筑的左上角
            int startX = i;
            int startY = j;
            int tileType = Type;

            while (startX > 0 && Main.tile[startX - 1, j].HasTile && Main.tile[startX - 1, j].TileType == tileType)
                startX--;
            while (startY > 0 && Main.tile[startX, startY - 1].HasTile && Main.tile[startX, startY - 1].TileType == tileType)
                startY--;

            // 检查升级材料（20个木材）
            const int requiredWood = 20;
            int haveWood = player.CountItem(ItemID.Wood);

            if (haveWood < requiredWood)
            {
                return true; // 材料不够，不升级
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

            // 移除旧建筑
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

            // 放置新建筑（ExchangeA02）
            int newTileType = ModContent.TileType<ExchangeA02>();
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

            // 播放音效
            SoundEngine.PlaySound(new SoundStyle("Luxcinder/Assets/Sounds/Build"), player.Center);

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
            // 计算建筑的中心位置
            int centerX = startX + width / 2;
            int centerY = startY + height / 2;
            
            // 创建木屑效果
            for (int i = 0; i < 30; i++)
            {
                float x = startX * 16f + Main.rand.NextFloat(width * 16f);
                float y = startY * 16f + Main.rand.NextFloat(height * 16f);
                
                Dust dust = Dust.NewDustPerfect(new Microsoft.Xna.Framework.Vector2(x, y), 
                    DustID.WoodFurniture, // 木屑粒子
                    new Microsoft.Xna.Framework.Vector2(Main.rand.NextFloat(-2f, 2f), Main.rand.NextFloat(-2f, 2f)), 
                    100, 
                    Microsoft.Xna.Framework.Color.SaddleBrown, // 棕色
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
                
                Dust dust = Dust.NewDustPerfect(new Microsoft.Xna.Framework.Vector2(x, y), 
                    DustID.Smoke, // 烟雾粒子
                    new Microsoft.Xna.Framework.Vector2(0, -Main.rand.NextFloat(1f, 3f)), // 向上飞
                    100, 
                    Microsoft.Xna.Framework.Color.LightGray, // 浅灰色
                    Main.rand.NextFloat(1.0f, 1.8f));
                
                dust.noGravity = true;
                dust.velocity *= 0.05f;
                dust.scale *= 1.0f;
                dust.noLight = false;
            }
        }
    }

    public class ExchangeA02 : ModTile
    {
        private const int TileWidth = 13;
        private const int TileHeight = 10;

        public override void SetStaticDefaults()
        {
            Main.tileFrameImportant[Type] = true;
            Main.tileNoAttach[Type] = true;
            Main.tileLavaDeath[Type] = true;
            
            TileObjectData.newTile.Width = 13;
            TileObjectData.newTile.Height = 10;
            TileObjectData.newTile.CoordinateHeights = new int[10];
            for (int i = 0; i < 10; i++)
            {
                TileObjectData.newTile.CoordinateHeights[i] = 16;
            }
            
            TileObjectData.newTile.UsesCustomCanPlace = true;
            TileObjectData.newTile.CoordinateWidth = 16;
            TileObjectData.newTile.CoordinatePadding = 2;
            
            TileObjectData.newTile.StyleHorizontal = true;
            TileObjectData.newTile.StyleMultiplier = 1;
            TileObjectData.newTile.StyleWrapLimit = 1;
            TileObjectData.newTile.StyleLineSkip = 0;
            
            TileObjectData.newTile.Origin = new Terraria.DataStructures.Point16(6, 9);
            
            Main.tileSolid[Type] = false;
            Main.tileSolidTop[Type] = false;
            Main.tileBlockLight[Type] = false;
            
            TileObjectData.addTile(Type);
            
            AddMapEntry(new Microsoft.Xna.Framework.Color(100, 150, 50), CreateMapEntryName());
            
            // 指定贴图
            string className = GetType().Name;
            string texturePath = $"Luxcinder/Content/Tiles/Building/ExchangeA/{className}";
            
            // 确保在模组加载时请求纹理
            ModContent.Request<Texture2D>(texturePath);
        }

        public override bool RightClick(int i, int j)
        {
            Player player = Main.LocalPlayer;
            
            // 找到建筑的左上角
            int startX = i;
            int startY = j;
            int tileType = Type;

            while (startX > 0 && Main.tile[startX - 1, j].HasTile && Main.tile[startX - 1, j].TileType == tileType)
                startX--;
            while (startY > 0 && Main.tile[startX, startY - 1].HasTile && Main.tile[startX, startY - 1].TileType == tileType)
                startY--;

            // 检查升级材料（20个木材）
            const int requiredWood = 20;
            int haveWood = player.CountItem(ItemID.Wood);

            if (haveWood < requiredWood)
            {
                return true;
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

            // 移除旧建筑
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

            // 放置新建筑（ExchangeA03）
            int newTileType = ModContent.TileType<ExchangeA03>();
            int placeX = startX + 6;
            int placeY = startY + 9;

            bool placed = TileObject.CanPlace(placeX, placeY, newTileType, 0, 0, out TileObject objectData, false);
            if (placed)
            {
                TileObject.Place(objectData);
            }
            else
            {
                WorldGen.PlaceTile(placeX, placeY, newTileType, true, true);
            }

            SoundEngine.PlaySound(new SoundStyle("Luxcinder/Assets/Sounds/Build"), player.Center);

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
            // 计算建筑的中心位置
            int centerX = startX + width / 2;
            int centerY = startY + height / 2;
            
            // 创建木屑效果
            for (int i = 0; i < 30; i++)
            {
                float x = startX * 16f + Main.rand.NextFloat(width * 16f);
                float y = startY * 16f + Main.rand.NextFloat(height * 16f);
                
                Dust dust = Dust.NewDustPerfect(new Microsoft.Xna.Framework.Vector2(x, y), 
                    DustID.WoodFurniture, // 木屑粒子
                    new Microsoft.Xna.Framework.Vector2(Main.rand.NextFloat(-2f, 2f), Main.rand.NextFloat(-2f, 2f)), 
                    100, 
                    Microsoft.Xna.Framework.Color.SaddleBrown, // 棕色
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
                
                Dust dust = Dust.NewDustPerfect(new Microsoft.Xna.Framework.Vector2(x, y), 
                    DustID.Smoke, // 烟雾粒子
                    new Microsoft.Xna.Framework.Vector2(0, -Main.rand.NextFloat(1f, 3f)), // 向上飞
                    100, 
                    Microsoft.Xna.Framework.Color.LightGray, // 浅灰色
                    Main.rand.NextFloat(1.0f, 1.8f));
                
                dust.noGravity = true;
                dust.velocity *= 0.05f;
                dust.scale *= 1.0f;
                dust.noLight = false;
            }
            
            // 添加金属光泽效果
            for (int i = 0; i < 15; i++)
            {
                float x = centerX * 16f + Main.rand.NextFloat(-width * 3f, width * 3f);
                float y = centerY * 16f + Main.rand.NextFloat(-height * 2f, height * 2f);
                
                Dust dust = Dust.NewDustPerfect(new Microsoft.Xna.Framework.Vector2(x, y), 
                    DustID.SilverFlame, // 银色火焰粒子
                    new Microsoft.Xna.Framework.Vector2(Main.rand.NextFloat(-1f, 1f), Main.rand.NextFloat(-1f, 1f)), 
                    150, 
                    Microsoft.Xna.Framework.Color.Silver, // 银色
                    Main.rand.NextFloat(1.0f, 1.5f));
                
                dust.noGravity = true;
                dust.fadeIn = 0.6f;
                dust.velocity *= 0.05f;
                dust.scale *= 1.1f;
                dust.noLight = false;
            }
        }
    }

    public class ExchangeA03 : ModTile
    {
        private const int TileWidth = 13;
        private const int TileHeight = 10;

        public override void SetStaticDefaults()
        {
            Main.tileFrameImportant[Type] = true;
            Main.tileNoAttach[Type] = true;
            Main.tileLavaDeath[Type] = true;
            
            TileObjectData.newTile.Width = 13;
            TileObjectData.newTile.Height = 10;
            TileObjectData.newTile.CoordinateHeights = new int[10];
            for (int i = 0; i < 10; i++)
            {
                TileObjectData.newTile.CoordinateHeights[i] = 16;
            }
            
            TileObjectData.newTile.UsesCustomCanPlace = true;
            TileObjectData.newTile.CoordinateWidth = 16;
            TileObjectData.newTile.CoordinatePadding = 2;
            
            TileObjectData.newTile.StyleHorizontal = true;
            TileObjectData.newTile.StyleMultiplier = 1;
            TileObjectData.newTile.StyleWrapLimit = 1;
            TileObjectData.newTile.StyleLineSkip = 0;
            
            TileObjectData.newTile.Origin = new Terraria.DataStructures.Point16(6, 9);
            
            Main.tileSolid[Type] = false;
            Main.tileSolidTop[Type] = false;
            Main.tileBlockLight[Type] = false;
            
            TileObjectData.addTile(Type);
            
            AddMapEntry(new Microsoft.Xna.Framework.Color(50, 150, 100), CreateMapEntryName());
            
            // 指定贴图
            string className = GetType().Name;
            string texturePath = $"Luxcinder/Content/Tiles/Building/ExchangeA/{className}";
            
            // 确保在模组加载时请求纹理
            ModContent.Request<Texture2D>(texturePath);
        }

        public override bool RightClick(int i, int j)
        {
            Player player = Main.LocalPlayer;
            
            // 找到建筑的左上角
            int startX = i;
            int startY = j;
            int tileType = Type;

            while (startX > 0 && Main.tile[startX - 1, j].HasTile && Main.tile[startX - 1, j].TileType == tileType)
                startX--;
            while (startY > 0 && Main.tile[startX, startY - 1].HasTile && Main.tile[startX, startY - 1].TileType == tileType)
                startY--;

            // 检查升级材料（20个木材）
            const int requiredWood = 20;
            int haveWood = player.CountItem(ItemID.Wood);

            if (haveWood < requiredWood)
            {
                return true;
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

            // 移除旧建筑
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

            // 放置新建筑（ExchangeA04 - 最终阶段）
            int newTileType = ModContent.TileType<ExchangeA04>();
            int placeX = startX + 6;
            int placeY = startY + 9;

            bool placed = TileObject.CanPlace(placeX, placeY, newTileType, 0, 0, out TileObject objectData, false);
            if (placed)
            {
                TileObject.Place(objectData);
            }
            else
            {
                WorldGen.PlaceTile(placeX, placeY, newTileType, true, true);
            }

            // 播放音效
            SoundEngine.PlaySound(new SoundStyle("Luxcinder/Assets/Sounds/Building/Build01") with { Volume = 1.25f, Pitch = 0.2f }, player.Center);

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
            // 计算建筑的中心位置
            int centerX = startX + width / 2;
            int centerY = startY + height / 2;
            
            // 创建木屑效果
            for (int i = 0; i < 30; i++)
            {
                float x = startX * 16f + Main.rand.NextFloat(width * 16f);
                float y = startY * 16f + Main.rand.NextFloat(height * 16f);
                
                Dust dust = Dust.NewDustPerfect(new Microsoft.Xna.Framework.Vector2(x, y), 
                    DustID.WoodFurniture, // 木屑粒子
                    new Microsoft.Xna.Framework.Vector2(Main.rand.NextFloat(-2f, 2f), Main.rand.NextFloat(-2f, 2f)), 
                    100, 
                    Microsoft.Xna.Framework.Color.SaddleBrown, // 棕色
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
                
                Dust dust = Dust.NewDustPerfect(new Microsoft.Xna.Framework.Vector2(x, y), 
                    DustID.Smoke, // 烟雾粒子
                    new Microsoft.Xna.Framework.Vector2(0, -Main.rand.NextFloat(1f, 3f)), // 向上飞
                    100, 
                    Microsoft.Xna.Framework.Color.LightGray, // 浅灰色
                    Main.rand.NextFloat(1.0f, 1.8f));
                
                dust.noGravity = true;
                dust.velocity *= 0.05f;
                dust.scale *= 1.0f;
                dust.noLight = false;
            }
            
            // 添加金色光束效果
            for (int i = 0; i < 15; i++)
            {
                float x = centerX * 16f + Main.rand.NextFloat(-width * 4f, width * 4f);
                float y = centerY * 16f + Main.rand.NextFloat(-height * 2f, height * 2f);
                
                Dust dust = Dust.NewDustPerfect(new Microsoft.Xna.Framework.Vector2(x, y), 
                    DustID.GoldFlame, // 金色火焰粒子
                    new Microsoft.Xna.Framework.Vector2(Main.rand.NextFloat(-1f, 1f), Main.rand.NextFloat(-1f, 1f)), 
                    150, 
                    Microsoft.Xna.Framework.Color.Gold, // 金色
                    Main.rand.NextFloat(1.0f, 1.8f));
                
                dust.noGravity = true;
                dust.fadeIn = 0.8f;
                dust.velocity *= 0.05f;
                dust.scale *= 1.2f;
                dust.noLight = false;
            }
        }
    }

    public class ExchangeA04 : ModTile
    {
        private const int TileWidth = 13;
        private const int TileHeight = 10;

        public override void SetStaticDefaults()
        {
            Main.tileFrameImportant[Type] = true;
            Main.tileNoAttach[Type] = true;
            Main.tileLavaDeath[Type] = true;
            
            TileObjectData.newTile.Width = 13;
            TileObjectData.newTile.Height = 10;
            TileObjectData.newTile.CoordinateHeights = new int[10];
            for (int i = 0; i < 10; i++)
            {
                TileObjectData.newTile.CoordinateHeights[i] = 16;
            }
            
            TileObjectData.newTile.UsesCustomCanPlace = true;
            TileObjectData.newTile.CoordinateWidth = 16;
            TileObjectData.newTile.CoordinatePadding = 2;
            
            TileObjectData.newTile.StyleHorizontal = true;
            TileObjectData.newTile.StyleMultiplier = 1;
            TileObjectData.newTile.StyleWrapLimit = 1;
            TileObjectData.newTile.StyleLineSkip = 0;
            
            TileObjectData.newTile.Origin = new Terraria.DataStructures.Point16(6, 9);
            
            Main.tileSolid[Type] = false;
            Main.tileSolidTop[Type] = false;
            Main.tileBlockLight[Type] = false;
            
            TileObjectData.addTile(Type);
            
            AddMapEntry(new Microsoft.Xna.Framework.Color(50, 100, 150), CreateMapEntryName());
            
            // 指定贴图
            string className = GetType().Name;
            string texturePath = $"Luxcinder/Content/Tiles/Building/ExchangeA/{className}";
            
            // 确保在模组加载时请求纹理
            ModContent.Request<Texture2D>(texturePath);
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

        public override void NumDust(int i, int j, bool fail, ref int num)
        {
            num = fail ? 1 : 3;
        }

        public override void KillMultiTile(int i, int j, int frameX, int frameY)
        {
            // 可以在这里添加摧毁时的特殊效果
        }
    }
}