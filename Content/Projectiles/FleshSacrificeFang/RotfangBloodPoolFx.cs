using System;
using Luxcinder.Assets.Register;
using Luxcinder.Common.Graphics;
using Luxcinder.Common.Graphics.Vfx;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Projectiles.FleshSacrificeFang;

/// <summary>
/// 腐牙匕首处决击杀的紫色血泊（2026-12-16 DxP）：
/// 复用血匕落地的 <c>BloodImpact.fx</c> pass1（不规则血泊 + 冠状溅射），
/// 只把配色换成腐牙的紫色，并在生成时喷一圈紫色血尘。
/// </summary>
public sealed class RotfangBloodPoolFx : ModProjectile
{
	private const int Life = 36;
	private const int StreakCount = 12;
	private const int RingPoints = 32;
	private const float Flatten = 0.30f;
	private const float QuadWidth = 248f;

	private readonly Vector2[] _streakDirs = new Vector2[StreakCount];
	private readonly float[] _streakLens = new float[StreakCount];
	private readonly float[] _streakWidths = new float[StreakCount];
	private readonly float[] _streakT = new float[StreakCount];
	private static Texture2D _whitePixel;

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
		Projectile.timeLeft = Life;
	}

	public override bool ShouldUpdatePosition() => false;

	public override bool? CanDamage() => false;

	public override void OnSpawn(IEntitySource source)
	{
		Projectile.velocity = Vector2.Zero;
		Projectile.timeLeft = Life;

		for (int i = 0; i < StreakCount; i++)
		{
			Vector2 dir = Main.rand.NextVector2Unit();
			dir.Y = MathF.Abs(dir.Y) * 0.65f + 0.12f;
			_streakDirs[i] = dir.SafeNormalize(Vector2.UnitY);
			_streakLens[i] = Main.rand.NextFloat(26f, 82f);
			_streakWidths[i] = Main.rand.NextFloat(1.0f, 3.0f);
			_streakT[i] = Main.rand.NextFloat();
		}

		SpawnSplashDust();
	}

	public override void AI()
	{
		Projectile.velocity = Vector2.Zero;
	}

	public override void Unload() => _whitePixel = null;

	private void SpawnSplashDust()
	{
		if (Main.dedServ)
			return;

		int count = 26;
		for (int i = 0; i < count; i++)
		{
			float angle = MathHelper.TwoPi * i / count + Main.rand.NextFloat(-0.2f, 0.2f);
			Vector2 dir = angle.ToRotationVector2();
			if (dir.Y < 0f)
				dir.Y *= 0.45f;

			Vector2 position = Projectile.Center + new Vector2(dir.X, dir.Y * 0.4f) * Main.rand.NextFloat(6f, 40f);
			Vector2 velocity = new Vector2(dir.X, dir.Y * 0.55f) * Main.rand.NextFloat(2.0f, 5.2f);
			velocity.Y -= Main.rand.NextFloat(0.4f, 2.6f);

			Dust dust = Dust.NewDustPerfect(position, DustID.PurpleTorch, velocity,
				100, default, Main.rand.NextFloat(1.0f, 1.7f));
			dust.noGravity = true;
		}
	}

	private bool TryDrawBloodImpact(float progress, Vector2 center)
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

		float widthPx = QuadWidth;
		float heightPx = widthPx * Flatten;
		Vector2 zoom = Main.GameViewMatrix.Zoom;
		Vector2 drawPos = center + new Vector2(0f, 8f) - Main.screenPosition;

		Matrix view = Main.GameViewMatrix.TransformationMatrix;
		Matrix projection = Matrix.CreateOrthographicOffCenter(
			0f, device.Viewport.Width, device.Viewport.Height, 0f, 0f, 1f);

		// 紫色：亮紫边缘 + 暗紫血心
		Vector3 main = new Color(192, 92, 255).ToVector3();
		Vector3 secondary = new Color(70, 10, 116).ToVector3();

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
			effect.CurrentTechnique.Passes[1].Apply();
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

		float t = 1f - Projectile.timeLeft / (float)Life;
		float inv = 1f - t;
		float easeOut = 1f - (1f - t) * (1f - t);
		float fade = MathF.Pow(inv, 1.15f);

		Vector2 center = Projectile.Center;
		SpriteBatch spriteBatch = Main.spriteBatch;
		spriteBatch.End();

		if (!TryDrawBloodImpact(t, center))
		{
			float radius = MathHelper.Lerp(10f, 84f, easeOut);
			float ringWidth = MathHelper.Lerp(8f, 1.4f, t);
			Vector2[] ringPoints = new Vector2[RingPoints];
			for (int i = 0; i < RingPoints; i++)
			{
				float angle = MathHelper.TwoPi * i / RingPoints;
				ringPoints[i] = center + new Vector2(MathF.Cos(angle), MathF.Sin(angle) * Flatten) * radius;
			}

			Color ringColor = Color.Lerp(new Color(210, 120, 255), new Color(80, 14, 140), t) * (fade * 0.9f);
			var ring = new LuxPrimitiveTrail(_ => ringWidth, _ => ringColor, ringEffect, 26, true);
			ring.Draw(ringPoints, -Main.screenPosition, noise, (float)Main.GlobalTimeWrappedHourly, closed: true);
		}

		// 向外溅开的紫色血刺
		for (int i = 0; i < StreakCount; i++)
		{
			float len = _streakLens[i] * (0.35f + 0.65f * easeOut);
			Vector2 dir = _streakDirs[i];
			Vector2 head = center + dir * len;
			Vector2 mid = center + dir * len * 0.5f;
			head.Y -= _streakT[i] * 7f * easeOut;

			Color color = Color.Lerp(new Color(104, 16, 168), new Color(228, 150, 255), _streakT[i]) * (fade * 0.95f);
			var streak = new LuxPrimitiveTrail(_ => _streakWidths[i], _ => color, sparkEffect, 12, false);
			streak.Draw(new[] { center, mid, head, head + dir * 2f }, -Main.screenPosition, noise,
				(float)Main.GlobalTimeWrappedHourly * 1.9f + i * 1.7f, false);
		}

		spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
			DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);

		return false;
	}
}
