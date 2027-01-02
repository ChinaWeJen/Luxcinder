using System;
using System.Collections.Generic;
using Luxcinder.Content.Items.BOSS_Booty.FleshSacrificeFang;
using Luxcinder.Content.Projectiles.FleshSacrificeFang;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace Luxcinder.Content.Players
{
	/// <summary>
	/// 嗜血之刃的玩家状态（2026-11-21，DxP 设计）：
	/// <list type="bullet">
	/// <item>命中缓慢积累 <see cref="Rage"/>（0~100）；</item>
	/// <item>≥ <see cref="EnrageThreshold"/> 进入<b>狂暴</b>：挥砍更快、每刀末尾甩血刃；</item>
	/// <item>狂暴时刀<b>常驻手持显示</b>，并且整个人绕脚底前倾（<see cref="TransformDrawData"/>）。</item>
	/// </list>
	/// <para>不做 <c>Player.fullRotation</c>：它只管本体绘制、不影响挥砍弹幕，统一在 DrawData 层旋转更可控。</para>
	/// </summary>
	public sealed class BloodthirstyBladePlayer : ModPlayer
	{
		public const float MaxRage = 100f;
		public const float EnrageThreshold = 50f;

		private const float RagePerHit = 4f;
		private const int NoHitZeroFrames = 360; // 6 秒未命中 → 狂暴值归零
		private const float LeanMaxRadians = 10f * (MathF.PI / 180f);
		private const float LeanEaseStep = 1f / 12f;
		private const float IdleBladeEaseStep = 1f / 10f;
		private const int AfterimageMax = 8;
		private const int AfterimageLife = 18;
		private const int AfterimageInterval = 3;
		private const float AfterimageMinDistanceSq = 9f;
		private const int SameTargetMaxStacks = 10;
		private const float SameTargetReductionPerHit = 0.08f; // 每层 -8%，10 层 = -80%
		private const int SameTargetResetFrames = 180;

		private int _framesSinceHit;
		private int _lastTargetIndex = -1;
		private int _sameTargetStacks;
		private int _sameTargetNoHitFrames;

		/// <summary>狂暴移动残影的单个采样点。</summary>
		public sealed class AfterimagePoint
		{
			public Vector2 Position;
			public int Age;
		}

		private readonly List<AfterimagePoint> _afterimages = new();
		private int _afterimageTimer;

		/// <summary>狂暴移动残影（由 <c>BloodthirstyAfterimageLayer</c> 绘制）。</summary>
		public IReadOnlyList<AfterimagePoint> Afterimages => _afterimages;

		/// <summary>残影寿命（帧），供绘制层做淡出。</summary>
		public const int AfterimageLifetime = AfterimageLife;

		/// <summary>出手时的后拉角（度）。</summary>
		private const float WindupPullDegrees = 18f;

		/// <summary>当前狂暴值（0~100）。</summary>
		public float Rage { get; private set; }

		/// <summary>是否处于狂暴（≥50 且手持嗜血之刃、未死亡）。</summary>
		public bool Enraged => Rage >= EnrageThreshold && IsHoldingBlade && !Player.dead && Player.active;

		/// <summary>前倾量 0~1（缓动，绘制与挥砍共用）。</summary>
		public float LeanAmount { get; private set; }

		/// <summary>常驻手持刀的淡入淡出 0~1。</summary>
		public float IdleBladeFade { get; private set; }

		private bool _wasEnraged;

		public bool IsHoldingBlade => Player.HeldItem.ModItem is BloodthirstyBlade;

		/// <summary>当前全身前倾角（含朝向镜像与轻微“疯癫”抖动）。</summary>
		public float LeanRadians
		{
			get
			{
				if (LeanAmount <= 0.0001f)
					return 0f;

				float dir = Player.direction == 0 ? 1f : Player.direction;
				float twitch = MathF.Sin((float)Main.GlobalTimeWrappedHourly * 6.3f)
					* (1.2f * (MathF.PI / 180f)) * LeanAmount;
				return LeanAmount * LeanMaxRadians * dir + twitch;
			}
		}

		/// <summary>贴图从握把(7,65)到刀尖(57,0)的像素长度。</summary>
		/// <summary>武器整体绘制/判定缩放（2026-12-15 尺寸 +50%）。</summary>
		public const float BladeScale = 1.5f;

		private const float BladeSpriteLength = 82f * BladeScale;

		/// <summary>贴图局部轴向（握把→刀尖，(50,-65) / 翻转后 (-50,-65)）。</summary>
		private const float BladeAxisRight = -0.9151f;
		private const float BladeAxisLeft = -2.2265f;

		/// <summary>狂暴待机时刀尖是否正拖在地上。</summary>
		public bool DragActive { get; private set; }

		/// <summary>拖地刀尖的世界坐标（火花从这里溅）。</summary>
		public Vector2 DragTipPosition { get; private set; }

		/// <summary>拖地姿态下直接可用的贴图旋转（已扣掉前倾补偿）。</summary>
		public float DragBladeRotation { get; private set; }

		private int _dragSparkTimer;

		/// <summary>待机手部角度（右手前下 35°，左手镜像）。</summary>
		public float IdleHandAngle => Player.direction >= 0
			? 35f * (MathF.PI / 180f)
			: MathHelper.Pi - 35f * (MathF.PI / 180f);

		/// <summary>待机刀身角度：反手握法，右手 115°（下左），左手镜像 65°（下右）。</summary>
		public float IdleBladeAngle => Player.direction >= 0
			? 115f * (MathF.PI / 180f)
			: MathHelper.Pi - 115f * (MathF.PI / 180f);

		/// <summary>待机持刀的手部世界坐标（含 gfxOffY）。</summary>
		public Vector2 IdleBladeHandPosition
		{
			get
			{
				Vector2 hand = Player.GetFrontHandPosition(
					Player.CompositeArmStretchAmount.Full, IdleHandAngle - MathHelper.PiOver2);
				hand.Y += Player.gfxOffY;
				return hand;
			}
		}

		/// <summary>挥砍蓄势/回拉角（弧度），供弹幕用。</summary>
		public static float WindupPull => WindupPullDegrees * (MathF.PI / 180f);

		public override void PostUpdateEquips()
		{
			// 狂暴攻速：和 LeanAmount 一起缓入，避免刚过 50% 时突然提速
			if (Enraged)
				Player.GetAttackSpeed(DamageClass.Melee) += 0.33f * LeanAmount;
		}

		public override void PostUpdate()
		{
			_framesSinceHit++;
			_sameTargetNoHitFrames++;

			// 2 秒内没有任何命中 → 狂暴值直接归零（持续命中可维持）
			if (Player.dead || !Player.active || _framesSinceHit >= NoHitZeroFrames)
				Rage = 0f;

			// 狂暴中切换武器：立刻取消狂暴（狂暴值清零，换回武器也不会重新狂暴）
			if (Rage >= EnrageThreshold && !IsHoldingBlade && !Player.dead && Player.active)
				Rage = 0f;

			// 同目标衰减：太久没打同一目标 / 目标没了就重置
			if (_lastTargetIndex >= 0
				&& (_sameTargetNoHitFrames >= SameTargetResetFrames
					|| _lastTargetIndex >= Main.maxNPCs
					|| !Main.npc[_lastTargetIndex].active))
				ResetSameTarget();

			bool enraged = Enraged;
			if (enraged != _wasEnraged)
			{
				if (enraged)
					OnEnrageStarted();
				else
					OnEnrageEnded();

				_wasEnraged = enraged;
			}

			float leanTarget = enraged ? 1f : 0f;
			LeanAmount = MoveToward(LeanAmount, leanTarget, LeanEaseStep);

			bool swinging = Player.ownedProjectileCounts[ModContent.ProjectileType<BloodthirstySwing>()] > 0;
			float bladeTarget = enraged && !swinging ? 1f : 0f;
			IdleBladeFade = MoveToward(IdleBladeFade, bladeTarget, IdleBladeEaseStep);

			// 待机持刀姿势（挥砍时由弹幕接管手臂）
			if (enraged && !swinging)
				Player.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full,
					IdleHandAngle - MathHelper.PiOver2);

			UpdateDragBlade(swinging);

			if (enraged && Main.rand.NextBool(4))
				SpawnRageDust();

			UpdateAfterimages(enraged);
		}

		/// <summary>
		/// 狂暴待机：刀尖贴地拖着走。手在高处够不到地时不启用（跳跃/被击飞）。
		/// 旋转已经扣掉前倾补偿，绘制层直接可用。
		/// </summary>
		private void UpdateDragBlade(bool swinging)
		{
			DragActive = false;
			if (!Enraged || swinging || Player.itemAnimation > 0 || IdleBladeFade < 0.5f)
			{
				_dragSparkTimer = 0;
				return;
			}

			Vector2 hand = IdleBladeHandPosition;
			Vector2 handLean = ApplyLean(hand);
			float groundY = FindGroundBelow(handLean);
			float drop = groundY - handLean.Y;
			if (drop <= 1f || drop >= BladeSpriteLength * 0.97f)
			{
				_dragSparkTimer = 0;
				return;
			}

			float facing = Player.direction >= 0 ? 1f : -1f;
			float horizontal = MathF.Sqrt(MathF.Max(1f, BladeSpriteLength * BladeSpriteLength - drop * drop));

			// 刀尖落在身后一点：负 facing 方向（和原待机刀向一致），只带一点下压
			float axis = MathF.Atan2(drop, -facing * horizontal);
			float localAxis = facing >= 0 ? BladeAxisRight : BladeAxisLeft;

			DragBladeRotation = axis - localAxis - LeanRadians;
			DragTipPosition = handLean + axis.ToRotationVector2() * BladeSpriteLength;
			DragActive = true;

			EmitDragSparks(facing);
		}

		/// <summary>拖地火花：移动时密、站住时稀疏。</summary>
		private void EmitDragSparks(float facing)
		{
			if (Main.dedServ || Player.whoAmI != Main.myPlayer)
				return;

			bool moving = MathF.Abs(Player.velocity.X) > 0.8f || MathF.Abs(Player.velocity.Y) > 3.5f;
			int interval = moving ? 2 : 7;
			if (++_dragSparkTimer < interval)
				return;

			_dragSparkTimer = 0;
			int count = moving ? 2 : 1;
			for (int i = 0; i < count; i++)
			{
				Vector2 position = DragTipPosition + Main.rand.NextVector2Circular(5f, 3f);
				Vector2 velocity = new(
					-facing * Main.rand.NextFloat(0.5f, 2.6f),
					-Main.rand.NextFloat(0.7f, 2.4f));

				Dust spark = Dust.NewDustPerfect(position,
					Main.rand.NextBool(5) ? BloodDust.Type : DustID.Torch,
					velocity, 100, default, Main.rand.NextFloat(0.75f, 1.2f));
				spark.noGravity = true;
			}
		}

		/// <summary>从手下方找第一块实心物块的地面高度；找不到就用脚底。</summary>
		private float FindGroundBelow(Vector2 world)
		{
			int tx = (int)(world.X / 16f);
			int ty = (int)(world.Y / 16f);
			for (int y = ty; y < ty + 20; y++)
			{
				if (!WorldGen.InWorld(tx, y, 1))
					break;

				Tile tile = Main.tile[tx, y];
				if (tile.HasTile && Main.tileSolid[tile.TileType] && !tile.IsActuated)
					return y * 16f;
			}

			return Player.Bottom.Y + Player.gfxOffY + 2f;
		}

		private void UpdateAfterimages(bool enraged)
		{
			for (int i = _afterimages.Count - 1; i >= 0; i--)
			{
				AfterimagePoint point = _afterimages[i];
				point.Age++;
				if (point.Age > AfterimageLife)
					_afterimages.RemoveAt(i);
			}

			if (!enraged || Player.dead || Player.velocity.LengthSquared() <= 0.20f)
			{
				_afterimageTimer = 0;
				return;
			}

			_afterimageTimer++;
			if (_afterimageTimer < AfterimageInterval)
				return;

			_afterimageTimer = 0;
			Vector2 position = Player.Center;
			bool farEnough = _afterimages.Count == 0
				|| Vector2.DistanceSquared(_afterimages[^1].Position, position) >= AfterimageMinDistanceSq;

			if (!farEnough)
				return;

			_afterimages.Add(new AfterimagePoint { Position = position, Age = 0 });
			if (_afterimages.Count > AfterimageMax)
				_afterimages.RemoveAt(0);
		}

		public override void OnEnterWorld()
		{
			_afterimages.Clear();
			_afterimageTimer = 0;
			_framesSinceHit = 0;
			ResetSameTarget();
		}

		public override void OnRespawn()
		{
			_afterimages.Clear();
			_afterimageTimer = 0;
			_framesSinceHit = 0;
			ResetSameTarget();
		}

		/// <summary>命中回调：攒狂暴值，并重置 2 秒未命中计时。</summary>
		public void OnHitEnemy(NPC target, int damageDone)
		{
			_framesSinceHit = 0;

			if (Player.dead || !IsHoldingBlade)
				return;

			Rage = MathF.Min(MaxRage, Rage + RagePerHit);
		}

		/// <summary>
		/// 同目标连续命中的伤害倍率：每层 -8%，最多 -80%（倍率 0.2）。
		/// 换目标 / 狂暴结束 / 超时都会重置。
		/// </summary>
		public float GetSameTargetDamageMultiplier(NPC target)
		{
			if (!Enraged || target is null || target.whoAmI != _lastTargetIndex)
				return 1f;

			float reduction = SameTargetReductionPerHit * _sameTargetStacks;
			return MathF.Max(1f - SameTargetMaxStacks * SameTargetReductionPerHit, 1f - reduction);
		}

		/// <summary>命中后登记同目标层数（由弹幕 / 血刃调用）。</summary>
		public void RegisterHit(NPC target)
		{
			if (!Enraged || target is null)
			{
				ResetSameTarget();
				return;
			}

			if (target.whoAmI == _lastTargetIndex)
				_sameTargetStacks = Math.Min(SameTargetMaxStacks, _sameTargetStacks + 1);
			else
			{
				_lastTargetIndex = target.whoAmI;
				_sameTargetStacks = 1;
			}

			_sameTargetNoHitFrames = 0;
		}

		private void ResetSameTarget()
		{
			_lastTargetIndex = -1;
			_sameTargetStacks = 0;
			_sameTargetNoHitFrames = 0;
		}

		/// <summary>把世界坐标绕玩家脚底做前倾旋转（挥砍弹幕用）。</summary>
		public Vector2 ApplyLean(Vector2 world)
		{
			float angle = LeanRadians;
			if (Math.Abs(angle) < 0.0001f)
				return world;

			Vector2 pivot = Player.Bottom + new Vector2(0f, Player.gfxOffY);
			return pivot + (world - pivot).RotatedBy(angle);
		}

		/// <summary>把屏幕角度叠上前倾角（挥砍弹幕用）。</summary>
		public float ApplyLeanAngle(float rotation) => rotation + LeanRadians;

		/// <summary>
		/// 整个玩家绕脚底前倾：把 <see cref="PlayerDrawSet.DrawDataCache"/> 里的每一份 DrawData
		/// 绕脚底旋转（DrawData 是屏幕坐标，参考 <c>SourceSpiritBowInspectDrawLayer</c>）。
		/// </summary>
		public override void TransformDrawData(ref PlayerDrawSet drawInfo)
		{
			if (drawInfo.drawPlayer != Player)
				return;

			float lean = LeanRadians;
			if (Math.Abs(lean) < 0.0001f)
				return;

			Vector2 pivot = Player.Bottom + new Vector2(0f, Player.gfxOffY) - Main.screenPosition;
			Vector2 headOrigin = drawInfo.headVect;

			// 微微点头：头不跟着身体前倾，只做一个小幅度的俯仰
			float nod = MathF.Sin((float)Main.GlobalTimeWrappedHourly * 4.2f)
				* (2.2f * (MathF.PI / 180f)) * LeanAmount;

			var cache = drawInfo.DrawDataCache;

			for (int i = 0; i < cache.Count; i++)
			{
				DrawData data = cache[i];

				// 头部/头发/头饰的 DrawData 都以 headVect 为 origin
				bool isHead = data.origin == headOrigin;

				data.position = pivot + (data.position - pivot).RotatedBy(lean);
				data.rotation += isHead ? nod : lean;
				cache[i] = data;
			}
		}

		private void OnEnrageStarted()
		{
			if (Player.whoAmI != Main.myPlayer)
				return;

			SoundEngine.PlaySound(SoundID.Roar with { Volume = 0.75f, Pitch = -0.15f }, Player.Center);
			CombatText.NewText(Player.getRect(), new Color(240, 70, 70),
				Language.GetTextValue("Mods.Luxcinder.Items.BloodthirstyBlade.RageEnter"));

			for (int i = 0; i < 24; i++)
			{
				Vector2 velocity = Main.rand.NextVector2Circular(5f, 5f);
				Dust dust = Dust.NewDustDirect(Player.Center, 1, 1, BloodDust.Type,
					velocity.X, velocity.Y, 100, default, 1.4f);
				dust.noGravity = true;
			}
		}

		private void OnEnrageEnded()
		{
			ResetSameTarget();

			if (Player.whoAmI != Main.myPlayer || Player.dead)
				return;

			SoundEngine.PlaySound(SoundID.Item4 with { Volume = 0.45f, Pitch = -0.2f }, Player.Center);
		}

		private void SpawnRageDust()
		{
			float angle = Main.rand.NextFloat() * MathHelper.TwoPi;
			float distance = Main.rand.NextFloat(26f, 54f);
			Vector2 spawn = Player.Center + angle.ToRotationVector2() * distance;
			Vector2 velocity = (Player.Center - spawn).SafeNormalize(Vector2.Zero) * Main.rand.NextFloat(0.8f, 2.2f);

			Dust dust = Dust.NewDustDirect(spawn, 1, 1, BloodDust.Type,
				velocity.X, velocity.Y, 120, default, 1.1f);
			dust.noGravity = true;
		}

		private static float MoveToward(float current, float target, float step)
		{
			if (current < target)
				return MathF.Min(target, current + step);

			return MathF.Max(target, current - step);
		}
	}
}
