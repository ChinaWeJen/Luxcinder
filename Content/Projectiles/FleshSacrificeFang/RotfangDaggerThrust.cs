using System;
using Luxcinder.Content.Items.BOSS_Booty.FleshSacrificeFang;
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
	/// 腐牙匕首的未满层突刺：从手部沿瞄准方向直线刺出，刀尖距离 = 攻击距离（2 格）。
	/// 蓄力层数由玩家在生成时折算进 <see cref="Projectile.ai"/>[1] 的长度里。
	/// </summary>
	public sealed class RotfangDaggerThrust : ModProjectile
	{
		public override string Texture =>
			"Luxcinder/Content/Items/BOSS_Booty/FleshSacrificeFang/RotfangDagger";

		private const int LifeFrames = 11;
		private const float HitWidth = 10f;

		// 贴图坐标系：刀柄（握点）与刀尖
		// 24×28 贴图，原点 = 中心 (12,14)，握点在原点 + (9,-10) = (21,4)
		private static readonly Vector2 Hilt = new(21f, 4f);
		private static readonly Vector2 Tip = new(1f, 26f);
		private static readonly float BladeLength = (Tip - Hilt).Length();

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
			Projectile.timeLeft = LifeFrames;
			Projectile.scale = 1f;
		}

		public override void OnSpawn(IEntitySource source)
		{
			Projectile.ai[1] = Projectile.ai[0];                  // 刀尖到玩家中心的距离（玩家传入）
			Projectile.ai[0] = Projectile.velocity.ToRotation();  // 瞄准角
			Projectile.velocity = Vector2.Zero;

			SoundEngine.PlaySound(SoundID.Item1 with { Volume = 0.6f, Pitch = 0.2f }, Projectile.Center);
		}

		public override void AI()
		{
			Player player = Owner;
			if (!player.active || player.dead || player.noItems || player.CCed)
			{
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

			float age = Projectile.localAI[0]++;
			if (age > LifeFrames)
			{
				Projectile.Kill();
				return;
			}

			float t = age / (LifeFrames - 1f);
			float windup = MathHelper.SmoothStep(0f, 1f, MathHelper.Clamp(t / 0.22f, 0f, 1f));
			float drive = MathHelper.SmoothStep(0f, 1f, MathHelper.Clamp((t - 0.18f) / 0.34f, 0f, 1f));
			float recover = MathHelper.SmoothStep(0f, 1f, MathHelper.Clamp((t - 0.72f) / 0.28f, 0f, 1f));

			float armRotation = aimAngle - MathHelper.PiOver2 - 0.35f * windup + 0.35f * drive;
			player.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, armRotation);

			Vector2 hand = player.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, armRotation);
			hand.Y += player.gfxOffY;

			// 刀尖：从「刀刃贴在手上」推到「玩家中心 + 攻击距离」，保证命中范围正好是 2 格
			float reach = Projectile.ai[1];
			Vector2 tipStart = hand + aim * BladeLength;
			Vector2 tipTarget = player.MountedCenter + aim * reach;
			float extend = MathHelper.Clamp(drive - recover * 0.35f, 0f, 1f);

			Projectile.localAI[1] = armRotation;
			Projectile.Center = Vector2.Lerp(tipStart, tipTarget, extend);
			Projectile.rotation = aimAngle;

			if (Projectile.timeLeft < 4)
				Projectile.Opacity = MathHelper.Clamp(Projectile.timeLeft / 4f, 0f, 1f);

			if (age > 1f && age < LifeFrames - 3f && Main.rand.NextBool(3))
			{
				Vector2 spawn = Vector2.Lerp(hand, Projectile.Center, Main.rand.NextFloat(0.4f, 1f));
				Vector2 velocity = Main.rand.NextVector2Circular(1.5f, 1.5f);
				Dust dust = Dust.NewDustDirect(spawn, 1, 1, DustID.PurpleTorch,
					velocity.X, velocity.Y, 100, default, 0.9f);
				dust.noGravity = true;
			}
		}

		public override bool? CanDamage()
		{
			float t = Projectile.localAI[0] / (LifeFrames - 1f);
			return t >= 0.12f && t <= 0.88f;
		}

		public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
		{
			Player player = Owner;
			if (!player.active || player.dead)
				return false;

			Vector2 hand = GetHand(player, Projectile.localAI[1]);
			float collisionPoint = 0f;
			return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(),
				hand, Projectile.Center, HitWidth, ref collisionPoint);
		}

		public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
		{
			for (int i = 0; i < 5; i++)
			{
				Vector2 velocity = Main.rand.NextVector2Circular(3f, 3f);
				Dust dust = Dust.NewDustDirect(target.Center, 1, 1,
					Main.rand.NextBool(2) ? DustID.Blood : DustID.PurpleTorch,
					velocity.X, velocity.Y, 100, default, 1.1f);
				dust.noGravity = true;
			}
		}

		public override bool PreDraw(ref Color lightColor)
		{
			Player player = Owner;
			if (!player.active || player.dead)
				return false;

			Texture2D texture = TextureAssets.Item[ModContent.ItemType<RotfangDagger>()].Value;
			if (texture is null || texture.IsDisposed)
				return false;

			float aimAngle = Projectile.ai[0];
			Vector2 aim = aimAngle.ToRotationVector2();
			bool flip = aim.X < 0f;
			float bodyAngle = (Tip - Hilt).ToRotation();
			float rot = flip ? aimAngle - (MathHelper.Pi - bodyAngle) : aimAngle - bodyAngle;
			SpriteEffects effects = flip ? SpriteEffects.FlipHorizontally : SpriteEffects.None;

			// 刀尖钉在弹幕中心，刀柄往回收一个刃长
			Vector2 hilt = Projectile.Center - aim * BladeLength;
			Vector2 drawPos = hilt - Main.screenPosition;
			Color body = Color.Lerp(lightColor, Color.White, 0.3f) * Projectile.Opacity;

			// 翻转时 origin.X 也要镜像（XOR），否则左手边握点会偏掉
			Vector2 origin = flip ? new Vector2(texture.Width - Hilt.X, Hilt.Y) : Hilt;

			Main.EntitySpriteDraw(texture, drawPos, null,
				new Color(150, 70, 255) * (0.35f * Projectile.Opacity),
				rot, origin, Projectile.scale * 1.15f, effects, 0);
			Main.EntitySpriteDraw(texture, drawPos, null, body,
				rot, origin, Projectile.scale, effects, 0);

			return false;
		}

		private static Vector2 GetHand(Player player, float armRotation)
		{
			Vector2 hand = player.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, armRotation);
			hand.Y += player.gfxOffY;
			return hand;
		}
	}
}
