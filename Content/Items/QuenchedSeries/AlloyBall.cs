using Luxcinder.Content.Items.BlackSeries;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.QuenchedSeries
{
	public class AlloyBall : ModItem
	{
		public override void SetStaticDefaults()
		{
			// 本地化文本已移至 zh-HansMods.Luxcinder.hjson 文件
		}

		public override void SetDefaults()
		{
			Item.width = 30;
			Item.height = 26;
			Item.value = Item.sellPrice(0, 1, 0, 0);
			Item.rare = ItemRarityID.Blue;
			Item.useStyle = ItemUseStyleID.Shoot;
			Item.useAnimation = 25;
			Item.useTime = 25;
			Item.knockBack = 4f;
			Item.damage = 24;
			Item.noMelee = true;
			Item.noUseGraphic = true;
			Item.shoot = ModContent.ProjectileType<Projectiles.AlloyBallProjectile>();
			Item.shootSpeed = 16f;
			Item.UseSound = SoundID.Item1;
			Item.DamageType = DamageClass.Melee;
		}

		public override void AddRecipes()
		{
			CreateRecipe()
				.AddIngredient<BlackIronIngot>(10)
				.AddIngredient(ItemID.Wood, 5)
				.AddTile(TileID.Anvils)
				.Register();
		}
	}
}