using Luxcinder.Assets.Register;
using Luxcinder.Content.Players;
using Luxcinder.Content.Projectiles.FleshSacrificeFang;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Projectiles.FleshSacrificeFang
{
	/// <summary>
	/// 嗜血之刃狂暴时每刀末尾甩出的血刃（2026-11-21）。
	/// 复用剑契的月牙贴图，调成血红色；命中吃一次近战伤害并溅血。
	/// </summary>
	public sealed class BloodThirstWave : ModProjectile
	{
		public override string Texture =>
			"Luxcinder/Content/Projectiles/MeleeSwing/SwordContract_Weapon/SwordContractWave";

		public override void SetStaticDefaults()
		{
			ProjectileID.Sets.TrailingMode[Type] = 2;
			ProjectileID.Sets.TrailCacheLength[Type] = 10;
		}

		public override void SetDefaults()
		{
			Projectile.width = 30;
			Projectile.height = 30;
			Projectile.aiStyle = -1;
			Projectile.scale = 1f;

			Projectile.friendly = true;
			Projectile.hostile = false;
			Projectile.penetrate = 2;
			Projectile.tileCollide = false;
			Projectile.ignoreWater = true;
			Projectile.DamageType = DamageClass.Melee;

			Projectile.usesLocalNPCImmunity = true;
			Projectile.localNPCHitCooldown = 12;

			Projectile.timeLeft = 45;
		}

		public override void AI()
		{
			Projectile.rotation = Projectile.velocity.ToRotation();
			Projectile.velocity *= 0.975f;

			if (Projectile.velocity.LengthSquared() < 0.25f)
			{
				Projectile.Kill();
				return;
			}

			if (Main.rand.NextBool(2))
			{
				Vector2 velocity = Main.rand.NextVector2Circular(1.8f, 1.8f);
				Dust dust = Dust.NewDustDirect(Projectile.Center, 1, 1, BloodDust.Type,
					velocity.X, velocity.Y, 100, default, 1.2f);
				dust.noGravity = true;
			}
		}

		public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
		{
			Player player = Main.player[Projectile.owner];
			if (!player.active || player.dead)
				return;

			float multiplier = player.GetModPlayer<BloodthirstyBladePlayer>().GetSameTargetDamageMultiplier(target);
			if (multiplier < 0.999f)
				modifiers.FinalDamage *= multiplier;
		}

		public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
		{
			if (Main.myPlayer == Projectile.owner)
			{
				var bp = Main.player[Projectile.owner].GetModPlayer<BloodthirstyBladePlayer>();
				bp.OnHitEnemy(target, damageDone);
				bp.RegisterHit(target);
			}

			for (int i = 0; i < 5; i++)
			{
				Vector2 velocity = Main.rand.NextVector2Circular(3f, 3f);
				Dust dust = Dust.NewDustDirect(target.Center, 1, 1, BloodDust.Type,
					velocity.X, velocity.Y, 100, default, 1.1f);
				dust.noGravity = true;
			}
		}

		public override bool PreDraw(ref Color lightColor)
		{
			Texture2D texture = Terraria.GameContent.TextureAssets.Projectile[Type].Value;
			Vector2 origin = texture.Size() * 0.5f;
			float fade = MathHelper.Clamp(Projectile.timeLeft / 12f, 0f, 1f);

			// 旧位置残影
			for (int i = Projectile.oldPos.Length - 1; i >= 0; i--)
			{
				Vector2 old = Projectile.oldPos[i];
				if (old == Vector2.Zero)
					continue;

				float t = 1f - i / (float)Projectile.oldPos.Length;
				Color ghost = new Color(170, 10, 20) * (0.35f * t * t * fade);
				float rotation = Projectile.oldRot.Length > i ? Projectile.oldRot[i] : Projectile.rotation;

				Main.EntitySpriteDraw(texture, old + Projectile.Size * 0.5f - Main.screenPosition,
					null, ghost, rotation, origin, Projectile.scale * (0.72f + 0.28f * t),
					SpriteEffects.None, 0);
			}

			Vector2 drawPos = Projectile.Center - Main.screenPosition;
			Color body = Color.Lerp(lightColor, new Color(255, 90, 80), 0.65f);

			Effect fx = LuxShader.BloodWave;
			if (fx is not null && !fx.IsDisposed)
			{
				Texture2D noise = ModContent.Request<Texture2D>("Luxcinder/Assets/Textures/SoftNoise",
					AssetRequestMode.ImmediateLoad).Value;

				SpriteBatch sb = Main.spriteBatch;
				sb.End();
				sb.Begin(SpriteSortMode.Immediate, BlendState.Additive, Main.DefaultSamplerState,
					DepthStencilState.None, RasterizerState.CullNone, null, Main.GameViewMatrix.TransformationMatrix);

				fx.Parameters["uTime"]?.SetValue((float)Main.GlobalTimeWrappedHourly);
				fx.CurrentTechnique.Passes[0].Apply();
				Main.instance.GraphicsDevice.Textures[1] = noise;

				Main.EntitySpriteDraw(texture, drawPos, null, Color.White * fade,
					Projectile.rotation, origin, Projectile.scale * 1.15f, SpriteEffects.None, 0);

				sb.End();
				sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
					DepthStencilState.None, RasterizerState.CullNone, null, Main.GameViewMatrix.TransformationMatrix);
			}
			else
			{
				// 血色外焰
				Main.EntitySpriteDraw(texture, drawPos, null, new Color(255, 40, 40) * (0.45f * fade),
					Projectile.rotation, origin, Projectile.scale * 1.18f, SpriteEffects.None, 0);

				// 热粉刀芯
				Main.EntitySpriteDraw(texture, drawPos, null, Color.Lerp(body, new Color(255, 110, 90), 0.6f) * fade,
					Projectile.rotation, origin, Projectile.scale * 0.82f, SpriteEffects.None, 0);
			}

			return false;
		}
	}
}
