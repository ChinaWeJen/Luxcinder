using System;
using Luxcinder.Assets.Register;
using Luxcinder.Common.Graphics;
using Luxcinder.Common.Graphics.Vfx;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Projectiles.FleshSacrificeFang
{
	/// <summary>
	/// 血匕猛扑的起跳 / 落地特效（2026-12-13，DxP「方向性双生」）：
	/// 起跳 = 脚下压地暗盘 + 只往脚下/两侧蹬的半圈冲击；落地 = 不规则血泊 + 冠状溅射。
	/// 两套都走同一个 <c>BloodImpact.fx</c>（pass0 起跳 / pass1 落地），
	/// 方向感由 shader 的上下半圈权重决定，不再靠调半径区分。
	/// <para>外圈辅料仍是 <c>MuzzleSpark</c> 短带，走 <see cref="LuxPrimitiveTrail"/> 裸设备绘制。</para>
	/// <para>ai[0]：0 = 起跳，1 = 落地。</para>
	/// </summary>
	public sealed class WickedDaggerPounceFx : ModProjectile
	{
		private const int LaunchLife = 11;
		private const int LandLife = 30;
		private const int StreakCount = 14;
		private const int RingPoints = 40;
		private const float GroundSquash = 0.42f; // 地面椭圆的纵向压缩（火花/尘用）
		private const float LaunchFlatten = 0.34f; // 冲击 quad 的纵向压缩（比火花更贴地）
		private const float LandFlatten = 0.30f;
		private const float LandQuadWidth = 232f;
		private const float LaunchQuadWidth = 132f;

		private readonly Vector2[] _streakDirs = new Vector2[StreakCount];
		private readonly float[] _streakLens = new float[StreakCount];
		private readonly float[] _streakWidths = new float[StreakCount];
		private readonly float[] _streakT = new float[StreakCount];
		private static Texture2D _whitePixel;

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
				// 起跳往下/两侧蹬地；落地向外铺开
				Vector2 dir = Main.rand.NextVector2Unit();
				if (!Land)
					dir.Y = MathF.Abs(dir.Y) * 0.85f + 0.15f;

				_streakDirs[i] = dir.SafeNormalize(Vector2.UnitY);
				_streakLens[i] = Main.rand.NextFloat(Land ? 30f : 16f, Land ? 88f : 38f);
				_streakWidths[i] = Main.rand.NextFloat(1.0f, Land ? 3.2f : 2.0f);
				_streakT[i] = Main.rand.NextFloat();
			}

			SpawnImpactDust();
		}

		public override void AI()
		{
			Projectile.velocity = Vector2.Zero;
		}

		public override void Unload() => _whitePixel = null;

		private void SpawnImpactDust()
		{
			int count = Land ? 32 : 16;
			float spread = Land ? 74f : 40f;

			for (int i = 0; i < count; i++)
			{
				float angle = MathHelper.TwoPi * i / count + Main.rand.NextFloat(-0.15f, 0.15f);
				Vector2 dir = angle.ToRotationVector2();

				// 起跳：尘被踩向斜下/外侧（蹬地）；落地：血点均匀溅开
				if (!Land && dir.Y < 0f)
					dir.Y *= 0.25f;

				Vector2 position = Projectile.Center + new Vector2(dir.X, dir.Y * GroundSquash) * spread * 0.35f;
				Vector2 velocity = new Vector2(dir.X, dir.Y * GroundSquash) * Main.rand.NextFloat(Land ? 2.4f : 1.8f, Land ? 5.4f : 4.2f);
				velocity.Y -= Main.rand.NextFloat(0.2f, Land ? 2.4f : 0.9f);

				// 纯血尘：这里原来每 3 颗混 1 颗 Shadowflame（27 紫火），
				// 一圈摆下来整环发紫，和血匕首的红色不搭。
				Dust dust = Dust.NewDustPerfect(position, BloodDust.Type,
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

		/// <summary>
		/// 贴地冲击：<c>BloodImpact.fx</c> 走 sprite-field 契约，quad 固定大小、预先压成贴地椭圆，
		/// 膨胀全部交给 shader（edgeR / ringR），避免像素带宽跟着 quad 一起缩放。
		/// 混合刻意用 NonPremultiplied：血泊需要把地面压暗，Additive 只能发亮，读不出「一滩血」。
		/// </summary>
		private bool TryDrawBloodImpact(float progress, Vector2 center, bool land)
		{
			Effect effect = LuxShader.BloodImpact;
			Texture2D noiseTexture = LuxNoiseTextures.Soft;
			if (effect is null || effect.IsDisposed || noiseTexture is null || noiseTexture.IsDisposed)
				return false;

			GraphicsDevice device = Main.instance.GraphicsDevice;
			if (_whitePixel is null || _whitePixel.IsDisposed)
			{
				_whitePixel = new Texture2D(device, 1, 1);
				_whitePixel.SetData(new[] { Color.White });
			}

			float widthPx = land ? LandQuadWidth : LaunchQuadWidth;
			float heightPx = widthPx * (land ? LandFlatten : LaunchFlatten);
			Vector2 zoom = Main.GameViewMatrix.Zoom;

			// 血泊中心略往下压，避免整块暗红盖住腿部；脚踝以上只留一点点
			Vector2 drawPos = center + new Vector2(0f, land ? 8f : 3f) - Main.screenPosition;

			Matrix view = Main.GameViewMatrix.TransformationMatrix;
			Matrix projection = Matrix.CreateOrthographicOffCenter(
				0f, device.Viewport.Width, device.Viewport.Height, 0f, 0f, 1f);

			Vector3 main = land
				? new Color(255, 96, 92).ToVector3()
				: new Color(255, 122, 88).ToVector3();
			Vector3 secondary = land
				? new Color(92, 6, 18).ToVector3()
				: new Color(78, 8, 14).ToVector3();

			SpriteBatch spriteBatch = Main.spriteBatch;
			spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.NonPremultiplied, SamplerState.LinearWrap,
				DepthStencilState.None, Main.Rasterizer, null, view);

			bool configured = VfxMaterials.TryConfigureSpriteField(
				effect,
				new SpriteFieldMaterial(progress, new Vector2(widthPx, heightPx) * zoom, main, secondary),
				view * projection,
				(float)Main.GlobalTimeWrappedHourly + Projectile.whoAmI * 0.13f);

			if (configured)
			{
				effect.CurrentTechnique.Passes[land ? 1 : 0].Apply();
				device.Textures[1] = noiseTexture;
				device.SamplerStates[1] = SamplerState.LinearWrap;
				spriteBatch.Draw(_whitePixel, drawPos, null, Color.White, 0f,
					new Vector2(0.5f), new Vector2(widthPx, heightPx), SpriteEffects.None, 0f);
			}

			spriteBatch.End();
			return configured;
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

			// 起跳 / 落地都走 BloodImpact；缺失时才回退到共用 RingTrail 细环
			if (!TryDrawBloodImpact(t, center, Land))
			{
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
			}

			// 向外溅开的血色火花：落地带一点被抛起的弧度，起跳贴地压出去
			for (int i = 0; i < StreakCount; i++)
			{
				float len = _streakLens[i] * (0.35f + 0.65f * easeOut);
				Vector2 dir = _streakDirs[i];
				Vector2 head = center + dir * len;
				Vector2 mid = center + dir * len * 0.5f;

				if (Land)
					head.Y -= _streakT[i] * 7f * easeOut;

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
