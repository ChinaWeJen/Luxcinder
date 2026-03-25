using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.Placement
{
    public class StoneBlastFurnace : ModItem
    {
        public override void SetDefaults()
        {
            // 物品属性设置
            Item.width = 30;
            Item.height = 30;
            Item.maxStack = 99;
            Item.useTurn = true;
            Item.autoReuse = true;
            Item.useAnimation = 15;
            Item.useTime = 10;
            Item.useStyle = ItemUseStyleID.Swing;
            Item.consumable = true;
            Item.createTile = ModContent.TileType<Tiles.Building.StoneBlastFurnaceTile>();
        }

        public override void AddRecipes()
        {
            CreateRecipe().
                AddIngredient(ItemID.GrayBrick, 20).
                AddIngredient(ItemID.Campfire).
                AddRecipeGroup(RecipeGroupID.Wood, 30).
                AddTile(TileID.WorkBenches).
                Register();
        }
    }
}
