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

			// 结束帧和刀（弹幕）同一帧收手：否则上一帧顶的 itemAnimation=2 还会让原版多画一帧"还在用武器"的手
			float age = Projectile.localAI[0]++;
			if (age > LifeFrames)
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

			float t = age / (LifeFrames - 1f);
			float windup = MathHelper.SmoothStep(0f, 1f, MathHelper.Clamp(t / 0.22f, 0f, 1f));
			float drive = MathHelper.SmoothStep(0f, 1f, MathHelper.Clamp((t - 0.18f) / 0.34f, 0f, 1f));

			float armRotation = aimAngle - MathHelper.PiOver2 - 0.35f * windup + 0.35f * drive;
			player.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, armRotation);

			Vector2 hand = GetHand(player, armRotation);

			// 刀柄钉在手上（和藏势同款：手 + 朝向 3px），刀尖 = 刀柄 + 刀身。
			// 手的离身体距离只有 ~6px，撑不起 3.5 格，所以够不到的部分靠玩家前冲补，
			// 不再把整把刀推出去（2026-12-12 DxP：满蓄力空刺时刀会脱手）。
			float reach = Projectile.ai[1];
			float wantedLunge = MathHelper.Max(0f, reach - (Vector2.Dot(hand - player.MountedCenter, aim) + 3f + BladeLength));
			ApplyLunge(player, aim, wantedLunge * MathHelper.SmoothStep(0f, 1f, drive));

			// 前冲之后再取一次手的位置，保证这一帧刀柄仍然贴着手
			hand = GetHand(player, armRotation);

			Projectile.localAI[1] = armRotation;
			Projectile.Center = hand + aim * (3f + BladeLength);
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

		/// <summary>
		/// 突刺前冲：刀柄钉在手上，手撑不到的射程靠玩家往前迈一步补。
		/// 只前进不后退；前方是实心块就这一步不走（此时射程自然缩短，刀仍然在手里）。
		/// 累积位移记在 localAI[2]（各端按自己的玩家位置算，视觉一致）。
		/// </summary>
		private void ApplyLunge(Player player, Vector2 aim, float lunge)
		{
			// 只由本地主人推：其他端/服务器的玩家位置吃同步结果，避免叠加两次
			if (player.whoAmI != Main.myPlayer)
				return;

			float previous = Projectile.localAI[2];
			if (lunge <= previous)
				return;

			Vector2 next = player.position + aim * (lunge - previous);
			if (Collision.SolidCollision(next, player.width, player.height))
				return;

			player.position = next;
			Projectile.localAI[2] = lunge;
		}
	}
}
