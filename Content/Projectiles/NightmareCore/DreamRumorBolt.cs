using System;
using Luxcinder.Assets.Register;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Projectiles.NightmareCore
{
	/// <summary>困梦谣言的「梦呓」：从裂缝飞出的追踪弹，转向有上限，撞一次就散。</summary>
	public sealed class DreamRumorBolt : ModProjectile
	{
		private const float Speed = 12.5f;
		private const float TurnRate = 0.13f;
		private const float HomingRange = 40f * 16f;

		// 没有贴图，光点全部程序化绘制；这里只是给 tML 一个合法路径
		public override string Texture => "Terraria/Images/Projectile_1";

		public override void SetDefaults()
		{
			Projectile.width = 12;
			Projectile.height = 12;
			Projectile.aiStyle = -1;
			Projectile.friendly = true;
			Projectile.hostile = false;
			Projectile.DamageType = DamageClass.Magic;
			Projectile.penetrate = 1;
			Projectile.tileCollide = false;
			Projectile.ignoreWater = true;
			Projectile.light = 0.55f;
			Projectile.timeLeft = 220;
			Projectile.usesLocalNPCImmunity = true;
			Projectile.localNPCHitCooldown = 12;
		}

		public override void AI()
		{
			Projectile.localAI[0]++;

			NPC target = FindTarget();
			if (target is not null)
			{
				float speed = MathHelper.Lerp(Projectile.velocity.Length(), Speed, 0.10f);
				Vector2 desired = (target.Center - Projectile.Center).SafeNormalize(Projectile.velocity.SafeNormalize(Vector2.UnitX));
				float current = Projectile.velocity.ToRotation();
				float turn = MathHelper.Clamp(MathHelper.WrapAngle(desired.ToRotation() - current), -TurnRate, TurnRate);
				Projectile.velocity = (current + turn).ToRotationVector2() * speed;
			}

			Projectile.rotation = Projectile.velocity.ToRotation();

			if (!Main.dedServ && Main.rand.NextBool(3))
			{
				Dust dust = Dust.NewDustDirect(Projectile.Center, 1, 1,
					Main.rand.NextBool(2) ? DustID.PurpleTorch : DustID.Shadowflame,
					-Projectile.velocity.X * 0.15f, -Projectile.velocity.Y * 0.15f, 100, default, 0.95f);
				dust.noGravity = true;
			}
		}

		private NPC FindTarget()
		{
			NPC best = null;
			float bestDistance = HomingRange * HomingRange;

			for (int i = 0; i < Main.maxNPCs; i++)
			{
				NPC npc = Main.npc[i];
				if (!npc.CanBeChasedBy(Projectile))
					continue;

				float distance = Vector2.DistanceSquared(npc.Center, Projectile.Center);
				if (distance >= bestDistance)
					continue;

				bestDistance = distance;
				best = npc;
			}

			return best;
		}

		public override void OnKill(int timeLeft)
		{
			if (Main.dedServ)
				return;

			for (int i = 0; i < 6; i++)
			{
				Dust dust = Dust.NewDustDirect(Projectile.Center, 1, 1, DustID.PurpleTorch,
					Main.rand.NextFloat(-2.4f, 2.4f), Main.rand.NextFloat(-2.4f, 2.4f), 100, default, 1.1f);
				dust.noGravity = true;
			}
		}

		public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
		{
			SoundEngine.PlaySound(SoundID.Item10 with { Volume = 0.25f, Pitch = 0.35f }, Projectile.Center);
		}

		public override bool PreDraw(ref Color lightColor)
		{
			Texture2D glow = ProceduralNoises.SoftBloomCircleAdditive;
			if (glow is null || glow.IsDisposed)
				return false;

			Vector2 center = Projectile.Center - Main.screenPosition;
			Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);

			SpriteBatch sb = Main.spriteBatch;
			sb.End();
			sb.Begin(SpriteSortMode.Immediate, BlendState.Additive, Main.DefaultSamplerState,
				DepthStencilState.None, RasterizerState.CullNone, null,
				Main.GameViewMatrix.TransformationMatrix);

			// 拖尾：沿反方向递减的光点
			for (int i = 3; i >= 1; i--)
			{
				Vector2 tail = center - dir * (i * 11f);
				float t = 1f - i / 4f;
				sb.Draw(glow, tail, null, new Color(120, 50, 220) * (0.28f * t), 0f,
					glow.Size() * 0.5f, 0.055f * t, SpriteEffects.None, 0f);
			}

			sb.Draw(glow, center, null, new Color(140, 60, 240) * 0.55f, 0f,
				glow.Size() * 0.5f, 0.11f, SpriteEffects.None, 0f);
			sb.Draw(glow, center, null, new Color(255, 235, 255) * 0.9f, 0f,
				glow.Size() * 0.5f, 0.045f, SpriteEffects.None, 0f);

			sb.End();
			sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
				DepthStencilState.None, RasterizerState.CullNone, null,
				Main.GameViewMatrix.TransformationMatrix);

			return false;
		}
	}
}
