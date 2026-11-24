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
	/// 腐牙匕首（战士-匕首，材料）：长按左键藏势蓄力，松手突刺；蓄满 5 层处决闪现到目标身后。
	/// 攻速加成不提升挥速，按 1% 攻速 = 1.5% 暴击伤害折算。
	/// </summary>
	public class RotfangDagger : ModItem
	{
		public override void SetStaticDefaults()
		{
			ItemID.Sets.IsAMaterial[Type] = true;
		}

		public override void SetDefaults()
		{
			Item.ResearchUnlockCount = 1;

			Item.damage = 24;
			Item.DamageType = DamageClass.Melee;
			Item.width = 24;
			Item.height = 28;
			Item.scale = 1f;

			Item.useTime = 15;
			Item.useAnimation = 15;
			Item.useStyle = ItemUseStyleID.Shoot;
			Item.knockBack = 0f;
			Item.crit = 4;

			Item.value = Item.sellPrice(0, 0, 60, 0);
			Item.rare = ItemRarityID.Orange;
			Item.UseSound = null; // 音效由状态机 / 弹幕在出手帧播放
			Item.autoReuse = false;
			Item.useTurn = false;

			Item.noMelee = true;
			Item.noUseGraphic = true; // 由 RotfangDaggerHold / 突刺弹幕绘制

			// 攻速不缩短使用间隔（全部转成暴击伤害，见 RotfangDaggerPlayer.ModifyHitNPCWithProj）
			Item.attackSpeedOnlyAffectsWeaponAnimation = true;

			Item.shoot = ModContent.ProjectileType<RotfangDaggerHold>();
			Item.shootSpeed = 1f;
		}

		public override bool CanUseItem(Player player)
		{
			// 藏势期间不允许再次点击，避免打断蓄力
			if (player.GetModPlayer<RotfangDaggerPlayer>().Concealed)
				return false;

			return base.CanUseItem(player);
		}

		public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
			Vector2 velocity, int type, int damage, float knockback)
		{
			var bp = player.GetModPlayer<RotfangDaggerPlayer>();
			if (bp.Concealed)
				return false;

			bp.StartConceal();

			// 藏势期间由这个"手持弹幕"负责刀身 / 蓄力光效
			Projectile.NewProjectile(source, player.MountedCenter, Vector2.Zero,
				ModContent.ProjectileType<RotfangDaggerHold>(), 0, 0f, player.whoAmI);

			return false;
		}

		public override void ModifyTooltips(List<TooltipLine> tooltips)
		{
			Player player = Main.LocalPlayer;
			if (player.HeldItem.ModItem != this)
				return;

			var bp = player.GetModPlayer<RotfangDaggerPlayer>();
			if (!bp.Concealed)
				return;

			tooltips.Add(new TooltipLine(Mod, "RotfangCharge",
				Language.GetTextValue("Mods.Luxcinder.Items.RotfangDagger.Charge",
					bp.ChargeLayers, RotfangDaggerPlayer.MaxLayers))
			{
				OverrideColor = new Color(190, 140, 255)
			});
		}

		public override bool MeleePrefix() => true;
	}
}
