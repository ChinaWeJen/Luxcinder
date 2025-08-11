using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Projectiles
{
	public class ForgedSteelSwordArrow : ModProjectile
	{
		public override void SetDefaults()
		{
			Projectile.width = 14;
			Projectile.height = 14;
			Projectile.friendly = true;
			Projectile.DamageType = DamageClass.Ranged;
			Projectile.penetrate = 1;
			Projectile.timeLeft = 600;
			Projectile.extraUpdates = 1;
			Projectile.aiStyle = ProjAIStyleID.Arrow;
			AIType = ProjectileID.WoodenArrowFriendly;
		}

		public override void AI()
		{
			// 添加黑铁剑刃的粒子效果
			if (Main.rand.NextBool(3))
			{
				Dust.NewDust(Projectile.position, Projectile.width, Projectile.height, DustID.Iron, Projectile.velocity.X * 0.5f, Projectile.velocity.Y * 0.5f);
			}
		}

		[Obsolete]
		public override void OnKill(int timeLeft)
		{
			// 箭矢消失时的粒子效果
			for (int i = 0; i < 5; i++)
			{
				Dust.NewDust(Projectile.position, Projectile.width, Projectile.height, DustID.Iron);
			}
			Collision.HitTiles(Projectile.position + Projectile.velocity, Projectile.velocity, Projectile.width, Projectile.height);
		}
	}
}