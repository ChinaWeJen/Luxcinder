using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.Placement
{
    public class DeepLightTower : ModItem
    {
        public override void SetStaticDefaults()
        {
        }

        public override void SetDefaults()
        {
            Item.width = 20;
            Item.height = 20;
            Item.maxStack = 99;
            Item.value = Item.buyPrice(0, 5, 0, 0);

            // 使用设置
            Item.useStyle = ItemUseStyleID.Swing;
            Item.useTurn = true;
            Item.useAnimation = 15;
            Item.useTime = 10;
            Item.autoReuse = true;
            Item.consumable = true;


            Item.createTile = ModContent.TileType<Content.Tiles.Building.DeepLightTowerA.DeepLightTowerPhase01>();
        }

        public override void AddRecipes()
        {
            // 基础合成配方
            Recipe recipe = CreateRecipe();
            recipe.AddIngredient(ItemID.Glass, 50);
            recipe.AddIngredient(ItemID.FallenStar, 5);
            recipe.AddTile(TileID.Anvils);
            recipe.Register();
        }
    }
}