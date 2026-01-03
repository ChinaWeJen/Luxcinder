using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.Localization;

namespace Luxcinder.Content.Tiles.Building.DeepLightTowerA
{
    /// <summary>
    /// 深光塔交互系统 - 处理自定义光标显示和升级提示
    /// </summary>
    public class DeepLightTowerInteractionSystem : ModSystem
    {
        // 动画状态
        private static float _tipAlpha = 0f; // 0..1
        private static int _hoverCounter = 0; // 连续帧计数
        private static bool _prevRightDown = false;
        
        // 塔的尺寸常量
        private const int TowerWidth = 36;
        private const int TowerHeight = 27;
        private const int TileSize = 16;

        public override void PostDrawInterface(SpriteBatch spriteBatch)
        {
            Player player = Main.LocalPlayer;

            // 鼠标覆盖的砖块
            int mouseTileX = (int)(Main.MouseWorld.X / 16f);
            int mouseTileY = (int)(Main.MouseWorld.Y / 16f);

            bool overTower = false;
            int towerStartX = -1, towerStartY = -1;
            int towerType = -1;

            if (mouseTileX >= 0 && mouseTileX < Main.maxTilesX && mouseTileY >= 0 && mouseTileY < Main.maxTilesY)
            {
                Tile t = Main.tile[mouseTileX, mouseTileY];
                if (t != null && t.HasTile)
                {
                    // 检查是否是深光塔的任意阶段
                    if (t.TileType == ModContent.TileType<DeepLightTowerPhase01>() ||
                        t.TileType == ModContent.TileType<DeepLightTowerPhase02>() ||
                        t.TileType == ModContent.TileType<DeepLightTowerPhase03>() ||
                        t.TileType == ModContent.TileType<DeepLightTowerPhase04>())
                    {
                        overTower = true;
                        towerType = t.TileType;
                        
                        // 找到塔的左上角
                        int sx = mouseTileX;
                        int sy = mouseTileY;
                        
                        // 向左搜索
                        while (sx > 0 && Main.tile[sx - 1, mouseTileY].HasTile && 
                               IsTowerTile(Main.tile[sx - 1, mouseTileY].TileType))
                            sx--;
                        
                        // 向上搜索
                        while (sy > 0 && Main.tile[sx, sy - 1].HasTile && 
                               IsTowerTile(Main.tile[sx, sy - 1].TileType))
                            sy--;
                        
                        towerStartX = sx;
                        towerStartY = sy;
                    }
                }
            }

            // 检查玩家与塔中心的距离
            bool withinPlayerRange = false;
            const float DisplayRange = 300f; // 像素阈值
            if (overTower)
            {
                Vector2 towerCenter = new Vector2((towerStartX + TowerWidth * 0.5f) * TileSize, 
                                                  (towerStartY + TowerHeight * 0.5f) * TileSize);
                float dist = Vector2.Distance(towerCenter, player.Center);
                withinPlayerRange = dist <= DisplayRange;
            }

            // 检查升级条件（根据塔的阶段）
            bool hasEnoughMaterials = false;
            string requiredMaterialsText = "";
            
            if (overTower && towerType != ModContent.TileType<DeepLightTowerPhase04>())
            {
                (hasEnoughMaterials, requiredMaterialsText) = CheckUpgradeRequirements(player, towerType);
            }
            
            // 检查是否可以升级（当前塔不是最终阶段）
            bool canUpgrade = overTower && towerType != ModContent.TileType<DeepLightTowerPhase04>();

            // 更新 hover 状态与 alpha（淡入淡出）
            if (overTower && withinPlayerRange && canUpgrade)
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

            // 获取要绘制的纹理
            Texture2D tex = null;
            
            if (hasEnoughMaterials && canUpgrade)
            {
                // 材料齐全，可以升级
                if (ModContent.HasAsset("Luxcinder/Assets/Textures/UI/ClickToBuild"))
                    tex = ModContent.Request<Texture2D>("Luxcinder/Assets/Textures/UI/ClickToBuild").Value;
                else if (ModContent.HasAsset("Luxcinder/Assets/Textures/UI/Tip"))
                    tex = ModContent.Request<Texture2D>("Luxcinder/Assets/Textures/UI/Tip").Value;
            }
            else if (canUpgrade)
            {
                // 材料不足
                if (ModContent.HasAsset("Luxcinder/Assets/Textures/UI/ClickToBuild02"))
                    tex = ModContent.Request<Texture2D>("Luxcinder/Assets/Textures/UI/ClickToBuild02").Value;
                else if (ModContent.HasAsset("Luxcinder/Assets/Textures/UI/Tip"))
                    tex = ModContent.Request<Texture2D>("Luxcinder/Assets/Textures/UI/Tip").Value;
            }

            if (tex == null)
                return;

            // 动画缩放（轻微呼吸效果）
            float pulse = 1f + 0.08f * (float)System.Math.Sin(Main.GameUpdateCount / 12f);
            float scale = 1f * pulse * (0.6f + 0.4f * _tipAlpha);

            // 绘制位置（鼠标右下角）
            Vector2 drawPos = Main.MouseScreen + new Vector2(32, 32);
            Color color = Color.White * _tipAlpha;
            Vector2 origin = new Vector2(tex.Width / 2f, tex.Height / 2f);

            spriteBatch.Draw(tex, drawPos, null, color, 0f, origin, scale, SpriteEffects.None, 0f);

            // 如果材料不足，在图标下方绘制材料图标与剩余数量
            if (!hasEnoughMaterials && canUpgrade && 
                ModContent.HasAsset("Luxcinder/Assets/Textures/UI/ClickToBuild02"))
            {
                // 绘制材料需求信息
                DrawRequiredMaterials(spriteBatch, player, towerType, drawPos, scale, _tipAlpha);
            }

            // 显示塔的当前阶段信息
            if (overTower && canUpgrade)
            {
                string stageText = GetTowerStageText(towerType);
                if (!string.IsNullOrEmpty(stageText))
                {
                    Vector2 textPos = new Vector2(drawPos.X, drawPos.Y - tex.Height * scale / 2f - 20f);
                    Utils.DrawBorderStringFourWay(spriteBatch, FontAssets.MouseText.Value, stageText, 
                        textPos.X, textPos.Y, Color.Yellow * _tipAlpha, Color.Black * 0.6f, 
                        new Vector2(0.5f, 1f), 0.8f);
                }
            }

            // 检测鼠标右键按下边沿
            bool rightDown = Main.mouseRight && Main.hasFocus;
            _prevRightDown = rightDown;
        }

        /// <summary>
        /// 检查是否是深光塔的贴图类型
        /// </summary>
        private bool IsTowerTile(int tileType)
        {
            return tileType == ModContent.TileType<DeepLightTowerPhase01>() ||
                   tileType == ModContent.TileType<DeepLightTowerPhase02>() ||
                   tileType == ModContent.TileType<DeepLightTowerPhase03>() ||
                   tileType == ModContent.TileType<DeepLightTowerPhase04>();
        }

        /// <summary>
        /// 获取塔的阶段文本描述
        /// </summary>
        private string GetTowerStageText(int towerType)
        {
            if (towerType == ModContent.TileType<DeepLightTowerPhase01>())
                return "阶段 1/4";
            else if (towerType == ModContent.TileType<DeepLightTowerPhase02>())
                return "阶段 2/4";
            else if (towerType == ModContent.TileType<DeepLightTowerPhase03>())
                return "阶段 3/4";
            else if (towerType == ModContent.TileType<DeepLightTowerPhase04>())
                return "最终阶段（无法升级）";
            
            return "";
        }

        /// <summary>
        /// 检查升级需求
        /// </summary>
        private (bool hasEnough, string materialsText) CheckUpgradeRequirements(Player player, int towerType)
        {
            bool hasEnough = true;
            string materialsText = "";
            
            if (towerType == ModContent.TileType<DeepLightTowerPhase01>())
            {
                // Phase01 -> Phase02: 20石块 + 10木材
                int requiredStone = 20;
                int requiredWood = 10;
                int haveStone = player.CountItem(ItemID.StoneBlock);
                int haveWood = player.CountItem(ItemID.Wood);
                
                hasEnough = haveStone >= requiredStone && haveWood >= requiredWood;
                materialsText = $"石块: {Math.Max(0, requiredStone - haveStone)}/{requiredStone}\n木材: {Math.Max(0, requiredWood - haveWood)}/{requiredWood}";
            }
            else if (towerType == ModContent.TileType<DeepLightTowerPhase02>())
            {
                // Phase02 -> Phase03: 30石块 + 10铁锭（铅锭） + 50木材
                int requiredStone = 30;
                int requiredIronBar = 10;
                int requiredWood = 50;
                int haveStone = player.CountItem(ItemID.StoneBlock);
                int haveIronBar = player.CountItem(ItemID.IronBar) + player.CountItem(ItemID.LeadBar);
                int haveWood = player.CountItem(ItemID.Wood);
                
                hasEnough = haveStone >= requiredStone && haveIronBar >= requiredIronBar && haveWood >= requiredWood;
                materialsText = $"石块: {Math.Max(0, requiredStone - haveStone)}/{requiredStone}\n铁锭: {Math.Max(0, requiredIronBar - haveIronBar)}/{requiredIronBar}\n木材: {Math.Max(0, requiredWood - haveWood)}/{requiredWood}";
            }
            else if (towerType == ModContent.TileType<DeepLightTowerPhase03>())
            {
                // Phase03 -> Phase04: 50石块 + 10金锭（铂金锭）- 圣光之塔竣工阶段
                int requiredStone = 50;      // 需要50个石块（大幅减少！）
                int requiredGoldBar = 10;    // 需要10个金锭（高品质材料）
                int haveStone = player.CountItem(ItemID.StoneBlock);
                int haveGoldBar = player.CountItem(ItemID.GoldBar) + player.CountItem(ItemID.PlatinumBar);  // 金锭+铂金锭
                
                hasEnough = haveStone >= requiredStone && haveGoldBar >= requiredGoldBar;
                materialsText = $"石块: {Math.Max(0, requiredStone - haveStone)}/{requiredStone}\n金锭: {Math.Max(0, requiredGoldBar - haveGoldBar)}/{requiredGoldBar}";
            }
            
            return (hasEnough, materialsText);
        }

        /// <summary>
        /// 绘制所需材料图标和数量
        /// </summary>
        private void DrawRequiredMaterials(SpriteBatch spriteBatch, Player player, int towerType, Vector2 drawPos, float scale, float alpha)
        {
            // 下方起始 Y - 调整间距
            float iconsStartY = drawPos.Y + (TextureAssets.Item[ItemID.StoneBlock].Value.Height * 1.2f) / 2f + 20f;
            float verticalSpacing = 35f; // 垂直间距
            float horizontalOffset = 0f; // 水平偏移（居中）
            
            if (towerType == ModContent.TileType<DeepLightTowerPhase01>())
            {
                // Phase01: 20石块 + 10木材
                DrawMaterialIcon(spriteBatch, player, ItemID.StoneBlock, 20, drawPos.X + horizontalOffset, iconsStartY, alpha);
                DrawMaterialIcon(spriteBatch, player, ItemID.Wood, 10, drawPos.X + horizontalOffset, iconsStartY + verticalSpacing, alpha);
            }
            else if (towerType == ModContent.TileType<DeepLightTowerPhase02>())
            {
                // Phase02: 30石块 + 10铁锭（铅锭） + 50木材
                DrawMaterialIcon(spriteBatch, player, ItemID.StoneBlock, 30, drawPos.X + horizontalOffset, iconsStartY, alpha);
                DrawMaterialIcon(spriteBatch, player, ItemID.IronBar, 10, drawPos.X + horizontalOffset, iconsStartY + verticalSpacing, alpha, ItemID.LeadBar);
                DrawMaterialIcon(spriteBatch, player, ItemID.Wood, 50, drawPos.X + horizontalOffset, iconsStartY + verticalSpacing * 2, alpha);
            }
            else if (towerType == ModContent.TileType<DeepLightTowerPhase03>())
            {
                // Phase03: 50石块 + 10金锭（铂金锭）- 圣光之塔竣工阶段
                // 注意：移除了生命水晶，改为更高品质的金锭/铂金锭，石块需求也大幅减少
                DrawMaterialIcon(spriteBatch, player, ItemID.StoneBlock, 50, drawPos.X + horizontalOffset, iconsStartY, alpha);
                DrawMaterialIcon(spriteBatch, player, ItemID.GoldBar, 10, drawPos.X + horizontalOffset, iconsStartY + verticalSpacing, alpha, ItemID.PlatinumBar);
            }
        }

        /// <summary>
        /// 绘制单个材料图标和数量（支持替代材料）
        /// </summary>
        private void DrawMaterialIcon(SpriteBatch spriteBatch, Player player, int itemID, int requiredAmount, float x, float y, float alpha, int alternativeItemID = -1)
        {
            Texture2D itemTex = TextureAssets.Item[itemID].Value;
            if (itemTex == null) return;

            float iconScale = 1.2f;
            int playerAmount = player.CountItem(itemID);
            int alternativeAmount = alternativeItemID != -1 ? player.CountItem(alternativeItemID) : 0;
            int totalAmount = playerAmount + alternativeAmount;
            bool hasEnough = totalAmount >= requiredAmount;
            
            // 绘制图标
            spriteBatch.Draw(itemTex, new Vector2(x, y), null, Color.White * alpha, 
                0f, new Vector2(itemTex.Width / 2f, itemTex.Height / 2f), iconScale, SpriteEffects.None, 0f);

            // 绘制数量文本（在图标右侧）
            string amountText = hasEnough ? $"已: {totalAmount}" : $"需: {Math.Max(0, requiredAmount - totalAmount)}";
            Color textColor = hasEnough ? Color.Green : Color.White;
            
            // 文本位置：图标右侧，垂直居中
            float textX = x + itemTex.Width * iconScale / 2f + 12f;
            float textY = y;
            
            Utils.DrawBorderStringFourWay(spriteBatch, FontAssets.MouseText.Value, amountText, 
                textX, textY, textColor * alpha, Color.Black * 0.6f, 
                new Vector2(0f, 0.5f), 0.8f);

            // 绘制勾选标记（在文本右侧）
            if (hasEnough)
            {
                Texture2D tickTex = null;
                if (ModContent.HasAsset("Luxcinder/Assets/Textures/UI/Tick"))
                    tickTex = ModContent.Request<Texture2D>("Luxcinder/Assets/Textures/UI/Tick").Value;

                if (tickTex != null)
                {
                    Vector2 textSize = FontAssets.MouseText.Value.MeasureString(amountText);
                    float tickScale = 0.6f;
                    float tickOffsetX = textX + textSize.X + 8f;
                    spriteBatch.Draw(tickTex, new Vector2(tickOffsetX, textY), null, 
                        Color.White * alpha, 0f, new Vector2(tickTex.Width / 2f, tickTex.Height / 2f), 
                        tickScale, SpriteEffects.None, 0f);
                }
            }
        }
    }
}