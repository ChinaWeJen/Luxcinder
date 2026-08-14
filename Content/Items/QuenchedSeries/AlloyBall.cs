using Luxcinder.Content.Items.ForgedSteelSeries;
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
			Item.value = Item.buyPrice(0, 0, 15, 0); //售卖价值
			Item.useStyle = ItemUseStyleID.Shoot;
			Item.useAnimation = 25;
			Item.useTime = 25;
			Item.knockBack = 4f;
			Item.damage = 20;
			Item.noMelee = true;
			Item.noUseGraphic = false;
			Item.shoot = ModContent.ProjectileType<Projectiles.AlloyBallProjectile>();
			Item.shootSpeed = 16f;
			Item.UseSound = SoundID.Item1;
			Item.DamageType = DamageClass.Melee;
			Item.rare = 3;//橙色
			// 物品稀有度

            // 设置悠悠球特有属性
            Item.channel = true; // 悠悠球需要持续按下按键
            Item.useTurn = false; // 使用时转动
            Item.autoReuse = true; // 自动重复使用
		}

		public override void AddRecipes()
		{
			CreateRecipe()
				.AddIngredient<QuenchedIngot>(10)
                .AddRecipeGroup(RecipeGroupID.Wood, 5)
				.AddTile<global::Luxcinder.Content.Tiles.Building.ForgedSteelAnvil>()
				.Register();
		}
	}
}
