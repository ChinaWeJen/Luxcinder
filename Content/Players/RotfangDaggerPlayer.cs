using System;
using Luxcinder.Phantom;
using Luxcinder.Content.Items.BOSS_Booty.FleshSacrificeFang;
using Luxcinder.Content.Projectiles.FleshSacrificeFang;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.Graphics.CameraModifiers;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Players
{
	/// <summary>
	/// 腐牙匕首的状态机（2026-11-23）：
	/// <list type="bullet">
	/// <item>长按左键进入「藏势」：移速 -10%，每层蓄力护甲 -4、伤害 +50%，最多 5 层（每层 0.3 秒）；</item>
	/// <item>未满层松手：朝光标方向快速突刺，突刺距离随层数从 2 格拉到 3.5 格；</item>
	/// <item>蓄满 5 层松手：处决——闪现到目标身后，必定暴击并施加碎甲 / 深度创伤；</item>
	/// <item>攻速加成不提升挥速，而是按 1% 攻速 = 1.5% 暴击伤害折算（见 <see cref="ModifyHitNPCWithProj"/>）。</item>
	/// </list>
	/// </summary>
	public sealed class RotfangDaggerPlayer : ModPlayer
	{
		public const int MaxLayers = 5;
		public const int FramesPerLayer = 18;          // 0.3 秒一层，满层 1.5 秒
		public const int DefenseLossPerLayer = 4;      // 满层 -20 护甲
		public const float MoveSpeedMultiplier = 0.90f;

		public const float MinThrustReach = 2f * 16f;  // 攻击距离两格
		public const float MaxThrustReach = 3.5f * 16f;
		public const float ExecuteRangePixels = 28f * 16f;
		public const int ExecuteInvulnFrames = 18;
		/// <summary>处决命中后沿闪现方向给玩家的惯性速度（地面摩擦会自然衰减成一段滑步）。</summary>
		public const float ExecuteInertiaSpeed = 10f;

		public const int ArmorCrushDuration = 480;     // 8 秒
		public const int DeepWoundDuration = 360;      // 6 秒

		/// <summary>处决时是否顺带把屏幕劈开（回滚开关：改 false 只保留刀路撕裂；2026-12-16 DxP 关闭腐牙碎屏，碎屏系统保留）。</summary>
		internal const bool ExecuteScreenShatter = false;

		public bool Concealed { get; private set; }
		public int ChargeLayers { get; private set; }
		public int ChargeTimer { get; private set; }

		public bool HoldingDagger => Player.HeldItem.ModItem is RotfangDagger;

		public override void PostUpdateEquips()
		{
			if (!Concealed)
				return;

			Player.moveSpeed *= MoveSpeedMultiplier;
			Player.statDefense -= DefenseLossPerLayer * ChargeLayers;
		}

		public override void PostUpdate()
		{
			if (!Concealed || Player.whoAmI != Main.myPlayer)
				return;

			if (Player.dead || Player.CCed || !HoldingDagger)
			{
				CancelConceal();
				return;
			}

			if (Player.mouseInterface || Main.blockInput)
				return; // 鼠标在 UI 上 / 过场演出：暂停蓄力，既不叠层也不放出去

			if (Main.mouseLeft)
			{
				if (ChargeLayers >= MaxLayers)
					return;

				ChargeTimer++;
				if (ChargeTimer < FramesPerLayer)
					return;

				ChargeTimer = 0;
				ChargeLayers++;
				SoundEngine.PlaySound(SoundID.Item71 with
				{
					Volume = 0.35f,
					Pitch = 0.05f + ChargeLayers * 0.06f
				}, Player.Center);
				SpawnChargeBurst();
			}
			else
			{
				Release();
			}
		}

		public void StartConceal()
		{
			Concealed = true;
			ChargeLayers = 0;
			ChargeTimer = 0;
			SoundEngine.PlaySound(SoundID.Item1 with { Volume = 0.4f, Pitch = -0.15f }, Player.Center);
		}

		private void CancelConceal()
		{
			Concealed = false;
			ChargeLayers = 0;
			ChargeTimer = 0;
		}

		private void Release()
		{
			int layers = ChargeLayers;
			Concealed = false;
			ChargeLayers = 0;
			ChargeTimer = 0;

			if (Player.dead || Player.CCed || Player.HeldItem.IsAir || !HoldingDagger)
				return;

			Vector2 fallback = new(Player.direction == 0 ? 1f : Player.direction, 0f);
			Vector2 aim = (Main.MouseWorld - Player.MountedCenter).SafeNormalize(fallback);

			if (layers >= MaxLayers && TryExecute(aim, layers))
				return;

			SpawnThrust(aim, layers);
		}

		private void SpawnThrust(Vector2 aim, int layers)
		{
			int damage = Math.Max(1,
				(int)(Player.GetWeaponDamage(Player.HeldItem) * (1f + 0.5f * layers)));
			float reach = MathHelper.Lerp(MinThrustReach, MaxThrustReach,
				MathHelper.Clamp(layers / (float)(MaxLayers - 1), 0f, 1f));

			Projectile.NewProjectile(Player.GetSource_ItemUse(Player.HeldItem),
				Player.MountedCenter, aim,
				ModContent.ProjectileType<RotfangDaggerThrust>(), damage, 0f, Player.whoAmI, reach);
		}

		/// <summary>蓄满后的处决：闪到目标身后并打一发必定暴击的斩击。没有目标就退化成满层突刺。</summary>
		private bool TryExecute(Vector2 aim, int layers)
		{
			NPC target = FindExecuteTarget();
			if (target is null)
				return false;

			int side = target.Center.X >= Player.Center.X ? 1 : -1; // 目标在右 → 从左侧接近 → 闪到右侧（身后）
			float offset = target.width * 0.5f + Player.width * 0.5f + 10f;
			Vector2 dest = new(target.Center.X + side * offset,
				target.Bottom.Y - Player.height * 0.5f);
			dest.X = MathHelper.Clamp(dest.X, 24f, Main.maxTilesX * 16f - 24f);

			Vector2 topLeft = dest - Player.Size * 0.5f;
			if (Collision.SolidCollision(topLeft, Player.width, Player.height))
			{
				dest.X = target.Center.X - side * offset;
				dest.X = MathHelper.Clamp(dest.X, 24f, Main.maxTilesX * 16f - 24f);
				topLeft = dest - Player.Size * 0.5f;
				if (Collision.SolidCollision(topLeft, Player.width, Player.height))
					return false;
			}

			Vector2 oldCenter = Player.Center;

			Player.position = topLeft;
			Player.velocity = Vector2.Zero;
			Player.fallStart = (int)(Player.position.Y / 16f);
			Player.ChangeDir(-side);
			Player.SetImmuneTimeForAllTypes(ExecuteInvulnFrames);

			int damage = Math.Max(1,
				(int)(Player.GetWeaponDamage(Player.HeldItem) * (1f + 0.5f * layers)));
			Projectile.NewProjectile(Player.GetSource_ItemUse(Player.HeldItem),
				target.Center, Vector2.Zero,
				ModContent.ProjectileType<RotfangExecutionSlash>(), damage, 0f,
				Player.whoAmI, target.whoAmI);

			// 瞬移路径中段撕开一道裂缝（起点→终点），而不是两端各炸一下
			var source = Player.GetSource_ItemUse(Player.HeldItem);
			float travelAngle = (dest - oldCenter).ToRotation();
			Vector2 mid = (oldCenter + dest) * 0.5f;
			float travelLength = Vector2.Distance(oldCenter, dest);
			Projectile.NewProjectile(source, mid, Vector2.Zero, ModContent.ProjectileType<RotfangBlinkFx>(),
				0, 0f, Player.whoAmI, travelAngle, travelLength);

			// 处决顺带把屏幕劈开：开裂点就是被处决的目标本身，碎片从它身上向外崩
			// 碎屏改到「处决击杀」时触发：见 RotfangExecutionSlash.OnHitNPC

			SpawnExecuteDust(oldCenter, 24, DustID.Shadowflame);
			SpawnExecuteDust(target.Center, 32, DustID.Blood);

			SoundEngine.PlaySound(SoundID.Item71 with { Volume = 0.9f, Pitch = -0.35f }, target.Center);
			SoundEngine.PlaySound(SoundID.Item14 with { Volume = 0.55f, Pitch = 0.2f }, target.Center);

			Main.instance.CameraModifiers.Add(new PunchCameraModifier(target.Center,
				Main.rand.NextVector2Unit(), 7f, 6f, 14, 1200f, "RotfangExecute"));

			return true;
		}

		/// <summary>处决命中后给玩家的惯性：沿闪现来路方向推一把，让玩家顺势滑出去。</summary>
		public void ApplyExecutionInertia(float directionX)
		{
			if (Player.dead || Player.CCed)
				return;

			float dir = MathF.Abs(directionX) > 0.01f
				? MathF.Sign(directionX)
				: (Player.direction == 0 ? 1f : Player.direction);
			Player.velocity.X = dir * ExecuteInertiaSpeed;
		}

		private NPC FindExecuteTarget()
		{
			NPC best = null;
			float bestDistance = ExecuteRangePixels * ExecuteRangePixels;

			for (int i = 0; i < Main.maxNPCs; i++)
			{
				NPC npc = Main.npc[i];
				if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.immortal || npc.life <= 0)
					continue;

				float distance = Vector2.DistanceSquared(npc.Center, Main.MouseWorld);
				if (distance > bestDistance)
					continue;

				bestDistance = distance;
				best = npc;
			}

			return best;
		}

		private void SpawnChargeBurst()
		{
			for (int i = 0; i < 8; i++)
			{
				Vector2 velocity = Main.rand.NextVector2Circular(2.4f, 2.4f);
				Dust dust = Dust.NewDustDirect(Player.Center, 1, 1, DustID.PurpleTorch,
					velocity.X, velocity.Y, 100, default, 1.1f);
				dust.noGravity = true;
			}
		}

		private static void SpawnExecuteDust(Vector2 center, int count, int dustType)
		{
			for (int i = 0; i < count; i++)
			{
				Vector2 velocity = Main.rand.NextVector2Circular(5.5f, 5.5f);
				Dust dust = Dust.NewDustDirect(center, 1, 1, dustType,
					velocity.X, velocity.Y, 100, default, 1.25f);
				dust.noGravity = true;
			}
		}

		/// <summary>1% 攻速 = 1.5% 暴击伤害：只在暴击时生效（HitModifiers.CritDamage 本身只乘在暴击上）。</summary>
		public override void ModifyHitNPCWithProj(Projectile proj, NPC target, ref NPC.HitModifiers modifiers)
		{
			int thrust = ModContent.ProjectileType<RotfangDaggerThrust>();
			int execute = ModContent.ProjectileType<RotfangExecutionSlash>();
			if (proj.type != thrust && proj.type != execute)
				return;

			float bonus = (Player.GetAttackSpeed(DamageClass.Melee) - 1f) * 1.5f;
			if (bonus > 0f)
				modifiers.CritDamage += bonus;
		}

		public override void OnEnterWorld()
		{
			CancelConceal();
		}

		public override void OnRespawn()
		{
			CancelConceal();
		}
	}
}
