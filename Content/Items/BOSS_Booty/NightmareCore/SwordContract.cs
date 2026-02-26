using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

using Luxcinder.Content.Projectiles.MeleeSwing.SwordContract_Weapon;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Spine;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.BOSS_Booty.NightmareCore
{
    #region 剑之契约武器
    /// <summary>
    /// 剑之契约 - 一把拥有侵蚀值系统的双刀武器
    /// 侵蚀值50%时解锁第二把刀，100%时进入狂暴状态
    /// </summary>
    public class SwordContract : ModItem
    {
        private int hitcount = 0;
        public override void SetDefaults()
        {
            Item.damage = 21;
            Item.DamageType = DamageClass.Melee;
            Item.width = 40;
            Item.height = 40;
            Item.useTime = 12;
            Item.useAnimation = 12;
            Item.useStyle = ItemUseStyleID.Swing;
            Item.knockBack = 4.5f;
            Item.value = Item.buyPrice(gold: 20);
            Item.rare = ItemRarityID.LightPurple;
            Item.UseSound = SoundID.Item1;
            Item.autoReuse = true;
            Item.useTurn = true;

            Item.noUseGraphic = true; // 使用时不显示物品本体
            Item.noMelee = true; // 物品本身不造成伤害
            Item.shoot = ModContent.ProjectileType<SwordContractSwing>();
        }

        public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position, Vector2 velocity,
                int type, int damage, float knockback)
        {
            if (Main.myPlayer != player.whoAmI)
                return false;

            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile p = Main.projectile[i];
                if (p.active && p.owner == player.whoAmI && p.type == type)
                    p.Kill();
            }

            Vector2 aim = Main.MouseWorld - player.MountedCenter;
            if (aim.LengthSquared() < 0.001f)
                aim = new Vector2(player.direction, 0f);

            float baseRot = aim.ToRotation();
            float lockedDir = player.direction;
            if (Math.Abs(aim.X) > 0.1f)
                lockedDir = aim.X >= 0f ? 1f : -1f;

            player.ChangeDir(lockedDir > 0f ? 1 : -1);
            int durationFrames = Math.Max(1, player.itemAnimationMax);

            hitcount++;
            var modPlayer = player.GetModPlayer<SwordContractPlayer>();
            modPlayer.SpawnShoot(baseRot, lockedDir * durationFrames, hitcount);
            
            return false;
        }

        public override void ModifyTooltips(List<TooltipLine> tooltips)
        {
            var player = Main.LocalPlayer;
            var modPlayer = player.GetModPlayer<SwordContractPlayer>();

            string erosionStatus = ErosionTooltipHelper.BuildStatus(
                modPlayer.ErosionValue,
                modPlayer.IsRaging,
                modPlayer.ErosionValue >= 50);
            Color statusColor = Color.Gray;

            if (modPlayer.IsRaging)
            {
                erosionStatus += " [狂暴中]";
                statusColor = Color.Red;
            }
            else if (modPlayer.ErosionValue >= 50)
            {
                erosionStatus += " [双刀解锁]";
                statusColor = Color.Purple;
            }

            tooltips.Add(new TooltipLine(Mod, "ErosionStatus", erosionStatus)
            {
                OverrideColor = statusColor
            });

            tooltips.Add(new TooltipLine(Mod, "ErosionDesc", ErosionTooltipHelper.GetDescription()));
        }

        public override void OnHitNPC(Player player, NPC target, NPC.HitInfo hit, int damageDone)
        {
            var modPlayer = player.GetModPlayer<SwordContractPlayer>();
            modPlayer.OnAttackWithSwordContract(target, damageDone, Item.damage);
            modPlayer.ApplySwordDarkMark(target, hit.SourceDamage);
        }

        public override void OnHitPvp(Player player, Player target, Player.HurtInfo hurtInfo)
        {
            var modPlayer = player.GetModPlayer<SwordContractPlayer>();
            modPlayer.AddErosion(7);
        }

        public override void UseItemHitbox(Player player, ref Rectangle hitbox, ref bool noHitbox)
        {
            // 攻击时的紫色粒子效果
            if (Main.rand.NextBool(3))
            {
                Dust.NewDustDirect(
                    new Vector2(hitbox.X, hitbox.Y),
                    hitbox.Width,
                    hitbox.Height,
                    DustID.PurpleTorch,
                    Main.rand.NextFloat(-2f, 2f),
                    Main.rand.NextFloat(-2f, 2f),
                    150,
                    default,
                    1.2f
                );
            }
        }

        public override void AddRecipes()
        {
            CreateRecipe()
                .AddIngredient(ModContent.ItemType<DecayedFragments>(), 12)
                .AddIngredient(ModContent.ItemType<NightmareEssence>(), 5)
                .AddIngredient(ItemID.SoulofNight, 15)
                .AddTile(TileID.MythrilAnvil)
                .Register();
        }

        internal void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone) => throw new NotImplementedException();
    }
    #endregion

    #region 侵蚀值玩家系统
    /// <summary>
    /// 噩梦契约玩家数据 - 管理侵蚀值系统（独立ModPlayer，低耦合）
    /// </summary>
    public class SwordContractPlayer : ModPlayer
    {
        // 侵蚀值 (0-100)
        public float ErosionValue { get; private set; } = 0f;
        public const float MaxErosion = 100f;
        public const float MinErosion = 0f;

        // 狂暴状态
        public bool IsRaging { get; private set; } = false;

        // 暗刻debuff跟踪
        private Dictionary<int, SwordDarkMarkData> darkMarks = new Dictionary<int, SwordDarkMarkData>();

        // 暗刻的回血改为在狂暴结束时统一触发
        private int pendingRageHeal = 0;

        // 第二把刀冷却
        private int secondBladeTimer = 0;

        public override void ResetEffects()
        {
            // 更新暗刻
            UpdateDarkMarks();
        }

        public override void PostUpdateEquips()
        {
            // 检查是否装备噩梦契约
            bool hasSwordContract = Player.HeldItem.ModItem is SwordContract;

            if (!hasSwordContract)
            {
                // 未装备时缓慢降低侵蚀值
                if (ErosionValue > 0)
                {
                    ErosionValue = Math.Max(0, ErosionValue - 0.05f);
                }

                // 即使切出武器，也要确保狂暴能在侵蚀值归零时正确结束并结算回血
                if (IsRaging && ErosionValue <= 0)
                {
                    ErosionValue = 0;
                    IsRaging = false;
                    CashOutSwordDarkMarkHealingOnRageEnd();
                    SoundEngine.PlaySound(SoundID.Item4, Player.position);
                    CombatText.NewText(Player.getRect(), Color.Gray, Language.GetTextValue("Mods.Luxcinder.Items.NightmareContract.RageEnded"));
                }
                return;
            }

            // 狂暴状态处理
            if (IsRaging)
            {
                // 狂暴时缓慢减少侵蚀值
                ErosionValue -= 0.5f;
                if (ErosionValue <= 0)
                {
                    ErosionValue = 0;
                    IsRaging = false;
                    CashOutSwordDarkMarkHealingOnRageEnd();
                    SoundEngine.PlaySound(SoundID.Item4, Player.position);
                    CombatText.NewText(Player.getRect(), Color.Gray, Language.GetTextValue("Mods.Luxcinder.Items.NightmareContract.RageEnded"));
                }

                // 狂暴时玩家周围散发向玩家聚拢的紫色腐化颗粒
                if (Main.rand.NextBool(2))
                {
                    float angle = Main.rand.NextFloat() * MathHelper.TwoPi;
                    float distance = Main.rand.NextFloat(60f, 120f);
                    Vector2 spawnPos = Player.Center + new Vector2((float)Math.Cos(angle), (float)Math.Sin(angle)) * distance;
                    Vector2 velocity = (Player.Center - spawnPos).SafeNormalize(Vector2.Zero) * Main.rand.NextFloat(2f, 4f);

                    Dust dust = Dust.NewDustDirect(
                        spawnPos,
                        1,
                        1,
                        DustID.Corruption,
                        velocity.X,
                        velocity.Y,
                        100,
                        default,
                        1.3f
                    );
                    dust.noGravity = true;
                }
            }

            // 应用侵蚀效果
            ApplyErosionEffects();

            // 第二把刀计时器
            if (secondBladeTimer > 0)
                secondBladeTimer--;
        }

        /// <summary>
        /// 攻击时调用
        /// </summary>
        public void OnAttackWithSwordContract(NPC target, int damageDone, int weaponDamage)
        {
            // 增加侵蚀值
            AddErosion(7);

            // 50%以上解锁第二把刀
            //if (ErosionValue >= 50 && secondBladeTimer <= 0)
            //{
            //    SpawnSecondBlade(target, damageDone * 2);
            //    secondBladeTimer = 10; // 冷却
            //}

            //// 狂暴时2/3几率发射剑气
            //if (IsRaging && Main.rand.NextFloat() < 0.667f)
            //{
            //    SpawnSwordWave(weaponDamage);
            //}


            
        }

        /// <summary>
        /// 增加侵蚀值
        /// </summary>
        public void AddErosion(float amount)
        {
            if (IsRaging)
                return; // 狂暴时不再增加

            ErosionValue += amount;

            if (ErosionValue >= MaxErosion)
            {
                ErosionValue = MaxErosion;
                EnterRageMode();
            }
        }

        /// <summary>
        /// 进入狂暴模式
        /// </summary>
        private void EnterRageMode()
        {
            IsRaging = true;
            SoundEngine.PlaySound(SoundID.Roar, Player.position);
            CombatText.NewText(Player.getRect(), Color.Red, Language.GetTextValue("Mods.Luxcinder.Items.NightmareContract.Rage"));

            // 狂暴特效
            for (int i = 0; i < 30; i++)
            {
                Dust.NewDustDirect(
                    Player.position,
                    Player.width,
                    Player.height,
                    DustID.Shadowflame,
                    Main.rand.NextFloat(-5f, 5f),
                    Main.rand.NextFloat(-5f, 5f),
                    100,
                    default,
                    2f
                );
            }
        }

        /// <summary>
        /// 应用侵蚀效果 - 使用对数拟合
        /// 50%时: -6防御, +10%攻速
        /// 100%时(狂暴): -10防御, +20%攻速
        /// </summary>
        private void ApplyErosionEffects()
        {
            if (ErosionValue < 50)
                return;

            float effectRatio;
            if (IsRaging)
            {
                // 狂暴时最大效果
                effectRatio = 1f;
            }
            else
            {
                // 使用对数关系: log(x-49) / log(51) 从50%到100%映射到0-1
                // 简化为对数插值
                float normalizedErosion = (ErosionValue - 50f) / 50f; // 0 到 1
                // 对数拟合: y = ln(1 + x*e) / (1+e) 近似
                effectRatio = (float)(Math.Log(1 + normalizedErosion * Math.E) / (1 + Math.E));
            }

            // 防御减少: 6 到 10
            int defenseReduction = (int)(6 + 4 * effectRatio);
            Player.statDefense -= defenseReduction;

            // 攻速增加: 10% 到 20%
            float attackSpeedBonus = 0.10f + 0.10f * effectRatio;
            Player.GetAttackSpeed(DamageClass.Melee) += attackSpeedBonus * 2;
        }

        /// <summary>
        /// 弹幕逻辑
        /// </summary>
        public void SpawnShoot(float rot, float dur, int hitcount)
        {
            SpawnSwing(rot, dur, hitcount);
        }

        private void SpawnSwing(float rot, float dur, int hitcount)
        {
            // 创建主刀的挥动弹幕
            if (ErosionValue < 50 || secondBladeTimer > 0)
            Projectile.NewProjectile(
                Player.GetSource_ItemUse(Player.HeldItem),
                Player.MountedCenter,
                Vector2.Zero,
                ModContent.ProjectileType<SwordContractSwing>(),
                Player.HeldItem.damage,
                Player.HeldItem.knockBack,
                Player.whoAmI,
                rot, //旋转角度
                dur //挥动持续时间
            );
            if (ErosionValue >= 50 && secondBladeTimer <= 0)
            {
                if (hitcount % 2 == 0) Projectile.NewProjectile(Player.GetSource_ItemUse(Player.HeldItem), Player.MountedCenter, Vector2.Zero, ModContent.ProjectileType<ReverseSwordContractSwing>(), Player.HeldItem.damage, Player.HeldItem.knockBack, Player.whoAmI, rot, dur);
                if (hitcount % 2 == 1) Projectile.NewProjectile(Player.GetSource_ItemUse(Player.HeldItem), Player.MountedCenter, Vector2.Zero, ModContent.ProjectileType<SwordContractSwing>(), Player.HeldItem.damage, Player.HeldItem.knockBack, Player.whoAmI, rot, dur);
            }

            if (IsRaging && Main.rand.NextFloat() < 0.667f)
            {
                SpawnSwordWave();
            }
        }
        /// <summary>
        /// 生成第二把刀的攻击效果 - 在玩家位置原地挥动
        /// </summary>
        //private void SpawnSecondBlade(NPC target, int damage)
        //{
        //    // 创建第二把刀的弹幕（双倍伤害的额外攻击）- 原地挥动，速度为0
        //    float swingDirection = Player.direction;

        //    Projectile.NewProjectile(
        //        Player.GetSource_ItemUse(Player.HeldItem),
        //        Player.Center,
        //        Vector2.Zero, // 原地不动
        //        ModContent.ProjectileType<SwordSecondBlade>(),
        //        damage,
        //        4f,
        //        Player.whoAmI,
        //        swingDirection // ai[0] 用于记录挥动方向
        //    );

        //    // 播放音效
        //    SoundEngine.PlaySound(SoundID.Item71, Player.position);
        //}

        /// <summary>
        /// 生成剑气
        /// </summary>
        private void SpawnSwordWave()
        {
            Vector2 direction = (Main.MouseWorld - Player.Center).SafeNormalize(Vector2.UnitX);

            Projectile.NewProjectile(
                Player.GetSource_ItemUse(Player.HeldItem),
                Player.Center,
                direction * 40f,
                ModContent.ProjectileType<SwordContractWave>(),
                Player.HeldItem.damage,
                3f,
                Player.whoAmI
                
            );

            SoundEngine.PlaySound(SoundID.Item60, Player.position);
        }

        /// <summary>
        /// 为目标添加暗刻
        /// </summary>
        public void ApplySwordDarkMark(NPC target, int weaponDamage)
        {
            if (!IsRaging)
                return; // 只有狂暴时的攻击才能上暗刻

            if (darkMarks.ContainsKey(target.whoAmI))
                return; // 不重复施加

            darkMarks[target.whoAmI] = new SwordDarkMarkData
            {
                TargetIndex = target.whoAmI,
                StartTime = Main.GameUpdateCount,
                Duration = 300,
                AccumulatedDamage = 0,
                WeaponDamage = weaponDamage
            };

            // 视觉效果
            for (int i = 0; i < 10; i++)
            {
                Dust.NewDustDirect(
                    target.position,
                    target.width,
                    target.height,
                    DustID.Wraith,
                    Main.rand.NextFloat(-3f, 3f),
                    Main.rand.NextFloat(-3f, 3f),
                    150,
                    default,
                    1.5f
                );
            }
        }

        /// <summary>
        /// 记录暗刻目标受到的伤害
        /// </summary>
        public void RecordSwordDarkMarkDamage(NPC target, int damage)
        {
            if (darkMarks.TryGetValue(target.whoAmI, out var data))
            {
                if (data.Locked)
                    return;
                data.AccumulatedDamage += damage;
            }
            
        }

        /// <summary>
        /// 更新暗刻状态
        /// </summary>
        private void UpdateDarkMarks()
        {
            
            List<int> toRemove = new List<int>();

            foreach (var kvp in darkMarks)
            {
                var data = kvp.Value;
                NPC target = Main.npc[data.TargetIndex];


                // 检查目标是否有效
                if (!target.active)
                {
                    toRemove.Add(kvp.Key);
                    continue;
                }

                // 检查持续时间
                if (Main.GameUpdateCount - data.StartTime >= data.Duration)
                {
                    // 持续时间结束，触发额外伤害
                    TriggerSwordDarkMarkExplosion(target, data);
                    toRemove.Add(kvp.Key);
                }
            }

            foreach (var key in toRemove)
            {
                darkMarks.Remove(key);
            }
        }

        /// <summary>
        /// 触发暗刻爆发
        /// </summary>
        private void TriggerSwordDarkMarkExplosion(NPC target, SwordDarkMarkData data)
        {
            int finalDamage = CalculateSwordDarkMarkExplosionDamage(data);

            // 对怪物造成伤害
            target.SimpleStrikeNPC(finalDamage, 0, false, 0, null, false, 0, true);

            // 回血不在暗刻结算时触发，改为狂暴结束（侵蚀值归零）时统一结算
            if (!data.HealingCashedOut)
            {
                pendingRageHeal += CalculateSwordDarkMarkHealAmount(finalDamage);
                data.HealingCashedOut = true;
            }

            // 爆发特效 - 紫色腐化颗粒迸发
            for (int i = 0; i < 25; i++)
            {
                float angle = Main.rand.NextFloat() * MathHelper.TwoPi;
                float speed = Main.rand.NextFloat(3f, 8f);
                Vector2 velocity = new Vector2((float)Math.Cos(angle), (float)Math.Sin(angle)) * speed;

                Dust dust = Dust.NewDustDirect(
                    target.Center - new Vector2(4, 4),
                    8,
                    8,
                    DustID.Corruption,
                    velocity.X,
                    velocity.Y,
                    100,
                    default,
                    1.8f
                );
                dust.noGravity = true;
            }

            CombatText.NewText(target.getRect(), Color.Magenta, Language.GetTextValue("Mods.Luxcinder.Items.NightmareContract.DarkMarkBurst", finalDamage));
            SoundEngine.PlaySound(SoundID.Item62, target.position);
        }

        private static int CalculateSwordDarkMarkExplosionDamage(SwordDarkMarkData data)
        {
            // max((AccumulatedDamage/10)^1.5, WeaponDamage*10)
            float damageFromAccumulated = (float)Math.Pow(data.AccumulatedDamage / 10.0, 1.5);
            float minDamage = data.WeaponDamage * 10;
            return (int)Math.Max(damageFromAccumulated, minDamage);
        }

        private static int CalculateSwordDarkMarkHealAmount(int finalDamage)
        {
            return Math.Min((int)(finalDamage * 0.1f), 10);
        }

        private void CashOutSwordDarkMarkHealingOnRageEnd()
        {
            //int totalHeal = pendingRageHeal;
            //pendingRageHeal = 0;

            //foreach (var kvp in darkMarks)
            //{
            //    var data = kvp.Value;
            //    if (data.HealingCashedOut)
            //        continue;

            //    NPC target = Main.npc[data.TargetIndex];
            //    if (!target.active)
            //        continue;

            //    int finalDamage = CalculateSwordDarkMarkExplosionDamage(data);
            //    totalHeal += CalculateSwordDarkMarkHealAmount(finalDamage);

            //    data.HealingCashedOut = true;
            //    data.Locked = true; // 狂暴结束后不再继续累积暗刻伤害
            //}

            //if (totalHeal > 0)
            //    Player.Heal(totalHeal);
            Player.Heal(10);
        }
    }
    #endregion

    #region 暗刻数据
    /// <summary>
    /// 暗刻数据 - 记录debuff状态
    /// </summary>
    public class SwordDarkMarkData
    {
        public int TargetIndex;
        public uint StartTime;
        public int Duration;
        public int AccumulatedDamage;
        public int WeaponDamage;
        public bool HealingCashedOut;
        public bool Locked;
    }
    #endregion

    #region 第二把刀弹幕
    /// <summary>
    /// 第二把刀弹幕 - 在玩家位置原地挥动（双倍伤害）
    /// </summary>
    public class SwordSecondBlade : ModProjectile
    {
        public override string Texture => "Luxcinder/Content/Items/BOSS_Booty/NightmareCore/NightmareContract";

        private float swingProgress = 0f;

        private const int Life = 30;
        private const float SwingSpeed = 1.0f / Life;
        private const float SwingRange = MathHelper.Pi; // 挥动弧度

        public override void SetDefaults()
        {
            Projectile.width = 60;
            Projectile.height = 60;
            Projectile.friendly = true;
            Projectile.hostile = false;
            Projectile.DamageType = DamageClass.Melee;
            Projectile.penetrate = -1; // 无限穿透
            Projectile.timeLeft = Life; // 挥动时间
            Projectile.ignoreWater = true;
            Projectile.tileCollide = false;
            Projectile.alpha = 50;
            Projectile.ownerHitCheck = true;
        }

        public override void AI()
        {
            Player owner = Main.player[Projectile.owner];

            // 跟随玩家位置
            Projectile.Center = owner.Center;

            // 挥动进度
            swingProgress += SwingSpeed;

            // 计算挥动角度 (Terraria Y轴朝下)
            float direction = Projectile.ai[0]; // 1 (右) 或 -1 (左)

            // 基准角度: 面向右为0, 面向左为Pi
            float baseAngle = direction > 0 ? 0 : MathHelper.Pi;
            float k = direction > 0 ? 1 : -1;

            // 挥动范围: 从上方开始(-SwingRange/2)挥到下方(+SwingRange/2)
            // Y轴朝下所以正角度是向下的
            float startAngle = baseAngle - k * SwingRange / 2;
            float endAngle = baseAngle + k * SwingRange / 2;

            // 使用正弦插值使挥动更流畅
            float progress = (float)Math.Sin(swingProgress * MathHelper.PiOver2);
            float currentAngle = MathHelper.Lerp(startAngle, endAngle, progress);

            Projectile.rotation = currentAngle;

            // 透明度渐变
            if (swingProgress > 0.7f)
            {
                Projectile.alpha += 15;
            }

            if (swingProgress >= 1f || Projectile.alpha > 255)
                Projectile.Kill();

            // 粒子轨迹
            if (Main.rand.NextBool(2))
            {
                Vector2 dustPos = owner.Center + new Vector2((float)Math.Cos(currentAngle), (float)Math.Sin(currentAngle)) * 30f;
                Dust dust = Dust.NewDustDirect(
                    dustPos,
                    1,
                    1,
                    DustID.Shadowflame,
                    0,
                    0,
                    150,
                    default,
                    1.2f
                );
                dust.noGravity = true;
            }
        }

        public override bool PreDraw(ref Color lightColor)
        {
            // 自定义绘制以实现挥动效果
            Texture2D texture = Terraria.GameContent.TextureAssets.Projectile[Projectile.type].Value;
            Player owner = Main.player[Projectile.owner];

            // 原点设在武器底部中心，这样旋转时会以玩家手部为轴心
            Vector2 origin = new Vector2(texture.Width / 2, texture.Height);
            float scale = 1.2f;
            Color drawColor = new Color(150, 50, 200, 150) * ((255 - Projectile.alpha) / 255f);

            // Terraria贴图默认朝右下45度，需要补偿
            float drawRotation = Projectile.rotation - Projectile.ai[0] switch
            {
                1 => MathHelper.PiOver4,
                -1 => MathHelper.Pi + MathHelper.PiOver4,
                _ => 0f
            };

            // 面向左时翻转贴图
            SpriteEffects effects = Projectile.ai[0] > 0 ? SpriteEffects.None : SpriteEffects.FlipHorizontally;

            Main.EntitySpriteDraw(
                texture,
                owner.Center - Main.screenPosition,
                null,
                drawColor,
                drawRotation,
                origin,
                scale,
                effects,
                0
            );

            return false;
        }

        public override Color? GetAlpha(Color lightColor)
        {
            return new Color(150, 50, 200, 150) * ((255 - Projectile.alpha) / 255f);
        }
    }
    #endregion

    #region 噩梦剑气弹幕
    /// <summary>
    /// 噩梦剑气弹幕 - 狂暴时发射
    /// </summary>
    //public class NightmareContractWave : ModProjectile
    //{
    //    // 使用原版贴图
    //    public override string Texture => "Terraria/Images/Projectile_" + ProjectileID.EnchantedBeam;

    //    public override void SetDefaults()
    //    {
    //        Projectile.width = 32;
    //        Projectile.height = 32;
    //        Projectile.friendly = true;
    //        Projectile.hostile = false;
    //        Projectile.DamageType = DamageClass.Melee;
    //        Projectile.penetrate = 2;
    //        Projectile.timeLeft = 180;
    //        Projectile.ignoreWater = true;
    //        Projectile.tileCollide = true;
    //        Projectile.extraUpdates = 1;
    //    }

    //    public override void AI()
    //    {
    //        // 朝向
    //        Projectile.rotation = Projectile.velocity.ToRotation() + MathHelper.PiOver4;

    //        // 粒子效果
    //        if (Main.rand.NextBool(2))
    //        {
    //            Dust dust = Dust.NewDustDirect(
    //                Projectile.position,
    //                Projectile.width,
    //                Projectile.height,
    //                DustID.Shadowflame,
    //                Projectile.velocity.X * 0.3f,
    //                Projectile.velocity.Y * 0.3f,
    //                100,
    //                default,
    //                1.5f
    //            );
    //            dust.noGravity = true;
    //            dust.velocity *= 0.5f;
    //        }
    //    }

    //    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    //    {
    //        // 给敌人施加暗刻
    //        Player owner = Main.player[Projectile.owner];
    //        var modPlayer = owner.GetModPlayer<NightmareContractPlayer>();
    //        modPlayer.ApplyDarkMark(target, hit.SourceDamage);
    //    }

    //    public override Color? GetAlpha(Color lightColor)
    //    {
    //        // 紫色调的剑气
    //        return new Color(180, 80, 220, 100);
    //    }
    //}
    #endregion 

    #region 全局NPC钩子
    /// <summary>
    /// 全局NPC钩子 - 用于记录暗刻伤害
    /// </summary>
    public class SwordContractGlobalNPC : GlobalNPC
    {
        public override void OnHitByItem(NPC npc, Player player, Item item, NPC.HitInfo hit, int damageDone)
        {
            var modPlayer = player.GetModPlayer<SwordContractPlayer>();
            modPlayer.RecordSwordDarkMarkDamage(npc, damageDone);
        }

        public override void OnHitByProjectile(NPC npc, Projectile projectile, NPC.HitInfo hit, int damageDone)
        {
            if (projectile.owner >= 0 && projectile.owner < Main.maxPlayers)
            {
                Player player = Main.player[projectile.owner];
                var modPlayer = player.GetModPlayer<SwordContractPlayer>();
                modPlayer.RecordSwordDarkMarkDamage(npc, damageDone);
            }
        }
    }
    #endregion
}
