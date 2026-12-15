using System;
using Luxcinder.Content.Buffs;
using Luxcinder.Content.Items.BOSS_Booty.FleshSacrificeFang;
using Luxcinder.Content.Players;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Projectiles.FleshSacrificeFang
{
	/// <summary>
	/// 邪恶血匕 P2：向前突刺。必定暴击 + 施加裂伤（6 HP/s，4 秒）。
	/// </summary>
	public sealed class WickedDaggerThrust : ModProjectile
	{
		public override string Texture =>
			"Luxcinder/Content/Items/BOSS_Booty/FleshSacrificeFang/WickedBloodDagger";

		private const float MinReach = 28f;
		private const float MaxReach = 52f;
		private const float HiltX = 16f;
		private const float HiltY = 47f;
		private const float HitWidth = 12f;

		private Player Owner => Main.player[Projectile.owner];

		public override void SetStaticDefaults()
		{
			ProjectileID.Sets.HeldProjDoesNotUsePlayerGfxOffY[Type] = true;
		}

		public override void SetDefaults()
		{
			Projectile.width = 4;
			Projectile.height = 4;
			Projectile.aiStyle = -1;
			Projectile.friendly = true;
			Projectile.hostile = false;
			Projectile.penetrate = -1;
			Projectile.tileCollide = false;
			Projectile.ignoreWater = true;
			Projectile.ownerHitCheck = true;
			Projectile.DamageType = DamageClass.Melee;
			Projectile.usesLocalNPCImmunity = true;
			Projectile.localNPCHitCooldown = 9999;
			Projectile.timeLeft = 12;
		}

		public override void OnSpawn(IEntitySource source)
		{
			Player player = Owner;
			Vector2 direction = Projectile.velocity.LengthSquared() > 0.01f
				? Projectile.velocity
				: new Vector2(player.direction == 0 ? 1f : player.direction, 0f);

			Projectile.ai[0] = direction.ToRotation();
			Projectile.velocity = Vector2.Zero;

			SoundEngine.PlaySound(Terraria.ID.SoundID.Item1 with { Volume = 0.6f, Pitch = 0.15f }, player.Center);
		}

		public override void AI()
		{
			Player player = Owner;
			if (!player.active || player.dead)
			{
				Projectile.Kill();
				return;
			}

			// 结束帧和刀（弹幕）同一帧收手：否则上一帧顶的 itemAnimation=2 还会让原版多画一帧"还在用武器"的手
			float age = Projectile.localAI[0]++;
			if (age > 12f)
			{
				player.itemAnimation = 0;
				player.itemTime = 0;
				player.heldProj = -1;
				Projectile.Kill();
				return;
			}

			player.itemAnimation = 2;
			player.itemTime = 2;
			player.heldProj = Projectile.whoAmI;

			float aimAngle = Projectile.ai[0];
			Vector2 aim = aimAngle.ToRotationVector2();
			Projectile.spriteDirection = aim.X >= 0f ? 1 : -1;
			player.ChangeDir(Projectile.spriteDirection);

			float t = age / 11f;
			float windup = MathHelper.SmoothStep(0f, 1f, MathHelper.Clamp(t / 0.18f, 0f, 1f));
			float drive = MathHelper.SmoothStep(0f, 1f, MathHelper.Clamp((t - 0.15f) / 0.35f, 0f, 1f));
			float recover = MathHelper.SmoothStep(0f, 1f, MathHelper.Clamp((t - 0.66f) / 0.34f, 0f, 1f));

			float armOffset = -0.55f * windup + 0.55f * drive - 0.10f * recover;
			float armRotation = aimAngle - MathHelper.PiOver2 + armOffset;
			float reach = MathHelper.Lerp(MinReach, MaxReach,
				MathHelper.Clamp(drive - recover * 0.30f, 0f, 1f));

			player.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, armRotation);
			Vector2 hand = player.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, armRotation);
			hand.Y += player.gfxOffY;

			Projectile.localAI[1] = armRotation;
			Projectile.localAI[2] = reach;

			Projectile.Center = hand + aim * reach;
			Projectile.rotation = aimAngle;
			Projectile.scale = 0.55f;

			if (Projectile.timeLeft < 5)
				Projectile.Opacity = MathHelper.Clamp(Projectile.timeLeft / 5f, 0f, 1f);
		}

		public override bool? CanDamage()
		{
			float t = Projectile.localAI[0] / 11f;
			return t >= 0.12f && t <= 0.88f;
		}

		public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
		{
			target.AddBuff(ModContent.BuffType<WickedBleed>(), WickedBloodDaggerPlayer.BleedDuration);

			for (int i = 0; i < 4; i++)
			{
				var velocity = Main.rand.NextVector2Circular(3f, 3f);
				var dust = Dust.NewDustDirect(target.Center, 1, 1, DustID.Blood,
					velocity.X, velocity.Y, 100, default, 1.1f);
				dust.noGravity = true;
			}
		}

		public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
		{
			var player = Owner;
			if (!player.active || player.dead)
				return false;

			float armRotation = Projectile.localAI[1];
			Vector2 hand = player.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, armRotation);
			hand.Y += player.gfxOffY;

			float collisionPoint = 0f;
			return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(),
				hand, Projectile.Center, HitWidth, ref collisionPoint);
		}

		public override void CutTiles()
		{
			var player = Owner;
			if (!player.active || player.dead)
				return;

			float armRotation = Projectile.localAI[1];
			Vector2 hand = player.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, armRotation);
			hand.Y += player.gfxOffY;
			Utils.PlotTileLine(hand, Projectile.Center, 16f, DelegateMethods.CutTiles);
		}

		public override bool PreDraw(ref Color lightColor)
		{
			var player = Owner;
			if (!player.active || player.dead)
				return false;

			Texture2D texture = TextureAssets.Item[ModContent.ItemType<WickedBloodDagger>()].Value;
			if (texture is null || texture.IsDisposed)
				return false;

			Vector2 origin;
			float rotationOffset;
			SpriteEffects effects;

			if (Projectile.spriteDirection >= 0)
			{
				origin = new Vector2(HiltX, HiltY);
				rotationOffset = MathHelper.PiOver4;
				effects = SpriteEffects.None;
			}
			else
			{
				origin = new Vector2(texture.Width - HiltX, HiltY);
				rotationOffset = MathHelper.Pi - MathHelper.PiOver4;
				effects = SpriteEffects.FlipHorizontally;
			}

			float armRotation = Projectile.localAI[1];
			Vector2 hand = player.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, armRotation);
			hand.Y += player.gfxOffY;
			Color body = Color.Lerp(lightColor, Color.White, 0.25f) * Projectile.Opacity;

			Main.EntitySpriteDraw(texture, hand - Main.screenPosition, null,
				new Color(220, 35, 45) * (0.30f * Projectile.Opacity),
				Projectile.rotation + rotationOffset, origin, Projectile.scale * 1.12f, effects, 0);

			Main.EntitySpriteDraw(texture, hand - Main.screenPosition, null, body,
				Projectile.rotation + rotationOffset, origin, Projectile.scale, effects, 0);

			return false;
		}
	}
}
