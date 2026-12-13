using System;
using Luxcinder.Assets.Register;
using Luxcinder.Common.Graphics;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Projectiles.FleshSacrificeFang
{
	/// <summary>
	/// 血匕猛扑的起跳 / 落地特效（2026-12-13，DxP）：
	/// 脚下一圈贴地的椭圆冲击环 + 一圈向外溅开的血色火花，落地版更大更慢。
	/// <para>
	/// 做法照 <c>MaliceHitImpactParticle</c>：环走 <c>RingTrail</c>，火花走 <c>MuzzleSpark</c>，
	/// 都用 <see cref="LuxPrimitiveTrail"/> 的裸设备绘制。
	/// </para>
	/// <para>ai[0]：0 = 起跳，1 = 落地。</para>
	/// </summary>
	public sealed class WickedDaggerPounceFx : ModProjectile
	{
		private const int LaunchLife = 13;
		private const int LandLife = 20;
		private const int StreakCount = 14;
		private const int RingPoints = 40;
		private const float GroundSquash = 0.42f; // 地面椭圆的纵向压缩

		private readonly Vector2[] _streakDirs = new Vector2[StreakCount];
		private readonly float[] _streakLens = new float[StreakCount];
		private readonly float[] _streakWidths = new float[StreakCount];
		private readonly float[] _streakT = new float[StreakCount];

		private bool Land => Projectile.ai[0] >= 0.5f;
		private int Life => Land ? LandLife : LaunchLife;

		public override string Texture => "Terraria/Images/Projectile_1";

		public override void SetDefaults()
		{
			Projectile.width = 8;
			Projectile.height = 8;
			Projectile.aiStyle = -1;
			Projectile.friendly = false;
			Projectile.hostile = false;
			Projectile.penetrate = -1;
			Projectile.tileCollide = false;
			Projectile.ignoreWater = true;
			Projectile.timeLeft = LaunchLife;
		}

		public override bool ShouldUpdatePosition() => false;

		public override bool? CanDamage() => false;

		public override void OnSpawn(Terraria.DataStructures.IEntitySource source)
		{
			Projectile.timeLeft = Life;
			Projectile.velocity = Vector2.Zero;

			for (int i = 0; i < StreakCount; i++)
			{
				// 起跳偏下/两侧（蹬地），落地铺开得更均匀
				Vector2 dir = Main.rand.NextVector2Unit();
				if (!Land)
					dir.Y = MathF.Abs(dir.Y) * 0.7f + 0.3f;

				_streakDirs[i] = dir.SafeNormalize(Vector2.UnitY);
				_streakLens[i] = Main.rand.NextFloat(Land ? 34f : 18f, Land ? 86f : 46f);
				_streakWidths[i] = Main.rand.NextFloat(1.1f, Land ? 3.2f : 2.2f);
				_streakT[i] = Main.rand.NextFloat();
			}

			SpawnImpactDust();
		}

		public override void AI()
		{
			Projectile.velocity = Vector2.Zero;
		}

		private void SpawnImpactDust()
		{
			int count = Land ? 34 : 18;
			float spread = Land ? 74f : 40f;

			for (int i = 0; i < count; i++)
			{
				float angle = MathHelper.TwoPi * i / count + Main.rand.NextFloat(-0.15f, 0.15f);
				Vector2 dir = angle.ToRotationVector2();
				Vector2 position = Projectile.Center + new Vector2(dir.X, dir.Y * GroundSquash) * spread * 0.35f;
				Vector2 velocity = new Vector2(dir.X, dir.Y * GroundSquash) * Main.rand.NextFloat(Land ? 2.4f : 1.6f, Land ? 5.4f : 3.6f);
				velocity.Y -= Main.rand.NextFloat(0.3f, Land ? 2.4f : 1.4f);

				Dust dust = Dust.NewDustPerfect(position,
					Main.rand.NextBool(3) ? DustID.Shadowflame : BloodDust.Type,
					velocity, 100, default, Main.rand.NextFloat(1f, Land ? 1.7f : 1.3f));
				dust.noGravity = true;
			}

			// 落地再补一圈贴地慢雾
			if (!Land)
				return;

			for (int i = 0; i < 14; i++)
			{
				Vector2 position = Projectile.Center + Main.rand.NextVector2Circular(46f, 12f);
				Dust dust = Dust.NewDustPerfect(position, DustID.Crimson,
					Main.rand.NextVector2Circular(1.4f, 0.5f), 120, default, Main.rand.NextFloat(1.2f, 2f));
				dust.noGravity = true;
				dust.velocity.Y -= Main.rand.NextFloat(0f, 0.5f);
			}
		}

		public override bool PreDraw(ref Color lightColor)
		{
			Effect ringEffect = LuxShader.RingTrail;
			Effect sparkEffect = LuxShader.MuzzleSpark;
			if (ringEffect is null || ringEffect.IsDisposed || sparkEffect is null || sparkEffect.IsDisposed)
				return false;

			Texture2D noise = TextureCache.Get("Luxcinder/Assets/Textures/SoftNoise");
			if (noise is null || noise.IsDisposed)
				return false;

			float t = 1f - Projectile.timeLeft / (float)Math.Max(1, Life);
			float inv = 1f - t;
			float easeOut = 1f - (1f - t) * (1f - t);
			float fade = MathF.Pow(inv, 1.15f);

			Vector2 center = Projectile.Center;

			SpriteBatch spriteBatch = Main.spriteBatch;
			spriteBatch.End();

			// 贴地椭圆冲击环
			float radius = MathHelper.Lerp(Land ? 10f : 6f, Land ? 88f : 40f, easeOut);
			float ringWidth = MathHelper.Lerp(Land ? 8f : 5f, 1.4f, t);

			Vector2[] ringPoints = new Vector2[RingPoints];
			for (int i = 0; i < RingPoints; i++)
			{
				float angle = MathHelper.TwoPi * i / RingPoints;
				ringPoints[i] = center + new Vector2(MathF.Cos(angle), MathF.Sin(angle) * GroundSquash) * radius;
			}

			Color ringColor = Color.Lerp(new Color(255, 110, 110), new Color(150, 20, 30), t) * (fade * 0.9f);
			var ring = new LuxPrimitiveTrail(_ => ringWidth, _ => ringColor, ringEffect, 26, true);
			ring.Draw(ringPoints, -Main.screenPosition, noise, (float)Main.GlobalTimeWrappedHourly, closed: true);

			// 向外溅开的血色火花
			for (int i = 0; i < StreakCount; i++)
			{
				float len = _streakLens[i] * (0.35f + 0.65f * easeOut);
				Vector2 dir = _streakDirs[i];
				Vector2 head = center + dir * len;
				Vector2 mid = center + dir * len * 0.5f;

				Color color = Color.Lerp(new Color(160, 10, 25), new Color(255, 130, 130), _streakT[i]) * (fade * 0.95f);
				var streak = new LuxPrimitiveTrail(_ => _streakWidths[i], _ => color, sparkEffect, 12, false);
				streak.Draw(new[] { center, mid, head, head + dir * 2f }, -Main.screenPosition, noise,
					(float)Main.GlobalTimeWrappedHourly * 1.9f + i * 1.7f, false);
			}

			spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.Additive, SamplerState.PointClamp,
				DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);

			return false;
		}
	}
}
