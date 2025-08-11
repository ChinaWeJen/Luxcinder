using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.Audio;
using Microsoft.Xna.Framework;

namespace Luxcinder.Content.Items.QuenchedSeries
{
    public class Arsonist : ModItem
    {
        public override void SetStaticDefaults()
        {
            Item.ResearchUnlockCount = 1;
        }

        public override void SetDefaults()
        {
            Item.damage = 25; // 介于熔火弓(24)和恶魔弓(14)之间
            Item.DamageType = DamageClass.Ranged;
            Item.width = 30;
            Item.height = 50;
            Item.useTime = 25;
            Item.useAnimation = 25;
            Item.useStyle = ItemUseStyleID.Shoot;
            Item.noMelee = true;
            Item.knockBack = 10f; // 中等偏弱击退
			Item.value = Item.buyPrice(0, 0, 15, 0); //售卖价值
            Item.UseSound = SoundID.Item5;
            Item.autoReuse = true;
            Item.shoot = ProjectileID.WoodenArrowFriendly; // 基础箭矢
            Item.shootSpeed = 12f;
            Item.useAmmo = AmmoID.Arrow; // 使用普通箭矢作为弹药
            Item.crit = 4; // 标准暴击率

            // 物品稀有度
            Item.rare = ItemRarityID.Orange;
            // ItemRarityID.White`（白色）：适合基础材料，如矿石、木材等。
            // ItemRarityID.Blue/Green`（蓝/绿）：适合早期游戏装备或普通魔法物品。
            // ItemRarityID.Orange/LightRed`（橙/浅红）：适合Boss掉落或困难模式初期装备。
            // ItemRarityID.Pink/LightPurple`（粉/浅紫）：适合后期高级装备。
            // ItemRarityID.Yellow/Red`（黄/红）：适合终极装备或大师模式专属物品。
        }

        public override void ModifyShootStats(Player player, ref Vector2 position, ref Vector2 velocity, ref int type, ref int damage, ref float knockback)
        {
            // 将所有箭矢转换为自定义爆炸箭
            type = ModContent.ProjectileType<ArsonistArrow>();
        }

        public override void OnHitNPC(Player player, NPC target, NPC.HitInfo hit, int damageDone)
        {
            // 额外爆炸效果
            Projectile.NewProjectile(
                player.GetSource_ItemUse(Item),
                target.Center,
                Vector2.Zero,
                ProjectileID.ExplosiveBullet,
                (int)(damageDone * 0.5f),
				KnockBack: 2f,
                player.whoAmI
            );

            // 火焰粒子效果
            for (int i = 0; i < 10; i++)
            {
                Dust dust = Dust.NewDustDirect(
                    target.position,
                    target.width,
                    target.height,
                    DustID.Torch,
                    Main.rand.NextFloat(-5f, 5f),
                    Main.rand.NextFloat(-5f, 5f),
                    100,
                    new Color(255, 150, 0),
                    2f
                );
                dust.noGravity = true;
            }
        }

        public override void AddRecipes()
        {
            CreateRecipe()
                .AddIngredient(ItemID.HellstoneBar, 10) // 狱炎锭
                .AddIngredient(ItemID.DemonBow) // 恶魔弓
                .AddTile(TileID.Anvils) // 铁砧合成
                .Register();
        }
    }

    public class ArsonistArrow : ModProjectile
    {


        public override void SetDefaults()
        {
            Projectile.CloneDefaults(ProjectileID.WoodenArrowFriendly);
            Projectile.penetrate = 1;
            Projectile.width = 10;
            Projectile.height = 10;
            AIType = ProjectileID.WoodenArrowFriendly;
        }

        public override void AI()
        {
            // 调用原版箭矢运动逻辑
            base.AI();
            
            // 根据速度方向动态调整旋转角度
            Projectile.rotation = Projectile.velocity.ToRotation() + MathHelper.PiOver2;
            
            // 红黄色轨迹效果
            if (Main.rand.NextBool(3))
            {
                Dust dust = Dust.NewDustDirect(
                    Projectile.position,
                    Projectile.width,
                    Projectile.height,
                    DustID.Torch,
                    Projectile.velocity.X * 0.2f,
                    Projectile.velocity.Y * 0.2f,
                    100,
                    new Color(255, 200, 0),
                    1f
                );
                dust.noGravity = true;
            }
        }

        public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
        {
            // 命中时产生小爆炸
            Projectile.NewProjectile(
                Projectile.GetSource_FromThis(),
                Projectile.Center,
                Vector2.Zero,
                ProjectileID.ExplosiveBullet,
                (int)(damageDone * 0.3f),
                KnockBack: 1f,
                Projectile.owner
            );
        }

        [Obsolete]
        public override void Kill(int timeLeft)
        {
            // 播放小型爆炸音效
            if (Main.netMode != NetmodeID.Server)
            {
                SoundEngine.PlaySound(SoundID.Item14 with { Volume = 0.7f }, Projectile.Center);
            }

            // 箭矢消失时产生爆炸效果
            for (int i = 0; i < 15; i++)
            {
                Dust dust = Dust.NewDustDirect(
                    Projectile.position,
                    Projectile.width,
                    Projectile.height,
                    DustID.Torch,
                    Main.rand.NextFloat(-6f, 6f),
                    Main.rand.NextFloat(-6f, 6f),
                    100,
                    new Color(255, 100, 0),
                    2f
                );
                dust.noGravity = true;
            }
        }
    }
}