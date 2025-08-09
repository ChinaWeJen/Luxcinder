using Luxcinder.Content.Projectiles;
using Luxcinder.Content.Tiles.Building;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.BlackSeries
{
	public class BlackIronBow : ModItem
	{
		public override void SetStaticDefaults()
		{
			// 本地化文本已移至 zh-HansMods.Luxcinder.hjson 文件
		}

		public override void SetDefaults()
		{
			Item.width = 29; // 贴图宽度
			Item.height = 50; // 贴图高度
			Item.damage = 14; // 金矿(11)和陨石矿(19)之间
			Item.crit = 4; // 标准暴击率
			Item.knockBack = 4.5f; // 中等击退
			Item.useStyle = ItemUseStyleID.Shoot;
			Item.useTime = 25;
			Item.useAnimation = 25;
			Item.useAmmo = AmmoID.Arrow;
			Item.shoot = ProjectileID.WoodenArrowFriendly;
			Item.shootSpeed = 12f;
			Item.rare = ItemRarityID.LightRed;; // 匹配陨石阶段
			Item.value = Item.buyPrice(0,0,36,0);
			Item.DamageType = DamageClass.Ranged;
			Item.noMelee = true;
			Item.UseSound = SoundID.Item5;
		}

		public override void AddRecipes()
		{
			CreateRecipe()
				.AddIngredient(ModContent.ItemType<BlackIronIngot>(), 12)
				.AddTile<GiantStoneBlastFurnace>()
				.Register();
		}

		public override void ModifyShootStats(Player player, ref Vector2 position, ref Vector2 velocity, ref int type, ref int damage, ref float knockback)
		{
			// 将普通箭矢替换为黑铁剑刃的箭矢
			if (type == ProjectileID.WoodenArrowFriendly)
			{
				type = ModContent.ProjectileType<BlackIronSwordArrow>();
			}
		}
	}
}
