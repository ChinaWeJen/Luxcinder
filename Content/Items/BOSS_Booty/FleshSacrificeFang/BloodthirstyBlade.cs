using System;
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
	/// 嗜血之刃（2026-11-21 重做，DxP）：
	/// 自定义两段伪 3D 来回横砍；命中积累狂暴值，≥50% 进入狂暴
	/// （挥砍更快、刀常驻手持、全身前倾、每刀甩血刃）。
	/// </summary>
	public class BloodthirstyBlade : ModItem
	{
		public override void SetDefaults()
		{
			Item.width = 58;
			Item.height = 72;

			Item.damage = 34;
			Item.DamageType = DamageClass.Melee;

			// 一次按键 = 两刀；实际时长由挥砍弹幕按 itemAnimationMax 跑
			Item.useTime = 34;
			Item.useAnimation = 34;
			Item.useStyle = ItemUseStyleID.Shoot;

			Item.knockBack = 6f;
			Item.crit = 4;
			Item.value = Item.sellPrice(0, 1, 0, 0);
			Item.rare = ItemRarityID.LightRed;

			// 音效在挥砍起手帧由弹幕播放，这里关掉避免双响
			Item.UseSound = null;
			Item.autoReuse = true;
			Item.useTurn = false;

			// 刀由 BloodthirstySwing 绘制
			Item.noMelee = true;
			Item.noUseGraphic = true;

			Item.shoot = ModContent.ProjectileType<BloodthirstySwing>();
			Item.shootSpeed = 1f;
		}

		public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
			Vector2 velocity, int type, int damage, float knockback)
		{
			if (Main.myPlayer != player.whoAmI)
				return false;

			// 同一时间只允许一段挥砍（防止高攻速叠出两把刀）
			for (int i = 0; i < Main.maxProjectiles; i++)
			{
				Projectile existing = Main.projectile[i];
				if (existing.active && existing.owner == player.whoAmI && existing.type == type)
					return false;
			}

			Vector2 aim = Main.MouseWorld - player.MountedCenter;
			if (aim.LengthSquared() < 0.001f)
				aim = new Vector2(player.direction == 0 ? 1f : player.direction, 0f);

			float baseRotation = aim.ToRotation();
			float direction = aim.X >= 0f ? 1f : -1f;
			player.ChangeDir(direction > 0f ? 1 : -1);

			int duration = Math.Max(1, player.itemAnimationMax);
			Projectile.NewProjectile(source, player.MountedCenter, Vector2.Zero, type, damage, knockback,
				player.whoAmI, baseRotation, direction * duration);

			return false;
		}

		public override void ModifyTooltips(List<TooltipLine> tooltips)
		{
			Player player = Main.LocalPlayer;
			if (player.HeldItem.ModItem != this)
				return;

			var bp = player.GetModPlayer<BloodthirstyBladePlayer>();
			string text = bp.Enraged
				? Language.GetTextValue("Mods.Luxcinder.Items.BloodthirstyBlade.RageActive")
				: Language.GetTextValue("Mods.Luxcinder.Items.BloodthirstyBlade.RageStatus", (int)bp.Rage);

			tooltips.Add(new TooltipLine(Mod, "BloodthirstyRage", text)
			{
				OverrideColor = bp.Enraged ? new Color(255, 90, 90) : new Color(205, 150, 150)
			});
		}

		public override bool MeleePrefix() => true;
	}
}
