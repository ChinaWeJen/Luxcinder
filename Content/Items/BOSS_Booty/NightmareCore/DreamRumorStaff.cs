using System;
using Luxcinder.Content.Players;
using Luxcinder.Content.Projectiles.NightmareCore;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.BOSS_Booty.NightmareCore
{
	/// <summary>
	/// 困梦谣言（法师法杖，2026-11-23）。
	/// <para>
	/// 使用一次 = <b>抽干全部法力</b>：每 <see cref="ManaPerRift"/> 点法力在身周撕开一条裂缝
	/// （上限 <see cref="MaxRifts"/> 条），每条裂缝飞 <see cref="DreamRumorRift.BoltsPerRift"/> 枚追踪梦呓，
	/// 并按概率拖出一只恍惚之握扑向敌人。
	/// </para>
	/// </summary>
	public class DreamRumorStaff : ModItem
	{
		public const int ManaPerRift = 25;
		public const int MaxRifts = 8;
		public const float RiftRadius = 54f;
		public const float GraspChancePerRift = 0.05f;
		/// <summary>一次施法最多拖出几只恍惚之握（超过一只同时扑上去会看成重影）。</summary>
		public const int MaxGraspsPerCast = 1;

		public override void SetDefaults()
		{
			Item.width = 25;
			Item.height = 29;
			Item.scale = 1.5f;
			Item.damage = 42;
			Item.DamageType = DamageClass.Magic;
			Item.useTime = 35;
			Item.useAnimation = 35;
			Item.useStyle = ItemUseStyleID.Shoot;
			Item.shootSpeed = 11f;
			Item.knockBack = 2f;
			Item.crit = 4;
			Item.mana = 0; // 法力由 Shoot 里一次性抽干，不走单次消耗

			Item.value = Item.sellPrice(0, 6, 0, 0);
			Item.rare = ItemRarityID.Pink;
			Item.autoReuse = true;
			Item.noMelee = true;
			Item.UseSound = SoundID.Item43;

			// 让它按「法杖」握在手里（否则 Shoot 风格会当成枪械/横握）
			Item.staff[Item.type] = true;

			Item.shoot = ModContent.ProjectileType<DreamRumorRift>();
		}

		/// <summary>
		/// 法杖握点（25×29 贴图）。
		/// <para>
		/// 注意：法杖（<c>Item.staff[]</c> + useStyle 5）**不吃 <c>HoldoutOffset</c>**——那个只对
		/// 非法杖的 useStyle 5 生效，所以之前调它不会有任何变化。法杖用的是 <c>HoldoutOrigin</c>：
		/// 实际旋转原点 = 贴图底角，这里给的是**相对底角的偏移**（X 向右、Y 向上为正，
		/// tML 会按朝向/重力自动镜像）。贴图左下角是 (0,29)，握把在 (4,25) 附近 ⇒ (4,4)。
		/// 放大后手和杖之间还露缝就微调这两个数（往右移加 X、往上移加 Y）。
		/// </para>
		/// </summary>
		public override Vector2? HoldoutOrigin() => new Vector2(4f, 4f);

		public override bool CanUseItem(Player player)
		{
			// 2026-12-12 DxP：改成 5 秒放一次
			if (player.GetModPlayer<DreamRumorStaffPlayer>().Cooldown > 0)
				return false;

			// 至少够开一条裂缝才挥得动
			return player.statMana >= ManaPerRift && base.CanUseItem(player);
		}

		public override void AddRecipes()
		{
			CreateRecipe()
				.AddIngredient(ModContent.ItemType<DecayedFragments>(), 9)
				.AddIngredient(ModContent.ItemType<NightmareEssence>(), 3)
				.AddIngredient(ItemID.SoulofNight, 10)
				.AddTile(TileID.Bookcases)
				.Register();
		}

		public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
			Vector2 velocity, int type, int damage, float knockback)
		{
			int rifts = Math.Min(MaxRifts, player.statMana / ManaPerRift);
			if (rifts <= 0)
				return false;

			player.statMana = 0;
			player.manaRegenDelay = 75;
			player.manaRegenCount = 0;

			float startAngle = Main.rand.NextFloat(MathHelper.TwoPi);
			int graspSpawned = 0;

			for (int i = 0; i < rifts; i++)
			{
				float angle = startAngle + MathHelper.TwoPi * i / rifts;
				Vector2 riftPos = player.Center + angle.ToRotationVector2() * RiftRadius;

				bool grasp = false;
				if (graspSpawned < MaxGraspsPerCast && Main.rand.NextFloat() < GraspChancePerRift)
				{
					grasp = true;
					graspSpawned++;
				}

				Projectile.NewProjectile(source, riftPos, Vector2.Zero, type, damage, knockback,
					player.whoAmI, angle, grasp ? 1f : 0f);
			}

			SoundEngine.PlaySound(SoundID.Item103 with { Volume = 0.55f, Pitch = -0.25f }, player.Center);

			// 起冷却（走完会叮一声）
			player.GetModPlayer<DreamRumorStaffPlayer>().Cooldown = DreamRumorStaffPlayer.CooldownFrames;

			return false;
		}
	}
}
