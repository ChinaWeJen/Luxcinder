using Luxcinder.Content.Projectiles;
using Luxcinder.Content.Tiles.Building;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.ForgedSteelSeries
{
	public class ForgedSteelBow : ModItem
	{
		public override void SetDefaults()
		{
			Item.width = 29;
			Item.height = 50;
			Item.damage = 14; 
			Item.DamageType = DamageClass.Ranged;
			Item.knockBack = 4.5f;
			Item.useStyle = ItemUseStyleID.Shoot;
            Item.useTime = Item.useAnimation = 25;
			Item.useAmmo = AmmoID.Arrow;
			Item.rare = ItemRarityID.Green;           
			Item.shoot = ProjectileID.WoodenArrowFriendly;
			Item.shootSpeed = 12f;
            Item.value = Item.sellPrice(0, 0, 5, 0);
			Item.noMelee = true;
			Item.UseSound = SoundID.Item5;
		}
        public override void ModifyWeaponCrit(Player player, ref float crit) => crit += 4;

		public override void AddRecipes()
		{
            CreateRecipe().
                AddIngredient<ForgedSteelIngot>(10).
                AddRecipeGroup(RecipeGroupID.Wood, 8).
                AddTile<global::Luxcinder.Content.Tiles.Building.ForgedSteelAnvil>().
                Register();
		}

		public override void ModifyShootStats(Player player, ref Vector2 position, ref Vector2 velocity, ref int type, ref int damage, ref float knockback)
		{
		
			if (type == ProjectileID.WoodenArrowFriendly)
			{
				type = ModContent.ProjectileType<ForgedSteelSwordArrow>();
			}
		}
	}
}
