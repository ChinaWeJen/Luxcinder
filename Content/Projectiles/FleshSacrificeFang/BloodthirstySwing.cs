using System;
using System.Collections.Generic;
using Luxcinder.Assets.Register;
using Luxcinder.Common.Graphics;
using Luxcinder.Content.Items.BOSS_Booty.FleshSacrificeFang;
using Luxcinder.Content.Players;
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
	/// 嗜血之刃的自定义挥舞（2026-11-21，DxP）：
	/// <b>两段伪 3D 来回横砍</b>——刀尖在「瞄准方向 × 屏幕上下」的平面里扫：
	/// 0° = 瞄准方向**再向下压 30°**，-100° 上后（远）、+100° 下前（近）；深度用缩放/压暗模拟，不随左右瞄准翻转。
	/// <para>
	/// 时间轴（归一化后按 <c>itemAnimationMax</c> 缩放，狂暴攻速会整体加快）：
	/// 蓄势 4/34 → 第一刀 12/34 → 衔接 3/34 → 第二刀 10/34 → 收势 5/34。
	/// 第二刀开始前 <see cref="Projectile.ResetLocalNPCHitImmunity"/>，保证同一敌人两刀都能吃到。
	/// </para>
	/// <para>
	/// 狂暴（<see cref="BloodthirstyBladePlayer.Enraged"/>）时每刀末尾各甩一道
	/// <see cref="BloodThirstWave"/>；玩家全身前倾由 <see cref="BloodthirstyBladePlayer.ApplyLean"/>
	/// 同步到手位与挥砍角，刀和身体不会脱节。
	/// </para>
	/// </summary>
	public sealed class BloodthirstySwing : ModProjectile
	{
		public override string Texture => "Luxcinder/Content/Items/BOSS_Booty/FleshSacrificeFang/BloodthirstyBlade";

		// ===== 伪 3D 参数 =====
		// 武器整体尺寸 +50%（2026-12-15）：绘制、拖尾、挥砍半径与碰撞同步放大
		private const float BladeScale = BloodthirstyBladePlayer.BladeScale;
		private const float Reach = 72f * BladeScale;   // 握把 (7,65) → 刀尖的贴图长度
		private const float DepthTilt = 0.9f; // 上下扫掠的压缩；1 = 半圆，越小越扁
		private const float SwingDownTiltDegrees = 30f; // 整条弧相对瞄准方向向下压 30°
		private const float DepthScale = 0.32f;
		private const float HitWidth = 18f * BladeScale;

		// 刀尖相对瞄准方向的扫掠角：-100°（上后）→ 100°（下前），经过 0°（正对瞄准）
		private const float SwingStartDegrees = -100f;
		private const float SwingEndDegrees = 100f;
		private const float LinkOvershootDegrees = 10f;
		private const float RecoverOvershootDegrees = 12f;

		// ===== 时间轴（34f 为基准）=====
		private const float WindupFraction = 4f / 34f;
		private const float FirstSlashFraction = 12f / 34f;
		private const float LinkFraction = 3f / 34f;
		private const float SecondSlashFraction = 10f / 34f;

		// ===== 贴图原点（58×72：中心 (29,36) + 握把偏移 (-22,29) = (7,65)）=====
		private const float HiltX = 7f;
		private const float HiltY = 65f;
		// 刀尖相对中心原点 (29,36) 的像素位置 (25,-32) → 刀尖像素 (54,4)
		private const float BladeCenterX = 29f;
		private const float BladeCenterY = 36f;
		private const float BladeTipOffsetX = 25f;
		private const float BladeTipOffsetY = -32f;

		// ===== 轨迹点（不依赖 Projectile.oldPos：held projectile 的 oldPos 可能不更新）=====
		// 存的是相对玩家锚点的局部坐标：玩家移动只整体平移，不改变拖尾几何形状
		private const int TrailPointCount = 14;
		private readonly Vector2[] _trailPoints = new Vector2[TrailPointCount];
		private readonly float[] _trailScales = new float[TrailPointCount];
		private int _trailHead = -1;
		private int _trailCount;
		private readonly List<Vector2> _smoothPoints = new();
		private readonly List<Vector2> _evenPoints = new();
		private readonly List<float> _rawScales = new();
		private readonly List<float> _evenScales = new();
		// 拖尾落点对齐底晕刀尖（放大绘制的血色底辉残影），而不是本体刀尖（相对玩家锚点）
		private Vector2 _trailTipLocal;

		// ===== 一次性标志位（Projectile.localAI[1]）=====
		private static bool _loggedShaderFallback;
		private static bool _loggedTrailFirst;
		private const int FlagFirstWave = 1 << 0;
		private const int FlagSecondWave = 1 << 1;
		private const int FlagSecondImmunity = 1 << 2;
		private const int FlagSound = 1 << 3;
		private const int FlagClearFirstTrail = 1 << 4;
		private const int FlagClearSecondTrail = 1 << 5;

		private Player Owner => Main.player[Projectile.owner];

		public override void SetStaticDefaults()
		{
			ProjectileID.Sets.TrailingMode[Type] = 2;
			ProjectileID.Sets.TrailCacheLength[Type] = 12;
			ProjectileID.Sets.HeldProjDoesNotUsePlayerGfxOffY[Type] = true;

			ModLoader.GetMod("Luxcinder")?.Logger.Info("[BloodthirstySwing] build 2026-11-21k loaded");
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

		public override void OnSpawn(Terraria.DataStructures.IEntitySource source)
		{
			Projectile.spriteDirection = Main.MouseWorld.X >= Owner.MountedCenter.X ? 1 : -1;

			int duration = (int)MathF.Abs(Projectile.ai[1]);
			if (duration <= 0)
				duration = 34;

			Projectile.localNPCHitCooldown = duration + 2;
			Projectile.rotation = Projectile.ai[0];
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

			int duration = (int)MathF.Abs(Projectile.ai[1]);
			if (duration <= 0)
				duration = 34;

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

			// 整段挥砍期间锁住物品动画与朝向，避免下一刀/转身插进来
			player.itemAnimation = 2;
			player.itemTime = 2;
			player.heldProj = Projectile.whoAmI;
			player.ChangeDir(Projectile.spriteDirection >= 0 ? 1 : -1);

			float t = age / MathF.Max(1f, duration - 1f);
			int flags = (int)Projectile.localAI[1];

			BloodthirstyBladePlayer bp = player.GetModPlayer<BloodthirstyBladePlayer>();
			float baseRot = bp.ApplyLeanAngle(Projectile.ai[0]);

			// 整条挥砍弧向下压 30°：瞄准右 → 顺时针，瞄准左 → 逆时针（两边都是朝屏幕下方）
			baseRot += MathHelper.ToRadians(SwingDownTiltDegrees)
				* (Projectile.spriteDirection >= 0 ? 1f : -1f);

			float theta = ComputeTheta(t);
			float depth = MathF.Sin(theta);
			float depthScale = 1f + DepthScale * depth;
			float radius = Reach * depthScale;

			// 扫掠平面：瞄准方向 × 屏幕上下（不是水平圆）。
			// side 永远朝向屏幕下方，保证 +θ 是“近/前”、-θ 是“远/后”，不会随左右瞄准翻转。
			Vector2 forward = baseRot.ToRotationVector2();
			Vector2 side = forward.RotatedBy(MathHelper.PiOver2);
			if (side.Y < 0f)
				side = -side;

			Vector2 offset = forward * (radius * MathF.Cos(theta))
				+ side * (radius * depth * DepthTilt);

			// 刀的方向只由 offset 决定，和手位无关 —— 先用它摆手臂，再取真实手位
			float bladeRotation = offset.ToRotation();
			Projectile.rotation = bladeRotation;

			float armRotation = bladeRotation - MathHelper.PiOver2;
			player.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, armRotation);

			Vector2 hand = GetHandPosition(player, bp);
			// 本体刀尖：仍用于碰撞/切块/刀尘，保持刀身实体判定
			Vector2 tip = GetBladeTip(hand, bladeRotation, depthScale, Projectile.spriteDirection);
			// 拖尾落点：底晕刀尖（DrawBlade 里底辉放大的那份残影），避免拖尾刃边半径跟底晕走、末端却被拉回本体刀尖
			_trailTipLocal = GetGlowTip(hand, bladeRotation, depthScale, Projectile.spriteDirection)
				- GetTrailAnchor(player);

			Projectile.Center = tip;
			Projectile.velocity = Vector2.Zero;
			Projectile.scale = depthScale;

			// 第一刀起手音效
			if ((flags & FlagSound) == 0 && t >= WindupFraction)
			{
				SoundEngine.PlaySound(SoundID.Item1 with { Volume = 0.7f, Pitch = -0.12f }, player.Center);
				flags |= FlagSound;
			}

			// 第一刀：清拖尾，保证不从蓄势位置拖过来
			if ((flags & FlagClearFirstTrail) == 0 && t >= WindupFraction)
			{
				ClearTrail();
				flags |= FlagClearFirstTrail;
			}

			// 第二刀：重置无敌帧；折返点清掉第一刀拖尾，避免两刀同一条带子反向重叠导致折返点亮斑
			if ((flags & FlagSecondImmunity) == 0 && t >= WindupFraction + FirstSlashFraction + LinkFraction)
			{
				Projectile.ResetLocalNPCHitImmunity();
				Projectile.localNPCHitCooldown = (int)(duration * SecondSlashFraction) + 2;
				flags |= FlagSecondImmunity;
			}

			if ((flags & FlagClearSecondTrail) == 0 && t >= WindupFraction + FirstSlashFraction + LinkFraction)
			{
				ClearTrail();
				flags |= FlagClearSecondTrail;
			}

			// 狂暴：每刀末尾各甩一道血刃（飞行方向 = 鼠标方向，不吃挥砍的 30° 下压）
			if (bp.Enraged && (flags & FlagFirstWave) == 0 && t >= WindupFraction + FirstSlashFraction)
			{
				SpawnBloodWave(player);
				flags |= FlagFirstWave;
			}

			if (bp.Enraged && (flags & FlagSecondWave) == 0
				&& t >= WindupFraction + FirstSlashFraction + LinkFraction + SecondSlashFraction)
			{
				SpawnBloodWave(player);
				flags |= FlagSecondWave;
			}

			Projectile.localAI[1] = flags;
			PushTrailPoint(_trailTipLocal, depthScale);

			if (IsDamagePhase(t) && Main.rand.NextBool(3))
				SpawnBladeDust(hand, tip);
		}

		private static float ComputeTheta(float t)
		{
			float start = MathHelper.ToRadians(SwingStartDegrees);
			float end = MathHelper.ToRadians(SwingEndDegrees);
			float linkEnd = end + MathHelper.ToRadians(LinkOvershootDegrees);

			float firstEnd = WindupFraction;
			float linkEndT = firstEnd + FirstSlashFraction;
			float secondEnd = linkEndT + LinkFraction;
			float recoverEnd = secondEnd + SecondSlashFraction;

			if (t < firstEnd)
			{
				// 蓄势：从更靠后的位置拉回起手角
				float p = firstEnd <= 0f ? 1f : t / firstEnd;
				float pull = BloodthirstyBladePlayer.WindupPull;
				return MathHelper.Lerp(start - pull, start, MathHelper.SmoothStep(0f, 1f, p));
			}

			if (t < linkEndT)
			{
				float p = (t - firstEnd) / FirstSlashFraction;
				return MathHelper.Lerp(start, end, MathHelper.SmoothStep(0f, 1f, p));
			}

			if (t < secondEnd)
			{
				float p = (t - linkEndT) / LinkFraction;
				return MathHelper.Lerp(end, linkEnd, p);
			}

			if (t < recoverEnd)
			{
				float p = (t - secondEnd) / SecondSlashFraction;
				return MathHelper.Lerp(linkEnd, start, MathHelper.SmoothStep(0f, 1f, p));
			}

			float q = MathF.Min(1f, (t - recoverEnd) / MathF.Max(0.0001f, 1f - recoverEnd));
			return MathHelper.Lerp(start, start - MathHelper.ToRadians(RecoverOvershootDegrees), q);
		}

		private static bool IsDamagePhase(float t)
		{
			float firstEnd = WindupFraction;
			float linkEndT = firstEnd + FirstSlashFraction;
			float secondEnd = linkEndT + LinkFraction;
			float recoverEnd = secondEnd + SecondSlashFraction;

			bool firstSlash = t >= firstEnd && t < linkEndT;
			bool secondSlash = t >= secondEnd && t < recoverEnd;
			return firstSlash || secondSlash;
		}

		private void ClearTrail()
		{
			_trailHead = -1;
			_trailCount = 0;
		}

		/// <summary>
		/// 刀尖贴图坐标经 DrawBlade 同一套 origin/rotation/scale/flip 变换后的世界坐标。
		/// 贴图 58×72，中心原点 (29,36)，刀尖相对中心 (25,-32)。
		/// </summary>
		private static Vector2 GetBladeTip(Vector2 hand, float bladeRotation, float scale, int spriteDirection)
		{
			bool right = spriteDirection >= 0;
			float tipPixelX = BladeCenterX + BladeTipOffsetX;
			float tipPixelY = BladeCenterY + BladeTipOffsetY;
			float localX = right ? tipPixelX - HiltX : HiltX - tipPixelX;
			Vector2 local = new(localX, tipPixelY - HiltY);
			float rotationOffset = right ? MathHelper.PiOver4 : MathHelper.Pi - MathHelper.PiOver4;
			return hand + local.RotatedBy(bladeRotation + rotationOffset) * (scale * BladeScale);
		}

		/// <summary>
		/// 底晕刀尖：<see cref="DrawBlade"/> 里血色底辉按 <c>drawScale * (1.12 + 0.08 * near)</c> 放大绘制，
		/// 拖尾末端要落在这份「加大残影」的刀尖上，而不是本体刀尖（否则末端会被拉回本体显得吸进去）。
		/// </summary>
		private static Vector2 GetGlowTip(Vector2 hand, float bladeRotation, float scale, int spriteDirection)
		{
			float depth = MathHelper.Clamp((scale - 1f) / DepthScale, -1f, 1f);
			float near = (depth + 1f) * 0.5f;
			float glowScale = 1.12f + 0.08f * near;
			return GetBladeTip(hand, bladeRotation, scale * glowScale, spriteDirection);
		}

		/// <summary>屏幕坐标(Y 向下)下：cross &gt; 0 = 顺时针扫弧（across=0 是外侧），否则逆时针。</summary>
		private static float ComputeTrailFlip(List<Vector2> points)
		{
			int count = points.Count;
			if (count < 8)
				return 0f;
			Vector2 a = points[count / 5];
			Vector2 b = points[count / 2];
			Vector2 c = points[count * 4 / 5];
			float cross = (b.X - a.X) * (c.Y - b.Y) - (b.Y - a.Y) * (c.X - b.X);
			return cross >= 0f ? 0f : 1f;
		}

		private void PushTrailPoint(Vector2 point, float depthScale)
		{
			_trailHead = (_trailHead + 1) % TrailPointCount;
			_trailPoints[_trailHead] = point;
			_trailScales[_trailHead] = depthScale;
			if (_trailCount < TrailPointCount)
				_trailCount++;
		}

		/// <summary>取真实的前手位置（与 AI 里设置的手臂角度一致），再叠前倾。</summary>
		private Vector2 GetHandPosition(Player player, BloodthirstyBladePlayer bp)
		{
			float armRotation = Projectile.rotation - MathHelper.PiOver2;
			Vector2 hand = player.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, armRotation);
			hand.Y += player.gfxOffY;
			return bp.ApplyLean(hand);
		}

		/// <summary>拖尾局部坐标系锚点：玩家脚底 + 绘制偏移；整条拖尾随玩家整体平移而不变形。</summary>
		private static Vector2 GetTrailAnchor(Player player)
			=> player.Bottom + new Vector2(0f, player.gfxOffY);

		private void SpawnBladeDust(Vector2 hand, Vector2 tip)
		{
			float along = Main.rand.NextFloat(0.35f, 1f);
			Vector2 pos = Vector2.Lerp(hand, tip, along);
			Vector2 velocity = Main.rand.NextVector2Circular(1.6f, 1.6f);

			Dust dust = Dust.NewDustDirect(pos, 1, 1, BloodDust.Type,
				velocity.X, velocity.Y, 100, default, Main.rand.NextFloat(0.8f, 1.3f));
			dust.noGravity = true;
		}

		private void SpawnBloodWave(Player player)
		{
			if (Main.myPlayer != Projectile.owner)
				return;

			// 血刃飞行方向 = 鼠标方向（不跟挥砍的 30° 下压走）
			Vector2 fallback = new Vector2(player.direction == 0 ? 1f : player.direction, 0f);
			Vector2 aim = (Main.MouseWorld - player.MountedCenter).SafeNormalize(fallback);
			Vector2 spawn = player.MountedCenter + aim * 24f;

			Projectile.NewProjectile(Projectile.GetSource_FromThis(), spawn, aim * 12f,
				ModContent.ProjectileType<BloodThirstWave>(),
				(int)(Projectile.damage * 0.5f), Projectile.knockBack * 0.5f, Projectile.owner);
		}

		public override bool? CanDamage()
		{
			return IsDamagePhase(CurrentPhaseT());
		}

		/// <summary>当前挥砍进度 0~1（供 CanDamage / Colliding 共用）。</summary>
		private float CurrentPhaseT()
		{
			int duration = (int)MathF.Abs(Projectile.ai[1]);
			if (duration <= 0)
				duration = 34;

			return Projectile.localAI[0] / MathF.Max(1f, duration - 1f);
		}

		public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
		{
			Player player = Owner;
			if (!player.active || player.dead)
				return false;

			if (!IsDamagePhase(CurrentPhaseT()))
				return false;

			Vector2 hand = GetHandPosition(player, player.GetModPlayer<BloodthirstyBladePlayer>());

			float collisionPoint = 0f;
			return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(),
				hand, Projectile.Center, HitWidth * Projectile.scale, ref collisionPoint);
		}

		public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
		{
			Player player = Owner;
			if (!player.active || player.dead)
				return;

			float multiplier = player.GetModPlayer<BloodthirstyBladePlayer>().GetSameTargetDamageMultiplier(target);
			if (multiplier < 0.999f)
				modifiers.FinalDamage *= multiplier;
		}

		public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
		{
			if (Main.myPlayer != Projectile.owner)
				return;

			var bp = Owner.GetModPlayer<BloodthirstyBladePlayer>();
			bp.OnHitEnemy(target, damageDone);
			bp.RegisterHit(target);

			for (int i = 0; i < 4; i++)
			{
				Vector2 velocity = Main.rand.NextVector2Circular(3.5f, 3.5f);
				Dust dust = Dust.NewDustDirect(target.Center, 1, 1, BloodDust.Type,
					velocity.X, velocity.Y, 100, default, 1.1f);
				dust.noGravity = true;
			}
		}

		public override void CutTiles()
		{
			Player player = Owner;
			if (!player.active || player.dead)
				return;

			Vector2 hand = GetHandPosition(player, player.GetModPlayer<BloodthirstyBladePlayer>());
			Utils.PlotTileLine(hand, Projectile.Center, 20f * Projectile.scale, DelegateMethods.CutTiles);
		}

		public override bool PreDraw(ref Color lightColor)
		{
			Player player = Owner;
			if (!player.active || player.dead)
				return false;

			BloodthirstyBladePlayer bp = player.GetModPlayer<BloodthirstyBladePlayer>();
			Vector2 hand = GetHandPosition(player, bp);

			DrawTrail(lightColor, hand);
			DrawBlade(lightColor, hand);

			return false;
		}

		private void DrawTrail(Color lightColor, Vector2 hand)
		{
			bool customShader = LuxShader.BloodthirstySlashTrail is { IsDisposed: false };
			Effect effect = customShader
				? LuxShader.BloodthirstySlashTrail
				: (LuxShader.BloodSlashTrail ?? LuxShader.RingTrail);
			if (effect is null || effect.IsDisposed)
				return;

			if (!customShader && !_loggedShaderFallback)
			{
				_loggedShaderFallback = true;
				ModLoader.GetMod("Luxcinder")?.Logger.Warn(
					"[BloodthirstySwing] BloodthirstySlashTrail missing; using BloodSlashTrail fallback.");
			}

			int duration = (int)MathF.Abs(Projectile.ai[1]);
			if (duration <= 0)
				duration = 34;

			float t = Projectile.localAI[0] / MathF.Max(1f, duration - 1f);
			float opacity = TrailOpacity(t);
			if (opacity <= 0.01f)
				return;

			// 伪 3D：刀身随深度缩放 ±32%；每帧把当时的深度 scale 跟拖尾点一起存，
			// 供宽度/明暗按局部深度取值（上撩由近到远时宽度自然大→小，不再用当前帧 scale 整体缩放整条）
			float scaleFactor = Projectile.scale;

			List<Vector2> points = new(_trailCount + 1);
			_rawScales.Clear();
			if (_trailCount > 0)
			{
				int start = (_trailHead - (_trailCount - 1) + TrailPointCount * 2) % TrailPointCount;
				for (int i = 0; i < _trailCount; i++)
				{
					int index = (start + i) % TrailPointCount;
					points.Add(_trailPoints[index]);
					_rawScales.Add(_trailScales[index]);
				}
			}

			points.Add(_trailTipLocal);
			_rawScales.Add(scaleFactor);
			if (points.Count <= 2)
				return;

			TrailSmoothing.Resample(points, _smoothPoints, 96, 0f);
			if (_smoothPoints.Count <= 2)
				return;

			// 再按弧长均分：SmoothStep 末端减速会让参数采样在刀尖处越堆越密，
			// completion 不再对应距离，头部收尖/纹样会被压成折痕。
			TrailSmoothing.ResampleByArcLength(_smoothPoints, _evenPoints, 96, 2f);
			if (_evenPoints.Count <= 2)
				return;

			// 把逐点深度 scale 按同一弧长比例映射到等距输出点（末尾引导点沿用头值）
			TrailSmoothing.SampleScalarByArcFraction(points, _rawScales, _evenPoints.Count,
				Math.Max(2, _evenPoints.Count - 1), _evenScales);

			// 局部坐标 → 世界坐标：整条拖尾按当前玩家锚点整体平移，玩家移动不会拉扯/歪曲几何
			Vector2 anchor = GetTrailAnchor(Owner);
			for (int i = 0; i < _evenPoints.Count; i++)
				_evenPoints[i] += anchor;

			if (!_loggedTrailFirst)
			{
				_loggedTrailFirst = true;
				ModLoader.GetMod("Luxcinder")?.Logger.Info($"[BloodthirstySwing] trail active (manual buffer), points={_evenPoints.Count}");
			}

			// VFExtra 打包纹理（R=暗血底潮 / G=盘旋血丝 / B=柔团块血块与溅射，s2 额外血细胞层；CC BY 4.0，见 VFX_LIBRARY）；回退旧 shader 仍给柔白噪
			Texture2D noise = customShader
				? TextureCache.Get("Luxcinder/Assets/Textures/Trails/BloodthirstyVF")
				: TextureCache.Get("Luxcinder/Assets/Textures/SoftNoise");
			if (noise is null || noise.IsDisposed)
				return;
			Texture2D extraNoise = customShader
				? TextureCache.Get("Luxcinder/Assets/Textures/Trails/BloodthirstyVFExtra")
				: null;

			float time = (float)Main.GlobalTimeWrappedHourly + Projectile.whoAmI * 0.53f;

			// 收尖端只占固定弧长（约 0.8 × 头部最大半宽），不能按整条拖尾的比例收尖：
			// 这把武器挥砍扫角很大（-100°→+100°），按比例收尖会把几十度的弧段都拉成吸向刀尖的长针。
			float trailLength = 0f;
			for (int i = 1; i < _evenPoints.Count; i++)
				trailLength += Vector2.Distance(_evenPoints[i - 1], _evenPoints[i]);
			float maxHeadWidth = 25f * BladeScale * scaleFactor;
			float headFraction = MathHelper.Clamp(maxHeadWidth * 0.80f / MathF.Max(1f, trailLength), 0.025f, 0.20f);

			// XNA MathHelper.SmoothStep(value1, value2, amount) 是两值间插值，不是 GLSL 的 edge0/edge1；
			// 收尖必须用 0→1 的 amount 调它，否则整条带子被压到 ~40% 宽度。
			static float HeadEase(float edge, float completion)
				=> MathHelper.SmoothStep(0f, 1f, MathHelper.Clamp((completion - edge) / (1f - edge), 0f, 1f));

			// 当前 completion 对应的历史局部深度 scale
			float LocalScale(float completion)
			{
				int count = _evenScales.Count;
				if (count == 0)
					return scaleFactor;
				float pos = MathHelper.Clamp(completion, 0f, 1f) * (count - 1);
				int i0 = Math.Min((int)pos, count - 1);
				int i1 = Math.Min(i0 + 1, count - 1);
				return MathHelper.Lerp(_evenScales[i0], _evenScales[i1], pos - i0);
			}

			// 拖尾带半宽（中心线到单侧边缘的距离）
			float TrailWidth(float completion)
			{
				// 宽度跟每点记录时的刀身深度走（近大远小），基准 15→25 只保留轻微头粗尾细：
				// 下劈由远到近自然小→大；上撩由近到远自然大→小，不再被当前帧 scale 整体缩放或反相。
				float width = MathHelper.Lerp(15f, 25f, completion) * BladeScale * LocalScale(completion);
				// 刀身位置(head)按固定短弧长收尖到 0：既不是暂停穿帮的平切宽边，也不会被大弧拖成长针
				float headTaper = 1f - HeadEase(1f - headFraction, completion);
				return width * headTaper;
			}

			// 几何中心线就是底晕刀尖路径（_trailTip）；亮刃对齐改由 shader 横截面重映射完成
			// （设计 outer≈0.79 ↔ 物理中心线 0.5），不再平移顶点，避免收尖处法线扭转把带子折起来。
			float flip = customShader ? ComputeTrailFlip(_evenPoints) : 0f;

			// 主血月牙：暗红 → 亮红，Shader 用 VFExtra 三通道纹理叠双侧血边/灼热血芯/血丝/血珠
			var trail = new LuxPrimitiveTrail(
				completion => TrailWidth(completion),
				completion =>
				{
					// 主色血红，不要白：尾部暗红 → 头部亮红，只留一点点热粉
					Color color = Color.Lerp(new Color(86, 2, 8), new Color(242, 36, 28), completion);
					float core = HeadEase(0.82f, completion);
					color = Color.Lerp(color, new Color(255, 120, 100), core * 0.30f);

					// 尾端完全淡出；只在最后 6% 轻微柔化头部
					float headFade = 1f - HeadEase(0.94f, completion) * 0.30f;
					// 逐点深度亮度（近亮远暗）烘焙进顶点 alpha，整条拖尾不会随当前帧 depth 一起呼吸
					float localDepth = MathHelper.Clamp((LocalScale(completion) - 1f) / DepthScale, -1f, 1f);
					float localNear = (localDepth + 1f) * 0.5f;
					float depthRatio = MathHelper.Lerp(0.70f, 1.06f, localNear) / 0.88f;
					color.A = (byte)MathHelper.Clamp(255f * opacity * MathF.Pow(completion, 1.15f) * headFade * depthRatio, 0f, 255f);
					return color;
				},
				effect, 56, false);

			// 非对称扇刃需要知道当前拖尾是顺时针还是逆时针扫弧（外侧 = across 的哪一侧）；
			// 伪 3D 的深度已经按每个拖尾点烘焙进宽度与顶点 alpha，这里 uScale/uNear 用中性值（1/0.5）
			// 防止整条纹样的缩放和亮度随当前帧刀身 scale 一起抖动。
			if (customShader)
			{
				EffectParameter flipParam = effect.Parameters["uFlip"];
				if (flipParam != null)
					flipParam.SetValue(flip);

				EffectParameter scaleParam = effect.Parameters["uScale"];
				if (scaleParam != null)
					scaleParam.SetValue(1f);
				EffectParameter nearParam = effect.Parameters["uNear"];
				if (nearParam != null)
					nearParam.SetValue(0.5f);
				EffectParameter headParam = effect.Parameters["uHead"];
				if (headParam != null)
					headParam.SetValue(headFraction);
			}

			SpriteBatch spriteBatch = Main.spriteBatch;
			spriteBatch.End();

			// VFExtra 纹理版只用单条主月牙（同 shader 再画宽光晕会把纹理图案放大重影一圈）
			if (customShader)
				trail.Draw(_evenPoints, -Main.screenPosition, noise, extraNoise ?? noise, time);
			else
				trail.Draw(_evenPoints, -Main.screenPosition, noise, time);

			// 手持弹幕在玩家绘制阶段被调用，必须用 Immediate 恢复设备状态，避免后续手部层串状态。
			spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, Main.DefaultSamplerState,
				DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);
		}

		private static float TrailOpacity(float t)
		{
			float firstEnd = WindupFraction;
			float linkEndT = firstEnd + FirstSlashFraction;
			float secondEnd = linkEndT + LinkFraction;
			float recoverEnd = secondEnd + SecondSlashFraction;

			if (t < firstEnd)
				return 0f;

			if (t < firstEnd + 0.04f)
				return MathHelper.Lerp(0f, 1f, (t - firstEnd) / 0.04f);

			if (t < linkEndT)
				return 1f;

			// 衔接段（第一刀收尾到折返点）淡出第一刀拖尾；第二刀起手会 ClearTrail 重开，避免折返点叠加亮斑
			if (t < secondEnd)
			{
				float p = (t - linkEndT) / MathF.Max(0.0001f, LinkFraction);
				return 1f - MathHelper.SmoothStep(0f, 1f, p);
			}

			if (t < recoverEnd)
				return 1f;

			float q = (t - recoverEnd) / MathF.Max(0.0001f, 1f - recoverEnd);
			return 1f - MathHelper.SmoothStep(0f, 1f, q);
		}

		private void DrawBlade(Color lightColor, Vector2 hand)
		{
			Texture2D texture = TextureAssets.Item[ModContent.ItemType<BloodthirstyBlade>()].Value;
			if (texture is null || texture.IsDisposed)
				return;

			float rotation = Projectile.rotation;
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

			Vector2 drawPos = hand - Main.screenPosition;

			float depth = MathHelper.Clamp((Projectile.scale - 1f) / DepthScale, -1f, 1f);
			float near = (depth + 1f) * 0.5f;
			float depthLight = MathHelper.Lerp(0.72f, 1.18f, near);
			float drawScale = Projectile.scale * BladeScale;
			Color body = Color.Lerp(lightColor, Color.White, 0.28f) * depthLight;
			Vector2 bladeDir = rotation.ToRotationVector2();

			// 速度残影：沿刀身方向拖两片亮红（不要黑色，避免看成黑影）
			for (int i = 1; i <= 2; i++)
			{
				Vector2 ghostPos = drawPos - bladeDir * (6f * BladeScale * i);
				Color ghost = new Color(235, 45, 55) * ((0.26f / i) * MathHelper.Lerp(0.6f, 1f, near));
				Main.EntitySpriteDraw(texture, ghostPos, null, ghost,
					rotation + rotationOffset, origin, drawScale * (1f - 0.07f * i), effects, 0);
			}

			// 血色底辉：近处更亮更大，远处更暗更小
			Main.EntitySpriteDraw(texture, drawPos, null,
				new Color(220, 35, 45) * MathHelper.Lerp(0.14f, 0.42f, near),
				rotation + rotationOffset, origin, drawScale * (1.12f + 0.08f * near), effects, 0);

			Main.EntitySpriteDraw(texture, drawPos, null, body,
				rotation + rotationOffset, origin, drawScale, effects, 0);
		}
	}
}
