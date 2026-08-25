
using Luxcinder.Content.Tiles.Building;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.ForgedSteelSeries
{
	public class ForgedSteelAxe: ModItem
	{
		public override void SetDefaults()
		{
			Item.width = 50;
			Item.height = 48;
			Item.damage = 8; 
			Item.DamageType = DamageClass.Melee;
			Item.useTime = Item.useAnimation = 20;
			Item.useStyle = ItemUseStyleID.Swing;
			Item.knockBack = 3.5f;
            Item.value = Item.sellPrice(0, 0, 5, 0);
            Item.rare = ItemRarityID.Green;
			Item.UseSound = SoundID.Item1;
			Item.autoReuse = true;
			Item.axe = 11;
		}

        public override void AddRecipes()
        {
            CreateRecipe().
                AddIngredient<ForgedSteelIngot>(10).
                AddRecipeGroup(RecipeGroupID.Wood, 8).
                AddTile<global::Luxcinder.Content.Tiles.Building.ForgedSteelAnvil>().
                Register();
        }
	}
}
