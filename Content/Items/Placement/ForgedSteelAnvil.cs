using Luxcinder.Content.Items.ForgedSteelSeries;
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
            Recipe recipe = Recipe.Create(Type);
            recipe.AddIngredient(ItemID.IronAnvil, 1);
            recipe.AddIngredient(ModContent.ItemType<ForgedSteelIngot>(), 15);
            recipe.AddTile<Content.Tiles.Building.StoneBlastFurnace>()
            ;
            recipe.Register();
        }
    }
}