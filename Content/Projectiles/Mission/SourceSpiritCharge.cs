using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Assets.Register;
using System.Reflection.Metadata.Ecma335;

namespace Luxcinder.Content.Projectiles.Mission
{
    /// <summary>
    /// 源灵之弓 - 手持蓄力弹幕：贴在玩家手上，按蓄力进度决定释放强度。
    /// 范本：Content/Items/Weapons/DeadStone.cs 的 DeadStoneHeldProj（手持弹幕全套写法）。
    /// </summary>
    public class SourceSpiritCharge : ModProjectile
    {
        /// <summary>蓄力上限（帧）：72 帧 ≈ 1.2 秒拉满。</summary>
        public const int MaxCharge = 72;

        public override string Texture => "Luxcinder/Common/Empty"; // 空贴图：本体完全程序绘制

        public Player Owner => Main.player[Projectile.owner];

        /// <summary>当前蓄力帧数（0 ~ MaxCharge）。</summary>
        public float ChargeProgress => Projectile.localAI[0];

        /// <summary>归一化蓄力比例（0 ~ 1）。</summary>
        public float ChargeRatio => MathHelper.Clamp(ChargeProgress / MaxCharge, 0f, 1f);

        /// <summary>是否已经拉满（用于音效/光效只触发一次）。</summary>
        private bool FullChargeAnnounced => Projectile.localAI[1] >= 1f;
        public int Mode => (int)Projectile.ai[0];

        /// <summary>一轮几发（三连发）。</summary>
        public const int BurstShots = 3;

        /// <summary>
        /// 一轮内两发之间的间隔（帧）：4 帧。
        /// 对齐原版发条式机枪（Item 434：useTime = 4、reuseDelay = 14、useAnimation = 12）。
        /// </summary>
        public const int BurstInterval = 4;

        /// <summary>
        /// 一轮打完到下一轮开火的冷却（帧）：14 帧（原版发条式机枪的 reuseDelay）。
        /// 三发 ×4 帧 + 14 帧 ≈ 26 帧一轮 ≈ 0.43 秒。
        /// </summary>
        public const int BurstCooldown = 14;

        public const float MinChargeToFire = 0.35f;

        /// <summary>三连发的弹速（比满蓄力的 8 更快）。</summary>
        public const float BurstSpeed = 15f;

        /// <summary>蓄力箭弹速：5 格 / 2 帧 = 5×16 ÷ 2 = 40 像素/帧（恒速，不再随蓄力变化）。</summary>
        public const float ChargeArrowSpeed = 40f;

        /// <summary>
        /// 当前是否还按着"开弓键"（判定松手用）。
        /// 左键三连发看 <see cref="Player.channel"/>；
        /// 右键蓄力<b>不能</b>看 channel —— vanilla 每帧都执行
        /// <c>if (!controlUseItem) channel = false;</c>，
        /// 而右键（alt-use）时 controlUseItem 是 false，channel 从第二帧起就掉，
        /// 蓄力会立刻走"松手"分支、以 0 蓄力开弓。
        /// 右键改看 <see cref="Player.controlUseTile"/>（右键/交互键的按住状态，兼容手柄）。
        /// </summary>
        private bool HoldingUseButton => Mode == 0
            ? Owner.channel
            : Owner.controlUseTile || (Projectile.owner == Main.myPlayer && Main.mouseRight);

        public override void SetDefaults()
        {
            Projectile.width = 40;
            Projectile.height = 40;
            Projectile.friendly = false;
            Projectile.hostile = false;
            Projectile.tileCollide = false;
            Projectile.ignoreWater = true;
            Projectile.penetrate = -1;
            Projectile.netImportant = true; // 联机也要跟手
            Projectile.timeLeft = 2;
            // 三连发初始状态：按下第一帧就打第一发
            // 注意：Projectile.localAI 只有 3 格（Terraria.Projectile.maxAI = 3，下标 0~2），
            // localAI[3] 会 IndexOutOfRange；剩余发数改用同样长度的 ai[1]（ai[0] 已被 Mode 占用）。
            Projectile.localAI[2] = BurstInterval - 1f;
            Projectile.ai[1] = BurstShots;
        }

        public override bool? CanDamage()
        {
            return false; // 手持弹幕不打人
        }


        public override void AI()
        {
            Player owner = Owner;

            // 玩家没了/死了/被缴械 → 直接收弓
            if (!owner.active || owner.dead || owner.noItems || owner.CCed)
            {
                Projectile.Kill();
                return;
            }

            Vector2 aim = Main.MouseWorld - owner.MountedCenter;
            if (aim.LengthSquared() < 0.0001f)
                aim = new Vector2(owner.direction, 0f);
            aim.Normalize();

            //  贴手：每帧续命 + 锁在手上 + 朝鼠标
            owner.itemAnimation = owner.itemTime = 2;
            owner.direction = aim.X >= 0f ? 1 : -1;
            Projectile.timeLeft = 2;
            Projectile.velocity = Vector2.Zero;
            Projectile.Center = owner.MountedCenter + aim * 26f;
            Projectile.rotation = aim.ToRotation();

            // 弓身跟光标：vanilla 只在"开火那一帧"写 itemRotation（Player.cs 的 Shoot 分支），
            // 蓄力期间和三连发的间歇里它会冻在上一发的角度 → 手动每帧刷新，才跟得上鼠标。
            // 朝向公式同 vanilla 链锤：面向左时 +180°，再 Wrap 回 (-π, π]。
            owner.itemRotation = MathHelper.WrapAngle(
                aim.ToRotation() + (owner.direction < 0 ? MathHelper.Pi : 0f));


            if (Mode == 0)
            {
                // localAI[2]：距上一发的帧数
                // ai[1]：本轮剩余发数（0 = 本轮已打完）

                if (Projectile.ai[1] <= 0f)
                {
                    // 上一轮打完了：松手就收弓（不在本轮中途打断，三连发一定打满）
                    if (!HoldingUseButton)
                    {
                        Projectile.Kill();
                        return;
                    }

                    // 还按着：等冷却再开新一轮
                    Projectile.localAI[2]++;
                    if (Projectile.localAI[2] < BurstCooldown)
                        return;

                    // 新一轮：把计时预置到"马上就打"
                    Projectile.localAI[2] = BurstInterval - 1f;
                    Projectile.ai[1] = BurstShots;
                }

                Projectile.localAI[2]++;
                if (Projectile.localAI[2] < BurstInterval)
                    return;

                // 到点：归零 + 打出一发
                Projectile.localAI[2] = 0f;
                Projectile.ai[1]--;
                ReleaseSpiritArrow(aim, 0f, BurstSpeed);
                Lighting.AddLight(Projectile.Center, SourceSpiritColors.Primary.ToVector3() * 0.35f);
                return;
            }

            // 攒力
            Projectile.localAI[0] = MathHelper.Min(ChargeProgress + 1f, MaxCharge);

            // 拉满的瞬间：一次音效 + 一记金色脉冲（只触发一次）
            if (ChargeRatio >= 1f && !FullChargeAnnounced)
            {
                Projectile.localAI[1] = 1f;
                if (Projectile.owner == Main.myPlayer)
                {
                    Terraria.Audio.SoundEngine.PlaySound(SoundID.Item4 with { Pitch = 0.25f, Volume = 0.55f }, Projectile.Center);
                    for (int i = 0; i < 10; i++)
                    {
                        Vector2 dir = Main.rand.NextVector2Unit();
                        Dust burst = Dust.NewDustPerfect(
                            Projectile.Center + dir * Main.rand.NextFloat(6f, 16f),
                            DustID.GoldCoin,
                            dir * Main.rand.NextFloat(1.2f, 3.4f),
                            100,
                            SourceSpiritColors.Soft,
                            Main.rand.NextFloat(0.8f, 1.3f));
                        burst.noGravity = true;
                    }
                }
            }

   
            if (!HoldingUseButton)
            {
                if (Projectile.owner == Main.myPlayer)
                {
                    if (ChargeRatio >= MinChargeToFire)
                    {
                        ReleaseSpiritArrow(aim, ChargeRatio);
                    }
                    else
                    {
                        // 泄力：几粒金尘散掉，不出箭
                        for (int i = 0; i < 4; i++)
                        {
                            Vector2 dir = Main.rand.NextVector2Unit();
                            Dust d = Dust.NewDustPerfect(
                                Projectile.Center + dir * Main.rand.NextFloat(4f, 12f),
                                DustID.GoldCoin,
                                dir * Main.rand.NextFloat(1.2f, 2.6f),
                                100,
                                SourceSpiritColors.Soft,
                                Main.rand.NextFloat(0.5f, 0.9f));
                            d.noGravity = true;
                        }
                    }
                }

                Projectile.Kill();
                return;
            }

            //  蓄力尘：从外圈向手汇聚
            if ((int)Projectile.localAI[0] % 5 == 0)
            {
                Vector2 dir = Main.rand.NextVector2Unit();
                Vector2 spawn = Projectile.Center + dir * Main.rand.NextFloat(14f, 34f);
                Dust d = Dust.NewDustPerfect(
                    spawn,
                    DustID.GoldCoin,
                    (Projectile.Center - spawn) * 0.09f,
                    100,
                    SourceSpiritColors.Soft,
                    Main.rand.NextFloat(0.6f, 1.0f) * (0.5f + 0.5f * ChargeRatio));
                d.noGravity = true;
                d.fadeIn = 0.5f;
            }

            // 蓄力越足，光越亮
            Lighting.AddLight(Projectile.Center,
                SourceSpiritColors.Primary.ToVector3() * (0.25f + 0.75f * ChargeRatio));
        }
        public override bool PreDraw(ref Color lightColor)
        {
            Texture2D flare = LuxTexture.Particle_FusableBall.Value;
            Texture2D orb = LuxTexture.Particle_ShinyOrb.Value;
            Texture2D cross = LuxTexture.Particle_CrossGlow.Value;         
            Texture2D tear = LuxTexture.Particle_SharpTearClean.Value;    
            Texture2D core = LuxTexture.Particle_ShinyOrbHard.Value;      
            if (flare is null || flare.IsDisposed || orb is null || orb.IsDisposed
                || cross is null || cross.IsDisposed
                || tear is null || tear.IsDisposed
                || core is null || core.IsDisposed)
                return false;

            float time = Main.GlobalTimeWrappedHourly;
            Vector2 center = Projectile.Center - Main.screenPosition;

            SpriteBatch sb = Main.spriteBatch;
            sb.End();
            sb.Begin(SpriteSortMode.Deferred, BlendState.Additive, Main.DefaultSamplerState,
                DepthStencilState.None, RasterizerState.CullNone, null, Main.GameViewMatrix.TransformationMatrix);
            if (Mode == 0)
            {
                float flash = Utils.GetLerpValue(3f, 0f, Projectile.localAI[2], true);
                if (flash > 0f)
                {
                    float ang = Projectile.rotation;
                    Vector2 muzzle = center + ang.ToRotationVector2() * 10f;
                    float env = flash * flash;         // 平方衰减：亮一下就灭
                    float grow = 0.75f + 0.5f * flash; // 刚开火时最大

                    //  前向锥：拉长的柔光，给"朝哪打"的方向感
                    sb.Draw(tear, muzzle, null,
                        SourceSpiritColors.Primary * (0.55f * env),
                        ang, tear.Size() * 0.5f,
                        new Vector2(0.22f, 0.07f) * grow, SpriteEffects.None, 0f);

                    //  十字眩光：枪口爆闪主体（和蓄力光球完全不同的形状）
                    sb.Draw(cross, muzzle, null,
                        SourceSpiritColors.Core * (0.85f * env),
                        ang + flash * 0.5f, cross.Size() * 0.5f,
                        0.055f * grow, SpriteEffects.None, 0f);

                    //  硬白芯：中心最亮的一点
                    sb.Draw(core, muzzle, null,
                        Color.White * (0.95f * env),
                        0f, core.Size() * 0.5f,
                        0.30f * grow, SpriteEffects.None, 0f);
                }

                RestoreSpriteBatch(sb);
                return false;
            }

            float ratio = ChargeRatio;
            float pulse = 1f + MathF.Sin(time * 8f) * (0.05f + 0.05f * ratio);

            // 外层金光球：0.10 → 0.35
            float scale = MathHelper.Lerp(0.10f, 0.35f, ratio) * pulse;
            sb.Draw(flare, center, null,
                SourceSpiritColors.Primary * (0.45f + 0.40f * ratio),
                0f, flare.Size() * 0.5f, scale, SpriteEffects.None, 0f);

            // 内层白芯
            sb.Draw(flare, center, null,
                SourceSpiritColors.Core * (0.30f + 0.45f * ratio),
                0f, flare.Size() * 0.5f, scale * 0.55f, SpriteEffects.None, 0f);

            // 环绕光点：半径随蓄力扩大
            const int OrbCount = 5;
            for (int i = 0; i < OrbCount; i++)
            {
                float ang = time * 2f + MathHelper.TwoPi * i / OrbCount;
                float radius = MathHelper.Lerp(13f, 30f, ratio);
                Vector2 p = center + ang.ToRotationVector2() * radius;
                float s = MathHelper.Lerp(0.16f, 0.34f, ratio) * (0.85f + 0.15f * MathF.Sin(time * 6f + i));
                sb.Draw(orb, p, null,
                    SourceSpiritColors.Soft * (0.55f + 0.35f * ratio),
                    ang, orb.Size() * 0.5f, s, SpriteEffects.None, 0f);
            }

            RestoreSpriteBatch(sb);
            return false; // 不画空贴图
        }

        /// <summary>把 SpriteBatch 还原成泰拉瑞亚默认的写实混合批次。</summary>
        private static void RestoreSpriteBatch(SpriteBatch sb)
        {
            sb.End();
            sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
                DepthStencilState.None, RasterizerState.CullNone, null, Main.GameViewMatrix.TransformationMatrix);
        }

        /// <summary>
        /// 松手结算。蓄力倍率只在这里乘一次：
        /// 伤害 1x → 2.5x，弹速固定 40 像素/帧（5 格 / 2 帧）。
        /// 三连发传 <paramref name="speedOverride"/> 覆盖弹速（BurstSpeed），不吃蓄力倍率。
        /// </summary>
        private void ReleaseSpiritArrow(Vector2 aim, float charge, float speedOverride = 0f)
        {
            int dmg = (int)(Projectile.damage * MathHelper.Lerp(1f, 2.5f, charge));
            float speed = speedOverride > 0f ? speedOverride : ChargeArrowSpeed;

            Projectile.NewProjectile(
                Projectile.GetSource_FromThis(),
                Projectile.Center,
                aim * speed * 0.5f, // SourceSpiritArrow.extraUpdates = 1：每帧 2 步，速度折半传入
                ModContent.ProjectileType<SourceSpiritArrow>(),
                dmg,
                Projectile.knockBack,
                Projectile.owner,
                ai0: charge);
        }
    }
}
