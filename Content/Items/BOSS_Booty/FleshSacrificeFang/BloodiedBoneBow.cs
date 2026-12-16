using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.DataStructures;
using Terraria.Audio;
using Terraria.GameInput;
using Terraria.Localization;
using Microsoft.Xna.Framework;
using Luxcinder.Content.Players;
using Luxcinder.Content.Projectiles.FleshSacrificeFang;

namespace Luxcinder.Content.Items.BOSS_Booty.FleshSacrificeFang
{
	/// <summary>
	/// 血染骨弓
	/// 左键：连发红色触手，0.4 秒一轮、固定 3 条，整轮只耗 1 根箭（1/3 概率不耗）。
	/// 右键：血箭（8 生命 + 30 秒冷却），命中 200% 面板，撞墙长血荆棘。
	/// </summary>
	public class BloodiedBoneBow : ModItem
	{
		/// <summary>左键一轮间隔（4 帧；原 24 帧 → 8 帧，再在当前基础上翻倍，合计 6 倍攻速）。</summary>
		private const int TendrilInterval = 16;

		/// <summary>一轮的触手条数（整轮只耗 1 支箭）。</summary>
		private const int TendrilPerVolley = 3;

		/// <summary>触手飞行速度（原版巫毒娃娃是 9）。</summary>
		private const float TendrilSpeed = 9f;

		/// <summary>触手出生点沿瞄准方向前移的距离（根部从伸出的手出来，不从身体里）。</summary>
		private const float TendrilMuzzleOffset = 24f;

		/// <summary>每条触手每次命中造成含弹药伤害的 25%；穿透可产生额外命中。</summary>
		private const float TendrilDamageScale = 0.75f;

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

		// 右键不再走原版 alt-use：原版 ItemCheck_ManageRightClickFeatures 要求 !controlUseItem
		// （没按住左键）才会拉起 altFunctionUse，按住左键连发时右键永远插不进去。
		// 现在由 BloodiedBoneBowPlayer 监听右键按下直接调 FireAltShot，也不占 itemAnimation。

		public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position, Vector2 velocity, int type, int damage, float knockback)
		{
			// ===== 左键：触手 =====
			// 2026-12-12 DxP：整轮只消耗 1 支箭（原版 PickAmmo 已经扣过），额外触手不再补扣弹药。
			Vector2 aim = velocity.SafeNormalize(Vector2.UnitX);
			float speed = TendrilSpeed;
			Vector2 muzzle = position + aim * TendrilMuzzleOffset;

			for (int i = 0; i < TendrilPerVolley; i++)
			{
				Vector2 shotVelocity = aim * speed;
				float bendX = 0f;
				float bendY = 0f;

				if (i < TendrilPerVolley - 1)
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
		/// 右键：血箭（2026-12-12 改成手动触发）。
		/// 不经过原版 alt-use，所以不占 itemAnimation / itemTime —— 按住左键放触手时也能随时穿插，
		/// 右键本身也不会给左键塞冷却。弹药照旧抽一根、伤害含弹药。
		/// </summary>
		public void FireAltShot(Player player)
		{
			var modPlayer = player.GetModPlayer<BloodiedBoneBowPlayer>();

			if (player.statLife <= HealthCost)
			{
				CombatText.NewText(player.getRect(), Color.Red, Language.GetTextValue("Mods.Luxcinder.Items.BloodiedBoneBow.NotEnoughHealth"));
				return;
			}

			if (modPlayer.chargeCooldown > 0)
			{
				float secondsLeft = modPlayer.chargeCooldown / 60f;
				CombatText.NewText(player.getRect(), Color.Gray, Language.GetTextValue("Mods.Luxcinder.Items.BloodiedBoneBow.OnCooldown", secondsLeft.ToString("F1")));
				return;
			}

			// 抽一根箭；没箭就静默不射，不扣血也不进冷却
			// （右键这一发固定消耗弹药，不享受左键的 1/3 白嫖）
			modPlayer.forceConsumeAmmo = true;
			bool pickedAmmo = player.PickAmmo(Item, out _, out float speed, out int damage, out float knockback, out _);
			modPlayer.forceConsumeAmmo = false;
			if (!pickedAmmo)
				return;

			Vector2 fallback = new(player.direction == 0 ? 1f : player.direction, 0f);
			Vector2 aim = (Main.MouseWorld - player.MountedCenter).SafeNormalize(fallback);
			Vector2 position = player.MountedCenter + aim * 12f;
			Vector2 velocity = aim * speed;

			// 生命代价（照搬梦魇弓）
			player.statLife -= HealthCost;
			player.lifeRegenTime = 0;
			CombatText.NewText(player.getRect(), Color.Crimson, Language.GetTextValue("Mods.Luxcinder.Items.BloodiedBoneBow.HealthCost", HealthCost));

			for (int i = 0; i < 10; i++)
			{
				Dust dust = Dust.NewDustDirect(player.position, player.width, player.height, BloodDust.Type, Main.rand.NextFloat(-2f, 2f), Main.rand.NextFloat(-2f, 2f), 100, default, 1.2f);
				dust.noGravity = true;
			}

			// 右键总伤害 +400%（×5）：直伤 2× → 10×，血荆棘 1× → 5×。
			// ai[0] 留给血荆棘当面板伤害。
			Projectile.NewProjectile(player.GetSource_ItemUse(Item), position, velocity * 1.5f,
				ModContent.ProjectileType<BloodiedArrow>(), (int)(damage * 10f), knockback * 1.2f,
				player.whoAmI, damage * 5);

			modPlayer.chargeCooldown = ChargeCooldown;
			player.GetModPlayer<BowAltShotPosePlayer>().BeginBowPose();
			SoundEngine.PlaySound(SoundID.Item72 with { Pitch = -0.2f }, player.Center);

			for (int i = 0; i < 15; i++)
			{
				Dust dust = Dust.NewDustDirect(position, 8, 8, BloodDust.Type, velocity.X * 0.5f + Main.rand.NextFloat(-1f, 1f), velocity.Y * 0.5f + Main.rand.NextFloat(-1f, 1f), 100, default, 1.5f);
				dust.noGravity = true;
			}
		}

		/// <summary>
		/// 左键整轮只扣 1 支箭，并且有 1/3 概率直接不消耗（2026-12-12 DxP）。
		/// 右键血箭照旧消耗。
		/// </summary>
		public override bool CanConsumeAmmo(Item ammo, Player player)
		{
			if (player.altFunctionUse == 2 || player.GetModPlayer<BloodiedBoneBowPlayer>().forceConsumeAmmo)
				return true;

			return Main.rand.Next(3) != 0; // 2/3 消耗，1/3 白嫖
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

		/// <summary>右键手动抽箭时置位：这一发强制消耗弹药，不吃左键的 1/3 白嫖。</summary>
		public bool forceConsumeAmmo;

		private bool _wasRightDown;

		public override void PostUpdateEquips()
		{
			if (chargeCooldown > 0)
				chargeCooldown--;
		}

		/// <summary>
		/// 右键血箭：手动监听按下边沿，不经过原版 alt-use（原版要求没按住左键），
		/// 所以左键放触手时可以随时穿插，右键也不占左键的 itemAnimation。
		/// </summary>
		public override void ProcessTriggers(TriggersSet triggersSet)
		{
			if (Player.whoAmI != Main.myPlayer || Main.gameMenu || Player.dead || Player.CCed
				|| Player.mouseInterface || Main.blockInput)
			{
				_wasRightDown = false;
				return;
			}

			if (Player.HeldItem.ModItem is not BloodiedBoneBow bow)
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
			bow.FireAltShot(Player);
		}
	}
}
