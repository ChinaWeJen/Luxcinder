using System;
using Luxcinder.Assets.Register;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Projectiles.Vowrose
{
	/// <summary>
	/// 誓约玫瑰 · 魔法外圈「魔力余波」爆炸（2026-11-16）。
	/// 纯视觉弹幕：伤害/减益在 <c>VowrosePlayer.BurstManaAftermath</c> 里结算，这里只负责
	/// 用专用 shader <c>ManaAftermathBurst.fx</c> 画半径 3 格的余波（不复用任何旧特效）。
	/// 批次体操范本：IceRiftPortalFx（End → Immediate/Additive → 设参 → Apply → Textures[1] 绑噪声 → 画 → End → 还原）。
	/// </summary>
	public class VowroseManaBurst : ModProjectile
	{
		private const string NoiseTexturePath = "Luxcinder/Assets/Textures/SoftNoise";
		private const int Lifetime = 42;      // 0.7 秒
		private const float RadiusPx = 48f;   // 3 格

		private static Texture2D _whitePixel;
		private static Asset<Texture2D> _noise;

		private ref float Timer => ref Projectile.localAI[0];

		public override string Texture => "Luxcinder/Common/Empty"; // 本体完全由 PreDraw 画

		public override void SetDefaults()
		{
			Projectile.width = (int)(RadiusPx * 2f);
			Projectile.height = (int)(RadiusPx * 2f);
			Projectile.aiStyle = -1;
			Projectile.tileCollide = false;
			Projectile.friendly = false;
			Projectile.hostile = false;
			Projectile.damage = 0;
			Projectile.penetrate = -1;
			Projectile.timeLeft = Lifetime;
			Projectile.ignoreWater = true;
		}

		public override void AI()
		{
			Timer++;
			float progress = MathHelper.Clamp(Timer / Lifetime, 0f, 1f);

			Lighting.AddLight(Projectile.Center, (1f - progress) * 0.55f, (1f - progress) * 0.30f, (1f - progress) * 0.85f);

			if (!Main.dedServ)
			{
				// 紫焰余烬：向外抛散，尾段收量
				int count = progress < 0.5f ? 3 : 1;
				for (int i = 0; i < count; i++)
				{
					float ang = Main.rand.NextFloat(MathHelper.TwoPi);
					float spd = Main.rand.NextFloat(2.2f, 5.2f) * (1f - progress * 0.6f);
					Dust dust = Dust.NewDustPerfect(
						Projectile.Center + Main.rand.NextVector2Circular(RadiusPx * 0.55f, RadiusPx * 0.55f),
						Main.rand.NextBool(3) ? DustID.PurpleTorch : DustID.ManaRegeneration,
						new Vector2(MathF.Cos(ang), MathF.Sin(ang)) * spd,
						100,
						default,
						Main.rand.NextFloat(0.9f, 1.5f));
					dust.noGravity = true;
				}
			}

			if (Timer >= Lifetime)
				Projectile.Kill();
		}

		public override bool PreDraw(ref Color lightColor)
		{
			Effect effect = LuxShader.ManaAftermathBurst;
			if (effect is not { IsDisposed: false })
				return false;

			_noise ??= ModContent.Request<Texture2D>(NoiseTexturePath, AssetRequestMode.ImmediateLoad);
			if (_whitePixel is null)
			{
				_whitePixel = new Texture2D(Main.instance.GraphicsDevice, 1, 1);
				_whitePixel.SetData(new[] { Color.White });
			}

			float progress = MathHelper.Clamp(Timer / Lifetime, 0f, 1f);

			SpriteBatch spriteBatch = Main.spriteBatch;
			Matrix view = Main.GameViewMatrix.TransformationMatrix;
			Matrix projection = Matrix.CreateOrthographicOffCenter(
				0f,
				Main.instance.GraphicsDevice.Viewport.Width,
				Main.instance.GraphicsDevice.Viewport.Height,
				0f,
				0f,
				1f);

			spriteBatch.End();
			spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.Additive, SamplerState.LinearWrap, DepthStencilState.None, Main.Rasterizer, null, view);

			effect.Parameters["MatrixTransform"].SetValue(view * projection);
			effect.Parameters["uTime"].SetValue(Main.GlobalTimeWrappedHourly);
			effect.Parameters["uProgress"].SetValue(progress);
			// 精灵被拉成方形：像素距离场需要真实屏幕像素尺寸
			effect.Parameters["uSpriteSize"].SetValue(new Vector2(RadiusPx * 2f) * new Vector2(view.M11, view.M22));
			effect.Parameters["uColorMain"].SetValue(new Vector3(0.42f, 0.22f, 0.66f));
			effect.Parameters["uColorSecondary"].SetValue(new Vector3(0.86f, 0.62f, 1.0f));
			effect.CurrentTechnique.Passes[0].Apply();
			// sampler 不在 Parameters 集合里（运行时实证），噪声在 Apply() 之后绑 Textures[1]
			Main.instance.GraphicsDevice.Textures[1] = _noise.Value;

			Vector2 drawPos = Projectile.Center - Main.screenPosition;
			drawPos = new Vector2((int)drawPos.X, (int)drawPos.Y);
			Vector2 origin = new(0.5f);
			Vector2 scale = new(RadiusPx * 2f);
			spriteBatch.Draw(_whitePixel, drawPos, null, Color.White, 0f, origin, scale, SpriteEffects.None, 0f);

			spriteBatch.End();
			spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState, DepthStencilState.None, Main.Rasterizer, null, view);
			return false;
		}
	}
}
