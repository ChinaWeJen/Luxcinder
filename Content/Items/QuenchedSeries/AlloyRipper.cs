using System;
using Luxcinder.Content.Players;
using Luxcinder.Content.Projectiles.QuenchedSeries;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.QuenchedSeries
{
	/// <summary>
	/// 合金撕裂者专属增益（2026-12-14 保留原设定）：防御低于 35 时最大生命 +100。
	/// </summary>
	public class Alloy_Ripper_Buff : ModBuff
	{
		public override void SetStaticDefaults()
		{
			Main.buffNoSave[Type] = true;
			Main.buffNoTimeDisplay[Type] = true;
		}

		public override void Update(Player player, ref int buffIndex)
		{
			player.statLifeMax2 += 100;
		}
	}

	/// <summary>
	/// 合金撕裂者（2026-12-14 重做）：重剑，攻速慢，蓄势—重劈—停顿—收势的自定义大弧度劈砍 + 单条宽月牙合金拖尾。
	/// 挥砍由 <see cref="AlloyRipperSwing"/> 绘制与判定。
	/// </summary>
	public class AlloyRipper : ModItem
	{
		public override void SetDefaults()
		{
			Item.width = 50;
			Item.height = 78;

			Item.damage = 58;
			Item.DamageType = DamageClass.Melee;
			// 重剑：慢但一击很重；实际挥舞时长由挥砍弹幕按 itemAnimationMax 走
			Item.useTime = 48;
			Item.useAnimation = 48;
			Item.useStyle = ItemUseStyleID.Shoot;
			Item.knockBack = 9f;
			Item.crit = 12;
			Item.value = Item.buyPrice(0, 0, 40, 0);
			Item.rare = ItemRarityID.Orange;

			// 音效由挥砍弹幕在起刀帧播放，避免双响
			Item.UseSound = null;
			Item.autoReuse = true;
			Item.useTurn = false;

			// 剑由 AlloyRipperSwing 绘制
			Item.noMelee = true;
			Item.noUseGraphic = true;
			Item.shoot = ModContent.ProjectileType<AlloyRipperSwing>();
			Item.shootSpeed = 1f;
		}

		public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
			Vector2 velocity, int type, int damage, float knockback)
		{
			if (Main.myPlayer != player.whoAmI)
				return false;

			// 同一时间只允许一段挥砍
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
			// 三连击：第 3 下是原地跳回旋斩（伪 3D），由 AlloyRipperSwing 走专用动作
			bool spinSwing = player.GetModPlayer<AlloyRipperPlayer>().RegisterSwing();
			Projectile.NewProjectile(source, player.MountedCenter, Vector2.Zero, type, damage, knockback,
				player.whoAmI, baseRotation, direction * duration, spinSwing ? 1f : 0f);

			return false;
		}

		public override void HoldItem(Player player)
		{
			if (player.statDefense < 35)
				player.AddBuff(ModContent.BuffType<Alloy_Ripper_Buff>(), 2);
		}

		public override void UpdateEquip(Player player)
		{
			if (player.statDefense < 35)
			{
				player.AddBuff(ModContent.BuffType<Alloy_Ripper_Buff>(), 2);
			}
			else
			{
				int buffIndex = player.FindBuffIndex(ModContent.BuffType<Alloy_Ripper_Buff>());
				if (buffIndex != -1)
					player.DelBuff(buffIndex);
			}
		}

		public override void UpdateInventory(Player player)
		{
			if (player.HeldItem.type != Item.type)
			{
				int buffIndex = player.FindBuffIndex(ModContent.BuffType<Alloy_Ripper_Buff>());
				if (buffIndex != -1)
					player.DelBuff(buffIndex);
			}
		}

		public override void AddRecipes()
		{
			CreateRecipe()
				.AddIngredient(ItemID.HellstoneBar, 18) // 狱岩锭×18
				.AddIngredient(ItemID.SoulofMight, 8)   // 力量之魂×8
				.AddTile(TileID.MythrilAnvil)
				.Register();
		}

		public override bool MeleePrefix() => true;
	}
}
