using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.Localization;

namespace Luxcinder.Content.Tiles.Building.ExchangeA
{
    /// <summary>
    /// 交换台交互系统 - 处理自定义光标显示和升级提示
    /// </summary>
    public class ExchangeAInteractionSystem : ModSystem
    {
        // 动画状态
        private static float _tipAlpha = 0f; // 0..1
        private static int _hoverCounter = 0; // 连续帧计数
        private static bool _prevRightDown = false;
        
        // 建筑的尺寸常量
        private const int BuildingWidth = 13;
        private const int BuildingHeight = 10;
        private const int TileSize = 16;

        public override void PostDrawInterface(SpriteBatch spriteBatch)
        {
            Player player = Main.LocalPlayer;

            // 鼠标覆盖的瓦片
            int mouseTileX = (int)(Main.MouseWorld.X / 16f);
            int mouseTileY = (int)(Main.MouseWorld.Y / 16f);

            bool overBuilding = false;
            int buildingStartX = -1, buildingStartY = -1;
            int buildingType = -1;

            if (mouseTileX >= 0 && mouseTileX < Main.maxTilesX && mouseTileY >= 0 && mouseTileY < Main.maxTilesY)
            {
                Tile t = Main.tile[mouseTileX, mouseTileY];
                if (t != null && t.HasTile)
                {
                    // 检查是否是交换台的任意阶段
                    if (t.TileType == ModContent.TileType<ExchangeA01>() ||
                        t.TileType == ModContent.TileType<ExchangeA02>() ||
                        t.TileType == ModContent.TileType<ExchangeA03>() ||
                        t.TileType == ModContent.TileType<ExchangeA04>())
                    {
                        overBuilding = true;
                        buildingType = t.TileType;
                        
                        // 找到建筑的左上角
                        int sx = mouseTileX;
                        int sy = mouseTileY;
                        
                        // 向左搜索
                        while (sx > 0 && Main.tile[sx - 1, mouseTileY].HasTile && 
                               IsExchangeATile(Main.tile[sx - 1, mouseTileY].TileType))
                            sx--;
                        
                        // 向上搜索
                        while (sy > 0 && Main.tile[sx, sy - 1].HasTile && 
                               IsExchangeATile(Main.tile[sx, sy - 1].TileType))
                            sy--;
                        
                        buildingStartX = sx;
                        buildingStartY = sy;
                    }
                }
            }

            // 检查玩家与建筑中心的距离
            bool withinPlayerRange = false;
            const float DisplayRange = 300f; // 像素阈值
            if (overBuilding)
            {
                Vector2 buildingCenter = new Vector2((buildingStartX + BuildingWidth * 0.5f) * TileSize, 
                                                  (buildingStartY + BuildingHeight * 0.5f) * TileSize);
                float dist = Vector2.Distance(buildingCenter, player.Center);
                withinPlayerRange = dist <= DisplayRange;
            }

            // 检查升级条件（根据建筑的阶段）
            bool hasEnoughMaterials = false;
            string requiredMaterialsText = "";
            
            if (overBuilding && buildingType != ModContent.TileType<ExchangeA04>())
            {
                (hasEnoughMaterials, requiredMaterialsText) = CheckUpgradeRequirements(player, buildingType);
            }
            
            // 检查是否可以升级（当前建筑不是最终阶段）
            bool canUpgrade = overBuilding && buildingType != ModContent.TileType<ExchangeA04>();

            // 更新 hover 状态与 alpha（淡入淡出）
            if (overBuilding && withinPlayerRange && canUpgrade)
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
                DrawRequiredMaterials(spriteBatch, player, buildingType, drawPos, scale, _tipAlpha);
            }

            // 显示建筑的当前阶段信息
            if (overBuilding && canUpgrade)
            {
                string stageText = GetBuildingStageText(buildingType);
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
        /// 检查是否是交换台的贴图类型
        /// </summary>
        private bool IsExchangeATile(int tileType)
        {
            return tileType == ModContent.TileType<ExchangeA01>() ||
                   tileType == ModContent.TileType<ExchangeA02>() ||
                   tileType == ModContent.TileType<ExchangeA03>() ||
                   tileType == ModContent.TileType<ExchangeA04>();
        }

        /// <summary>
        /// 获取建筑的阶段文本描述
        /// </summary>
        private string GetBuildingStageText(int buildingType)
        {
            if (buildingType == ModContent.TileType<ExchangeA01>())
                return "阶段 1/4";
            else if (buildingType == ModContent.TileType<ExchangeA02>())
                return "阶段 2/4";
            else if (buildingType == ModContent.TileType<ExchangeA03>())
                return "阶段 3/4";
            else if (buildingType == ModContent.TileType<ExchangeA04>())
                return "最终阶段（无法升级）";
            
            return "";
        }

        /// <summary>
        /// 检查升级需求
        /// </summary>
        private (bool hasEnough, string materialsText) CheckUpgradeRequirements(Player player, int buildingType)
        {
            bool hasEnough = true;
            string materialsText = "";
            
            // 所有阶段都只需要20个木材
            const int requiredWood = 20;
            int haveWood = player.CountItem(ItemID.Wood);
            
            hasEnough = haveWood >= requiredWood;
            materialsText = $"木材: {Math.Max(0, requiredWood - haveWood)}/{requiredWood}";
            
            return (hasEnough, materialsText);
        }

        /// <summary>
        /// 绘制所需材料图标和数量
        /// </summary>
        private void DrawRequiredMaterials(SpriteBatch spriteBatch, Player player, int buildingType, Vector2 drawPos, float scale, float alpha)
        {
            // 下方起始 Y - 调整间距
            float iconsStartY = drawPos.Y + (TextureAssets.Item[ItemID.Wood].Value.Height * 1.2f) / 2f + 20f;
            float horizontalOffset = 0f; // 水平偏移（居中）
            
            // 所有阶段都只需要木材
            DrawMaterialIcon(spriteBatch, player, ItemID.Wood, 20, drawPos.X + horizontalOffset, iconsStartY, alpha);
        }

        /// <summary>
        /// 绘制单个材料图标和数量
        /// </summary>
        private void DrawMaterialIcon(SpriteBatch spriteBatch, Player player, int itemID, int requiredAmount, float x, float y, float alpha)
        {
            Texture2D itemTex = TextureAssets.Item[itemID].Value;
            if (itemTex == null) return;

            float iconScale = 1.2f;
            int playerAmount = player.CountItem(itemID);
            bool hasEnough = playerAmount >= requiredAmount;
            
            // 绘制图标
            spriteBatch.Draw(itemTex, new Vector2(x, y), null, Color.White * alpha, 
                0f, new Vector2(itemTex.Width / 2f, itemTex.Height / 2f), iconScale, SpriteEffects.None, 0f);

            // 绘制数量文本（在图标右侧）
            string amountText = hasEnough ? $"已: {playerAmount}" : $"需: {Math.Max(0, requiredAmount - playerAmount)}";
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