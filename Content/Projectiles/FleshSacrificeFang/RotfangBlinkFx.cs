using Luxcinder.Assets.Register;
using Luxcinder.Common.Graphics.Vfx;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Content.Projectiles.FleshSacrificeFang
{
	/// <summary>
	/// 腐牙匕首处决闪现的视觉爆点（2026-11-23）：起点与落点各放一枚，
	/// 由 <c>RotfangBlink.fx</c> 画外扩的「&lt;」形冲击 + 八向撕裂细芒 + 中心闪白，纯视觉、不开伤害。
	/// <para>ai[0] = 传导方向角（让「&lt;」顺着闪现方向张开）。</para>
	/// </summary>
	public sealed class RotfangBlinkFx : ModProjectile
	{
		private const int Life = 26;
		private const float BandHeight = 110f;
		private const float LengthPadding = 90f;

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

		public override void AI() => Projectile.velocity = Vector2.Zero;

		public override void Unload() => _whitePixel = null;

		public override bool PreDraw(ref Color lightColor)
		{
			Effect effect = LuxShader.RotfangBlink;
			Texture2D noise = LuxNoiseTextures.Soft;
			if (effect is null || effect.IsDisposed || noise is null || noise.IsDisposed)
				return false;

			if (_whitePixel is null || _whitePixel.IsDisposed)
			{
				_whitePixel = new Texture2D(Main.instance.GraphicsDevice, 1, 1);
				_whitePixel.SetData(new[] { Color.White });
			}

			float progress = 1f - Projectile.timeLeft / (float)Life;

			float length = MathHelper.Clamp(Projectile.ai[1], 48f, 1800f);
			float sizeX = length + LengthPadding;
			float sizeY = BandHeight;

			GraphicsDevice device = Main.instance.GraphicsDevice;
			Vector2 drawPos = Projectile.Center - Main.screenPosition;
			Vector2 worldSize = new Vector2(sizeX, sizeY) * Main.GameViewMatrix.Zoom;
			Matrix view = Main.GameViewMatrix.TransformationMatrix;

			Matrix projection = Matrix.CreateOrthographicOffCenter(
				0f, device.Viewport.Width, device.Viewport.Height, 0f, 0f, 1f);

			Vector3 primary = new Color(120, 40, 200).ToVector3();
			Vector3 secondary = new Color(240, 180, 255).ToVector3();

			SpriteBatch sb = Main.spriteBatch;
			sb.End();
			sb.Begin(SpriteSortMode.Immediate, BlendState.Additive, Main.DefaultSamplerState,
				DepthStencilState.None, RasterizerState.CullNone, null, view);

			if (VfxMaterials.TryConfigureSpriteField(
					effect,
					new SpriteFieldMaterial(progress, worldSize, primary, secondary),
					view * projection,
					Main.GlobalTimeWrappedHourly))
			{
				effect.CurrentTechnique.Passes[0].Apply();
				device.Textures[1] = noise;
				device.SamplerStates[1] = SamplerState.LinearWrap;
				sb.Draw(_whitePixel, drawPos, null, Color.White, Projectile.ai[0], new Vector2(0.5f),
					new Vector2(sizeX, sizeY), SpriteEffects.None, 0f);
			}

			sb.End();
			sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
				DepthStencilState.None, RasterizerState.CullNone, null, view);

			return false;
		}
	}
}
