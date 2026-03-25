using Luxcinder.Common.GlobalInstance.Items;
using Luxcinder.Content.Items.ForgedSteelSeries;
using Luxcinder.Content.Tiles.Building;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.Placement
{
    public class ForgedSteelAnvil : ModItem
    {
        public override void SetStaticDefaults()
        {

        }

        public override void SetDefaults()
        {
            Item.width = 28;
            Item.height = 14;
            Item.maxStack = 99;
            Item.useTurn = true;
            Item.autoReuse = true;
            Item.useAnimation = 15;
            Item.useTime = 10;
            Item.useStyle = ItemUseStyleID.Swing;
            Item.consumable = true;
            Item.createTile = ModContent.TileType<Tiles.Building.ForgedSteelAnvil>();
        }

        public override void AddRecipes()
        {
            CreateRecipe().
                AddRecipeGroup(LuxRecipeGroup.AnyIronAnvil).
                AddIngredient<ForgedSteelIngot>(15).
                AddTile<StoneBlastFurnaceTile>().
                Register();
        }
    }
}