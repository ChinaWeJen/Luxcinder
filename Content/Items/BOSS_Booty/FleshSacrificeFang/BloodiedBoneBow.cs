using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.DataStructures;
using Terraria.Audio;
using Terraria.Localization;
using Microsoft.Xna.Framework;
using Luxcinder.Content.Projectiles.FleshSacrificeFang;

namespace Luxcinder.Content.Items.BOSS_Booty.FleshSacrificeFang
{
	/// <summary>
	/// 血染骨弓
	/// 左键：连发红色触手，0.4 秒一轮、最多 3 条，每条耗 1 根箭。
	/// 右键：血箭（8 生命 + 30 秒冷却），命中 200% 面板，撞墙长血荆棘。
	/// </summary>
	public class BloodiedBoneBow : ModItem
	{
		/// <summary>左键一轮间隔（24 帧 = 0.4 秒）。</summary>
		private const int TendrilInterval = 24;

		/// <summary>一轮最多几条触手（每条耗 1 根箭）。</summary>
		private const int TendrilPerVolley = 3;

		/// <summary>触手飞行速度（原版巫毒娃娃是 9）。</summary>
		private const float TendrilSpeed = 9f;

		/// <summary>触手出生点沿瞄准方向前移的距离（根部从伸出的手出来，不从身体里）。</summary>
		private const float TendrilMuzzleOffset = 24f;

		/// <summary>每条触手每次命中造成含弹药伤害的 25%；穿透可产生额外命中。</summary>
		private const float TendrilDamageScale = 0.25f;

		/// <summary>右键生命代价（照搬梦魇弓）。</summary>
		private const int HealthCost = 8;

		/// <summary>右键冷却帧数（30 秒）。</summary>
		private const int ChargeCooldown = 1800;

		public override void SetDefaults()
		{
			Item.width = 30;
			Item.height = 50;
			Item.damage = 28;
			Item.crit = 5;
			Item.knockBack = 4.5f;

			Item.DamageType = DamageClass.Ranged;
			Item.useStyle = ItemUseStyleID.Shoot;
			Item.useTime = TendrilInterval;
			Item.useAnimation = TendrilInterval;
			Item.autoReuse = true;
			Item.channel = true;

			Item.useAmmo = AmmoID.Arrow;
			Item.shoot = ProjectileID.WoodenArrowFriendly;
			Item.shootSpeed = 12f;

			Item.rare = ItemRarityID.Orange;
			Item.value = Item.sellPrice(0, 0, 55, 0);
			Item.UseSound = SoundID.Item5;
			Item.noMelee = true;
			Item.useTurn = true;
		}

		public override bool AltFunctionUse(Player player) => true;

		public override bool CanUseItem(Player player)
		{
			if (player.altFunctionUse == 2)
			{
				
				var modPlayer = player.GetModPlayer<BloodiedBoneBowPlayer>();
				if (player.statLife <= HealthCost)
				{
					CombatText.NewText(player.getRect(), Color.Red, Language.GetTextValue("Mods.Luxcinder.Items.BloodiedBoneBow.NotEnoughHealth"));
					return false;
				}
				if (modPlayer.chargeCooldown > 0)
				{
					float secondsLeft = modPlayer.chargeCooldown / 60f;
					CombatText.NewText(player.getRect(), Color.Gray, Language.GetTextValue("Mods.Luxcinder.Items.BloodiedBoneBow.OnCooldown", secondsLeft.ToString("F1")));
					return false;
				}

				Item.useTime = 60;
				Item.useAnimation = 60;
				Item.autoReuse = false;
			}
			else
			{
				// 左键：恢复触手节奏
				Item.useTime = TendrilInterval;
				Item.useAnimation = TendrilInterval;
				Item.autoReuse = true;
			}

			return base.CanUseItem(player);
		}

		public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position, Vector2 velocity, int type, int damage, float knockback)
		{
			if (player.altFunctionUse == 2)
			{
				// ===== 右键：血箭 =====
				if (player.statLife <= HealthCost)
				{
					CombatText.NewText(player.getRect(), Color.Red, Language.GetTextValue("Mods.Luxcinder.Items.BloodiedBoneBow.NotEnoughHealth"));
					return false;
				}

				// 生命代价（照搬梦魇弓）
				player.statLife -= HealthCost;
				player.lifeRegenTime = 0;
				CombatText.NewText(player.getRect(), Color.Crimson, Language.GetTextValue("Mods.Luxcinder.Items.BloodiedBoneBow.HealthCost", HealthCost));

				for (int i = 0; i < 10; i++)
				{
					Dust dust = Dust.NewDustDirect(player.position, player.width, player.height, BloodDust.Type, Main.rand.NextFloat(-2f, 2f), Main.rand.NextFloat(-2f, 2f), 100, default, 1.2f);
					dust.noGravity = true;
				}

				// 箭速 x1.5、伤害 x2.0；ai[0] 留给血荆棘当「100% 面板」
				Projectile.NewProjectile(source, position, velocity * 1.5f, ModContent.ProjectileType<BloodiedArrow>(), (int)(damage * 2f), knockback * 1.2f, player.whoAmI, damage);

				player.GetModPlayer<BloodiedBoneBowPlayer>().chargeCooldown = ChargeCooldown;
				SoundEngine.PlaySound(SoundID.Item72 with { Pitch = -0.2f }, player.Center);

				for (int i = 0; i < 15; i++)
				{
					Dust dust = Dust.NewDustDirect(position, 8, 8, BloodDust.Type, velocity.X * 0.5f + Main.rand.NextFloat(-1f, 1f), velocity.Y * 0.5f + Main.rand.NextFloat(-1f, 1f), 100, default, 1.5f);
					dust.noGravity = true;
				}

				return false;
			}

			// ===== 左键：触手 =====
			// 原版一次 use 只扣 1 根箭，多放的触手在这里补扣；箭不够就少放。
			Vector2 aim = velocity.SafeNormalize(Vector2.UnitX);
			float speed = TendrilSpeed;
			Vector2 muzzle = position + aim * TendrilMuzzleOffset;

			int tendrilCount = 1;
			while (tendrilCount < TendrilPerVolley && TryConsumeOneAmmo(player, type))
			{
				tendrilCount++;
			}

			for (int i = 0; i < tendrilCount; i++)
			{
				Vector2 shotVelocity = aim * speed;
				float bendX = 0f;
				float bendY = 0f;

				if (i < tendrilCount - 1)
				{
					// 原版：方向向量 + 一个随机单位向量 再归一化（最大约 45 度偏折）
					Vector2 curl = Main.rand.NextVector2Circular(1f, 1f).SafeNormalize(Vector2.UnitX);
					shotVelocity = (aim * 4f + curl).SafeNormalize(aim) * speed;

					bendX = Main.rand.NextFloat(0.01f, 0.08f) * (Main.rand.NextBool() ? -1f : 1f);
					bendY = Main.rand.NextFloat(0.01f, 0.08f) * (Main.rand.NextBool() ? -1f : 1f);
				}

				Projectile.NewProjectile(source, muzzle, shotVelocity, ModContent.ProjectileType<BloodTendril>(), (int)(damage * TendrilDamageScale), knockback, player.whoAmI, bendX, bendY);
			}

			return false;
		}

		/// <summary>
		/// 补扣一根弹药（原版一次 use 只扣 1 根）。
		/// 返回 false = 没箭了；无尽箭袋/省弹效果不扣但算可用。
		/// </summary>
		private bool TryConsumeOneAmmo(Player player, int projToShoot)
		{
			// 选弹顺序同原版：弹药栏 54~57 优先
			Item ammo = player.ChooseAmmo(Item);
			if (ammo == null || ammo.stack <= 0)
				return false;

			if (ammo.consumable && !player.IsAmmoFreeThisShot(Item, ammo, projToShoot))
			{
				ItemLoader.OnConsumeAmmo(Item, ammo, player);

				ammo.stack--;
				if (ammo.stack <= 0)
				{
					ammo.active = false;
					ammo.TurnToAir();
				}
			}

			return true;
		}

		public override Vector2? HoldoutOffset()
		{
			return new Vector2(-2, 0);
		}
	}

	/// <summary>
	/// 血染骨弓的右键冷却（照搬 MaliceWhisperBowPlayer 的写法）。
	/// </summary>
	public class BloodiedBoneBowPlayer : ModPlayer
	{
		public int chargeCooldown;

		public override void PostUpdateEquips()
		{
			if (chargeCooldown > 0)
				chargeCooldown--;
		}
	}
}
