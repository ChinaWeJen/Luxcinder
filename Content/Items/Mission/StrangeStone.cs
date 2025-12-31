using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ObjectData;
using Luxcinder.Content.Tiles.Building;
using Luxcinder.Content.NPCs.Siay;

namespace Luxcinder.Content.Items.Mission
{
    /// <summary>
    /// 奇怪的石头 - 传送门修复任务物品
    /// 右键点击传送门遗迹可将其修复为传送门
    /// </summary>
    public class StrangeStone : ModItem
    {
        // 遗迹检测范围（像素）
        private const float RuinsInteractRange = 160f;

        public override void SetDefaults()
        {
            Item.width = 24;
            Item.height = 24;
            Item.maxStack = 1;
            Item.value = Item.sellPrice(silver: 50);
            Item.rare = ItemRarityID.Blue;
            Item.useStyle = ItemUseStyleID.HoldUp;
            Item.useTime = 30;
            Item.useAnimation = 30;
            Item.useTurn = true;
        }

        public override bool AltFunctionUse(Player player)
        {
            return true; // 允许右键使用
        }

        public override bool CanUseItem(Player player)
        {
            // 只有右键才能使用
            if (player.altFunctionUse != 2)
                return false;

            // 检测是否在传送门遗迹附近
            return IsNearPortalRuins(player, out _, out _);
        }

        public override bool? UseItem(Player player)
        {
            if (player.altFunctionUse != 2)
                return false;

            // 检测并修复传送门遗迹
            if (IsNearPortalRuins(player, out int ruinsTileX, out int ruinsTileY))
            {
                RepairPortalRuins(ruinsTileX, ruinsTileY);

                // 播放建造音效
                SoundEngine.PlaySound(new SoundStyle("Luxcinder/Assets/Sounds/Build"), player.Center);

                // 消耗物品
                Item.stack--;

                // 设置世界进度
                LuxcinderWorld.portalRepaired = true;

                return true;
            }

            return false;
        }

        /// <summary>
        /// 检测玩家是否在传送门遗迹附近
        /// </summary>
        private bool IsNearPortalRuins(Player player, out int ruinsTileX, out int ruinsTileY)
        {
            ruinsTileX = 0;
            ruinsTileY = 0;
            int ruinsTileType = ModContent.TileType<AshPortalRuins>();

            int searchRadius = 10; // 搜索半径（砖块）
            int playerTileX = (int)(player.Center.X / 16);
            int playerTileY = (int)(player.Center.Y / 16);

            for (int x = playerTileX - searchRadius; x < playerTileX + searchRadius; x++)
            {
                for (int y = playerTileY - searchRadius; y < playerTileY + searchRadius; y++)
                {
                    if (x < 0 || x >= Main.maxTilesX || y < 0 || y >= Main.maxTilesY)
                        continue;

                    Tile tile = Main.tile[x, y];
                    if (tile.HasTile && tile.TileType == ruinsTileType)
                    {
                        ruinsTileX = x;
                        ruinsTileY = y;
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>
        /// 修复传送门遗迹，将其替换为传送门
        /// </summary>
        private void RepairPortalRuins(int tileX, int tileY)
        {
            // 找到遗迹的左上角
            int ruinsTileType = ModContent.TileType<AshPortalRuins>();

            // 向左上搜索找到遗迹起点
            int startX = tileX;
            int startY = tileY;

            while (startX > 0 && Main.tile[startX - 1, tileY].HasTile && Main.tile[startX - 1, tileY].TileType == ruinsTileType)
                startX--;
            while (startY > 0 && Main.tile[startX, startY - 1].HasTile && Main.tile[startX, startY - 1].TileType == ruinsTileType)
                startY--;

            // 移除旧的遗迹
            for (int x = startX; x < startX + 22; x++)
            {
                for (int y = startY; y < startY + 12; y++)
                {
                    if (x >= 0 && x < Main.maxTilesX && y >= 0 && y < Main.maxTilesY)
                    {
                        WorldGen.KillTile(x, y, false, false, true);
                    }
                }
            }

            // 放置新的传送门（AshPortal 是 22x12，Origin 是 (11,11)）
            int portalType = ModContent.TileType<AshPortalInactive>();
            // 放置坐标 = 新传送门左上角 + Origin
            int placeX = startX + 11; // Origin.X
            int placeY = startY + 11; // Origin.Y

            // 使用 PlaceObject 更可靠地放置多砖块结构
            bool placed = TileObject.CanPlace(placeX, placeY, portalType, 0, 0, out TileObject objectData, false);
            if (placed)
            {
                TileObject.Place(objectData);
            }
            else
            {
                // 备用方案：强制放置
                WorldGen.PlaceTile(placeX, placeY, portalType, true, true);
            }

            // 同步网络
            if (Main.netMode != NetmodeID.SinglePlayer)
            {
                NetMessage.SendTileSquare(-1, startX, startY, 25, 15);
            }
        }
    }

    /// <summary>
    /// 奇怪的石头交互系统 - 处理自定义光标显示
    /// </summary>
    public class StrangeStoneInteractionSystem : ModSystem
    {
        public override void PostDrawInterface(SpriteBatch spriteBatch)
        {
            Player player = Main.LocalPlayer;

            // 检查玩家是否手持奇怪的石头
            if (player.HeldItem.type != ModContent.ItemType<StrangeStone>())
                return;

            // 检查是否在传送门遗迹附近
            if (!IsNearPortalRuins(player))
                return;

            // 显示自定义光标
            if (ModContent.HasAsset("Luxcinder/Assets/Textures/UI/ClickToBuild"))
            {
                Texture2D cursorTexture = ModContent.Request<Texture2D>("Luxcinder/Assets/Textures/UI/ClickToBuild").Value;
                Vector2 cursorPos = Main.MouseScreen + new Vector2(16, 16);
                spriteBatch.Draw(cursorTexture, cursorPos, Color.White);
            }
        }

        private bool IsNearPortalRuins(Player player)
        {
            int ruinsTileType = ModContent.TileType<AshPortalRuins>();
            int searchRadius = 10;
            int playerTileX = (int)(player.Center.X / 16);
            int playerTileY = (int)(player.Center.Y / 16);

            for (int x = playerTileX - searchRadius; x < playerTileX + searchRadius; x++)
            {
                for (int y = playerTileY - searchRadius; y < playerTileY + searchRadius; y++)
                {
                    if (x < 0 || x >= Main.maxTilesX || y < 0 || y >= Main.maxTilesY)
                        continue;

                    Tile tile = Main.tile[x, y];
                    if (tile.HasTile && tile.TileType == ruinsTileType)
                        return true;
                }
            }

            return false;
        }
    }
}
