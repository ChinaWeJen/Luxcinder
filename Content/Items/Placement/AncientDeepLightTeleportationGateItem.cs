using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.Placement
{
    /// <summary>
    /// 古代暗光传送门放置物品
    /// 用于在游戏中放置古代暗光传送门建筑
    /// 建筑尺寸：宽48格，高25格
    /// 像素尺寸：宽864，高450
    /// </summary>
    public class AncientDeepLightTeleportationGateItem : ModItem
    {
        public override void SetStaticDefaults()
        {
            // 设置物品的悬停提示文本
            // 可以通过Localization文件添加多语言支持
        }

        public override void SetDefaults()
        {
            // ========== 物品基础设置 ==========
            Item.width = 20;      // 物品图标宽度
            Item.height = 20;     // 物品图标高度
            Item.maxStack = 99;    // 最大堆叠数量
            Item.value = Item.buyPrice(0, 15, 0, 0);  // 价值：15金币

            // ========== 使用设置 ==========
            Item.useStyle = ItemUseStyleID.Swing;  // 挥动使用样式
            Item.useTurn = true;                   // 使用时转身
            Item.useAnimation = 15;                // 使用动画时长（帧）
            Item.useTime = 10;                     // 使用时间（帧）
            Item.autoReuse = true;                 // 自动重复使用
            Item.consumable = true;                // 使用后消耗物品

            // ========== 关联Tile ==========
            // 关联到古代暗光传送门的Tile类
            Item.createTile = ModContent.TileType<Tiles.Building.AncientDeepLightTeleportationGateA.AncientDeepLightTeleportationGate_Broken>();

            // ========== 稀有度 ==========
            Item.rare = ItemRarityID.Yellow;  // 黄色稀有度
        }

        public override void AddRecipes()
        {
            // 基础合成配方
            // 这里可以根据需要调整材料和合成台
            Recipe recipe = CreateRecipe();

            // 示例配方：需要一定量的珍贵材料
            recipe.AddIngredient(ItemID.GoldBar, 50);
            recipe.AddIngredient(ItemID.Glass, 100);
            recipe.AddIngredient(ItemID.FallenStar, 20);

            // 在铁砧上合成
            recipe.AddTile(TileID.MythrilAnvil);

            // 注册配方
            recipe.Register();
        }
    }
}
