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
			Item.ResearchUnlockCount = 1;
			Item.damage = 80;
			Item.DamageType = DamageClass.Melee;
			Item.width = 40;
			Item.height = 40;
			Item.useTime = 25;
			Item.useAnimation = 25;
			Item.useStyle = ItemUseStyleID.Swing;
			Item.knockBack = 6;
			Item.value = Item.sellPrice(0, 6, 0, 0);
			Item.rare = 10;
			Item.UseSound = SoundID.Item1;
			Item.autoReuse = true;
			Item.useTurn = true;
			Item.axe = 40;
			Item.hammer = 125;
		}
		public override void AddRecipes()
		{
			Recipe recipe = CreateRecipe();
			recipe.AddIngredient<QuenchedIngot>(10);
			recipe.AddIngredient(ItemID.Wood, 13);
			recipe.AddTile(TileID.Anvils)
				.Register();
		}
	}
}