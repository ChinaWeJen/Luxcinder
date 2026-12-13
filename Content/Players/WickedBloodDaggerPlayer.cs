using System;
using System.Collections.Generic;
using Luxcinder.Content.Buffs;
using Luxcinder.Content.Effects;
using Luxcinder.Content.Items.BOSS_Booty.FleshSacrificeFang;
using Luxcinder.Content.Projectiles.FleshSacrificeFang;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace Luxcinder.Content.Players
{
	/// <summary>
	/// 邪恶血匕的状态机（2026-12-12 DxP 改版）：
	/// <list type="bullet">
	/// <item>普通左键：投掷血匕，命中造成伤害+裂伤并钉在敌人身上（每个敌人最多 5 把）；</item>
	/// <item>右键起势后长按右键蓄力、松手朝鼠标抛物线猛扑；准备时按左键可直接取消，无惩罚；</item>
	/// <item>猛扑途中自动撕裂附近敌人（必暴击 + 流血），飞行途中无敌；</item>
	/// <item>命中身上钉满 5 把血匕的敌人 → 处决，额外 5% 最大生命值伤害 + X 形血色撕裂；</item>
	/// <item>落空 / 准备超时：不再晕眩 / 扣血 / 进冷却，只给提示。</item>
	/// </list>
	/// </summary>
	public sealed class WickedBloodDaggerPlayer : ModPlayer
	{
		public enum MadnessPhase { Idle, Ready, Pouncing, Stunned }

		public const int CooldownFrames = 1200;       // 20 秒
		public const int SuccessReductionFrames = 600; // 成功 -10 秒
		public const int ReadyFrames = 360;            // 6 秒
		public const int PounceChargeFrames = 45;      // 按住右键 0.75 秒蓄满
		public const int PounceFlightFrames = 60;      // 满距离 1 秒抵达终点
		public const float PounceMinDistancePixels = 8f * 16f;   // 轻点：8 格
		public const float PounceMaxDistancePixels = 30f * 16f;  // 满蓄：30 格
		public const float PounceApexPixels = 15f * 16f;         // 基准高度（光标与玩家齐平时约 8 格）
		public const float PounceApexMaxTiles = 30f;            // 光标抬到最高时最高 30 格
		public const float PounceMaxRiseSpeed = 11f;            // 起跳竖直速度上限（px/帧），防止"一发冲上天"
		public const int PounceMaxFlightFrames = 240;           // 高弧线时允许把滞空拉长（最多 4 秒）
		public const float PounceRadius = 8f * 16f;    // 8 格（撕裂判定半径）
		public const int StunFrames = 90;              // 1.5 秒（旧失败状态，保留兼容）
		public const int BleedDuration = 240;          // 4 秒
		public const int ComboWindow = 90;

		/// <summary>
		/// 猛扑飞行速度倍率（1 = 原速）。
		/// 实现方式是「滞空帧数 ÷ 倍率」：水平距离与弧线高度都不变，
		/// 所以弹道形状、落点、预览完全一致，只是整体飞得更快。
		/// </summary>
		public const float PounceSpeedScale = 1.5f;

		public MadnessPhase Phase { get; private set; }
		public int Cooldown;
		public int ReadyTimer;
		public int PounceTimer;
		public bool PounceHit;
		public bool PounceStruck;

		// 这次猛扑已经撕过的敌人（每只只撕一次，但一次猛扑可以连续撕多只）
		private readonly HashSet<int> _pounceStruckNpcs = new();

		public float CrouchAmount;
		public float PounceCharge;      // 0~1 蓄力
		public bool PounceCharging;
		public int ComboStep;
		public int ComboTimer;
		public int MessageCooldown;

		// ---- 左键投掷动作（2026-12-12 DxP）----
		/// <summary>一次投掷动作的总帧数（约 0.6 秒，宁可扔慢一点）。</summary>
		public const int ThrowFrames = 36;
		/// <summary>剩余多少帧时真正把匕首扔出去（手臂甩到位的那一帧）。</summary>
		private const int ThrowReleaseFrame = 10;

		public int ThrowTimer;
		public Vector2 ThrowAim = Vector2.UnitX;
		public bool ThrowPending;
		/// <summary>当前刀身朝向角（手部绘制层用）。</summary>
		public float ThrowAngle;
		/// <summary>刀身绘制角：投掷时跟着手臂一起甩，待机时朝下。</summary>
		public float ThrowBladeAngle;

		// ---- 召回增益（2026-12-12 DxP）：每把召回的血匕 +2% 移速 + 4 点回血 ----
		public const int RecallSpeedDuration = 600;   // 10 秒
		public const float RecallSpeedPerDagger = 0.02f;
		public const int RecallHealPerDagger = 4;
		private const float RecallSpeedCap = 0.35f;    // 最多 +35%

		public float RecallSpeedBonus;
		private int _recallSpeedTimer;

		/// <summary>中键收回的冷却（20 秒）。</summary>
		public const int RecallCooldownFrames = 20 * 60;
		public int RecallCooldown;

		private bool _pounceAirborne;
		private bool _pounceFalling;
		private bool _noFallDmgBackup;
		private float _pounceGravityBackup;
		private float _pounceSpeedX;
		private float _pounceStartVy;
		private float _pounceGravityRate;
		private int _pounceApexFrame;
		private int _pounceFlightFrames;
		private int _pounceMaxFrames;
		private int _pounceStallFrames;
		private bool _chargeArmed;
		private bool _wasMiddleDown;

		// ---- 落地翻滚（2026-12-13 DxP）----
		/// <summary>落地翻滚的总帧数。</summary>
		public const int RollFrames = 18;
		/// <summary>翻滚起始水平速度（px/帧），之后线性衰减。</summary>
		private const float RollStartSpeed = 8.5f;

		public int RollTimer;
		public bool IsRolling => RollTimer > 0;

		// 落地时承接“猛扑水平身体”的角度，再顺着一路滚到站直
		private float _rollStep;
		private float _rollVisualAngle;
		private Vector2 _rollCompensation;
		private Vector2 _rollCompensationStart;

		// 落地时可能还差一两帧才真正踩到地面：先挂起，等脚落下再滚
		private int _rollPendingFrames;
		// 这一帧玩家按住的左右方向（-1/0/1），落地翻滚用它决定往哪滚
		private int _moveInputDir;

		public bool InMadnessPose => Phase is MadnessPhase.Ready or MadnessPhase.Pouncing;
		public bool HoldingDagger => Player.HeldItem.ModItem is WickedBloodDagger;

		public override void PostUpdateEquips()
		{
			// 失败晕眩：面板免伤 -10%
			if (Player.HasBuff(ModContent.BuffType<MadnessStun>()))
				Player.endurance -= 0.10f;

			// 召回血匕的临时移速
			if (_recallSpeedTimer > 0 && RecallSpeedBonus > 0f)
				Player.moveSpeed += RecallSpeedBonus;
		}

		public override void PreUpdateMovement()
		{
			// 必须在把 controlLeft/Right 清零之前抓原始方向键
			_moveInputDir = (Player.controlRight ? 1 : 0) - (Player.controlLeft ? 1 : 0);

			bool stunned = Phase == MadnessPhase.Stunned
				|| Player.HasBuff(ModContent.BuffType<MadnessStun>());
			bool pouncing = Phase == MadnessPhase.Pouncing;
			bool ready = Phase == MadnessPhase.Ready;
			bool rolling = RollTimer > 0;

			if (!stunned && !pouncing && !ready && !rolling)
				return;

			Player.controlLeft = false;
			Player.controlRight = false;
			Player.controlUp = false;
			Player.controlDown = false;
			Player.controlJump = false;

			if (stunned)
				Player.velocity.X *= 0.85f;
			else if (pouncing)
			{
				// 自己接管整条抛物线：原版重力每帧会改写 velocity.Y / 地面摩擦也会吃掉水平速度，
				// 之前只钉 X 的话实际飞行距离会短一截。这里连 Y 一起按时间解析出来，弹道与预览完全一致。
				Player.gravity = 0f;
				Player.velocity = new Vector2(_pounceSpeedX, _pounceStartVy + _pounceGravityRate * PounceTimer);
			}
			else if (ready)
				Player.velocity.X *= 0.70f;        // 准备态刹停，只允许转身
			else if (rolling)
			{
				// 翻滚：锁死操作，按剩余时间线性减速滚出去
				float k = RollTimer / (float)RollFrames;
				float dir = Player.direction == 0 ? 1f : Player.direction;
				Player.velocity.X = dir * RollStartSpeed * (0.30f + 0.70f * k);
			}
		}

		public override void PostUpdate()
		{
			if (Cooldown > 0)
				Cooldown--;
			if (MessageCooldown > 0)
				MessageCooldown--;
			if (RecallCooldown > 0)
				RecallCooldown--;

			if (_recallSpeedTimer > 0)
			{
				_recallSpeedTimer--;
				if (_recallSpeedTimer == 0)
					RecallSpeedBonus = 0f;
			}

			if (ComboTimer > 0)
			{
				ComboTimer--;
				if (ComboTimer == 0)
					ComboStep = 0;
			}

			if (Phase == MadnessPhase.Ready)
			{
				UpdateCharge();

				// 蓄力期间冻结准备倒计时，免得按久了反被判失败
				if (Phase == MadnessPhase.Ready && !PounceCharging)
				{
					ReadyTimer--;
					if (ReadyTimer <= 0)
						FailMadness();
				}
			}
			else if (Phase == MadnessPhase.Pouncing)
			{
				UpdatePounce();
			}
			else if (Phase == MadnessPhase.Stunned
				&& !Player.HasBuff(ModContent.BuffType<MadnessStun>()))
			{
				Phase = MadnessPhase.Idle;
			}

			// 翻滚等待期间保持水平姿势，别先站直再滚
			bool holdCrouch = _rollPendingFrames > 0 && Phase == MadnessPhase.Idle;
			if (!holdCrouch)
			{
				float target = Phase == MadnessPhase.Pouncing
					? 1f
					: Phase == MadnessPhase.Ready ? 0.6f + 0.4f * PounceCharge : 0f;
				CrouchAmount = MoveToward(CrouchAmount, target, 1f / 8f);
			}

			bool lockedPose = InMadnessPose || _rollPendingFrames > 0 || IsRolling;
			if (lockedPose)
			{
				if (InMadnessPose)
					Player.ChangeDir(Main.MouseWorld.X >= Player.Center.X ? 1 : -1);
				Player.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, 0f);
				Player.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.Full, 0f);
			}

			if (InMadnessPose && Main.rand.NextBool(PounceCharging ? 2 : 3))
				SpawnMadnessDust();

			if (RollTimer > 0)
				UpdateRoll();
			else if (_rollPendingFrames > 0)
			{
				// 落地后可能还悬空一两帧，踩稳了再滚
				if (TryStartRoll())
					_rollPendingFrames = 0;
				else
					_rollPendingFrames--;
			}

			UpdateThrowAnimation();
		}

		/// <summary>左键投掷起手：记录瞄准方向并开始 36 帧的投掷动作（真正出刀在动作后段）。</summary>
		public void BeginThrow(Vector2 aim)
		{
			if (RollTimer > 0)
				return;

			ThrowAim = aim.SafeNormalize(new Vector2(Player.direction == 0 ? 1f : Player.direction, 0f));
			ThrowTimer = ThrowFrames;
			ThrowPending = true;
			Player.ChangeDir(ThrowAim.X >= 0f ? 1 : -1);
		}

		/// <summary>
		/// 投掷动作：垂手 → 过肩后拉 → 甩出 → 收回；待机时把刀握在手上（配合 WickedDaggerHandLayer）。
		/// </summary>
		private void UpdateThrowAnimation()
		{
			if (Player.HeldItem.ModItem is not WickedBloodDagger || Phase != MadnessPhase.Idle || RollTimer > 0)
			{
				ThrowPending = false;
				return;
			}

			float progress = 0f;
			float armAngle = MathHelper.PiOver2; // 世界角：0=右，+90°=下

			if (ThrowPending)
			{
				ThrowTimer--;
				progress = 1f - ThrowTimer / (float)ThrowFrames;

				// 出手前每帧都重新读光标：走位时光标一直压在敌人身上也能扔准，
				// 不会用"点下去那一刻"的旧方向（2026-12-12 DxP）
				if (Player.whoAmI == Main.myPlayer)
					ThrowAim = (Main.MouseWorld - Player.MountedCenter).SafeNormalize(ThrowAim);

				float aimAngle = ThrowAim.ToRotation();

				// 后拉点固定在「背后上方」，按左右朝向镜像（不用 aim+180°，避免对角方向扫反）：
				// 右朝 = 250°，左朝 = 290°
				float facing = Player.direction == 0 ? 1f : Player.direction;
				float windupAngle = MathHelper.ToRadians(facing > 0 ? 250f : 290f);

				// 待机(垂手 90°) → 背后上方 → 甩出(瞄准角) → 收回待机，全程走最短弧
				if (progress < 0.55f)
				{
					float t = PolyOut2(progress / 0.55f);
					armAngle = LerpAngle(MathHelper.PiOver2, windupAngle, t);
				}
				else if (progress < 0.72f)
				{
					float t = PolyOut3((progress - 0.55f) / 0.17f);
					armAngle = LerpAngle(windupAngle, aimAngle, t);
				}
				else
				{
					float t = MathHelper.SmoothStep(0f, 1f, (progress - 0.72f) / 0.28f);
					armAngle = LerpAngle(aimAngle, MathHelper.PiOver2, t);
				}

				// 手臂甩到位的那一帧把匕首扔出去
				if (ThrowTimer == ThrowReleaseFrame && Player.whoAmI == Main.myPlayer)
				{
					Projectile.NewProjectile(Player.GetSource_ItemUse(Player.HeldItem),
						Player.MountedCenter + ThrowAim * 10f, ThrowAim * 14f,
						ModContent.ProjectileType<WickedDaggerThrown>(),
						Player.HeldItem.damage, Player.HeldItem.knockBack, Player.whoAmI);
				}

				if (ThrowTimer <= 0)
					ThrowPending = false;
			}

			ThrowAngle = armAngle;
			ThrowBladeAngle = armAngle; // 刀身跟着手臂甩

			Player.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full,
				armAngle - MathHelper.PiOver2);
		}

		private static float PolyOut2(float t) => 1f - (1f - t) * (1f - t);

		private static float PolyOut3(float t) => 1f - MathF.Pow(1f - t, 3f);

		/// <summary>按最短弧插值两个世界角。</summary>
		private static float LerpAngle(float from, float to, float t)
			=> from + MathHelper.WrapAngle(to - from) * MathHelper.Clamp(t, 0f, 1f);

		/// <summary>
		/// 鼠标中键：把钉在所有敌人身上的血匕全部召回（20 秒冷却）。
		/// 每把回收 +2% 移速（10 秒）并回复 4 点生命；回程的刀会划伤敌人。
		/// </summary>
		public override void ProcessTriggers(TriggersSet triggersSet)
		{
			if (Player.whoAmI != Main.myPlayer || Main.gameMenu || Player.dead)
			{
				_wasMiddleDown = false;
				return;
			}

			bool down = !Player.mouseInterface && Main.mouseMiddle
				&& Player.HeldItem.ModItem is WickedBloodDagger;

			if (!down)
			{
				_wasMiddleDown = false;
				return;
			}

			if (_wasMiddleDown)
				return;

			_wasMiddleDown = true;

			if (RecallCooldown > 0)
			{
				if (MessageCooldown <= 0)
				{
					MessageCooldown = 30;
					CombatText.NewText(Player.getRect(), Color.OrangeRed,
						Language.GetTextValue("Mods.Luxcinder.Items.WickedBloodDagger.RecallCooldown",
							(RecallCooldown / 60f).ToString("F1")));
				}
				return;
			}

			int recalled = WickedDaggerThrown.RecallAll(Player.whoAmI);
			if (recalled <= 0)
				return;

			RecallCooldown = RecallCooldownFrames;

			// 每把 +2% 移速 / 回 4 血（2026-12-12 DxP）
			int heal = RecallHealPerDagger * recalled;
			Player.statLife = Math.Min(Player.statLifeMax2, Player.statLife + heal);
			Player.HealEffect(heal);

			RecallSpeedBonus = MathHelper.Min(
				RecallSpeedBonus + RecallSpeedPerDagger * recalled, RecallSpeedCap);
			_recallSpeedTimer = RecallSpeedDuration;

			CombatText.NewText(Player.getRect(), new Color(255, 120, 120),
				Language.GetTextValue("Mods.Luxcinder.Items.WickedBloodDagger.Recall", recalled));
			SoundEngine.PlaySound(SoundID.Item4 with { Volume = 0.5f, Pitch = 0.3f }, Player.Center);
		}

		public bool StartReady()
		{
			if (Phase != MadnessPhase.Idle || RollTimer > 0 || !HoldingDagger || Player.dead)
				return false;
			if (Cooldown > 0)
				return false;

			Phase = MadnessPhase.Ready;
			ReadyTimer = ReadyFrames;
			CrouchAmount = 0f;
			PounceCharge = 0f;
			PounceCharging = false;
			_chargeArmed = false; // 进入准备的那次右键不算蓄力，要松开再按
			return true;
		}

		/// <summary>
		/// 准备态：长按右键蓄力调猛扑距离（8 格 → 30 格），松手起跳。
		/// 进入准备的那次按键不算，必须先松开一次。
		/// </summary>
		private void UpdateCharge()
		{
			if (!HoldingDagger || Player.dead || Player.HeldItem.IsAir)
			{
				CancelReady();
				return;
			}

			bool holding = Main.mouseRight;

			if (!holding)
				_chargeArmed = true;

			if (!_chargeArmed)
				return;

			if (holding)
			{
				PounceCharging = true;
				if (PounceCharge < 1f)
				{
					float previous = PounceCharge;
					PounceCharge = MathHelper.Min(1f, PounceCharge + 1f / PounceChargeFrames);
					if (previous < 1f && PounceCharge >= 1f)
						SoundEngine.PlaySound(SoundID.Item71 with { Volume = 0.5f, Pitch = 0.2f }, Player.Center);
				}
			}
			else if (PounceCharging)
			{
				LaunchPounce();
			}
		}

		/// <summary>左键取消准备态 / 手动取消：不消耗、不惩罚（2026-12-12 DxP）。</summary>
		public void CancelReady()
		{
			Phase = MadnessPhase.Idle;
			PounceCharging = false;
			PounceCharge = 0f;
			_chargeArmed = false;
		}

		/// <summary>
		/// 猛扑弹道参数（预览与实际起跳共用，防两边漂移）：
		/// 水平距离吃蓄力，弹道高度吃光标高度（cursorUpTiles &gt; 0 = 光标在玩家上方）。
		/// </summary>
		public static void GetPounceParameters(float charge, float cursorUpTiles,
			out float distance, out float apex, out int frames)
		{
			distance = MathHelper.Lerp(PounceMinDistancePixels, PounceMaxDistancePixels,
				MathHelper.Clamp(charge, 0f, 1f));
			// 光标每抬高 24 格把高度推到 2 倍基准 → 最高 PounceApexMaxTiles（30 格）
			apex = MathHelper.Clamp(PounceApexPixels * (0.55f + cursorUpTiles * 1.45f / 24f),
				3f * 16f, PounceApexMaxTiles * 16f);

			// 滞空时间同时吃距离与高度：
			// 以前只按水平距离算，低蓄力（16 帧）配 30 格高度 → 起跳速度 -120px/帧，人直接被弹上天。
			// 现在只要弧线高，就把帧数拉长，让竖直速度不超过 PounceMaxRiseSpeed。
			int framesFromDistance = (int)MathF.Round(
				PounceFlightFrames * (distance / PounceMaxDistancePixels));
			int framesFromApex = (int)MathF.Ceiling(4f * apex / PounceMaxRiseSpeed);
			frames = Math.Clamp(Math.Max(framesFromDistance, framesFromApex), 16, PounceMaxFlightFrames);

			// 速度倍率：帧数 ÷ 倍率。距离/弧高不变 ⇒ 弹道形状不变，整体更快。
			frames = Math.Max(10, (int)MathF.Round(frames / PounceSpeedScale));
		}

		/// <summary>松手起跳：水平距离吃蓄力，弹道高度吃光标高度。</summary>
		private void LaunchPounce()
		{
			PounceCharging = false;
			if (Phase != MadnessPhase.Ready)
				return;

			float dir = Main.MouseWorld.X >= Player.Center.X ? 1f : -1f;
			Player.ChangeDir(dir > 0f ? 1 : -1);

			float upTiles = (Player.Center.Y - Main.MouseWorld.Y) / 16f;
			GetPounceParameters(PounceCharge, upTiles, out float distance, out float apex, out int frames);

			float speedX = distance / frames;
			float jump = -4f * apex / frames;
			float gravity = -2f * jump / frames;

			Player.velocity = new Vector2(dir * speedX, jump);
			_pounceSpeedX = Player.velocity.X;
			_pounceStartVy = jump;
			_pounceGravityRate = gravity;
			_pounceFlightFrames = frames;
			_pounceApexFrame = frames / 2;
			_pounceMaxFrames = frames + 30;

			_pounceAirborne = false;
			_pounceFalling = false;
			_pounceStallFrames = 0;
			PounceTimer = 0;
			PounceHit = false;
			PounceStruck = false;
			_pounceStruckNpcs.Clear();
			Phase = MadnessPhase.Pouncing;

			// 起跳当帧就先给上无敌
			Player.SetImmuneTimeForAllTypes(3);
			Player.immuneNoBlink = true;

			_noFallDmgBackup = Player.noFallDmg;
			Player.noFallDmg = true;
			_pounceGravityBackup = Player.gravity;
			Player.gravity = gravity;

			// 起跳蹬地特效（脚下一圈冲击环 + 血尘）
			SpawnPounceFx(landing: false);

			SoundEngine.PlaySound(SoundID.Roar with { Volume = 0.6f, Pitch = -0.2f }, Player.Center);
		}

		private void UpdatePounce()
		{
			PounceTimer++;

			// 猛扑全程无敌（3 帧一续，落地后自然失效；不闪白）
			Player.SetImmuneTimeForAllTypes(3);
			Player.immuneNoBlink = true;

			// 猛扑沿途自动撕裂：不用左键，每只敌人这次猛扑只撕一次，可以连续撕多只
			StrikePounceEnemies();

			if (Player.velocity.Y > 0f)
				_pounceFalling = true;

			if (!_pounceAirborne && Player.velocity.Y != 0f)
				_pounceAirborne = true;

			// 落地：过了顶点、竖直速度被地面吃掉（原版碰撞会把 velocity.Y 归零）。
			//
			// 但**低弧线 + 远距离**时，浅平的弹道会在半途就蹭到地面，
			// 如果这里立刻收势，玩家根本飞不到目标距离。
			// 所以只有在「接近弧线终点」时才真正落地；中途蹭地就让它贴着地面滑行，
			// 靠每帧重新赋 velocity 把水平速度维持住。
			bool descending = PounceTimer > _pounceApexFrame;
			bool nearEnd = PounceTimer >= _pounceFlightFrames - 4;
			bool stalled = MathF.Abs(Player.velocity.X) < MathF.Abs(_pounceSpeedX) * 0.35f;

			if (descending && Player.velocity.Y == 0f)
			{
				if (nearEnd)
				{
					LandPounce();
					return;
				}

				// 撞墙/卡住（水平速度掉太多）连续 12 帧才收势，避免原地滑到超时
				_pounceStallFrames = stalled ? _pounceStallFrames + 1 : 0;
				if (_pounceStallFrames >= 12)
				{
					LandPounce();
					return;
				}
			}
			else
			{
				_pounceStallFrames = 0;
			}

			// 抛物线走完（回到起跳高度）也收势；地形更低时由上面那条件兜底
			if (PounceTimer >= _pounceFlightFrames || PounceTimer > _pounceMaxFrames)
				LandPounce();
		}

		/// <summary>
		/// 猛扑撕裂（自动）：每帧扫一次 8 格半径，把这次猛扑还没撕过的敌人各撕一刀。
		/// 同一只敌人一次猛扑只吃一次，所以可以一路连续撕多只，不需要按左键。
		/// </summary>
		public bool StrikePounceEnemies()
		{
			if (Phase != MadnessPhase.Pouncing)
				return false;

			bool hitAny = false;
			int damage = Math.Max(1, Player.HeldItem.damage);

			for (int i = 0; i < Main.maxNPCs; i++)
			{
				NPC npc = Main.npc[i];
				if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
					continue;
				if (Vector2.DistanceSquared(npc.Center, Player.Center) > PounceRadius * PounceRadius)
					continue;
				if (!_pounceStruckNpcs.Add(i))
					continue;

				int dir = npc.Center.X >= Player.Center.X ? 1 : -1;
				npc.SimpleStrikeNPC(damage, dir, true, 6f, DamageClass.Melee);
				npc.AddBuff(ModContent.BuffType<WickedBleed>(), BleedDuration);

				// 钉满 5 把血匕的敌人：额外触发处决（5% 最大生命值）
				if (WickedDaggerThrown.CountStuck(npc.whoAmI) >= WickedDaggerThrown.MaxStuckPerNpc)
					Execute(npc);

				hitAny = true;
			}

			if (!hitAny)
				return false;

			PounceHit = true;

			// 一次猛扑只回一次血 / 弹一次提示，多目标时不刷屏
			if (!PounceStruck)
			{
				PounceStruck = true;
				Player.statLife = Math.Min(Player.statLifeMax2, Player.statLife + 30);
				Player.HealEffect(30);
				CombatText.NewText(Player.getRect(), new Color(120, 255, 120),
					Language.GetTextValue("Mods.Luxcinder.Items.WickedBloodDagger.Success"));
				SoundEngine.PlaySound(SoundID.Item14 with { Volume = 0.6f, Pitch = 0.2f }, Player.Center);
			}

			SpawnStrikeRing();
			return true;
		}

		/// <summary>兼容左键调用：手动补扫一次（和自动撕裂同一套判定）。</summary>
		public bool TryPounceStrike() => StrikePounceEnemies();

		/// <summary>
		/// 处决：钉满 5 把血匕的目标额外吃 5% 最大生命值（固定数值、不过防御），
		/// 消耗所有插着的血匕，并在目标身上放一记 X 形血色裂口。
		/// </summary>
		private void Execute(NPC npc)
		{
			int execDamage = Math.Max(1, (int)MathF.Ceiling(npc.lifeMax * 0.05f));

			NPC.HitInfo hit = new()
			{
				Damage = execDamage,
				Knockback = 0f,
				HitDirection = npc.Center.X >= Player.Center.X ? 1 : -1,
				Crit = false,
				DamageType = DamageClass.Melee,
			};

			npc.StrikeNPC(hit, false, true);
			if (Main.netMode != NetmodeID.SinglePlayer)
				NetMessage.SendStrikeNPC(npc, hit);

			Mod.Logger.Info($"[WickedDagger] 处决 npc={npc.whoAmI} type={npc.type} dmg={execDamage} lifeMax={npc.lifeMax}");

			WickedDaggerThrown.ConsumeStuck(npc.whoAmI);

			Projectile.NewProjectile(Player.GetSource_ItemUse(Player.HeldItem), npc.Center, Vector2.Zero,
				ModContent.ProjectileType<WickedDaggerExecutionFx>(), 0, 0f, Player.whoAmI,
				npc.whoAmI, Main.rand.NextFloat(MathHelper.TwoPi));

			CombatText.NewText(npc.getRect(), new Color(255, 60, 60), execDamage, true);
			SoundEngine.PlaySound(SoundID.Item71 with { Volume = 0.9f, Pitch = -0.3f }, npc.Center);
			SoundEngine.PlaySound(SoundID.Item14 with { Volume = 0.5f, Pitch = 0.1f }, npc.Center);
		}

		private void LandPounce()
		{
			Player.noFallDmg = _noFallDmgBackup;
			Player.gravity = _pounceGravityBackup;
			Phase = MadnessPhase.Idle;
			PounceCharging = false;
			PounceCharge = 0f;

			// 落地冲击特效（更大的一圈 + 震动）
			SpawnPounceFx(landing: true);

			// 落地接一记前滚翻（先挂起，等真正踩到地面那一帧再滚）
			_rollPendingFrames = 12;
			if (TryStartRoll())
				_rollPendingFrames = 0;

			if (PounceHit)
			{
				// 冷却从落地开始算：20 秒 - 10 秒
				Cooldown = SuccessReductionFrames;
				return;
			}

			ApplyFailure();
		}

		/// <summary>
		/// 落地翻滚：踩到地面时沿猛扑朝向滚出去，锁操作、整只玩家绕身体中心转一圈。
		/// 只做位移与表现，不给无敌帧。返回 true = 已经开滚。
		/// </summary>
		private bool TryStartRoll()
		{
			if (RollTimer > 0)
				return true;

			// 还在空中就不滚（落地后由 _rollPendingFrames 继续等）
			if (Player.velocity.Y != 0f)
				return false;

			RollTimer = RollFrames;
			float dir = Player.direction == 0 ? 1f : Player.direction;

			// 按住左右方向键就往那边滚；没按才用猛扑朝向
			int rollDir = _moveInputDir != 0 ? _moveInputDir : (int)dir;
			Player.ChangeDir(rollDir);
			dir = rollDir;

			// 猛扑时机身已经水平（前倾 80°×CrouchAmount）。翻滚直接从这个角度接上，
			// 绕身体中心继续转到一整圈（方向与滚动方向一致），落地不会先“站直”再滚。
			float startAngle = dir * MathHelper.ToRadians(80f) * CrouchAmount;
			float endAngle = dir * MathHelper.TwoPi;
			_rollStep = (endAngle - startAngle) / RollFrames;
			_rollVisualAngle = startAngle;

			// 猛扑前倾是绕脚底转的，翻滚绕身体中心转：
			// 用一个起始补偿把两者在落地那一帧对齐，再在前 1/3 段淡掉。
			Vector2 v = new Vector2(0f, Player.height * 0.5f); // 脚底 - 身体中心
			_rollCompensationStart = v - v.RotatedBy(startAngle);
			_rollCompensation = _rollCompensationStart;

			CrouchAmount = 0f;
			Player.velocity.X = dir * RollStartSpeed;
			Player.fullRotation = 0f;
			return true;
		}

		private void UpdateRoll()
		{
			_rollVisualAngle += _rollStep;

			float progress = 1f - RollTimer / (float)RollFrames;
			float compFade = 1f - MathHelper.SmoothStep(0f, 1f,
				MathHelper.Clamp(progress * 3f, 0f, 1f));
			_rollCompensation = _rollCompensationStart * compFade;

			float dir = Player.direction == 0 ? 1f : Player.direction;

			// 血尘拖尾
			if (Main.rand.NextBool(2))
			{
				Vector2 position = Player.Bottom + Main.rand.NextVector2Circular(10f, 5f);
				Vector2 velocity = new Vector2(-dir * Main.rand.NextFloat(0.5f, 2f), -Main.rand.NextFloat(0.2f, 1.2f));
				Dust dust = Dust.NewDustPerfect(position,
					Main.rand.NextBool(3) ? DustID.Shadowflame : BloodDust.Type,
					velocity, 100, default, Main.rand.NextFloat(0.9f, 1.35f));
				dust.noGravity = true;
			}

			RollTimer--;
			if (RollTimer <= 0)
			{
				_rollVisualAngle = 0f;
				_rollCompensation = Vector2.Zero;
			}
		}

		private void FailMadness()
		{
			Phase = MadnessPhase.Idle;
			ApplyFailure();
		}

		private void ApplyFailure()
		{
			// 2026-12-12 DxP：失败不再晕眩 / 扣血 / 进冷却，只给个提示和血尘
			Phase = MadnessPhase.Idle;
			PounceCharging = false;
			PounceCharge = 0f;
			Player.noFallDmg = _noFallDmgBackup;
			Player.gravity = _pounceGravityBackup;

			CombatText.NewText(Player.getRect(), new Color(255, 60, 60),
				Language.GetTextValue("Mods.Luxcinder.Items.WickedBloodDagger.Failed"));

			for (int i = 0; i < 20; i++)
			{
				Vector2 velocity = Main.rand.NextVector2Circular(4f, 4f);
				Dust dust = Dust.NewDustDirect(Player.Center, 1, 1, DustID.Blood,
					velocity.X, velocity.Y, 100, default, 1.2f);
				dust.noGravity = true;
			}
		}

		private void SpawnMadnessDust()
		{
			float charge = Phase == MadnessPhase.Ready ? PounceCharge : 0f;
			float angle = Main.rand.NextFloat() * MathHelper.TwoPi;
			float radius = 18f + 30f * charge;
			Vector2 spawn = Player.Center
				+ angle.ToRotationVector2() * Main.rand.NextFloat(radius, radius + 14f);
			Vector2 velocity = (Player.Center - spawn).SafeNormalize(Vector2.Zero) * Main.rand.NextFloat(1f, 2.5f);
			Dust dust = Dust.NewDustDirect(spawn, 1, 1, DustID.Blood,
				velocity.X, velocity.Y, 100, default, 1.1f + 0.6f * charge);
			dust.noGravity = true;
		}

		private void SpawnStrikeRing()
		{
			for (int i = 0; i < 28; i++)
			{
				float angle = MathHelper.TwoPi * i / 28f;
				Vector2 pos = Player.Center + angle.ToRotationVector2() * PounceRadius;
				Vector2 velocity = (pos - Player.Center).SafeNormalize(Vector2.Zero) * 2f;
				Dust dust = Dust.NewDustDirect(pos, 1, 1, DustID.Blood,
					velocity.X, velocity.Y, 100, default, 1.4f);
				dust.noGravity = true;
			}
		}

		/// <summary>起跳 / 落地：脚下一圈贴地冲击环 + 血色火花，并带一点屏幕震动。</summary>
		private void SpawnPounceFx(bool landing)
		{
			if (Main.myPlayer != Player.whoAmI || Main.dedServ)
				return;

			Vector2 position = Player.Bottom;

			Projectile.NewProjectile(Player.GetSource_FromThis(), position, Vector2.Zero,
				ModContent.ProjectileType<WickedDaggerPounceFx>(), 0, 0f, Player.whoAmI,
				landing ? 1f : 0f);

			ScreenShakeSystem.ShakeAt(position, landing ? 4.2f : 2.0f, landing ? 900f : 520f);

			if (landing)
				SoundEngine.PlaySound(SoundID.Item14 with { Volume = 0.45f, Pitch = -0.35f }, position);
		}

		public override void TransformDrawData(ref PlayerDrawSet drawInfo)
		{
			if (drawInfo.drawPlayer != Player)
				return;

			if (RollTimer > 0)
			{
				ApplyRollTransform(ref drawInfo);
				return;
			}

			if (CrouchAmount <= 0.001f)
				return;

			float direction = Player.direction == 0 ? 1f : Player.direction;
			float lean = MathHelper.ToRadians(80f) * CrouchAmount * direction;

			// 猛扑飞行中头只朝正前方（跟着光标会显得别扭）；准备态才按光标抬低头
			float look = Phase == MadnessPhase.Pouncing
				? 0f
				: MathHelper.Clamp((Main.MouseWorld.Y - Player.Center.Y) / 180f, -1f, 1f)
					* 0.35f * direction;
			Vector2 pivot = Player.Bottom + new Vector2(0f, Player.gfxOffY) - Main.screenPosition;
			Texture2D daggerTexture = Terraria.GameContent.TextureAssets.Item[
				ModContent.ItemType<WickedBloodDagger>()].Value;

			var cache = drawInfo.DrawDataCache;

			for (int i = 0; i < cache.Count; i++)
			{
				DrawData data = cache[i];
				data.position = pivot + (data.position - pivot).RotatedBy(lean);
				data.position.Y -= 2f * CrouchAmount;
				bool isHead = data.origin == drawInfo.headVect;
				bool isMouthDagger = data.texture == daggerTexture;
				bool isFrontArm = data.sourceRect.HasValue
					&& data.sourceRect.Value == drawInfo.compFrontArmFrame;
				bool isBackArm = data.sourceRect.HasValue
					&& data.sourceRect.Value == drawInfo.compBackArmFrame;

				if (isHead || isMouthDagger)
				{
					// 旋转是各自独立的（不继承身体），所以头只需要"不快照身体前倾"：
					// 保持原本朝向，再叠加光标俯仰。
					data.rotation += look;
				}
				else if (isFrontArm || isBackArm)
				{
					// 手臂不跟身体转，向前下方撑地（rotation 0 = 自然下垂）
					data.rotation = -0.55f * direction;
				}
				else
				{
					data.rotation += lean;
				}

				cache[i] = data;
			}
		}

		/// <summary>
		/// 翻滚绘制：把整只玩家绕身体中心转 <see cref="_rollVisualAngle"/>，
		/// 再加一个只在起手阶段存在的补偿，让第一帧刚好落在猛扑绕脚底转出来的位置上。
		/// </summary>
		private void ApplyRollTransform(ref PlayerDrawSet drawInfo)
		{
			Vector2 pivot = Player.Center + new Vector2(0f, Player.gfxOffY) - Main.screenPosition;
			Vector2 compensation = _rollCompensation;
			float angle = _rollVisualAngle;

			var cache = drawInfo.DrawDataCache;
			for (int i = 0; i < cache.Count; i++)
			{
				DrawData data = cache[i];
				data.position = pivot + (data.position - pivot).RotatedBy(angle) + compensation;
				data.rotation += angle;
				cache[i] = data;
			}
		}

		public override void OnEnterWorld()
		{
			Mod.Logger.Info("[WickedBloodDaggerPlayer] build 2026-12-13d (pounce roll)");
			ResetAll();
		}

		public override void OnRespawn()
		{
			ResetAll();
		}

		private void ResetAll()
		{
			Phase = MadnessPhase.Idle;
			Cooldown = 0;
			ReadyTimer = 0;
			PounceTimer = 0;
			PounceHit = false;
			PounceStruck = false;
			_pounceStruckNpcs.Clear();
			RecallSpeedBonus = 0f;
			_recallSpeedTimer = 0;
			RecallCooldown = 0;
			CrouchAmount = 0f;
			PounceCharge = 0f;
			PounceCharging = false;
			_chargeArmed = false;
			ComboStep = 0;
			ComboTimer = 0;
			MessageCooldown = 0;
			RollTimer = 0;
			_rollPendingFrames = 0;
			_rollStep = 0f;
			_rollVisualAngle = 0f;
			_rollCompensation = Vector2.Zero;
			_rollCompensationStart = Vector2.Zero;
			Player.fullRotation = 0f;
			_pounceAirborne = false;
			_pounceFalling = false;
			_pounceSpeedX = 0f;
			Player.noFallDmg = false;
		}

		private static float MoveToward(float current, float target, float step)
		{
			if (current < target)
				return MathF.Min(target, current + step);
			return MathF.Max(target, current - step);
		}
	}
}
