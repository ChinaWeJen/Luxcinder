using Terraria;
using Terraria.ID;
using Terraria.GameContent.Creative;
using Terraria.ModLoader;
using Terraria.Audio;
using Microsoft.Xna.Framework;

namespace Luxcinder.Content.Items.QuenchedSeries
{
	public class AlloyHammerAxe : ModItem
	{
		public override void SetDefaults()
		{
			Item.damage = 15;
			Item.DamageType = DamageClass.Melee;
			Item.width = 40;
			Item.height = 40;
			Item.useTime = 25;
			Item.useAnimation = 25;
			Item.useStyle = ItemUseStyleID.Swing;
			Item.knockBack = 6;
			Item.value = Item.buyPrice(0, 0, 15, 0); //售卖价值
			Item.UseSound = SoundID.Item1;
			Item.autoReuse = true;
			Item.useTurn = true;
			Item.axe = 10;
			Item.hammer = 50;
            Item.rare = ItemRarityID.Orange;

		}
		public override void AddRecipes()
		{
            CreateRecipe().
                AddIngredient<QuenchedIngot>(10).
                AddRecipeGroup(RecipeGroupID.Wood, 10).
                AddTile<global::Luxcinder.Content.Tiles.Building.ForgedSteelAnvil>().
                Register();
		}
	}
}
