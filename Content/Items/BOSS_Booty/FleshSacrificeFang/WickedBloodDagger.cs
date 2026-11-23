using System.Collections.Generic;
using Luxcinder.Content.Players;
using Luxcinder.Content.Projectiles.FleshSacrificeFang;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.BOSS_Booty.FleshSacrificeFang
{
	/// <summary>
	/// 左键横砍→突刺二段；右键癫狂准备（6 秒禁用左键）→ 再右键抛物线猛扑，
	/// 猛扑中左键 5 格突击（必暴击 + 流血）；命中回血/减冷却，失败晕眩扣血。
	/// </summary>
	public class WickedBloodDagger : ModItem
	{
		public override void SetDefaults()
		{
			Item.ResearchUnlockCount = 1;

			Item.damage = 30;
			Item.DamageType = DamageClass.Melee;
			Item.width = 30;
			Item.height = 22;
			Item.scale = 0.55f;

			Item.useTime = 16;
			Item.useAnimation = 16;
			Item.useStyle = ItemUseStyleID.Shoot;
			Item.knockBack = 4f;
			Item.crit = 4;

			Item.value = Item.sellPrice(0, 0, 55, 0);
			Item.rare = ItemRarityID.Orange;
			Item.UseSound = null; // 音效由弹幕在出手帧播放，避免双响
			Item.autoReuse = true;
			Item.useTurn = false;

			Item.noMelee = true;
			Item.noUseGraphic = true; // 由 WickedBloodDaggerDrawLayer / 弹幕 / 嘴咬层绘制

			Item.shoot = ModContent.ProjectileType<WickedDaggerSwing>();
			Item.shootSpeed = 1f;
		}

		public override bool AltFunctionUse(Player player) => true;

		/// <summary>
		/// 右键起手必须踏在实地：跳到空中 / 翅膀悬停 / 骑乘时一律不许起势（2026-11-22 DxP）。
		/// </summary>
		private static bool IsStandingOnGround(Player player)
		{
			if (player.velocity.Y != 0f || player.mount.Active)
				return false;

			Point feet = player.Bottom.ToTileCoordinates();
			for (int x = feet.X - 1; x <= feet.X + 1; x++)
			{
				Tile tile = Framing.GetTileSafely(x, feet.Y);
				if (!tile.HasTile)
					continue;
				if (Main.tileSolid[tile.TileType] || TileID.Sets.Platforms[tile.TileType])
					return true;
			}

			return false;
		}

		public override bool CanUseItem(Player player)
		{
			var bp = player.GetModPlayer<WickedBloodDaggerPlayer>();

			if (player.altFunctionUse == 2)
			{
				// 准备态：蓄力/起跳都在 WickedBloodDaggerPlayer.UpdateCharge 里处理
				if (bp.Phase is WickedBloodDaggerPlayer.MadnessPhase.Ready
					or WickedBloodDaggerPlayer.MadnessPhase.Pouncing
					or WickedBloodDaggerPlayer.MadnessPhase.Stunned)
					return false;

				if (bp.Cooldown > 0)
				{
					if (player.whoAmI == Main.myPlayer && bp.MessageCooldown <= 0)
					{
						bp.MessageCooldown = 30;
						CombatText.NewText(player.getRect(), Color.OrangeRed,
							Language.GetTextValue("Mods.Luxcinder.Items.WickedBloodDagger.Cooldown",
								(bp.Cooldown / 60f).ToString("F1")));
					}
					return false;
				}

				// 空中 / 翅膀悬停 / 骑乘：不许起势
				if (!IsStandingOnGround(player))
					return false;

				if (bp.StartReady() && player.whoAmI == Main.myPlayer)
				{
					CombatText.NewText(player.getRect(), new Color(240, 90, 90),
						Language.GetTextValue("Mods.Luxcinder.Items.WickedBloodDagger.Ready"));
				}

				return false;
			}

			// 左键
			if (bp.Phase == WickedBloodDaggerPlayer.MadnessPhase.Pouncing)
			{
				bp.TryPounceStrike();
				return false;
			}

			// 准备态禁用左键；晕眩时也不让出刀
			if (bp.Phase is WickedBloodDaggerPlayer.MadnessPhase.Ready
				or WickedBloodDaggerPlayer.MadnessPhase.Stunned)
				return false;

			return base.CanUseItem(player);
		}

		public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
			Vector2 velocity, int type, int damage, float knockback)
		{
			if (player.altFunctionUse == 2)
				return false;

			var bp = player.GetModPlayer<WickedBloodDaggerPlayer>();
			if (bp.Phase != WickedBloodDaggerPlayer.MadnessPhase.Idle)
				return false;

			Vector2 aim = (Main.MouseWorld - player.MountedCenter)
				.SafeNormalize(new Vector2(player.direction == 0 ? 1f : player.direction, 0f));

			if (bp.ComboStep == 1)
			{
				// 第二段：突刺（必暴击 + 流血）
				bp.ComboStep = 0;
				bp.ComboTimer = 0;
				Projectile.NewProjectile(source, player.MountedCenter, aim * 10f,
					ModContent.ProjectileType<WickedDaggerThrust>(), damage, knockback, player.whoAmI);
			}
			else
			{
				// 第一段：反手伪 3D 横砍
				bp.ComboStep = 1;
				bp.ComboTimer = WickedBloodDaggerPlayer.ComboWindow;

				float baseRot = aim.ToRotation();
				float dir = aim.X >= 0f ? 1f : -1f;
				player.ChangeDir(dir > 0f ? 1 : -1);
				int duration = Math.Max(1, player.itemAnimationMax);

				Projectile.NewProjectile(source, player.MountedCenter, Vector2.Zero,
					ModContent.ProjectileType<WickedDaggerSwing>(), damage, knockback,
					player.whoAmI, baseRot, dir * duration);
			}

			return false;
		}

		public override void ModifyTooltips(List<TooltipLine> tooltips)
		{
			Player player = Main.LocalPlayer;
			if (player.HeldItem.ModItem != this)
				return;

			var bp = player.GetModPlayer<WickedBloodDaggerPlayer>();
			string key = bp.Phase switch
			{
				WickedBloodDaggerPlayer.MadnessPhase.Ready => "Ready",
				WickedBloodDaggerPlayer.MadnessPhase.Pouncing => "Pouncing",
				WickedBloodDaggerPlayer.MadnessPhase.Stunned => "Failed",
				_ when bp.Cooldown > 0 => "Cooldown",
				_ => null,
			};

			if (key is null)
				return;

			string text = key == "Cooldown"
				? Language.GetTextValue("Mods.Luxcinder.Items.WickedBloodDagger.Cooldown",
					(bp.Cooldown / 60f).ToString("F1"))
				: Language.GetTextValue($"Mods.Luxcinder.Items.WickedBloodDagger.{key}");

			tooltips.Add(new TooltipLine(Mod, "WickedDaggerState", text)
			{
				OverrideColor = new Color(240, 110, 110)
			});
		}

		public override bool MeleePrefix() => true;
	}
}
