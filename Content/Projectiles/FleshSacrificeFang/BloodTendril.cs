using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Projectiles.FleshSacrificeFang
{
	/// <summary>
	/// 血触手：直接照搬原版暗影焰巫毒娃娃弹幕（ProjectileID.ShadowFlame = 496，aiStyle 91）。
	/// 原版 496 的 alpha 就是 255 —— 本体贴图根本不画，整个视觉全靠 AI 里那圈 dust。
	/// 所以这里只做两件事：AI 一模一样，dust 从 27（暗影焰紫火）换成红光 dust。
	/// 数值照抄原版：穿透 3、每目标 10 帧、MaxUpdates 3、命中上暗影焰（这里换流血）。
	/// </summary>
	public class BloodTendril : ModProjectile
	{
		/// <summary>拖尾 dust。原版是 27（Shadowflame 紫火）；要更「血」，改成 BloodDust.Type 即可。</summary>
		private const int TrailDust = DustID.RedTorch;

		public override string Texture => "Terraria/Images/Projectile_496";

		public override void SetDefaults()
		{
			Projectile.width = 40;
			Projectile.height = 40;
			Projectile.friendly = true;
			Projectile.hostile = false;
			Projectile.DamageType = DamageClass.Ranged;
			Projectile.aiStyle = -1;

			Projectile.penetrate = 3;
			Projectile.MaxUpdates = 3;
			Projectile.usesLocalNPCImmunity = true;
			Projectile.localNPCHitCooldown = 10;

			Projectile.tileCollide = false;
			Projectile.ignoreWater = true;
			Projectile.alpha = 255;      // 原版 496 也是 255：本体不画，视觉交给 dust
			Projectile.timeLeft = 120;
		}

		public override void AI()
		{
			// ===== 原版 aiStyle 91：边收缩、边被 ai[0]/ai[1] 横向带弯 =====
			Vector2 center = Projectile.Center;

			Projectile.scale = 1f - Projectile.localAI[0];
			Projectile.width = (int)(20f * Projectile.scale);
			Projectile.height = Projectile.width;
			Projectile.position = center - Projectile.Size * 0.5f;

			Projectile.localAI[0] += Projectile.localAI[0] < 0.1f ? 0.01f : 0.025f;
			if (Projectile.localAI[0] >= 0.95f)
			{
				Projectile.Kill();
				return;
			}

			Projectile.velocity.X += Projectile.ai[0] * 1.5f;
			Projectile.velocity.Y += Projectile.ai[1] * 1.5f;
			if (Projectile.velocity.Length() > 16f)
			{
				Projectile.velocity.Normalize();
				Projectile.velocity *= 16f;
			}
			Projectile.ai[0] *= 1.05f;
			Projectile.ai[1] *= 1.05f;

			Lighting.AddLight(Projectile.Center, new Vector3(0.45f, 0.05f, 0.05f) * Projectile.scale);

			// ===== 原版那段拖尾 dust：条数 = scale * 10，位置往身后拉，长度由 (1.3 - scale) 决定 =====
			if (Projectile.scale < 1f)
			{
				for (int i = 0; i < Projectile.scale * 10f; i++)
				{
					int index = Dust.NewDust(new Vector2(Projectile.position.X, Projectile.position.Y), Projectile.width, Projectile.height,
						TrailDust, Projectile.velocity.X, Projectile.velocity.Y, 100, default, 1.1f);

					Dust dust = Main.dust[index];
					dust.position = (dust.position + Projectile.Center) / 2f;
					dust.noGravity = true;
					dust.velocity *= 0.1f;
					dust.velocity -= Projectile.velocity * (1.3f - Projectile.scale);
					dust.fadeIn = 100 + Projectile.owner;
					dust.scale += Projectile.scale * 0.75f;
				}
			}
		}

		public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
		{
			// 原版是 153（暗影焰）240~480 帧；红色版换流血，时长照抄。
			target.AddBuff(BuffID.Bleeding, Main.rand.Next(240, 480));
		}
	}
}
