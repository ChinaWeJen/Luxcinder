using System;
using System.Collections.Generic;
using Luxcinder.Assets.Register;
using Luxcinder.Common.Graphics;
using Luxcinder.Content.Effects;
using Luxcinder.Content.Items.QuenchedSeries;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Projectiles.QuenchedSeries
{
	/// <summary>
	/// 合金撕裂者（重剑，2026-12-14 重做）的自定义挥舞：
	/// 纯 2D 大弧度劈砍——沉腰后拉（蓄势）→ 快速重劈（伤害段）→ 收势 → 回收。
	/// <para>
	/// 结构参考 Calamity 的 BaseSwordHoldoutProjectile：弹幕不设 hide，走正常弹幕绘制
	/// （PreDraw 内画拖尾 + 剑体后返回 false）；拖尾不是逐帧存点，而是按当前进度从
	/// 重劈起点到当前角度**解析采样 48 个点**，得到没有折角的平滑月牙。
	/// </para>
	/// <para>ai[0] = 基准瞄准角；ai[1] = 朝向 × 持续帧数。</para>
	/// </summary>
	public sealed class AlloyRipperSwing : ModProjectile
	{
		private const int DefaultDuration = 48;
		private const int TrailSamples = 48;

		// ===== 挥砍几何（平面 2D）=====
		private const float Reach = 89.6f; // 握点(-1,77) 到剑尖(48,2) 约 89.59px
		private const float HitWidth = 26f;

		// ===== 时间轴（0~1）=====
		private const float WindupEnd = 0.30f;  // 蓄势结束 / 开始劈
		private const float SlashEnd = 0.60f;   // 重劈结束
		private const float FollowEnd = 0.78f;  // 收势结束 / 开始回收

		// ===== 角度（相对基准瞄准角，屏幕顺时针为正）=====
		private const float StartDegrees = -128f; // 举到身后上方
		private const float EndDegrees = 92f;     // 劈到身前下方
		private const float FollowOvershootDegrees = 10f;
		private const float RestDegrees = 56f;
		private const float WindupPullDegrees = 14f;

		// ===== 剑贴图（50×78，原点/中心 25,39）：握点 = 中心 + (-26, 38) = 贴图像素 (-1, 77)；剑尖在右上 =====
		private const float HiltX = -1f;
		private const float HiltY = 77f;
		private const float TipX = 48f;
		private const float TipY = 2f;
		private static readonly float BladeTextureAngle = MathF.Atan2(TipY - HiltY, TipX - HiltX);

		private readonly List<Vector2> _points = new();
		private const int FlagSound = 1 << 0;
		private static bool _loggedFallback;

		private Player Owner => Main.player[Projectile.owner];

		public override string Texture => "Luxcinder/Content/Items/QuenchedSeries/AlloyRipper";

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
			Projectile.timeLeft = 3600;
		}

		public override void OnSpawn(IEntitySource source)
		{
			Projectile.spriteDirection = Main.MouseWorld.X >= Owner.MountedCenter.X ? 1 : -1;
			int duration = Duration;
			Projectile.localNPCHitCooldown = duration + 2;
			Projectile.rotation = Projectile.ai[0];
		}

		private int Duration
		{
			get
			{
				int duration = (int)MathF.Abs(Projectile.ai[1]);
				return duration > 0 ? duration : DefaultDuration;
			}
		}

		public override void SendExtraAI(System.IO.BinaryWriter writer)
		{
			writer.Write((sbyte)Projectile.spriteDirection);
		}

		public override void ReceiveExtraAI(System.IO.BinaryReader reader)
		{
			Projectile.spriteDirection = reader.ReadSByte();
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
			int duration = Duration;
			float age = Projectile.localAI[0]++;
			if (age >= duration)
			{
				player.itemAnimation = 0;
				player.itemTime = 0;
				player.heldProj = -1;
				Projectile.Kill();
				return;
			}

			// 维持手持姿态（同 Calamity BaseSwordHoldoutProjectile）
			player.itemAnimation = 2;
			player.itemTime = 2;
			player.heldProj = Projectile.whoAmI;
			player.ChangeDir(Projectile.spriteDirection >= 0 ? 1 : -1);

			float t = age / MathF.Max(1f, duration - 1f);
			int flags = (int)Projectile.localAI[1];

			float baseRot = Projectile.ai[0];
			float dirSign = Projectile.spriteDirection >= 0 ? 1f : -1f;
			float theta = ComputeTheta(t) * dirSign;

			// 纯 2D 扫掠：刀尖方向 = 瞄准角 + θ（朝左时镜像 θ，保持上→下劈砍而不是反着撩上来）
			float bladeRotation = baseRot + theta;
			Projectile.rotation = bladeRotation;

			float armRotation = bladeRotation - MathHelper.PiOver2;
			player.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, armRotation);

			Vector2 hand = GetHandPosition(player);
			Vector2 offset = bladeRotation.ToRotationVector2() * Reach;
			Vector2 tip = hand + offset;
			Projectile.Center = tip;
			Projectile.velocity = Vector2.Zero;
			Projectile.scale = 1f;

			if ((flags & FlagSound) == 0 && t >= WindupEnd)
			{
				SoundEngine.PlaySound(SoundID.Item1 with { Volume = 0.9f, Pitch = -0.30f }, player.Center);
				flags |= FlagSound;
				Projectile.localAI[1] = flags;
			}

			float opacity = TrailOpacity(t);
			if (opacity > 0.01f)
			{
				Lighting.AddLight(Projectile.Center,
					new Vector3(1.0f, 0.62f, 0.28f) * (0.85f * opacity));
				Lighting.AddLight(hand + offset * 0.5f,
					new Vector3(0.30f, 0.42f, 0.62f) * (0.45f * opacity));
			}

			if (IsDamagePhase(t) && Main.rand.NextBool(2))
				SpawnBladeSparks(hand, tip);
		}

		private static float ComputeTheta(float t)
		{
			float start = MathHelper.ToRadians(StartDegrees);
			float end = MathHelper.ToRadians(EndDegrees);
			float overshoot = MathHelper.ToRadians(FollowOvershootDegrees);

			if (t < WindupEnd)
			{
				float p = WindupEnd <= 0f ? 1f : t / WindupEnd;
				return MathHelper.Lerp(start - MathHelper.ToRadians(WindupPullDegrees), start,
					MathHelper.SmoothStep(0f, 1f, p));
			}

			if (t < SlashEnd)
			{
				float p = (t - WindupEnd) / (SlashEnd - WindupEnd);
				return MathHelper.Lerp(start, end, MathHelper.SmoothStep(0f, 1f, p));
			}

			if (t < FollowEnd)
			{
				float p = (t - SlashEnd) / (FollowEnd - SlashEnd);
				return MathHelper.Lerp(end, end + overshoot, MathHelper.SmoothStep(0f, 1f, p));
			}

			float q = MathHelper.Clamp((t - FollowEnd) / MathF.Max(0.0001f, 1f - FollowEnd), 0f, 1f);
			return MathHelper.Lerp(end + overshoot, MathHelper.ToRadians(RestDegrees),
				MathHelper.SmoothStep(0f, 1f, q));
		}

		private static bool IsDamagePhase(float t) => t >= WindupEnd && t < FollowEnd;

		private static float TrailOpacity(float t)
		{
			if (t < WindupEnd)
				return 0f;

			if (t < WindupEnd + 0.04f)
				return MathHelper.Lerp(0f, 1f, (t - WindupEnd) / 0.04f);

			if (t < FollowEnd)
				return 1f;

			float q = (t - FollowEnd) / MathF.Max(0.0001f, 1f - FollowEnd);
			return 1f - MathHelper.SmoothStep(0f, 1f, q);
		}

		private float CurrentPhaseT()
		{
			int duration = Duration;
			return Projectile.localAI[0] / MathF.Max(1f, duration - 1f);
		}

		private Vector2 GetHandPosition(Player player)
		{
			float armRotation = Projectile.rotation - MathHelper.PiOver2;
			Vector2 hand = player.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, armRotation);
			hand.Y += player.gfxOffY;
			return hand;
		}

		private void SpawnBladeSparks(Vector2 hand, Vector2 tip)
		{
			float along = Main.rand.NextFloat(0.25f, 1f);
			Vector2 pos = Vector2.Lerp(hand, tip, along) + Main.rand.NextVector2Circular(4f, 4f);
			bool cool = Main.rand.NextBool(3);
			int dustType = cool ? DustID.SilverFlame : (Main.rand.NextBool(2) ? DustID.Torch : DustID.Firefly);
			Color color = cool ? new Color(190, 220, 255) : new Color(255, 170, 80);

			Dust dust = Dust.NewDustPerfect(pos, dustType, Main.rand.NextVector2Circular(1.8f, 1.8f),
				100, color, Main.rand.NextFloat(0.9f, 1.5f));
			dust.noGravity = true;
		}

		public override bool? CanDamage() => IsDamagePhase(CurrentPhaseT());

		public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
		{
			Player player = Owner;
			if (!player.active || player.dead)
				return false;

			if (!IsDamagePhase(CurrentPhaseT()))
				return false;

			Vector2 hand = GetHandPosition(player);
			float collisionPoint = 0f;
			return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(),
				hand, Projectile.Center, HitWidth * Projectile.scale, ref collisionPoint);
		}

		public override void CutTiles()
		{
			Player player = Owner;
			if (!player.active || player.dead)
				return;

			Vector2 hand = GetHandPosition(player);
			Utils.PlotTileLine(hand, Projectile.Center, 20f * Projectile.scale, DelegateMethods.CutTiles);
		}

		public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
		{
			target.AddBuff(BuffID.OnFire, 360);

			for (int i = 0; i < 10; i++)
			{
				bool cool = i % 3 == 0;
				int dustType = cool ? DustID.SilverFlame : DustID.Firefly;
				Color color = cool ? new Color(190, 220, 255) : new Color(255, 150, 50);
				Dust dust = Dust.NewDustPerfect(target.Center + Main.rand.NextVector2Circular(target.width * 0.4f, target.height * 0.4f),
					dustType, Main.rand.NextVector2Circular(2.6f, 2.6f), 80, color, Main.rand.NextFloat(1.0f, 1.7f));
				dust.noGravity = true;
			}

			if (Projectile.owner == Main.myPlayer)
				ScreenShakeSystem.ShakeAt(target.Center, 2.0f, 320f);
		}

		public override bool PreDraw(ref Color lightColor)
		{
			Player player = Owner;
			if (!player.active || player.dead)
				return false;

			Vector2 hand = GetHandPosition(player);
			DrawTrail(hand);
			DrawBlade(lightColor, hand);
			return false;
		}

		private void DrawTrail(Vector2 hand)
		{
			Effect effect = LuxShader.AlloySlashTrail ?? LuxShader.BloodSlashTrail ?? LuxShader.RingTrail;
			if (effect is null || effect.IsDisposed)
				return;

			if (LuxShader.AlloySlashTrail is null && !_loggedFallback)
			{
				_loggedFallback = true;
				ModLoader.GetMod("Luxcinder")?.Logger.Warn("[AlloyRipperSwing] AlloySlashTrail missing; using fallback trail shader.");
			}

			float t = CurrentPhaseT();
			float opacity = TrailOpacity(t);
			float endT = MathF.Min(t, FollowEnd);
			if (opacity <= 0.01f || endT <= WindupEnd + 0.0001f)
				return;

			Texture2D noise = ProceduralNoises.SoftCloudNoise;
			if (noise is null || noise.IsDisposed)
				return;

			// 解析采样：从重劈起点到当前角度均匀取 48 个点，得到无折角的平滑月牙，
			// 不再依赖逐帧存点（帧数低时会折成多边形）。
			// 中心线取刀身中线（58% 挥砍半径），配 42% 半径的半宽 → 月牙从握把附近一直铺到刀尖。
			float dirSign = Projectile.spriteDirection >= 0 ? 1f : -1f;
			const float MidReach = Reach * 0.58f;
			_points.Clear();
			for (int i = 0; i <= TrailSamples; i++)
			{
				float st = MathHelper.Lerp(WindupEnd, endT, i / (float)TrailSamples);
				float rot = Projectile.ai[0] + ComputeTheta(st) * dirSign;
				_points.Add(hand + rot.ToRotationVector2() * MidReach);
			}

			// LuxTrailBridge/LuxTrailBatch 把最后一个顶点对放在倒数第二个点上：末尾补一个切线引导点
			Vector2 lead = _points[^1] - _points[^2];
			lead = lead.LengthSquared() > 0.0001f ? lead.SafeNormalize(Vector2.Zero) : Vector2.Zero;
			_points.Add(_points[^1] + lead * 2f);

			float time = (float)Main.GlobalTimeWrappedHourly;

			// 单条月牙（Calamity 剑拖尾思路）：横截面由 shader 做内缘淡出 + 外缘银蓝切割亮边，
			// 宽度从尾端收细过渡到满宽；顶点色暗铜 → 熔金。
			var trail = new LuxPrimitiveTrail(
				completion =>
				{
					float full = Reach * 0.42f;
					return full * (0.25f + 0.75f * MathF.Pow(completion, 0.65f));
				},
				completion =>
				{
					Color color = Color.Lerp(new Color(105, 48, 24), new Color(235, 160, 80), completion);
					color.A = (byte)(255 * opacity * MathF.Pow(completion, 0.90f));
					return color;
				}, effect, TrailSamples, false);

			// 朝左时扫掠变成逆时针，LuxTrailBridge 的横截面内外侧会互换；
			// 给 AlloySlashTrail.fx 传 uFlip 把 outerness（刀尖侧外缘）翻回来。
			effect.Parameters["uFlip"]?.SetValue(dirSign < 0f ? 1f : 0f);

			SpriteBatch spriteBatch = Main.spriteBatch;
			spriteBatch.End();
			trail.Draw(_points, -Main.screenPosition, noise, time);
			// 手持弹幕在玩家绘制阶段（Immediate 批次 + spriteBuffer）里被调用：
			// 必须以 Immediate 恢复，否则下一层 ArmOverItem（挥动的手）会沿用上一个
			// 批次遗留的 Additive 混合状态，看起来像没吃到全屏滤镜。
			spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, Main.DefaultSamplerState,
				DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);
		}

		private void DrawBlade(Color lightColor, Vector2 hand)
		{
			Texture2D texture = TextureAssets.Item[ModContent.ItemType<AlloyRipper>()].Value;
			if (texture is null || texture.IsDisposed)
				return;

			float rotation = Projectile.rotation;
			Vector2 origin;
			float rotationOffset;
			SpriteEffects effects;

			if (Projectile.spriteDirection >= 0)
			{
				origin = new Vector2(HiltX, HiltY);
				rotationOffset = -BladeTextureAngle;
				effects = SpriteEffects.None;
			}
			else
			{
				origin = new Vector2(texture.Width - HiltX, HiltY);
				rotationOffset = MathHelper.Pi + BladeTextureAngle;
				effects = SpriteEffects.FlipHorizontally;
			}

			Vector2 drawPos = hand - Main.screenPosition;
			Color body = Color.Lerp(lightColor, Color.White, 0.30f);
			Vector2 bladeDir = rotation.ToRotationVector2();

			SpriteBatch spriteBatch = Main.spriteBatch;
			Matrix view = Main.GameViewMatrix.TransformationMatrix;

			// 加色层：沿刀身的残影 + 熔金/银蓝双层轮廓辉光
			spriteBatch.End();
			spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.Additive, Main.DefaultSamplerState,
				DepthStencilState.None, Main.Rasterizer, null, view);

			for (int i = 1; i <= 3; i++)
			{
				Vector2 ghostPos = drawPos - bladeDir * (8f * i);
				float ghostAlpha = 0.34f / i;
				Color ghost = i % 2 == 0 ? new Color(255, 130, 50) : new Color(130, 190, 255);
				spriteBatch.Draw(texture, ghostPos, null, ghost * ghostAlpha,
					rotation + rotationOffset, origin, Projectile.scale * (1f - 0.05f * i), effects, 0f);
			}

			spriteBatch.Draw(texture, drawPos, null,
				new Color(255, 120, 45) * 0.34f,
				rotation + rotationOffset, origin, Projectile.scale * 1.12f, effects, 0f);
			spriteBatch.Draw(texture, drawPos, null,
				new Color(120, 180, 255) * 0.18f,
				rotation + rotationOffset, origin, Projectile.scale * 1.05f, effects, 0f);

			spriteBatch.End();
			spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, Main.DefaultSamplerState,
				DepthStencilState.None, Main.Rasterizer, null, view);

			spriteBatch.Draw(texture, drawPos, null, body, rotation + rotationOffset, origin,
				Projectile.scale, effects, 0f);
		}
	}
}
