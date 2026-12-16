using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.Audio;
using Terraria.Localization;
using Microsoft.Xna.Framework;
using Luxcinder.Common.GlobalInstance.Items;
using Luxcinder.Content.Buffs;
using Luxcinder.Content.Players;
using Luxcinder.Content.Projectiles.QuenchedSeries;

namespace Luxcinder.Content.Items.QuenchedSeries
{
	/// <summary>
	/// 纵火者（2026-12-13 重做）：
	/// 左键把箭变成烈焰爆炸箭并在地面留火；右键把弓当回旋镖掷出，穿透敌人，
	/// 对燃烧中的敌人造成额外伤害并在脚下爆燃。
	/// </summary>
	public class Arsonist : ModItem
	{
		/// <summary>抛弓冷却（帧）。</summary>
		public const int ThrowCooldownFrames = 150;

		public override void SetStaticDefaults()
		{
			Item.ResearchUnlockCount = 1;
		}

		public override void SetDefaults()
		{
			Item.damage = 26;
			Item.DamageType = DamageClass.Ranged;
			Item.width = 30;
			Item.height = 70;
			Item.useTime = 24;
			Item.useAnimation = 24;
			Item.useStyle = ItemUseStyleID.Shoot;
			Item.noMelee = true;
			// 手持由 ArsonistHandLayer 画；抛出去时手上是空的
			Item.noUseGraphic = true;
			Item.knockBack = 6f;
			Item.value = Item.buyPrice(0, 0, 15, 0);
			Item.UseSound = SoundID.Item5;
			Item.autoReuse = true;
			Item.shoot = ProjectileID.WoodenArrowFriendly;
			Item.shootSpeed = 12f;
			Item.useAmmo = AmmoID.Arrow;
			Item.crit = 4;
			Item.rare = ItemRarityID.Orange;
		}

		public override void ModifyShootStats(Player player, ref Vector2 position, ref Vector2 velocity, ref int type, ref int damage, ref float knockback)
		{
			// 所有箭矢转换为自定义烈焰箭
			type = ModContent.ProjectileType<ArsonistArrow>();
		}

		/// <summary>抛弓动作期间 / 弓还没回到手里时不能再用它射箭。</summary>
		public override bool CanUseItem(Player player)
		{
			var bp = player.GetModPlayer<ArsonistPlayer>();
			return !bp.ThrowPending && !bp.BowInFlight;
		}

		/// <summary>
		/// 右键：把弓当回旋镖掷出。消耗 1 支箭，伤害/击退吃弹药加成。
		/// 由 <see cref="ArsonistPlayer"/> 监听右键按下边沿调用，不占用原版 alt-use。
		/// </summary>
		public void ThrowBow(Player player)
		{
			var bp = player.GetModPlayer<ArsonistPlayer>();

			if (bp.BowInFlight || bp.ThrowCooldown > 0)
				return;

			if (!player.PickAmmo(Item, out _, out float speed, out int damage, out float knockback, out _))
			{
				CombatText.NewText(player.getRect(), new Color(255, 190, 90),
					Language.GetTextValue("Mods.Luxcinder.Items.Arsonist.NoAmmo"));
				return;
			}

			Vector2 fallback = new(player.direction == 0 ? 1f : player.direction, 0f);
			Vector2 aim = (Main.MouseWorld - player.MountedCenter).SafeNormalize(fallback);
			Vector2 spawn = player.MountedCenter + aim * 18f;

			Projectile.NewProjectile(player.GetSource_ItemUse(Item), spawn, aim * speed * 1.25f,
				ModContent.ProjectileType<ArsonistBoomerang>(), damage, knockback, player.whoAmI);

			bp.BowInFlight = true;
			bp.ThrowCooldown = ThrowCooldownFrames;
			bp.BowFlightGrace = 3;

			SoundEngine.PlaySound(SoundID.Item1 with { Volume = 0.7f, Pitch = 0.25f }, player.Center);

			for (int i = 0; i < 12; i++)
			{
				Dust dust = Dust.NewDustDirect(spawn, 8, 8, DustID.Torch,
					aim.X * Main.rand.NextFloat(0.5f, 2.5f) + Main.rand.NextFloat(-1f, 1f),
					aim.Y * Main.rand.NextFloat(0.5f, 2.5f) + Main.rand.NextFloat(-1f, 1f),
					100, new Color(255, 180, 60), 1.4f);
				dust.noGravity = true;
			}
		}

		public override void AddRecipes()
		{
			CreateRecipe()
				.AddIngredient(ItemID.HellstoneBar, 10) // 狱炎锭
				.AddRecipeGroup(LuxRecipeGroup.AnyEvilBow)
				.AddTile(TileID.Anvils) // 铁砧合成
				.Register();
		}
	}

	/// <summary>
	/// 烈焰箭：命中/撞墙时留下一个 <see cref="ArsonistFirePatch"/> 火场，
	/// 并给目标挂纵火灼烧（ArsonistBurn）。本体不再额外生成原版爆炸弹（旧版物品和弹幕各炸一次，重复伤害）。
	/// </summary>
	public class ArsonistArrow : ModProjectile
	{
		public override string Texture => "Luxcinder/Content/Items/QuenchedSeries/ArsonistArrow";

		public override void SetDefaults()
		{
			Projectile.CloneDefaults(ProjectileID.WoodenArrowFriendly);
			Projectile.penetrate = 1;
			Projectile.width = 10;
			Projectile.height = 10;
			Projectile.DamageType = DamageClass.Ranged;
			AIType = ProjectileID.WoodenArrowFriendly;
		}

		public override void AI()
		{
			// 原版箭矢运动由 VanillaAI 负责（tML 会先跑 VanillaAI 再跑这里）。
			// ArsonistArrow.png 是横版（30×14，箭头朝右），所以直接用速度角；
			// 原版 WoodenArrowFriendly 贴图是竖的才需要 + PiOver2，抄过来会把箭立起来。
			Projectile.rotation = Projectile.velocity.ToRotation();

			if (Main.rand.NextBool(2))
			{
				Dust dust = Dust.NewDustDirect(Projectile.position, Projectile.width, Projectile.height,
					DustID.Torch, Projectile.velocity.X * 0.2f, Projectile.velocity.Y * 0.2f,
					100, new Color(255, 200, 0), 1.1f);
				dust.noGravity = true;
			}
		}

		public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
		{
			// 只挂纵火者自己的灼烧；普通 OnFire 不算，避免别的火源也触发爆燃
			bool wasBurning = ArsonistBurn.IsBurning(target);
			ArsonistBurn.Apply(target, wasBurning ? 300 : 240);

			TrySpawnPatch(target.Center, 0f);
		}

		public override bool OnTileCollide(Vector2 oldVelocity)
		{
			TrySpawnPatch(Projectile.Center, 0f);
			return true;
		}

		private void TrySpawnPatch(Vector2 position, float sizeFlag)
		{
			if (Projectile.owner != Main.myPlayer || !ArsonistFirePatch.CanSpawn(Projectile.owner))
				return;

			int damage = System.Math.Max(1, (int)(Projectile.damage * 0.25f));
			Projectile.NewProjectile(Projectile.GetSource_FromThis(), position, Vector2.Zero,
				ModContent.ProjectileType<ArsonistFirePatch>(), damage, 0f, Projectile.owner, sizeFlag);
		}

		public override void OnKill(int timeLeft)
		{
			// 箭矢落下只留火场，不再播爆炸音效（爆破只属于抛弓引爆）
			if (Main.netMode != NetmodeID.Server)
				SoundEngine.PlaySound(SoundID.Dig with { Volume = 0.35f, Pitch = 0.1f }, Projectile.Center);

			for (int i = 0; i < 10; i++)
			{
				Dust dust = Dust.NewDustDirect(Projectile.position, Projectile.width, Projectile.height,
					DustID.Torch, Main.rand.NextFloat(-4f, 4f), Main.rand.NextFloat(-4f, 4f),
					100, new Color(255, 130, 20), 1.6f);
				dust.noGravity = true;
			}
		}
	}
}
