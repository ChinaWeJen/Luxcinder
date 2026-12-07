using System;
using Luxcinder.Content.Buffs;
using Luxcinder.Content.Items.BOSS_Booty.FleshSacrificeFang;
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
	/// 邪恶血匕的状态机（2026-11-21，DxP）：
	/// <list type="bullet">
	/// <item>普通左键：横砍 → 突刺 二段；</item>
	/// <item>右键 #1：癫狂准备 6 秒（禁用左键）；右键 #2：朝鼠标抛物线猛扑；</item>
	/// <item>猛扑中左键：5 格半径突刺（必暴击 + 流血）；命中回 30 HP 且冷却 -10 秒；猛扑飞行途中无敌；</item>
	/// <item>落地没命中 / 准备超时：晕眩 1.5 秒、-20 HP、受伤减免 -10%、进 20 秒冷却。</item>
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
		public const float PounceApexMaxTiles = 30f;            // 光标抬到最高时最高 30 格（2026-11-22 DxP 从 25 格放大）
		public const float PounceMaxRiseSpeed = 11f;            // 起跳竖直速度上限（px/帧），防止低蓄力+高光标被"一发冲上天"
		public const int PounceMaxFlightFrames = 240;           // 高弧线时允许把滞空拉长（最多 4 秒）
		public const float PounceRadius = 8f * 16f;    // 8 格（突刺判定半径，2026-11-22 DxP 从 5 格放大）
		public const int StunFrames = 90;              // 1.5 秒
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
		public float CrouchAmount;
		public float PounceCharge;      // 0~1 蓄力
		public bool PounceCharging;
		public int ComboStep;
		public int ComboTimer;
		public int MessageCooldown;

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

		public bool InMadnessPose => Phase is MadnessPhase.Ready or MadnessPhase.Pouncing;
		public bool HoldingDagger => Player.HeldItem.ModItem is WickedBloodDagger;

		public override void PostUpdateEquips()
		{
			// 失败晕眩：面板免伤 -10%
			if (Player.HasBuff(ModContent.BuffType<MadnessStun>()))
				Player.endurance -= 0.10f;
		}

		public override void PreUpdateMovement()
		{
			bool stunned = Phase == MadnessPhase.Stunned
				|| Player.HasBuff(ModContent.BuffType<MadnessStun>());
			bool pouncing = Phase == MadnessPhase.Pouncing;
			bool ready = Phase == MadnessPhase.Ready;

			if (!stunned && !pouncing && !ready)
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
		}

		public override void PostUpdate()
		{
			if (Cooldown > 0)
				Cooldown--;
			if (MessageCooldown > 0)
				MessageCooldown--;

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

			float target = Phase == MadnessPhase.Pouncing
				? 1f
				: Phase == MadnessPhase.Ready ? 0.6f + 0.4f * PounceCharge : 0f;
			CrouchAmount = MoveToward(CrouchAmount, target, 1f / 8f);

			if (InMadnessPose)
			{
				Player.ChangeDir(Main.MouseWorld.X >= Player.Center.X ? 1 : -1);
				Player.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, 0f);
				Player.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.Full, 0f);
			}

			if (InMadnessPose && Main.rand.NextBool(PounceCharging ? 2 : 3))
				SpawnMadnessDust();
		}

		public bool StartReady()
		{
			if (Phase != MadnessPhase.Idle || !HoldingDagger || Player.dead)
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

		private void CancelReady()
		{
			Phase = MadnessPhase.Idle;
			PounceCharging = false;
			PounceCharge = 0f;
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
			Phase = MadnessPhase.Pouncing;

			// 起跳当帧就先给上无敌
			Player.SetImmuneTimeForAllTypes(3);
			Player.immuneNoBlink = true;

			_noFallDmgBackup = Player.noFallDmg;
			Player.noFallDmg = true;
			_pounceGravityBackup = Player.gravity;
			Player.gravity = gravity;

			SoundEngine.PlaySound(SoundID.Roar with { Volume = 0.6f, Pitch = -0.2f }, Player.Center);
		}

		private void UpdatePounce()
		{
			PounceTimer++;

			// 猛扑全程无敌（3 帧一续，落地后自然失效；不闪白）
			Player.SetImmuneTimeForAllTypes(3);
			Player.immuneNoBlink = true;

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

		/// <summary>猛扑中的左键：8 格半径突刺，命中任何敌人都算成功。</summary>
		public bool TryPounceStrike()
		{
			if (Phase != MadnessPhase.Pouncing || PounceStruck)
				return false;

			PounceStruck = true;
			bool hit = false;
			int damage = Math.Max(1, Player.HeldItem.damage);

			for (int i = 0; i < Main.maxNPCs; i++)
			{
				NPC npc = Main.npc[i];
				if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
					continue;
				if (Vector2.DistanceSquared(npc.Center, Player.Center) > PounceRadius * PounceRadius)
					continue;

				int dir = npc.Center.X >= Player.Center.X ? 1 : -1;
				npc.SimpleStrikeNPC(damage, dir, true, 6f, DamageClass.Melee);
				npc.AddBuff(ModContent.BuffType<WickedBleed>(), BleedDuration);
				hit = true;
			}

			if (hit)
			{
				PounceHit = true;
				Player.statLife = Math.Min(Player.statLifeMax2, Player.statLife + 30);
				Player.HealEffect(30);
				CombatText.NewText(Player.getRect(), new Color(120, 255, 120),
					Language.GetTextValue("Mods.Luxcinder.Items.WickedBloodDagger.Success"));
				SoundEngine.PlaySound(SoundID.Item14 with { Volume = 0.6f, Pitch = 0.2f }, Player.Center);
			}

			SpawnStrikeRing();
			return true;
		}

		private void LandPounce()
		{
			Player.noFallDmg = _noFallDmgBackup;
			Player.gravity = _pounceGravityBackup;
			Phase = MadnessPhase.Idle;
			PounceCharging = false;
			PounceCharge = 0f;

			if (PounceHit)
			{
				// 冷却从落地开始算：20 秒 - 10 秒
				Cooldown = SuccessReductionFrames;
				return;
			}

			ApplyFailure();
		}

		private void FailMadness()
		{
			Phase = MadnessPhase.Idle;
			ApplyFailure();
		}

		private void ApplyFailure()
		{
			Player.AddBuff(ModContent.BuffType<MadnessStun>(), StunFrames);
			Player.statLife = Math.Max(1, Player.statLife - 20);
			CombatText.NewText(Player.getRect(), new Color(255, 60, 60),
				Language.GetTextValue("Mods.Luxcinder.Items.WickedBloodDagger.Failed"));
			Cooldown = CooldownFrames;
			Phase = MadnessPhase.Stunned;
			PounceCharging = false;
			PounceCharge = 0f;
			Player.noFallDmg = _noFallDmgBackup;
			Player.gravity = _pounceGravityBackup;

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

		public override void TransformDrawData(ref PlayerDrawSet drawInfo)
		{
			if (drawInfo.drawPlayer != Player || CrouchAmount <= 0.001f)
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
					// 保持原本朝向，再叠加光标俯仰。之前 -=lean 会把头反向掰到 -80°，看起来像歪了 90°。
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

		public override void OnEnterWorld()
		{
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
			CrouchAmount = 0f;
			PounceCharge = 0f;
			PounceCharging = false;
			_chargeArmed = false;
			ComboStep = 0;
			ComboTimer = 0;
			MessageCooldown = 0;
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
