using Terraria;
using Terraria.ID;
using Terraria.GameContent.Creative;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.BOSSFallingObject.FleshSacrificeFang
{
	public class BloodiedBoneBow : ModItem
	{
		public override void SetDefaults()
		{
			Item.width = 30;
			Item.height = 50;
			Item.damage = 28;
			Item.crit = 5; // 标准暴击率
			Item.knockBack = 4.5f; // 中等击退
			Item.useStyle = ItemUseStyleID.Shoot;
			Item.useTime = 25;
			Item.useAnimation = 25;
			Item.useAmmo = AmmoID.Arrow;
			Item.shoot = ProjectileID.WoodenArrowFriendly;
			Item.shootSpeed = 12f;
			Item.rare = 5;
			Item.value = Item.buyPrice(0, 0, 55, 0);
			Item.DamageType = DamageClass.Ranged;
			Item.noMelee = true;
			Item.UseSound = SoundID.Item5;
			Item.useTurn = true;
		}
		public override void ModifyShootStats(Player player, ref Vector2 position, ref Vector2 velocity, ref int type, ref int damage, ref float knockback)
		{
			if (type == ProjectileID.WoodenArrowFriendly)
			{
				
			}
		}
	}
}