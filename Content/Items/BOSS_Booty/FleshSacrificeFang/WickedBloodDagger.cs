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
	/// 左键：投掷血匕，命中敌人后钉在它身上（每个敌人最多 5 把，带裂伤）；
	/// 右键：蓄力猛扑，撞到敌人自动结算突刺；命中身上钉满 5 把血匕的敌人触发处决（8% 最大生命值 + X 形血色撕裂）。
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

			Item.useTime = 36;
			Item.useAnimation = 36;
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

			Item.shoot = ModContent.ProjectileType<WickedDaggerThrown>();
			Item.shootSpeed = 14f;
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

			// 准备态：左键直接取消，不惩罚（2026-12-12 DxP）
			if (bp.Phase == WickedBloodDaggerPlayer.MadnessPhase.Ready)
			{
				bp.CancelReady();
				return false;
			}

			// 晕眩（旧状态，保留兼容）也不让出刀
			if (bp.Phase == WickedBloodDaggerPlayer.MadnessPhase.Stunned)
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

			player.ChangeDir(aim.X >= 0f ? 1 : -1);

			// 2026-12-12 DxP：不在这里直接出刀，交给玩家端播 30 帧投掷动作，动作中段再扔出去
			bp.BeginThrow(aim);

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
