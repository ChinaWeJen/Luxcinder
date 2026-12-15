using Luxcinder.Content.Items.QuenchedSeries;
using Luxcinder.Content.Projectiles.QuenchedSeries;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameInput;
using Terraria.Localization;
using Terraria.ModLoader;

namespace Luxcinder.Content.Players
{
	/// <summary>
	/// 纵火者的抛弓动作与状态：
	/// 右键 → 过肩后拉 → 甩出（这一帧才真正生成回旋镖）→ 收手；松手后手上是空的，飞回来才恢复。
	/// </summary>
	public sealed class ArsonistPlayer : ModPlayer
	{
		/// <summary>整套抛弓动作帧数。</summary>
		public const int ThrowFrames = 26;

		/// <summary>倒计时到这一帧时出手（progress ≈ 0.69，正好在甩臂结束）。</summary>
		private const int ThrowReleaseFrame = 8;

		/// <summary>弓被掷出、还没回到手里。</summary>
		public bool BowInFlight;

		/// <summary>右键冷却剩余帧数。</summary>
		public int ThrowCooldown;

		/// <summary>刚抛出的几帧不检查 ownedProjectileCounts，避免生成当帧被误判回收。</summary>
		public int BowFlightGrace;

		/// <summary>正在播抛弓动作。</summary>
		public bool ThrowPending;

		public int ThrowTimer;
		public Vector2 ThrowAim = Vector2.UnitX;
		public float ThrowAngle = MathHelper.PiOver2;
		public float ThrowBowAngle = MathHelper.PiOver2;
		public float ThrowStartAngle = MathHelper.PiOver2;

		private bool _wasRightDown;

		public override void PostUpdateEquips()
		{
			if (ThrowCooldown > 0)
				ThrowCooldown--;

			if (BowFlightGrace > 0)
			{
				BowFlightGrace--;
				return;
			}

			// 回旋镖被击杀/超时后自动恢复手持，不依赖额外网络消息
			if (BowInFlight && Player.ownedProjectileCounts[ModContent.ProjectileType<ArsonistBoomerang>()] <= 0)
				BowInFlight = false;
		}

		public override void PostUpdate() => UpdateThrowAnimation();

		public override void ProcessTriggers(TriggersSet triggersSet)
		{
			if (Player.whoAmI != Main.myPlayer || Main.gameMenu || Player.dead || Player.CCed
				|| Player.mouseInterface || Main.blockInput)
			{
				_wasRightDown = false;
				return;
			}

			if (Player.HeldItem.ModItem is not Arsonist)
			{
				_wasRightDown = false;
				return;
			}

			if (!Player.controlUseTile)
			{
				_wasRightDown = false;
				return;
			}

			if (_wasRightDown)
				return;

			_wasRightDown = true;
			BeginThrow();
		}

		/// <summary>右键起手：先查冷却和弹药，再进入抛弓动作（真正生成弹幕在 <see cref="ThrowReleaseFrame"/>）。</summary>
		public void BeginThrow()
		{
			if (ThrowPending || BowInFlight)
				return;

			if (ThrowCooldown > 0)
				return;

			if (!Player.HasAmmo(Player.HeldItem))
			{
				CombatText.NewText(Player.getRect(), new Color(255, 190, 90),
					Language.GetTextValue("Mods.Luxcinder.Items.Arsonist.NoAmmo"));
				return;
			}

			Vector2 fallback = new(Player.direction == 0 ? 1f : Player.direction, 0f);
			ThrowAim = (Main.MouseWorld - Player.MountedCenter).SafeNormalize(fallback);
			// 从当前手臂姿态起手；闲置时手臂没被 SET 成复合臂，就用垂手角兜底
			ThrowStartAngle = Player.compositeFrontArm.enabled
				? Player.compositeFrontArm.rotation + MathHelper.PiOver2
				: MathHelper.PiOver2;
			ThrowTimer = ThrowFrames;
			ThrowPending = true;
			Player.ChangeDir(ThrowAim.X >= 0f ? 1 : -1);
		}

		/// <summary>
		/// 抛弓动作：垂手 → 过肩后拉 → 甩出 → 收回。
		/// 出手帧调用 <see cref="Arsonist.ThrowBow"/>，之后手上由手绘层隐藏。
		/// </summary>
		private void UpdateThrowAnimation()
		{
			if (Player.HeldItem.ModItem is not Arsonist || Player.dead)
			{
				ThrowPending = false;
				return;
			}

			float armAngle = MathHelper.PiOver2; // 世界角：0=右，+90°=下

			if (ThrowPending)
			{
				ThrowTimer--;
				float progress = 1f - ThrowTimer / (float)ThrowFrames;

				// 出手前每帧重新读光标，走位时也能扔准
				if (Player.whoAmI == Main.myPlayer)
					ThrowAim = (Main.MouseWorld - Player.MountedCenter).SafeNormalize(ThrowAim);

				float aimAngle = ThrowAim.ToRotation();

				// 后拉点固定在背后上方，按左右朝向镜像
				float facing = Player.direction == 0 ? 1f : Player.direction;
				float windupAngle = MathHelper.ToRadians(facing > 0 ? 250f : 290f);

				if (progress < 0.50f)
				{
					float t = PolyOut2(progress / 0.50f);
					armAngle = LerpAngle(ThrowStartAngle, windupAngle, t);
				}
				else if (progress < 0.68f)
				{
					float t = PolyOut3((progress - 0.50f) / 0.18f);
					armAngle = LerpAngle(windupAngle, aimAngle, t);
				}
				else
				{
					float t = MathHelper.SmoothStep(0f, 1f, (progress - 0.68f) / 0.32f);
					armAngle = LerpAngle(aimAngle, ThrowStartAngle, t);
				}

				// 甩到位的那一帧真正出手
				if (ThrowTimer == ThrowReleaseFrame && Player.whoAmI == Main.myPlayer
					&& Player.HeldItem.ModItem is Arsonist arsonist)
				{
					arsonist.ThrowBow(Player);
				}

				if (ThrowTimer <= 0)
					ThrowPending = false;

				// 甩出去时让弓自身多转一点，像脱手翻出去，而不是粘在手臂上
				float bowSpin = progress > 0.5f ? (progress - 0.5f) * MathHelper.TwoPi : 0f;
				ThrowAngle = armAngle;
				ThrowBowAngle = armAngle + bowSpin;
				Player.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full,
					armAngle - MathHelper.PiOver2);
			}
		}

		private static float PolyOut2(float t) => 1f - (1f - t) * (1f - t);

		private static float PolyOut3(float t) => 1f - MathF.Pow(1f - t, 3f);

		private static float LerpAngle(float from, float to, float t)
			=> from + MathHelper.WrapAngle(to - from) * MathHelper.Clamp(t, 0f, 1f);

		public override void OnRespawn()
		{
			ResetThrowState();
		}

		public override void OnEnterWorld()
		{
			ResetThrowState();
		}

		private void ResetThrowState()
		{
			BowInFlight = false;
			ThrowCooldown = 0;
			BowFlightGrace = 0;
			ThrowPending = false;
			ThrowTimer = 0;
		}
	}
}
