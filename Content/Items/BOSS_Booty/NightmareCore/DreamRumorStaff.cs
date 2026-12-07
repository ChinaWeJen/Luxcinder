using System;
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
		public const int MaxGraspsPerCast = 2;

		public override void SetDefaults()
		{
			Item.width = 25;
			Item.height = 29;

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
		/// 手持偏移。25×29 的贴图，相对原点 (12,14) 像素。
		/// </summary>
		public override Vector2? HoldoutOffset() => new Vector2(-10f, 12f);

		public override bool CanUseItem(Player player)
		{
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
			return false;
		}
	}
}
