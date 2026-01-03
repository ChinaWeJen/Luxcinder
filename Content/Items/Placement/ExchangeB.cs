using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.DataStructures;

namespace Luxcinder.Content.Items.Placement
{
    public class ExchangeB : ModItem
    {
        public override void SetStaticDefaults()
        {
            // 设置物品的显示名称和工具提示
            // DisplayName.SetDefault("交换台");
            // Tooltip.SetDefault("放置一个可以升级的交换台\n每次升级消耗20个木材");
        }

        public override void SetDefaults()
        {
            Item.width = 32;
            Item.height = 32;
            Item.maxStack = 99;
            Item.useTurn = true;
            Item.autoReuse = true;
            Item.useAnimation = 30;
            Item.useTime = 25;
            Item.useStyle = ItemUseStyleID.Swing;
            Item.consumable = true;
            Item.noMelee = true;
            Item.value = Item.buyPrice(0, 5, 0, 0); // 5金币价格
            Item.createTile = ModContent.TileType<Content.Tiles.Building.ExchangeA.ExchangeA01>();
        }

        public override void AddRecipes()
        {
            Recipe recipe = CreateRecipe();
            recipe.AddIngredient(ItemID.Wood, 50); // 需要50个木材制作
            recipe.AddIngredient(ItemID.StoneBlock, 20); // 需要20个石块
            recipe.AddTile(TileID.WorkBenches); // 在工作台上制作
            recipe.Register();
        }
    }
}