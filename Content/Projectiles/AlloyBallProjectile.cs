using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Content.Projectiles
{
	public class AlloyBallProjectile : ModProjectile
	{
		public override void SetStaticDefaults()
		{
			// 弹幕ID关联到主物品
			ProjectileID.Sets.YoyosLifeTimeMultiplier[Projectile.type] = 12f;
			ProjectileID.Sets.YoyosMaximumRange[Projectile.type] = 300f;
			ProjectileID.Sets.YoyosTopSpeed[Projectile.type] = 16f;
		}

		public override void SetDefaults()
		{
			Projectile.width = 16;
			Projectile.height = 16;
			Projectile.aiStyle = ProjAIStyleID.Yoyo;
			Projectile.friendly = true;
			Projectile.penetrate = -1;
			Projectile.DamageType = DamageClass.Melee;
			Projectile.scale = 1.2f;
		}

		public override void AI()
		{
			// 基础粒子效果
			if (Main.rand.NextBool(20))
			{
				Dust.NewDust(Projectile.position, Projectile.width, Projectile.height, DustID.Torch, Projectile.velocity.X * 0.2f, Projectile.velocity.Y * 0.2f);
			}
		}
	}
}