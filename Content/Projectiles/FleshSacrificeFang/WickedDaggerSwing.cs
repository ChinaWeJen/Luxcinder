using System;
using System.Collections.Generic;
using Luxcinder.Assets.Register;
using Luxcinder.Common.Graphics;
using Luxcinder.Content.Items.BOSS_Booty.FleshSacrificeFang;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Projectiles.FleshSacrificeFang
{
	/// <summary>
	/// 邪恶血匕 P1：反手伪 3D 横砍（匕首尺寸，单段）。
	/// 小弧度 ±60°、短半径、深度缩放/压暗；轨迹用 BloodSlashTrail shader。
	/// </summary>
	public sealed class WickedDaggerSwing : ModProjectile
	{
		public override string Texture =>
			"Luxcinder/Content/Items/BOSS_Booty/FleshSacrificeFang/WickedBloodDagger";

		private const float Reach = 38f;
		private const float DepthTilt = 0.6f;
		private const float DepthScale = 0.30f;
		private const float DownTiltDegrees = 20f;
		private const float HitWidth = 12f;

		private const float StartDegrees = -60f;
		private const float EndDegrees = 60f;
		private const float WindupFraction = 3f / 15f;
		private const float SlashFraction = 8f / 15f;

		private const float HiltX = 16f;
		private const float HiltY = 47f;

		// 相对玩家锚点的局部坐标：玩家移动只整体平移，不改变拖尾几何形状
		private const int TrailPointCount = 10;
		private readonly Vector2[] _trailPoints = new Vector2[TrailPointCount];
		private int _trailHead = -1;
		private int _trailCount;
		private readonly List<Vector2> _smoothPoints = new();
		private Vector2 _trailTipLocal;

		private Player Owner => Main.player[Projectile.owner];

		public override void SetStaticDefaults()
		{
			ProjectileID.Sets.HeldProjDoesNotUsePlayerGfxOffY[Type] = true;
			ModLoader.GetMod("Luxcinder")?.Logger.Info("[WickedDaggerSwing] build 2026-11-21a loaded");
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
			Projectile.timeLeft = 3600;
		}

		public override void AI()
		{
			Player player = Owner;
			if (!player.active || player.dead || player.noItems || player.CCed)
			{
				Projectile.Kill();
				return;
			}

			int duration = (int)MathF.Abs(Projectile.ai[1]);
			if (duration <= 0)
				duration = 15;

			// 结束帧和刀（弹幕）同一帧收手：否则上一帧顶的 itemAnimation=2 还会让原版多画一帧"还在用武器"的手
			float age = Projectile.localAI[0]++;
			if (age >= duration)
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
			Projectile.spriteDirection = Projectile.ai[1] >= 0f ? 1 : -1;
			player.ChangeDir(Projectile.spriteDirection >= 0 ? 1 : -1);

			float t = age / MathF.Max(1f, duration - 1f);
			float baseRot = Projectile.ai[0];
			baseRot += MathHelper.ToRadians(DownTiltDegrees)
				* (Projectile.spriteDirection >= 0 ? 1f : -1f);

			float theta = ComputeTheta(t);
			float depth = MathF.Sin(theta);
			float depthScale = 1f + DepthScale * depth;
			float radius = Reach * depthScale;

			Vector2 forward = baseRot.ToRotationVector2();
			Vector2 side = forward.RotatedBy(MathHelper.PiOver2);
			if (side.Y < 0f)
				side = -side;

			Vector2 offset = forward * (radius * MathF.Cos(theta))
				+ side * (radius * depth * DepthTilt);
			float bladeRotation = offset.ToRotation();
			Projectile.rotation = bladeRotation;

			float armRotation = bladeRotation - MathHelper.PiOver2;
			player.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, armRotation);

			Vector2 hand = player.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, armRotation);
			hand.Y += player.gfxOffY;

			Projectile.Center = hand + offset;
			_trailTipLocal = Projectile.Center - GetTrailAnchor(player);
			Projectile.velocity = Vector2.Zero;
			Projectile.scale = 0.55f * depthScale;

			if (t >= WindupFraction && Projectile.localAI[1] == 0f)
			{
				Projectile.localAI[1] = 1f;
				ClearTrail();
				Projectile.localNPCHitCooldown = duration + 2;
				SoundEngine.PlaySound(SoundID.Item1 with { Volume = 0.7f, Pitch = 0.05f }, player.Center);
			}

			PushTrailPoint(_trailTipLocal);

			if (IsDamagePhase(t) && Main.rand.NextBool(4))
				SpawnDust(hand, Projectile.Center);
		}

		private static float ComputeTheta(float t)
		{
			float start = MathHelper.ToRadians(StartDegrees);
			float end = MathHelper.ToRadians(EndDegrees);
			float slashEnd = WindupFraction + SlashFraction;

			if (t < WindupFraction)
			{
				float p = t / WindupFraction;
				return MathHelper.Lerp(start - MathHelper.ToRadians(12f), start,
					MathHelper.SmoothStep(0f, 1f, p));
			}

			if (t < slashEnd)
			{
				float p = (t - WindupFraction) / SlashFraction;
				return MathHelper.Lerp(start, end, MathHelper.SmoothStep(0f, 1f, p));
			}

			float q = MathF.Min(1f, (t - slashEnd) / MathF.Max(0.0001f, 1f - slashEnd));
			return MathHelper.Lerp(end, end + MathHelper.ToRadians(10f), q);
		}

		private static bool IsDamagePhase(float t) =>
			t >= WindupFraction && t < WindupFraction + SlashFraction;

		private void ClearTrail()
		{
			_trailHead = -1;
			_trailCount = 0;
		}

		/// <summary>拖尾局部坐标系锚点：玩家脚底 + 绘制偏移；整条拖尾随玩家整体平移而不变形。</summary>
		private static Vector2 GetTrailAnchor(Player player)
			=> player.Bottom + new Vector2(0f, player.gfxOffY);

		private void PushTrailPoint(Vector2 point)
		{
			_trailHead = (_trailHead + 1) % TrailPointCount;
			_trailPoints[_trailHead] = point;
			if (_trailCount < TrailPointCount)
				_trailCount++;
		}

		private void SpawnDust(Vector2 hand, Vector2 tip)
		{
			Vector2 pos = Vector2.Lerp(hand, tip, Main.rand.NextFloat(0.3f, 1f));
			Vector2 velocity = Main.rand.NextVector2Circular(1.5f, 1.5f);
			Dust dust = Dust.NewDustDirect(pos, 1, 1, DustID.Blood,
				velocity.X, velocity.Y, 100, default, 1f);
			dust.noGravity = true;
		}

		public override bool? CanDamage()
		{
			int duration = (int)MathF.Abs(Projectile.ai[1]);
			if (duration <= 0)
				duration = 15;
			return IsDamagePhase(Projectile.localAI[0] / MathF.Max(1f, duration - 1f));
		}

		public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
		{
			Player player = Owner;
			if (!player.active || player.dead)
				return false;

			int duration = (int)MathF.Abs(Projectile.ai[1]);
			if (duration <= 0)
				duration = 15;
			if (!IsDamagePhase(Projectile.localAI[0] / MathF.Max(1f, duration - 1f)))
				return false;

			float armRotation = Projectile.rotation - MathHelper.PiOver2;
			Vector2 hand = player.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, armRotation);
			hand.Y += player.gfxOffY;

			float collisionPoint = 0f;
			return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(),
				hand, Projectile.Center, HitWidth * Projectile.scale, ref collisionPoint);
		}

		public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
		{
			for (int i = 0; i < 3; i++)
			{
				Vector2 velocity = Main.rand.NextVector2Circular(2.5f, 2.5f);
				Dust dust = Dust.NewDustDirect(target.Center, 1, 1, DustID.Blood,
					velocity.X, velocity.Y, 100, default, 1f);
				dust.noGravity = true;
			}
		}

		public override void CutTiles()
		{
			Player player = Owner;
			if (!player.active || player.dead)
				return;

			float armRotation = Projectile.rotation - MathHelper.PiOver2;
			Vector2 hand = player.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, armRotation);
			hand.Y += player.gfxOffY;
			Utils.PlotTileLine(hand, Projectile.Center, 16f, DelegateMethods.CutTiles);
		}

		public override bool PreDraw(ref Color lightColor)
		{
			Player player = Owner;
			if (!player.active || player.dead)
				return false;

			float armRotation = Projectile.rotation - MathHelper.PiOver2;
			Vector2 hand = player.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, armRotation);
			hand.Y += player.gfxOffY;

			DrawTrail();
			DrawBlade(lightColor, hand);
			return false;
		}

		private void DrawTrail()
		{
			Effect effect = LuxShader.BloodSlashTrail ?? LuxShader.RingTrail;
			if (effect is null || effect.IsDisposed || _trailCount < 2)
				return;

			int duration = (int)MathF.Abs(Projectile.ai[1]);
			if (duration <= 0)
				duration = 15;
			float t = Projectile.localAI[0] / MathF.Max(1f, duration - 1f);
			float opacity = TrailOpacity(t);
			if (opacity <= 0.01f)
				return;

			List<Vector2> points = new(_trailCount + 1);
			int start = (_trailHead - (_trailCount - 1) + TrailPointCount * 2) % TrailPointCount;
			for (int i = 0; i < _trailCount; i++)
				points.Add(_trailPoints[(start + i) % TrailPointCount]);
			points.Add(_trailTipLocal);
			if (points.Count <= 2)
				return;

			Texture2D noise = TextureCache.Get("Luxcinder/Assets/Textures/SoftNoise");

			TrailSmoothing.Resample(points, _smoothPoints, 72, 2f);
			if (_smoothPoints.Count <= 2)
				return;

			// 局部坐标 → 世界坐标：整条拖尾按当前玩家锚点整体平移，玩家移动不会拉扯/歪曲几何
			Vector2 anchor = GetTrailAnchor(Owner);
			for (int i = 0; i < _smoothPoints.Count; i++)
				_smoothPoints[i] += anchor;

			var trail = new LuxPrimitiveTrail(
				completion =>
				{
					float width = MathHelper.Lerp(2f, 11f, completion);
					width *= 1f - TrailSmoothing.HeadEase(0.94f, completion) * 0.5f;
					return width;
				},
				completion =>
				{
					Color color = Color.Lerp(new Color(90, 0, 8), new Color(235, 35, 30), completion);
					color.A = (byte)(255 * opacity * MathF.Pow(completion, 1.2f));
					return color;
				},
				effect, 48, false);

			SpriteBatch sb = Main.spriteBatch;
			sb.End();
			trail.Draw(_smoothPoints, -Main.screenPosition, noise, (float)Main.GlobalTimeWrappedHourly);
			sb.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, Main.DefaultSamplerState,
				DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);
		}

		private static float TrailOpacity(float t)
		{
			float slashEnd = WindupFraction + SlashFraction;
			if (t < WindupFraction)
				return 0f;
			if (t < WindupFraction + 0.06f)
				return MathHelper.Lerp(0f, 1f, (t - WindupFraction) / 0.06f);
			if (t < slashEnd)
				return 1f;
			float q = (t - slashEnd) / MathF.Max(0.0001f, 1f - slashEnd);
			return 1f - MathHelper.SmoothStep(0f, 1f, q);
		}

		private void DrawBlade(Color lightColor, Vector2 hand)
		{
			Texture2D texture = TextureAssets.Item[ModContent.ItemType<WickedBloodDagger>()].Value;
			if (texture is null || texture.IsDisposed)
				return;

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

			float depth = MathHelper.Clamp((Projectile.scale / 0.55f - 1f) / DepthScale, -1f, 1f);
			float near = (depth + 1f) * 0.5f;
			Color body = Color.Lerp(lightColor, Color.White, 0.25f) * MathHelper.Lerp(0.72f, 1.15f, near);

			Main.EntitySpriteDraw(texture, hand - Main.screenPosition, null,
				new Color(220, 35, 45) * MathHelper.Lerp(0.12f, 0.35f, near),
				Projectile.rotation + rotationOffset, origin, Projectile.scale * 1.12f, effects, 0);

			Main.EntitySpriteDraw(texture, hand - Main.screenPosition, null, body,
				Projectile.rotation + rotationOffset, origin, Projectile.scale, effects, 0);
		}
	}
}
