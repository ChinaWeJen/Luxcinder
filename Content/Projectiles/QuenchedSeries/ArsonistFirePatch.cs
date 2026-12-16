using System;
using Luxcinder.Assets.Register;
using Luxcinder.Common.Graphics.Vfx;
using Luxcinder.Content.Buffs;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Projectiles.QuenchedSeries
{
	/// <summary>
	/// 纵火者火场（2026-12-13）：
	/// 前 14 帧用 <c>FireBurst.fx</c>（橙红火团 + 火环 + 火舌，不混白）爆开，之后是一小片持续燃烧的地面火。
	/// 火场本身是 <c>friendly</c> 弹幕，站在里面的敌人每 60 帧吃一跳伤害并被挂纵火灼烧（ArsonistBurn）。
	/// <para>ai[0]：0 = 箭留下的小火场，1 = 回旋镖爆燃的大火场。</para>
	/// <para>ai[1]：生成时的 timeLeft，用于算年龄。</para>
	/// </summary>
	public sealed class ArsonistFirePatch : ModProjectile
	{
		public const int MaxPatchesPerOwner = 4;
		private static Texture2D _whitePixel;

		public override string Texture => "Terraria/Images/Projectile_1";

		public override void SetDefaults()
		{
			Projectile.width = 64;
			Projectile.height = 64;
			Projectile.aiStyle = -1;
			Projectile.friendly = true;
			Projectile.hostile = false;
			Projectile.penetrate = -1;
			Projectile.tileCollide = false;
			Projectile.ignoreWater = true;
			Projectile.timeLeft = 150;
			Projectile.DamageType = DamageClass.Ranged;
			Projectile.usesLocalNPCImmunity = true;
			Projectile.localNPCHitCooldown = 60;
			Projectile.knockBack = 0f;
		}

		public override void OnSpawn(IEntitySource source)
		{
			bool big = Projectile.ai[0] >= 0.5f;
			int size = big ? 88 : 64;

			Vector2 center = Projectile.Center;
			Projectile.width = Projectile.height = size;
			Projectile.position = center - new Vector2(size * 0.5f);
			Projectile.timeLeft = big ? 120 : 150;
			Projectile.ai[1] = Projectile.timeLeft;
			Projectile.netUpdate = true;
		}

		public override bool ShouldUpdatePosition() => false;

		public override void AI()
		{
			Projectile.velocity = Vector2.Zero;

			bool big = Projectile.ai[0] >= 0.5f;
			float radius = big ? 78f : 56f;
			float fade = MathHelper.Clamp(Projectile.timeLeft / 30f, 0f, 1f);

			Lighting.AddLight(Projectile.Center, new Vector3(1.0f, 0.45f, 0.10f) * (0.85f * fade));

			if (!Main.rand.NextBool(2))
				return;

			Vector2 spawn = Projectile.Center + Main.rand.NextVector2Circular(radius * 0.7f, radius * 0.45f);
			Vector2 velocity = new(
				Main.rand.NextFloat(-0.6f, 0.6f),
				-Main.rand.NextFloat(0.4f, 1.8f));

			Dust dust = Dust.NewDustPerfect(spawn,
				Main.rand.NextBool(3) ? DustID.OrangeTorch : DustID.Torch,
				velocity, 100, new Color(255, 170, 60), Main.rand.NextFloat(0.9f, 1.7f));
			dust.noGravity = true;
		}

		public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
		{
			// 火场也只会施加纵火者的灼烧
			ArsonistBurn.Apply(target, Projectile.ai[0] >= 0.5f ? 300 : 240);
		}

		public override void Unload() => _whitePixel = null;

		/// <summary>场上已经有 <see cref="MaxPatchesPerOwner"/> 个火场时不再生成，防止刷屏。</summary>
		public static bool CanSpawn(int owner)
		{
			int type = ModContent.ProjectileType<ArsonistFirePatch>();
			int count = 0;
			for (int i = 0; i < Main.maxProjectiles; i++)
			{
				Projectile projectile = Main.projectile[i];
				if (!projectile.active || projectile.type != type || projectile.owner != owner)
					continue;

				count++;
				if (count >= MaxPatchesPerOwner)
					return false;
			}

			return true;
		}


		public override bool PreDraw(ref Color lightColor)
		{
			int max = (int)Projectile.ai[1];
			if (max <= 0)
				max = Projectile.timeLeft;

			float age = Math.Max(0f, max - Projectile.timeLeft);
			float fade = MathHelper.Clamp(Projectile.timeLeft / 30f, 0f, 1f);
			bool big = Projectile.ai[0] >= 0.5f;
			float radius = big ? 78f : 56f;
			Vector2 center = Projectile.Center;
			Vector2 drawPos = center - Main.screenPosition;
			Matrix view = Main.GameViewMatrix.TransformationMatrix;

			// 箭矢留下的小火场只余烬+火团，不放爆燃；只有抛弓引爆的大火场（big）才给 FireBurst 爆点。
			if (!big)
				fade *= MathHelper.Clamp(age / 10f, 0f, 1f);

			SpriteBatch spriteBatch = Main.spriteBatch;
			spriteBatch.End();

			// 前 14 帧：只有抛弓引爆的大火场才有 FireBurst 橙红爆开；箭矢落点不再爆
			if (big && age < 14f)
				TryDrawBurst(MathHelper.Clamp(age / 14f, 0f, 1f), radius, drawPos, view);

			// 之后：低矮的橙色火团 + 闪烁
			Texture2D bloom = ProceduralNoises.SoftBloomCircleAdditive;
			if (bloom is { IsDisposed: false })
			{
				float flicker = 0.90f + 0.10f * MathF.Sin(Main.GlobalTimeWrappedHourly * 9f + Projectile.whoAmI * 0.7f);
				float scale = radius * 1.7f / bloom.Width;

				spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.Additive, Main.DefaultSamplerState,
					DepthStencilState.None, Main.Rasterizer, null, view);
				spriteBatch.Draw(bloom, drawPos, null,
					new Color(255, 110, 30) * (0.55f * fade * flicker), 0f, bloom.Size() * 0.5f, scale,
					SpriteEffects.None, 0f);
				spriteBatch.Draw(bloom, drawPos, null,
					new Color(255, 165, 70) * (0.30f * fade), 0f, bloom.Size() * 0.5f, scale * 0.55f,
					SpriteEffects.None, 0f);
				spriteBatch.End();
			}

			spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
				DepthStencilState.None, Main.Rasterizer, null, view);
			return false;
		}

		private static bool TryDrawBurst(float progress, float radius, Vector2 drawPos, Matrix view)
		{
			Effect effect = LuxShader.FireBurst;
			Texture2D noise = LuxNoiseTextures.Soft;
			if (effect is null || effect.IsDisposed || noise is null || noise.IsDisposed)
				return false;

			if (_whitePixel is null || _whitePixel.IsDisposed)
			{
				_whitePixel = new Texture2D(Main.instance.GraphicsDevice, 1, 1);
				_whitePixel.SetData(new[] { Color.White });
			}

			float sizePx = (radius * 2.05f + 40f) * 1.5f;
			Vector2 zoom = Main.GameViewMatrix.Zoom;
			Matrix projection = Matrix.CreateOrthographicOffCenter(
				0f, Main.instance.GraphicsDevice.Viewport.Width,
				Main.instance.GraphicsDevice.Viewport.Height, 0f, 0f, 1f);

			// 暖黄橙（亮部）→ 赤橙（边缘/暗部），整个爆点不出现纯白
			Vector3 main = new Color(255, 186, 64).ToVector3();
			Vector3 secondary = new Color(224, 64, 16).ToVector3();

			SpriteBatch spriteBatch = Main.spriteBatch;
			spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.Additive, SamplerState.LinearWrap,
				DepthStencilState.None, Main.Rasterizer, null, view);

			bool configured = VfxMaterials.TryConfigureSpriteField(
				effect,
				new SpriteFieldMaterial(progress, new Vector2(sizePx) * zoom, main, secondary),
				view * projection,
				Main.GlobalTimeWrappedHourly);

			if (configured)
			{
				effect.CurrentTechnique.Passes[0].Apply();
				Main.instance.GraphicsDevice.Textures[1] = noise;
				Main.instance.GraphicsDevice.SamplerStates[1] = SamplerState.LinearWrap;
				spriteBatch.Draw(_whitePixel, drawPos, null, Color.White, 0f, new Vector2(0.5f),
					new Vector2(sizePx), SpriteEffects.None, 0f);
			}

			spriteBatch.End();
			return configured;
		}
	}
}
