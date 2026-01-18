using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.BOSS_Booty.NightmareCore
{
    /// <summary>
    /// 噩梦契约 - 梦魇核心系列武器
    /// 特性：侵蚀值系统、挥剑射弹、剑气、暗刻 debuff
    /// </summary>
    public class NightmareContract : ModItem
    {
        public override string Texture => "Terraria/Images/Item_" + ItemID.CopperShortsword;

        public override void SetDefaults()
        {
            // 基础属性
            Item.damage = 21;
            Item.DamageType = DamageClass.Melee;
            Item.width = 64;  // 4个身位 (16像素 * 4)
            Item.height = 64;
            Item.useTime = 12;
            Item.useAnimation = 12;
            Item.useStyle = ItemUseStyleID.Swing;
            Item.knockBack = 5;
            Item.value = Item.sellPrice(0, 0, 50, 0);
            Item.rare = ItemRarityID.Blue;
            Item.UseSound = SoundID.Item1;
            Item.autoReuse = true;
            Item.crit = 4;

            // 射弹设置（虽然是近战武器，但会发射射弹）
            Item.shoot = ModContent.ProjectileType<NightmareContractSlash>();
            Item.shootSpeed = 0f; // 挥剑射弹不移动
        }

        public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position, Vector2 velocity, int type, int damage, float knockback)
        {
            var modPlayer = player.GetModPlayer<NightmareContractPlayer>();

            // 根据侵蚀值触发挥剑射弹
            if (modPlayer.CorrosionValue >= 100)
            {
                // 100% 侵蚀：75% 概率触发挥剑射弹
                if (Main.rand.NextFloat() < 0.75f)
                {
                    SpawnSlashProjectile(player, source, position, velocity, damage, knockback);
                }

                // 100% 侵蚀：发射剑气
                SpawnBeamProjectile(player, source, position, velocity, damage, knockback);
            }
            else if (modPlayer.CorrosionValue >= 50)
            {
                // 50% 侵蚀：50% 概率触发挥剑射弹
                if (Main.rand.NextFloat() < 0.5f)
                {
                    SpawnSlashProjectile(player, source, position, velocity, damage, knockback);
                }
            }

            return false; // 阻止默认射弹
        }

        private void SpawnSlashProjectile(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position, Vector2 velocity, int damage, float knockback)
        {
            // 在玩家面前生成挥剑射弹
            Vector2 spawnPos = player.Center + velocity.SafeNormalize(Vector2.UnitX * player.direction) * 40f;
            Projectile.NewProjectile(source, spawnPos, Vector2.Zero,
                ModContent.ProjectileType<NightmareContractSlash>(), damage, knockback, player.whoAmI);
        }

        private void SpawnBeamProjectile(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position, Vector2 velocity, int damage, float knockback)
        {
            // 发射剑气
            Vector2 shootVelocity = velocity.SafeNormalize(Vector2.UnitX * player.direction) * 12f;
            Projectile.NewProjectile(source, player.Center, shootVelocity,
                ModContent.ProjectileType<NightmareContractBeam>(), 10, knockback, player.whoAmI);
        }

        public override void HoldItem(Player player)
        {
            var modPlayer = player.GetModPlayer<NightmareContractPlayer>();

            // 根据侵蚀值调整攻速
            if (modPlayer.CorrosionValue >= 100)
            {
                player.GetAttackSpeed(DamageClass.Melee) += 0.3f; // +30% 攻速
            }
            else if (modPlayer.CorrosionValue >= 50)
            {
                player.GetAttackSpeed(DamageClass.Melee) += 0.15f; // +15% 攻速
            }

            // 根据侵蚀值降低防御
            if (modPlayer.CorrosionValue >= 100)
            {
                player.statDefense -= 10;
            }
            else if (modPlayer.CorrosionValue >= 50)
            {
                player.statDefense -= 5;
            }

            // 生成粒子效果
            SpawnCorrosionDust(player, modPlayer.CorrosionValue);
        }

        private void SpawnCorrosionDust(Player player, int corrosionValue)
        {
            if (corrosionValue >= 100)
            {
                // 高侵蚀：每帧生成 2-3 个粒子
                for (int i = 0; i < Main.rand.Next(2, 4); i++)
                {
                    Dust.NewDust(player.position, player.width, player.height, DustID.PurpleTorch, 0f, 0f, 150, default, 1.5f);
                }
            }
            else if (corrosionValue >= 50)
            {
                // 中侵蚀：每 3 帧生成 1 个粒子
                if (Main.GameUpdateCount % 3 == 0)
                {
                    Dust.NewDust(player.position, player.width, player.height, DustID.PurpleTorch, 0f, 0f, 150, default, 1.2f);
                }
            }
            else if (corrosionValue > 0)
            {
                // 低侵蚀：每 5 帧生成 1 个粒子
                if (Main.GameUpdateCount % 5 == 0)
                {
                    Dust.NewDust(player.position, player.width, player.height, DustID.PurpleTorch, 0f, 0f, 150, default, 0.8f);
                }
            }
        }

        public override void OnHitNPC(Player player, NPC target, NPC.HitInfo hit, int damageDone)
        {
            var modPlayer = player.GetModPlayer<NightmareContractPlayer>();

            // 每次攻击增加侵蚀值
            modPlayer.CorrosionValue = Math.Min(modPlayer.CorrosionValue + 10, NightmareContractPlayer.MaxCorrosion);
            modPlayer.CorrosionDecayTimer = 0; // 重置衰减计时器

            // 生成紫色粒子效果
            for (int i = 0; i < 8; i++)
            {
                Dust.NewDust(target.position, target.width, target.height, DustID.Shadowflame,
                    Main.rand.NextFloat(-2f, 2f), Main.rand.NextFloat(-2f, 2f), 100, default, 1.2f);
            }
        }

        public override void AddRecipes()
        {
            Recipe recipe = CreateRecipe();
            recipe.AddIngredient<MeatminCeshell>(8);
            recipe.AddIngredient<DecayedFragments>(5);
            recipe.AddTile(TileID.Anvils);
            recipe.Register();
        }
    }

    /// <summary>
    /// 噩梦契约专用 ModPlayer - 管理侵蚀值系统
    /// </summary>
    public class NightmareContractPlayer : ModPlayer
    {
        public int CorrosionValue;           // 当前侵蚀值 (0-100)
        public int CorrosionDecayTimer;      // 衰减计时器
        public const int MaxCorrosion = 100; // 最大侵蚀值

        public override void ResetEffects()
        {
            // 检查玩家是否持有噩梦契约
            bool holdingNightmareContract = Player.HeldItem.type == ModContent.ItemType<NightmareContract>();

            if (!holdingNightmareContract)
            {
                // 未持有时快速归零
                CorrosionValue = Math.Max(0, CorrosionValue - 5);
                CorrosionDecayTimer = 0;
            }
        }

        public override void PostUpdate()
        {
            // 持有武器但不攻击时，侵蚀值逐渐衰减
            bool holdingNightmareContract = Player.HeldItem.type == ModContent.ItemType<NightmareContract>();

            if (holdingNightmareContract && CorrosionValue > 0)
            {
                CorrosionDecayTimer++;

                // 每 20 帧（约 0.33 秒）减少 1 点，即每秒 -3
                if (CorrosionDecayTimer >= 20)
                {
                    CorrosionValue = Math.Max(0, CorrosionValue - 1);
                    CorrosionDecayTimer = 0;
                }
            }
        }
    }

    /// <summary>
    /// 挥剑射弹 - 原地播放挥剑动画后淡出
    /// </summary>
    public class NightmareContractSlash : ModProjectile
    {
        public override void SetStaticDefaults()
        {
            Main.projFrames[Projectile.type] = 1;
        }

        public override void SetDefaults()
        {
            Projectile.width = 64;
            Projectile.height = 64;
            Projectile.friendly = true;
            Projectile.DamageType = DamageClass.Melee;
            Projectile.penetrate = -1;
            Projectile.timeLeft = 30; // 0.5 秒
            Projectile.tileCollide = false;
            Projectile.ignoreWater = true;
            Projectile.alpha = 0;
        }

        public override void AI()
        {
            // 旋转动画
            Projectile.rotation += 0.3f;

            // 逐渐淡出
            Projectile.alpha += 8;
            if (Projectile.alpha >= 255)
            {
                Projectile.Kill();
            }

            // 紫色粒子环绕
            if (Main.rand.NextBool(3))
            {
                Dust.NewDust(Projectile.position, Projectile.width, Projectile.height,
                    DustID.PurpleTorch, 0f, 0f, 150, default, 1.0f);
            }
        }

        public override bool PreDraw(ref Color lightColor)
        {
            // 使用铜短剑贴图（临时）
            Texture2D texture = ModContent.Request<Texture2D>("Terraria/Images/Item_" + ItemID.CopperShortsword).Value;
            Vector2 drawPos = Projectile.Center - Main.screenPosition;
            Color drawColor = lightColor * (1f - Projectile.alpha / 255f);

            Main.EntitySpriteDraw(texture, drawPos, null, drawColor, Projectile.rotation,
                texture.Size() / 2f, Projectile.scale, SpriteEffects.None, 0);

            return false;
        }
    }

    /// <summary>
    /// 剑气射弹 - 直线飞行并施加暗刻 debuff
    /// </summary>
    public class NightmareContractBeam : ModProjectile
    {
        public override void SetStaticDefaults()
        {
            Main.projFrames[Projectile.type] = 1;
        }

        public override void SetDefaults()
        {
            Projectile.width = 32;
            Projectile.height = 32;
            Projectile.friendly = true;
            Projectile.DamageType = DamageClass.Melee;
            Projectile.penetrate = 3;
            Projectile.timeLeft = 180; // 3 秒
            Projectile.tileCollide = true;
            Projectile.ignoreWater = false;
            Projectile.alpha = 0;
        }

        public override void AI()
        {
            // 旋转对准飞行方向
            Projectile.rotation = Projectile.velocity.ToRotation();

            // 发光效果
            Lighting.AddLight(Projectile.Center, 0.5f, 0f, 0.8f);

            // 拖尾粒子
            if (Main.rand.NextBool(2))
            {
                Dust dust = Dust.NewDustDirect(Projectile.position, Projectile.width, Projectile.height,
                    DustID.PurpleTorch, 0f, 0f, 150, default, 1.2f);
                dust.velocity *= 0.3f;
                dust.noGravity = true;
            }
        }

        public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
        {
            // 施加暗刻 debuff（仅当目标没有暗刻时）
            if (!target.HasBuff(ModContent.BuffType<DarkMark>()))
            {
                target.AddBuff(ModContent.BuffType<DarkMark>(), 180); // 3 秒

                // 初始化 GlobalNPC 数据
                var globalNPC = target.GetGlobalNPC<DarkMarkNPC>();
                globalNPC.DarkMarkHitCount = 0;
                globalNPC.DarkMarkSourceDamage = Main.player[Projectile.owner].HeldItem.damage;
            }

            // 命中爆炸特效
            for (int i = 0; i < 15; i++)
            {
                Dust.NewDust(target.position, target.width, target.height, DustID.Shadowflame,
                    Main.rand.NextFloat(-3f, 3f), Main.rand.NextFloat(-3f, 3f), 100, default, 1.5f);
            }

            SoundEngine.PlaySound(SoundID.Item14, Projectile.position);
        }

        public override bool PreDraw(ref Color lightColor)
        {
            // 使用铜短剑贴图（临时）
            Texture2D texture = ModContent.Request<Texture2D>("Terraria/Images/Item_" + ItemID.CopperShortsword).Value;
            Vector2 drawPos = Projectile.Center - Main.screenPosition;
            Color drawColor = Color.Purple * 0.8f; // 紫色光效

            Main.EntitySpriteDraw(texture, drawPos, null, drawColor, Projectile.rotation,
                texture.Size() / 2f, Projectile.scale * 0.8f, SpriteEffects.None, 0);

            return false;
        }
    }

    /// <summary>
    /// 暗刻 Debuff - 追踪受击次数并在结束时结算伤害
    /// </summary>
    public class DarkMark : ModBuff
    {
        public override void SetStaticDefaults()
        {
            Main.debuff[Type] = true;
            Main.buffNoSave[Type] = true;
            Main.buffNoTimeDisplay[Type] = false;
        }

        public override void Update(NPC npc, ref int buffIndex)
        {
            var globalNPC = npc.GetGlobalNPC<DarkMarkNPC>();

            // debuff 即将结束时结算伤害
            if (npc.buffTime[buffIndex] <= 1)
            {
                // 计算伤害：武器伤害 × log₄(受击次数 + 1)
                int hitCount = globalNPC.DarkMarkHitCount;
                int baseDamage = globalNPC.DarkMarkSourceDamage;

                // 使用换底公式：log₄(x) = log(x) / log(4)
                double logValue = Math.Log(hitCount + 1) / Math.Log(4);
                int finalDamage = (int)(baseDamage * logValue);

                if (finalDamage > 0)
                {
                    // 造成伤害
                    npc.SimpleStrikeNPC(finalDamage, 0, false, 0f, null, false, 0f, true);

                    // 视觉效果
                    for (int i = 0; i < 20; i++)
                    {
                        Dust.NewDust(npc.position, npc.width, npc.height, DustID.Shadowflame,
                            Main.rand.NextFloat(-5f, 5f), Main.rand.NextFloat(-5f, 5f), 100, default, 2.0f);
                    }

                    // 显示伤害数字
                    CombatText.NewText(npc.getRect(), Color.Purple, finalDamage, true);

                    SoundEngine.PlaySound(SoundID.NPCHit1, npc.position);
                }

                // 重置计数
                globalNPC.DarkMarkHitCount = 0;
            }
        }
    }

    /// <summary>
    /// GlobalNPC - 追踪暗刻 debuff 的受击次数
    /// </summary>
    public class DarkMarkNPC : GlobalNPC
    {
        public override bool InstancePerEntity => true;

        public int DarkMarkHitCount;        // 受击次数
        public int DarkMarkSourceDamage;    // 施加暗刻的武器伤害

        public override void ResetEffects(NPC npc)
        {
            // 如果没有暗刻 debuff，重置数据
            if (!npc.HasBuff(ModContent.BuffType<DarkMark>()))
            {
                DarkMarkHitCount = 0;
                DarkMarkSourceDamage = 0;
            }
        }

        public override void OnHitByItem(NPC npc, Player player, Item item, NPC.HitInfo hit, int damageDone)
        {
            // 如果 NPC 有暗刻 debuff，增加受击计数
            if (npc.HasBuff(ModContent.BuffType<DarkMark>()))
            {
                DarkMarkHitCount++;
            }
        }

        public override void OnHitByProjectile(NPC npc, Projectile projectile, NPC.HitInfo hit, int damageDone)
        {
            // 如果 NPC 有暗刻 debuff，增加受击计数
            if (npc.HasBuff(ModContent.BuffType<DarkMark>()))
            {
                DarkMarkHitCount++;
            }
        }
    }
}
