using Luxcinder.Content.Items.BOSS_Booty.FleshSacrificeFang;
using Luxcinder.Content.Items.BOSS_Booty.NightmareCore;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Content.Players
{
	/// <summary>
	/// 血肉弓（BloodiedBoneBow）/ 恶言弓（MaliceWhisperBow）右键特殊射击的短暂持弓姿态。
	/// 这两把弓的右键走 ProcessTriggers → FireAltShot（刻意不占 itemAnimation，方便左键连射时穿插），
	/// 但原版只有 itemAnimation > 0 或 holdStyle != 0 才会画手持物，所以右键出手时弓会“消失”。
	/// 这里补十几帧举起前臂瞄准的姿态，由 <see cref="BowAltShotPoseLayer"/> 把弓画在手上。
	/// </summary>
	public sealed class BowAltShotPosePlayer : ModPlayer
	{
		public const int PoseFrames = 14;

		public int PoseTimer;

		public bool IsPoseBow(Item item)
			=> item.ModItem is BloodiedBoneBow or MaliceWhisperBow;

		public override void PostUpdate()
		{
			if (PoseTimer <= 0)
				return;

			PoseTimer--;

			if (!IsPoseBow(Player.HeldItem))
			{
				PoseTimer = 0;
				return;
			}

			Vector2 fallback = new(Player.direction == 0 ? 1f : Player.direction, 0f);
			Vector2 aim = Player.whoAmI == Main.myPlayer
				? (Main.MouseWorld - Player.MountedCenter).SafeNormalize(fallback)
				: fallback;
			float aimAngle = aim.ToRotation();
			float armRotation = aimAngle - MathHelper.PiOver2;
			float dir = Player.direction == 0 ? 1f : Player.direction;

			Player.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, armRotation);
			// 与原版 ItemCheck_Shoot 一致：itemRotation 乘上朝向，配合 drawInfo.itemEffect 的左右翻转
			Player.itemRotation = MathF.Atan2(aim.Y * dir, aim.X * dir);
			Player.itemLocation = Player.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, armRotation);
		}

		public void BeginBowPose()
		{
			PoseTimer = PoseFrames;

			if (Player.whoAmI != Main.myPlayer)
				return;

			Vector2 fallback = new(Player.direction == 0 ? 1f : Player.direction, 0f);
			Vector2 aim = (Main.MouseWorld - Player.MountedCenter).SafeNormalize(fallback);
			Player.ChangeDir(aim.X >= 0f ? 1 : -1);
		}
	}
}
