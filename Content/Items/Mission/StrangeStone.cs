using Terraria.Audio;
using Terraria.ModLoader;
using Luxcinder.Content.Tiles.Building.AncientDeepLightTeleportationGateA;
using Luxcinder.Content.NPCs;
using Terraria.GameContent;
using Luxcinder.Content.NPCs.Bosses.GolemScorpion;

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
            return base.CanUseItem(player);
        }

        public override bool? UseItem(Player player)
        {
            // 使用物品时，如果在遗迹附近则修复遗迹
            if (IsNearPortalRuins(player, out int ruinsTileX, out int ruinsTileY))
            {
                RepairPortalRuins(ruinsTileX, ruinsTileY);
                return true;
            }
            return base.UseItem(player);
        }

        /// <summary>
        /// 检测玩家是否在传送门遗迹附近
        /// </summary>
        private bool IsNearPortalRuins(Player player, out int ruinsTileX, out int ruinsTileY)
        {
            ruinsTileX = 0;
            ruinsTileY = 0;
            int ruinsTileType = ModContent.TileType<AncientDeepLightTeleportationGate_Broken>();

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
            int ruinsTileType = ModContent.TileType<AncientDeepLightTeleportationGate_Broken>();

            // 向左上搜索找到遗迹起点（添加边界检查）
            int startX = tileX;
            int startY = tileY;

            while (startX > 0 && Main.tile[startX - 1, tileY].HasTile && Main.tile[startX - 1, tileY].TileType == ruinsTileType)
                startX--;
            while (startY > 0 && Main.tile[startX, startY - 1] != null &&
                   Main.tile[startX, startY - 1].HasTile &&
                   Main.tile[startX, startY - 1].TileType == ruinsTileType)
                startY--;

            // 移除旧的遗迹
            for (int x = startX; x < startX + 48; x++)
            {
                for (int y = startY; y < startY + 25; y++)
                {
                    if (x >= 0 && x < Main.maxTilesX && y >= 0 && y < Main.maxTilesY)
                    {
                        WorldGen.KillTile(x, y, false, false, true);
                    }
                }
            }

            // 放置新的传送门（AncientDeepLightTeleportationGate 是 48x25，Origin 是 (24,22)）
            int portalType = ModContent.TileType<AncientDeepLightTeleportationGate>();
            // 放置坐标 = 新传送门左上角 + Origin
            int placeX = startX + 24; // Origin.X
            int placeY = startY + 22; // Origin.Y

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
                NetMessage.SendTileSquare(-1, startX, startY, 50, 27);
            }
        }
    }

    /// <summary>
    /// 奇怪的石头交互系统 - 处理自定义光标显示
    /// </summary>
    public class StrangeStoneInteractionSystem : ModSystem
    {
        // 如果为 true，则下一次 ModTile.RightClick 调用将被屏蔽（用于区分 Tip 右键行为）
        public static bool SuppressNextTileRightClick = false;
        // 动画状态
        private static float _tipAlpha = 0f; // 0..1
        private static int _hoverCounter = 0; // 连续帧计数
        private static bool _prevRightDown = false;

        public override void PostDrawInterface(SpriteBatch spriteBatch)
        {
            Player player = Main.LocalPlayer;

            // 鼠标覆盖的砖块
            int mouseTileX = (int)(Main.MouseWorld.X / 16f);
            int mouseTileY = (int)(Main.MouseWorld.Y / 16f);

            bool overRuins = false;
            int ruinsStartX = -1, ruinsStartY = -1;
            const int RuinsWidth = 48;
            const int RuinsHeight = 25;
            const int TileSizeLocal = 16;

            if (mouseTileX >= 0 && mouseTileX < Main.maxTilesX && mouseTileY >= 0 && mouseTileY < Main.maxTilesY)
            {
                Tile t = Main.tile[mouseTileX, mouseTileY];
                if (t != null && t.HasTile && t.TileType == ModContent.TileType<AncientDeepLightTeleportationGate_Broken>())
                {
                    overRuins = true;
                    // 找到遗迹左上角
                    int sx = mouseTileX;
                    int sy = mouseTileY;
                    while (sx > 0 && Main.tile[sx - 1, mouseTileY].HasTile && Main.tile[sx - 1, mouseTileY].TileType == ModContent.TileType<AncientDeepLightTeleportationGate_Broken>())
                        sx--;
                    while (sy > 0 && Main.tile[sx, sy - 1].HasTile && Main.tile[sx, sy - 1].TileType == ModContent.TileType<AncientDeepLightTeleportationGate_Broken>())
                        sy--;
                    ruinsStartX = sx;
                    ruinsStartY = sy;
                }
            }

            // 检查玩家与遗迹中心的距离（避免误触）
            bool withinPlayerRange = false;
            const float DisplayRange = 240f; // 像素阈值，可调整
            if (overRuins)
            {
                Vector2 ruinsCenter = new Vector2((ruinsStartX + RuinsWidth * 0.5f) * TileSizeLocal, (ruinsStartY + RuinsHeight * 0.5f) * TileSizeLocal);
                float dist = Vector2.Distance(ruinsCenter, player.Center);
                withinPlayerRange = dist <= DisplayRange;
            }
            const int requiredStone = 50;
            const int requiredWood = 30;
            if (player.CountItem(ItemID.StoneBlock) >= requiredStone && player.CountItem(ItemID.Wood) >= requiredWood && player.HasItem(ModContent.ItemType<StrangeStone>()))
            {
            }

            // 更新 hover 状态与 alpha（淡入淡出）
            if (overRuins && withinPlayerRange)
            {
                _hoverCounter++;
            }
            else
            {
                _hoverCounter = 0;
            }

            // 目标 alpha 基于是否 hover，并且渐变速度基于帧数
            float target = _hoverCounter > 0 ? 1f : 0f;
            float speed = 0.08f; // 渐变速度
            _tipAlpha = MathHelper.Clamp(MathHelper.Lerp(_tipAlpha, target, speed), 0f, 1f);

            if (_tipAlpha <= 0.01f)
                return;

            // 获取要绘制的纹理逻辑：
            // - 在世界未击败 StrangeStoneNPC 前，始终显示 Tip.png（并可右键召唤 NPC）
            // - 在世界已击败后：若材料足够则显示 Tip.png（准备就绪），否则显示 ClickToBuild02 并展示纵向材料列表与勾选
            Texture2D tex = null;
            int playerStone = player.CountItem(ItemID.StoneBlock);
            int playerWood = player.CountItem(ItemID.Wood);
            bool missingMaterials = playerStone < requiredStone || playerWood < requiredWood;

            // 解锁条件改为：玩家是否持有 StrangeStone
            bool hasStoneItem = player.HasItem(ModContent.ItemType<StrangeStone>());

            if (!hasStoneItem)
            {
                // 玩家未持有 StrangeStone：显示 Tip（并允许右键召唤 NPC）
                if (ModContent.HasAsset("Luxcinder/Assets/Textures/UI/Tip"))
                    tex = ModContent.Request<Texture2D>("Luxcinder/Assets/Textures/UI/Tip").Value;
            }
            else
            {
                // 玩家持有 StrangeStone：若材料足够显示 Tip（准备就绪），否则显示 ClickToBuild02
                if (!missingMaterials)
                {
                    // 当材料齐全时优先显示 ClickToBuild（若不存在则回退到 Tip）
                    if (ModContent.HasAsset("Luxcinder/Assets/Textures/UI/ClickToBuild"))
                        tex = ModContent.Request<Texture2D>("Luxcinder/Assets/Textures/UI/ClickToBuild").Value;
                    else if (ModContent.HasAsset("Luxcinder/Assets/Textures/UI/Tip"))
                        tex = ModContent.Request<Texture2D>("Luxcinder/Assets/Textures/UI/Tip").Value;
                }
                else
                {
                    if (ModContent.HasAsset("Luxcinder/Assets/Textures/UI/ClickToBuild02"))
                        tex = ModContent.Request<Texture2D>("Luxcinder/Assets/Textures/UI/ClickToBuild02").Value;
                    else if (ModContent.HasAsset("Luxcinder/Assets/Textures/UI/Tip"))
                        tex = ModContent.Request<Texture2D>("Luxcinder/Assets/Textures/UI/Tip").Value;
                }
            }

            if (tex == null)
                return;

            // 动画缩放（轻微呼吸效果）
            float pulse = 1f + 0.08f * (float)Math.Sin(Main.GameUpdateCount / 12f);
            float scale = 1f * pulse * (0.6f + 0.4f * _tipAlpha);

            // 偏移改为右下角更远一些，避免与鼠标指针重叠
            Vector2 drawPos = Main.MouseScreen + new Vector2(32, 32);
            Color color = Color.White * _tipAlpha;
            Vector2 origin = new Vector2(tex.Width / 2f, tex.Height / 2f);

            spriteBatch.Draw(tex, drawPos, null, color, 0f, origin, scale, SpriteEffects.None, 0f);
            // 如果使用 ClickToBuild02（或玩家未集齐材料），在图标下方绘制石块和木材图标与剩余数量（纵向、放大）
            if (hasStoneItem && missingMaterials && ModContent.HasAsset("Luxcinder/Assets/Textures/UI/ClickToBuild02"))
            {
                // 准备物品纹理
                Texture2D stoneTex = TextureAssets.Item[ItemID.StoneBlock].Value;
                Texture2D woodTex = TextureAssets.Item[ItemID.Wood].Value;

                float iconScale = 1.2f; // 放大
                float spacingY = 40f;
                // 下方起始 Y（第一个图标）
                float iconsStartY = drawPos.Y + (tex.Height * scale) / 2f + 12f;
                // 图标 X（靠左）和文本 X（图标右侧）
                float iconX = drawPos.X - 24f;
                float textX = iconX + 28f;

                if (stoneTex != null)
                    spriteBatch.Draw(stoneTex, new Vector2(iconX, iconsStartY), null, Color.White * _tipAlpha, 0f, new Vector2(stoneTex.Width / 2f, stoneTex.Height / 2f), iconScale, SpriteEffects.None, 0f);
                if (woodTex != null)
                    spriteBatch.Draw(woodTex, new Vector2(iconX, iconsStartY + spacingY), null, Color.White * _tipAlpha, 0f, new Vector2(woodTex.Width / 2f, woodTex.Height / 2f), iconScale, SpriteEffects.None, 0f);

                int needStone = System.Math.Max(0, requiredStone - playerStone);
                int needWood = System.Math.Max(0, requiredWood - playerWood);

                string stoneText = needStone > 0 ? $"还需: {needStone}" : $"已: {playerStone}";
                string woodText = needWood > 0 ? $"还需: {needWood}" : $"已: {playerWood}";

                Utils.DrawBorderStringFourWay(spriteBatch, Terraria.GameContent.FontAssets.MouseText.Value, stoneText, textX, iconsStartY - 6f, Color.White * _tipAlpha, Color.Black * 0.6f, new Microsoft.Xna.Framework.Vector2(0f, 0.5f), 0.9f);
                Utils.DrawBorderStringFourWay(spriteBatch, Terraria.GameContent.FontAssets.MouseText.Value, woodText, textX, iconsStartY + spacingY - 6f, Color.White * _tipAlpha, Color.Black * 0.6f, new Microsoft.Xna.Framework.Vector2(0f, 0.5f), 0.9f);

                // 勾选贴图
                Texture2D tickTex = null;
                if (ModContent.HasAsset("Luxcinder/Assets/Textures/UI/Tick"))
                    tickTex = ModContent.Request<Texture2D>("Luxcinder/Assets/Textures/UI/Tick").Value;

                if (tickTex != null)
                {
                    Vector2 stoneSize = Terraria.GameContent.FontAssets.MouseText.Value.MeasureString(stoneText);
                    Vector2 woodSize = Terraria.GameContent.FontAssets.MouseText.Value.MeasureString(woodText);
                    float tickScale = 0.8f;
                    float tickOffsetX = textX + Math.Max(stoneSize.X, woodSize.X) + 12f;
                    if (needStone <= 0)
                        spriteBatch.Draw(tickTex, new Vector2(tickOffsetX, iconsStartY - 6f), null, Color.White * _tipAlpha, 0f, new Vector2(tickTex.Width / 2f, tickTex.Height / 2f), tickScale, SpriteEffects.None, 0f);
                    if (needWood <= 0)
                        spriteBatch.Draw(tickTex, new Vector2(tickOffsetX, iconsStartY + spacingY - 6f), null, Color.White * _tipAlpha, 0f, new Vector2(tickTex.Width / 2f, tickTex.Height / 2f), tickScale, SpriteEffects.None, 0f);
                }
            }
            // 检测鼠标右键按下边沿以召唤 StrangeStoneNPC
            bool rightDown = Main.mouseRight && Main.hasFocus;

            // 在检测NPC生成之前，先检查世界中是否已有该 NPC（优先阻止）
            if (NPC.AnyNPCs(ModContent.NPCType<GolemScorpion>()))
            {
                _prevRightDown = rightDown;
                return;
            }

            // 若 portal 已修复且鼠标不在遗迹上，则阻止
            if (LuxcinderWorld.portalRepaired && !overRuins)
            {
                _prevRightDown = rightDown;
                return;
            }

            // 右键行为：当玩家不持有 StrangeStone（显示 Tip）时，右键召唤 NPC；持有 StrangeStone 时不召唤
            if (rightDown && !_prevRightDown && overRuins && withinPlayerRange)
            {
                if (!hasStoneItem)
                {
                    SuppressNextTileRightClick = true;
                    Vector2 ruinsCenter = new Vector2((ruinsStartX + RuinsWidth * 0.5f) * TileSizeLocal, (ruinsStartY + RuinsHeight * 0.5f) * TileSizeLocal);
                    Vector2 spawnPos = ruinsCenter + new Vector2(Main.rand.Next(-200, 200), Main.rand.Next(-100, 50));

                    int npcIndex = NPC.NewNPC(new Terraria.DataStructures.EntitySource_Misc("Luxcinder"), (int)spawnPos.X, (int)spawnPos.Y, ModContent.NPCType<GolemScorpion>());
                    if (Main.netMode == NetmodeID.Server && npcIndex < Main.maxNPCs)
                    {
                        NetMessage.SendData(MessageID.SyncNPC, -1, -1, null, npcIndex);
                    }

                    SoundEngine.PlaySound(SoundID.Roar, player.Center);
                }
            }

            _prevRightDown = rightDown;
        }

        private bool IsNearPortalRuins(Player player)
        {
            int ruinsTileType = ModContent.TileType<AncientDeepLightTeleportationGate_Broken>();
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
