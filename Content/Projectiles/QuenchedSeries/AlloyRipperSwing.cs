using System;
using System.Collections.Generic;
using Luxcinder.Assets.Register;
using Luxcinder.Common.Graphics;
using Luxcinder.Content.Effects;
using Luxcinder.Content.Items.QuenchedSeries;
using Luxcinder.Content.Players;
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
		private const int TrailSamples = 96;
		// 回旋斩弧长均分前的密集参数采样数（避免 SmoothStep 端点减速把点堆成折痕）
		private const int SpinDenseSamples = 384;
		// 回旋斩拖尾最多保留接近一整圈（留 0.22rad ≈ 12.6° 缺口），避免第 3 段转满 360° 后头尾在终点重叠叠色
		private const float SpinTrailMaxSpan = MathHelper.TwoPi - 0.22f;

		// ===== 挥砍几何（平面 2D）=====
		private const float Reach = 89.6f; // 握点(-1,77) 到剑尖(48,2) 约 89.59px
		private const float HitWidth = 26f;

		// ===== 时间轴（0~1）=====
		private const float WindupEnd = 0.30f;  // 蓄势结束 / 开始劈
		private const float SlashEnd = 0.60f;   // 重劈结束
		private const float FollowEnd = 0.78f;  // 收势结束 / 开始回收

		// ===== 第 3 段：原地跳回旋斩（伪 3D）=====
		private const float SpinWindupEnd = 0.16f; // 蓄势结束 / 开始转体
		private const float SpinSlashEnd = 0.68f;  // 一周扫完
		private const float SpinFollowEnd = 0.86f; // 收势结束 / 拖尾开始淡出
		private const float SpinHopStart = 0.10f;  // 视觉起跳起点
		private const float SpinHopEnd = 0.84f;    // 落地
		private const float SpinHopHeight = 44f;   // 原地跳高度（视觉像素，仅改绘制）
		// 纵向压缩别太扁：0.66 既看得出是斜椭圆，又不会让拖尾带在小半径端折回自交（0.38 时曲率半径 < 带宽）
		private const float SpinOrbitTilt = 0.66f; // 水平回旋圆在屏幕上的纵向压缩（伪 3D 俯视透视）
		private const float SpinDownTiltDegrees = 16f; // 回旋椭圆整体向下斜一点（按朝向镜像）
		private const float SpinTrailReach = 0.72f; // 回旋拖尾中心线半径（比普攻更靠刀尖，保证椭圆环不折叠）
		private const float SpinTrailWidth = 0.27f; // 回旋拖尾半宽比例
		private const float SpinHiltOrbit = 20f;   // 握把绕身体中心的轨道半径
		private const float SpinDepthScale = 0.30f; // 近大远小幅度
		private const float SpinReachFactor = 0.94f; // 回旋斩刀身比例（略收一点避免范围过大）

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
		private readonly List<Vector2> _spinDense = new();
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
				ClearSpinPose(player);
				Projectile.Kill();
				return;
			}

			// 结束帧和刀（弹幕）同一帧收手：否则上一帧顶的 itemAnimation=2 还会让原版多画一帧"还在用武器"的手
			int duration = Duration;
			float age = Projectile.localAI[0]++;
			if (age >= duration)
			{
				ClearSpinPose(player);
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
			Vector2 hand;
			Vector2 offset;

			if (IsSpin)
			{
				// 第 3 段：原地跳起 + 绕身体一整圈的回旋斩（椭圆透视 + 近大远小 + 玩家整组压扁自转）
				// 刀必须握在真实手位上：先按椭圆方向摆手臂，再取 GetFrontHandPosition，
				// 并套用和 TransformDrawData 完全一样的伪 3D 挤压/抬升，刀柄才不会脱手。
				hand = ComputeSpinHand(player, t, dirSign,
					out float bladeRotation, out float spinScale, out float hop, out float yaw);

				float armAngle = bladeRotation - MathHelper.PiOver2;
				player.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, armAngle);

				Projectile.rotation = bladeRotation;
				Projectile.scale = spinScale;

				Vector2 tip = hand + bladeRotation.ToRotationVector2() * (Reach * SpinReachFactor * spinScale);
				Projectile.Center = tip;
				Projectile.velocity = Vector2.Zero;
				offset = tip - hand;

				AlloyRipperPlayer spinPlayer = player.GetModPlayer<AlloyRipperPlayer>();
				spinPlayer.SpinHop = hop;
				spinPlayer.SpinYaw = yaw;
				spinPlayer.SpinProjectileIndex = Projectile.whoAmI;
			}
			else
			{
				ClearSpinPose(player);

				float theta = ComputeTheta(t) * dirSign;

				// 纯 2D 扫掠：刀尖方向 = 瞄准角 + θ（朝左时镜像 θ，保持上→下劈砍而不是反着撩上来）
				float bladeRotation = baseRot + theta;
				Projectile.rotation = bladeRotation;

				float armRotation = bladeRotation - MathHelper.PiOver2;
				player.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, armRotation);

				hand = GetHandPosition(player);
				offset = bladeRotation.ToRotationVector2() * Reach;
				Projectile.Center = hand + offset;
				Projectile.velocity = Vector2.Zero;
				Projectile.scale = 1f;
			}

			float soundT = IsSpin ? SpinWindupEnd : WindupEnd;
			if ((flags & FlagSound) == 0 && t >= soundT)
			{
				SoundEngine.PlaySound(
					SoundID.Item1 with { Volume = IsSpin ? 1.0f : 0.9f, Pitch = IsSpin ? -0.45f : -0.30f },
					player.Center);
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
				SpawnBladeSparks(hand, Projectile.Center);
		}

		private bool IsSpin => Projectile.ai[2] > 0.5f;

		private static float SpinHopAt(float t)
		{
			if (t <= SpinHopStart || t >= SpinHopEnd)
				return 0f;

			float p = (t - SpinHopStart) / (SpinHopEnd - SpinHopStart);
			return MathF.Sin(p * MathHelper.Pi) * SpinHopHeight;
		}

		private static float SpinYawAt(float t, float sweepDir)
		{
			if (t < SpinWindupEnd)
			{
				float p = SpinWindupEnd <= 0f ? 1f : t / SpinWindupEnd;
				return -0.32f * sweepDir * MathHelper.SmoothStep(0f, 1f, p);
			}

			if (t < SpinSlashEnd)
			{
				float p = (t - SpinWindupEnd) / (SpinSlashEnd - SpinWindupEnd);
				return sweepDir * MathHelper.TwoPi * MathHelper.SmoothStep(0f, 1f, p);
			}

			return sweepDir * MathHelper.TwoPi;
		}

		private static float SpinAngleAt(float t, float baseRot, float sweepDir)
		{
			float start = baseRot + MathHelper.Pi;
			if (t < SpinWindupEnd)
			{
				float p = SpinWindupEnd <= 0f ? 1f : t / SpinWindupEnd;
				return start + MathHelper.Lerp(-0.35f * sweepDir, 0f, MathHelper.SmoothStep(0f, 1f, p));
			}

			if (t < SpinSlashEnd)
			{
				float p = (t - SpinWindupEnd) / (SpinSlashEnd - SpinWindupEnd);
				return start + sweepDir * MathHelper.TwoPi * MathHelper.SmoothStep(0f, 1f, p);
			}

			float q = MathHelper.Clamp((t - SpinSlashEnd) / MathF.Max(0.0001f, SpinFollowEnd - SpinSlashEnd),
				0f, 1f);
			return start + sweepDir * (MathHelper.TwoPi + 0.30f * MathHelper.SmoothStep(0f, 1f, q));
		}

		/// <summary>
		/// 计算回旋斩当前帧的真实握刀手位（世界坐标）：
		/// 先由椭圆轨道定刀身角 → 摆前臂 → 取真实手位 → 套用与玩家绘制相同的伪 3D 位移/水平压缩。
		/// </summary>
		private Vector2 ComputeSpinHand(Player player, float t, float sweepDir,
			out float bladeRotation, out float depthScale, out float hop, out float yaw)
		{
			hop = SpinHopAt(t);
			yaw = SpinYawAt(t, sweepDir);
			return ComputeSpinHandAt(player, t, sweepDir, hop, yaw, out bladeRotation, out depthScale);
		}

		/// <summary>
		/// 用指定的起跳高度与自转角投影某一时刻的刀身中点（拖尾采样用统一姿态，避免历史 hop/yaw 把中心线折成尖角）。
		/// </summary>
		private Vector2 ComputeSpinHandAt(Player player, float t, float sweepDir,
			float hop, float yaw, out float bladeRotation, out float depthScale)
		{
			float angle = SpinAngleAt(t, Projectile.ai[0], sweepDir);

			float sinA = MathF.Sin(angle);
			float cosA = MathF.Cos(angle);

			// 伪 3D 椭圆：刀身水平指向画面左右时全长，指向屏幕上方/下方（纵深方向）时按纵向压缩率缩短。
			// 只旋转方向不够（那样长度不变仍是正圆），还要把刀长按投影后的向量模长缩短：
			// |(cos a, sin a * T)| = sqrt(cos² + sin² * T²)，投影轨迹才是压扁的椭圆。
			float foreshorten = MathF.Sqrt(cosA * cosA + sinA * sinA * SpinOrbitTilt * SpinOrbitTilt);
			float depth = sinA; // >0 靠近镜头 → 稍稍放大
			depthScale = foreshorten * (1f + SpinDepthScale * 0.35f * depth);

			// 刀身朝水平圆的径向外侧；纵向压缩后得到椭圆平面里的朝向，再整体往下斜一点（按朝向镜像）
			bladeRotation = MathF.Atan2(sinA * SpinOrbitTilt, cosA)
				+ MathHelper.ToRadians(SpinDownTiltDegrees) * (sweepDir >= 0f ? 1f : -1f);

			float armRotation = bladeRotation - MathHelper.PiOver2;
			Vector2 rawHand = player.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, armRotation);
			rawHand.Y += player.gfxOffY;

			// 与 AlloyRipperPlayer.TransformDrawData 保持同一套变换：绕玩家中心水平压缩 + 整体上移起跳
			float cosYaw = MathF.Cos(yaw);
			float sx = MathF.Abs(cosYaw) < 0.12f ? (cosYaw >= 0f ? 0.12f : -0.12f) : cosYaw;
			Vector2 center = player.Center;
			return new Vector2(center.X + (rawHand.X - center.X) * sx, rawHand.Y - hop);
		}

		private void ClearSpinPose(Player player)
		{
			AlloyRipperPlayer mp = player.GetModPlayer<AlloyRipperPlayer>();
			if (mp.SpinProjectileIndex == -1 || mp.SpinProjectileIndex == Projectile.whoAmI)
				mp.ClearSpinPose();
		}

		public override void OnKill(int timeLeft)
		{
			if (Projectile.owner >= 0 && Projectile.owner < Main.maxPlayers)
			{
				Player owner = Main.player[Projectile.owner];
				if (owner is not null)
					ClearSpinPose(owner);
			}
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

		private bool IsDamagePhase(float t)
			=> IsSpin
				? t >= SpinWindupEnd && t < SpinSlashEnd
				: t >= WindupEnd && t < FollowEnd;

		private float TrailOpacity(float t)
		{
			if (IsSpin)
			{
				if (t < SpinWindupEnd)
					return 0f;

				if (t < SpinWindupEnd + 0.03f)
					return MathHelper.Lerp(0f, 1f, (t - SpinWindupEnd) / 0.03f);

				if (t < SpinFollowEnd)
					return 1f;

				float sq = (t - SpinFollowEnd) / MathF.Max(0.0001f, 1f - SpinFollowEnd);
				return 1f - MathHelper.SmoothStep(0f, 1f, sq);
			}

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
			// AI 开头做的是 float age = Projectile.localAI[0]++;，所以 AI 的 t = (localAI[0] - 1) / (duration - 1)。
			// 之前 PreDraw 直接读 localAI[0] 会提前一帧：手位按下一帧算、Projectile.rotation 仍是当前帧，
			// 回旋斩/普攻拖尾头与刀身错位，看起来刀身在晃。这里减 1 与 AI 当前帧对齐。
			float age = MathF.Max(0f, Projectile.localAI[0] - 1f);
			return age / MathF.Max(1f, duration - 1f);
		}

		/// <summary>
		/// 普攻的稳定持刀枢轴（玩家局部锚点）：不再用 <see cref="Player.GetFrontHandPosition"/>
		/// 那个随刀角绕身体转 ~10px 圆的手位，否则刀柄/拖尾整条每帧跟着晃。
		/// 玩家移动只整体平移枢轴，拖尾几何不变。
		/// </summary>
		private Vector2 GetSwingPivot(Player player)
		{
			float dir = Projectile.spriteDirection >= 0 ? 1f : -1f;
			Vector2 pivot = player.MountedCenter;
			pivot.Y += player.gfxOffY;
			pivot += new Vector2(-4f * dir, -2f);
			return pivot;
		}

		private Vector2 GetHandPosition(Player player)
		{
			if (IsSpin)
			{
				float dirSign = Projectile.spriteDirection >= 0 ? 1f : -1f;
				return ComputeSpinHand(player, CurrentPhaseT(), dirSign, out _, out _, out _, out _);
			}

			return GetSwingPivot(player);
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
			float startT = IsSpin ? SpinWindupEnd : WindupEnd;
			float maxEndT = IsSpin ? SpinFollowEnd : FollowEnd;
			float endT = MathF.Min(t, maxEndT);
			if (opacity <= 0.01f || endT <= startT + 0.0001f)
				return;

			// 通用分形杂色：R=fBm（熔流）/ G=ridged fBm（合金脉络）/ B=turbulence（火舌与火花）
			Texture2D noise = ProceduralNoises.FractalNoise;
			if (noise is null || noise.IsDisposed)
				return;

			// 解析采样：从重劈起点到当前角度均匀取点，得到无折角的平滑月牙，
			// 不再依赖逐帧存点（帧数低时会折成多边形）。
			// 中心线取刀身中线（58% 挥砍半径），配 42% 半径的半宽 → 月牙从握把附近一直铺到刀尖。
			float dirSign = Projectile.spriteDirection >= 0 ? 1f : -1f;
			const float MidReach = Reach * 0.58f;
			_points.Clear();
			if (IsSpin)
			{
				// 回旋斩：中心线按真实手位 + 刀身方向逐样本采样，和实际刀路完全重合。
				// 第 3 段是整圈 360° 回旋 + 收势再转 0.30rad；不裁剪的话拖尾头会扫回起点并与尾端重叠叠色，
				// 所以当跨度超过 SpinTrailMaxSpan 时用二分把起点往头部滑，让拖尾像蛇一样沿圆环滑动并始终留出缺口。
				float baseRot = Projectile.ai[0];
				float endAngle = SpinAngleAt(endT, baseRot, dirSign);
				float sampleStartT = startT;
				if (MathF.Abs(SpinAngleAt(startT, baseRot, dirSign) - endAngle) > SpinTrailMaxSpan)
				{
					float lo = startT;
					float hi = endT;
					for (int k = 0; k < 16; k++)
					{
						float mid = (lo + hi) * 0.5f;
						if (MathF.Abs(SpinAngleAt(mid, baseRot, dirSign) - endAngle) > SpinTrailMaxSpan)
							lo = mid;
						else
							hi = mid;
					}
					sampleStartT = hi;
				}

				// 整条回旋拖尾统一用当前帧的起跳高度与自转角投影：
				// 若逐样本取历史 hop/yaw，落地段的下沉会和扫掠末端的停顿反向叠加，把中心线折成尖角，
				// 带宽 ~20px 的带子在尖角处翻折自交 → Additive 叠出亮斑（第 3 段"叠色"）。
				// 统一姿态后中心线是干净的单调椭圆，头部仍与当前刀身中点完全重合。
				Player player = Owner;
				float spinMidReach = Reach * SpinTrailReach;
				float trailHop = SpinHopAt(endT);
				float trailYaw = SpinYawAt(endT, dirSign);
				// 先密集参数采样得到真实椭圆弧，再按弧长均分：SmoothStep 起步/收尾导数为 0，
				// 直接按参数均匀取 96 点会把大半采样点堆在停留段（头部相邻截面几乎重合但半宽仍在增大），
				// 扇面内缘翻折自交 → Additive 叠出亮斑。弧长均分后 completion 线性对应长度、零自交。
				_spinDense.Clear();
				for (int i = 0; i <= SpinDenseSamples; i++)
				{
					float st = MathHelper.Lerp(sampleStartT, endT, i / (float)SpinDenseSamples);
					Vector2 sampleHand = ComputeSpinHandAt(player, st, dirSign, trailHop, trailYaw,
						out float sampleRot, out float sampleScale);
					_spinDense.Add(sampleHand + sampleRot.ToRotationVector2() * (spinMidReach * sampleScale));
				}

				// leadLength = 2f 会自动补引导点（LuxTrailBatch 把最后一个顶点对放在倒数第二个点上）
				TrailSmoothing.ResampleByArcLength(_spinDense, _points, TrailSamples, 2f);
			}
			else
			{
				// 普攻：固定枢轴 + 角度均匀采样（圆弧上角度均分 = 弧长均分）。
				// ComputeTheta 用 SmoothStep，端点导数为 0，按参数均匀取点会在 SlashEnd/Follow 起点处
				// 把一堆点堆在 92° 附近，半宽继续涨 → 面片内缘翻折叠色；按角度均分彻底避免。
				// 枢轴是玩家局部锚点，玩家移动只整体平移，拖尾几何不变。
				Vector2 pivot = GetSwingPivot(Owner);
				float startAngle = Projectile.ai[0] + ComputeTheta(startT) * dirSign;
				float endAngle = Projectile.ai[0] + ComputeTheta(endT) * dirSign;
				for (int i = 0; i <= TrailSamples; i++)
				{
					float angle = MathHelper.Lerp(startAngle, endAngle, i / (float)TrailSamples);
					_points.Add(pivot + angle.ToRotationVector2() * MidReach);
				}

				// LuxTrailBridge/LuxTrailBatch 把最后一个顶点对放在倒数第二个点上：末尾补一个切线引导点
				Vector2 lead = _points[^1] - _points[^2];
				lead = lead.LengthSquared() > 0.0001f ? lead.SafeNormalize(Vector2.Zero) : Vector2.Zero;
				_points.Add(_points[^1] + lead * 2f);
			}

			float time = (float)Main.GlobalTimeWrappedHourly;

			// 单条月牙（Calamity 剑拖尾思路）：横截面由 shader 做内缘淡出 + 外缘银蓝切割亮边，
			// 宽度从尾端收细过渡到满宽；顶点色暗铜 → 熔金。
			var trail = new LuxPrimitiveTrail(
				completion =>
				{
					float full = Reach * (IsSpin ? SpinTrailWidth : 0.42f);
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
