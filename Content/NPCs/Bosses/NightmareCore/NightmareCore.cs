using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.Audio;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using Luxcinder.Content.NPCs;
using Luxcinder.Content.Items.Mission;
using System.Globalization;
using Spine;

namespace Luxcinder.Content.NPCs.Bosses.NightmareCore
{
    // [AutoloadBossHead] // 临时禁用：头部贴图文件损坏（460 B）
    public class NightmareCore : ModNPC
    {
        #region Enums & State Management

        /// <summary>
        /// Boss 的主要状态
        /// </summary>
        public enum BossState
        {
            Spawning, // 出生
            Phase1,   // 第一阶段
            Phase2,   // 第二阶段
            Dying,    // 死亡
        }

        /// <summary>
        /// 第一阶段的具体行为
        /// </summary>
        public enum Phase1Action
        {
            Chasing,        // 追逐玩家（当距离过远时）
            AimingLeft,     // 在左侧瞄准射击
            AimingRight,    // 在右侧瞄准射击
            BeforeSummon,   // 召唤前的准备（减速）
            Summoning,      // 召唤仆从并冲刺
            Marching,       // 移动调整（撤退/游走）
            PrepareSummon,   // 准备进入召唤状态（远离玩家）
            FiringLaser,      // 发射光束
        }

        /// <summary>
        /// 第二阶段的具体行为
        /// </summary>
        public enum Phase2Action
        {
            Targeting,      // 寻找目标并准备跳跃下砸
            Chasing,        // 隐身追逐（当距离过远时）
            Slamming,       // 下砸攻击
            AdjustingSlam,  // 下砸前的水平位置调整
            BeforeSlam,     // 下砸前的短暂滞空
            Encircling,     // 环绕玩家并在周围生成幻影
            Sniping,        // 狙击模式
            Marching,       // 阶段切换间的移动调整
        }

        // 使用属性封装 ai 数组，提高代码可读性

        /// <summary>
        /// ai[0]: Boss 的主要状态 <see cref="BossState"/>
        /// </summary>
        private BossState CurrentState
        {
            get => (BossState)NPC.ai[0];
            set => NPC.ai[0] = (float)value;
        }

        /// <summary>
        /// ai[1]: 第一阶段子状态 <see cref="Phase1Action"/>
        /// </summary>
        private Phase1Action P1Action
        {
            get => (Phase1Action)NPC.ai[1];
            set => NPC.ai[1] = (float)value;
        }

        /// <summary>
        /// ai[1]: 第二阶段子状态 <see cref="Phase2Action"/>
        /// </summary>
        private Phase2Action P2Action
        {
            get => (Phase2Action)NPC.ai[1];
            set => NPC.ai[1] = (float)value;
        }

        /// <summary>
        /// ai[2]: 累计受到的伤害，用于触发特殊机制
        /// </summary>
        private int DamageTaken
        {
            get => (int)NPC.ai[2];
            set => NPC.ai[2] = value;
        }

        /// <summary>
        /// ai[3]: 通用计时器
        /// </summary>
        private int Timer
        {
            get => (int)NPC.ai[3];
            set => NPC.ai[3] = value;
        }
        #endregion

        #region Constants & Static Fields

        public int BGM => MusicLoader.GetMusicSlot(Mod, "Assets/Music/Boss/Blood/FoulAbyssEcho");
        public static SoundStyle ShootSound = new SoundStyle("Luxcinder/Assets/Sounds/Custom/NightmareCoreShoot");
        public static SoundStyle BornSound = new SoundStyle("Luxcinder/Assets/Sounds/Custom/NightmareCoreBorn");
        public static SoundStyle HitSound = new SoundStyle("Luxcinder/Assets/Sounds/Custom/NightmareCoreHurt");
        public static SoundStyle DeathSound = new SoundStyle("Luxcinder/Assets/Sounds/Custom/NightmareCoreDie");

        public const int FrameCount = 4;
        public const int Width = 242;
        public const int Height = 192;

        // Phase 1 常量
        private const float Phase1AimingSpeed = 6.0f;
        private const float Phase1ChaseSpeed = 19.0f;
        private const float Phase1ChaseLerp = 0.037f;
        private const float Phase1ChaseDistStart = 850f;
        private const float Phase1ChaseDistEnd = 320f;
        private const float Phase1SummonChargeSpeed = 16.0f;

        // Phase 2 常量
        private const int Phase2TeleportFadeOutTime = 30;
        private const int Phase2TeleportFadeInTime = 60;
        private const float Phase2SnipeBulletSpeed = 13.0f;
        private const float Phase2MaxFallSpeed = 20.0f;
        private const float Phase2SlamGravity = 0.8f;

        // 伤害阈值比例
        private const float DamageThresholdRatio = 0.1f;

        public static int SpitDamage => NPCUtils.CalculateProjectileDamage(70, 120, 180);

        #endregion

        #region Initialization

        public override void SetStaticDefaults()
        {
            Main.npcFrameCount[Type] = FrameCount;
        }

        public override void SetDefaults()
        {
            NPC.width = Width;
            NPC.height = Height;
            NPC.defense = 10;
            NPC.knockBackResist = 0f;
            NPC.value = Item.buyPrice(0, 3, 0, 0);
            NPC.boss = true;
            NPC.noGravity = true;
            NPC.noTileCollide = true;
            NPC.netAlways = true;
            NPC.aiStyle = -1;
            NPC.alpha = 255;
            NPC.damage = 28;
            NPC.lifeMax = 11000;

            NPC.HitSound = HitSound;
            NPC.DeathSound = DeathSound;

            Music = BGM;

            CurrentState = BossState.Spawning;
        }

        public override void ApplyDifficultyAndPlayerScaling(int numPlayers, float balance, float bossAdjustment)
        {
            if (Main.masterMode)
            {
                NPC.damage = 180;
                NPC.lifeMax = 20000 * (int)(1 + balance * Math.Log2(numPlayers));
            }
            else if (Main.expertMode)
            {
                NPC.damage = 120;
                NPC.lifeMax = 17500 * (int)(1 + balance * Math.Log2(numPlayers));
            }
        }
        #endregion

        #region Core AI & Frame

        public override void FindFrame(int frameHeight)
        {
            ++NPC.frameCounter;
            if (NPC.frameCounter >= 10)
            {
                NPC.frameCounter = 0;
                NPC.frame.Y = (NPC.frame.Y + frameHeight) % (frameHeight * FrameCount);
            }
        }

        public override void AI()
        {
            HandleCommonAI();

            switch (CurrentState)
            {
                case BossState.Spawning:
                    HandleSpawning();
                    break;
                case BossState.Phase1:
                    HandlePhase1();
                    break;
                case BossState.Phase2:
                    HandlePhase2();
                    break;
            }
        }


        public override bool CanHitPlayer(Player target, ref int cooldownSlot)
        {
            // 出生阶段不可造成伤害
            return CurrentState != BossState.Spawning && base.CanHitPlayer(target, ref cooldownSlot);
        }

        #endregion

        #region Phase Logic
        /// <summary>
        /// 处理共同 AI 逻辑
        /// </summary>
        private void HandleCommonAI()
        {
            ++Timer;
            var angle = Math.Atan2(NPC.velocity.X, 21.0);
            NPC.rotation = MathHelper.Lerp(NPC.rotation, (float)angle, 0.05f);
        }

        /// <summary>
        /// 处理出生阶段逻辑
        /// </summary>
        private void HandleSpawning()
        {
            NPCUtils.TargetIfRequired(this);
            var player = NPCUtils.GetTargetPlayer(NPC.target);
            if (player != null)
            {
                var pos = player.Center;
                pos.Y -= 270;
                NPC.Center = pos;
            }

            if (NPC.alpha > 0)
            {
                NPC.alpha -= 4;
            }
            else
            {
                NPC.alpha = 0;
                CurrentState = BossState.Phase1;
                P1Action = Phase1Action.AimingLeft;
                DamageTaken = 0;
                NPC.netUpdate = true;
                NPCUtils.PlaySound(this, BornSound);
            }
        }

        /// <summary>
        /// 处理第一阶段逻辑
        /// </summary>
        private void HandlePhase1()
        {
            // 半血进入二阶段
            if (NPC.life <= NPC.lifeMax * 0.5)
            {
                CurrentState = BossState.Phase2;
                P2Action = Phase2Action.Targeting;
                Timer = 0;
                NPC.noGravity = false;
                NPC.noTileCollide = false;
                NPC.netUpdate = true;
                return;
            }

            NPCUtils.TargetIfRequired(this);
            var target = NPCUtils.GetTargetPlayer(NPC.target);
            var speed = NPC.velocity.Length();

            // 如果没有目标，飞离屏幕
            if (!NPC.HasValidTarget)
            {
                speed = Math.Max(25.0f, speed + 1.0f);
                NPC.velocity = NPC.velocity.SafeNormalize(Vector2.UnitX) * speed;
                return;
            }

            var toTarget = target.Center - NPC.Center;
            var dist = toTarget.Length();
            var direction = toTarget.SafeNormalize(Vector2.Zero);
            var velocityDirection = NPC.velocity.SafeNormalize(Vector2.UnitX);

            // 距离过远强制进入追逐模式
            if (dist > Phase1ChaseDistStart && (P1Action == Phase1Action.AimingLeft || P1Action == Phase1Action.AimingRight))
            {
                P1Action = Phase1Action.Chasing;
                if (Main.netMode != NetmodeID.MultiplayerClient)
                {
                    for (int i = 0; i < 3; ++i)
                    {
                        var projtl = Projectile.NewProjectileDirect(NPC.GetSource_FromAI(), NPC.Center, direction.RotateRandom(0.09) * 14.0f, ModContent.ProjectileType<NightmareSpit>(), SpitDamage, 0.5f);
                        projtl.netUpdate = true;
                    }
                }
                NPC.netUpdate = true;
            }
            // 距离足够近，结束追逐，随机选择射击位置
            else if (dist <= Phase1ChaseDistEnd && P1Action == Phase1Action.Chasing)
            {
                NPCUtils.ForceSyncNPCWithAction(NPC.whoAmI, () =>
                {
                    P1Action = Main.rand.NextBool() ? Phase1Action.AimingLeft : Phase1Action.AimingRight;
                });
            }

            // 累计伤害达到阈值，生成 DazedGrasp
            if (DamageTaken >= NPC.lifeMax * DamageThresholdRatio)
            {
                var grasp = NPC.NewNPCDirect(NPC.GetSource_FromAI(), (int)target.Center.X, (int)target.Center.Y + 1000,
                    ModContent.NPCType<DazedGrasp>());
                grasp.netUpdate = true;
                DamageTaken = 0;
            }

            switch (P1Action)
            {
                case Phase1Action.Chasing:
                    var dest = target.Center;
                    dest.Y -= 270;
                    NPC.velocity = Vector2.Lerp(NPC.velocity, (dest - NPC.Center).SafeNormalize(Vector2.Zero) * Phase1ChaseSpeed, Phase1ChaseLerp);
                    break;

                case Phase1Action.PrepareSummon:
                    // 靠近目标时减速
                    if (dist < 320.0f)
                    {
                        NPC.velocity = Vector2.Lerp(NPC.velocity, -direction * 15.0f, 0.05f);
                    }
                    // 准备完毕，进入召唤前摇
                    else
                    {
                        P1Action = Phase1Action.BeforeSummon;
                        Timer = 0;
                        NPC.netUpdate = true;
                    }
                    break;

                case Phase1Action.AimingRight:
                case Phase1Action.AimingLeft:
                    // 处于合适角度且时间满足，进行射击
                    if (Math.Abs(direction.AngleFrom(Vector2.UnitY)) < 1.4f && Timer > 150)
                    {
                        NPCUtils.PlaySound(this, ShootSound);
                        if (Main.netMode != NetmodeID.MultiplayerClient)
                        {
                            // 1/3 的概率发射光波
                            if (Main.rand.NextBool(3))
                            {
                                NPCUtils.ForceSyncNPCWithAction(NPC.whoAmI, () =>
                                {
                                    P1Action = Phase1Action.FiringLaser;
                                    Timer = 0;

                                });
                                goto AfterAimed;
                            }
                            // 发射弹幕
                            else
                            {
                                // 大师模式下弹幕更多更密集
                                int n = Main.masterMode ? 2 : 1;
                                float f = Main.masterMode ? 0.07f : 0.7f;
                                for (int i = -n; i <= n; ++i)
                                {
                                    var projtl = Projectile.NewProjectileDirect(NPC.GetSource_FromAI(), NPC.Center, direction.RotatedBy(i * f) * 7.0f, ModContent.ProjectileType<NightmareSpit>(), SpitDamage, 0.5f);
                                    projtl.netUpdate = true;
                                }
                            }
                        }

                        // 状态切换
                        NPCUtils.ForceSyncNPCWithAction(NPC.whoAmI, () =>
                        {
                            if (Main.rand.NextBool(2))
                            {
                                P1Action = P1Action == Phase1Action.AimingLeft ? Phase1Action.AimingRight : Phase1Action.AimingLeft;
                            }
                            else
                            {
                                P1Action = Phase1Action.PrepareSummon;
                            }
                            Timer = 0;
                        });
                    AfterAimed:
                        ;
                    }
                    else if (Timer < 200)
                    {
                        // 移动到目标上方偏移位置
                        var hoverPos = target.Center;
                        hoverPos.Y -= 300;
                        if (P1Action == Phase1Action.AimingLeft)
                        {
                            hoverPos.X -= 400;
                        }
                        else
                        {
                            hoverPos.X += 400;
                        }

                        var acc = (hoverPos - NPC.Center).SafeNormalize(Vector2.Zero) * 0.55f;
                        NPC.velocity += acc;
                        // 包含由于正弦波动产生的位移
                        NPC.velocity = NPC.velocity.SafeNormalize(Vector2.Zero) * Math.Min(NPC.velocity.Length(), Phase1AimingSpeed)
                                       + 0.1f * new Vector2((float)Math.Sin(Timer / 120.0), (float)Math.Sin(Timer / 120.0 + 0.2));
                    }
                    else
                    {
                        // 没能锁定玩家，发射光波
                        NPCUtils.ForceSyncNPCWithAction(NPC.whoAmI, () =>
                        {
                            P1Action = Phase1Action.FiringLaser;
                            Timer = 0;
                        });
                    }
                    break;

                case Phase1Action.BeforeSummon:
                    {
                        // 减速直到几乎停止
                        var resFromVel = -velocityDirection * Math.Min(speed, 0.6f);
                        NPC.velocity += resFromVel;
                        if (NPC.velocity.Length() < 1E-2f)
                        {
                            P1Action = Phase1Action.Summoning;
                            Timer = 0;
                            NPC.netUpdate = true;
                        }
                        break;
                    }

                case Phase1Action.Summoning:
                    {
                        const int ticksToCharge = 45;
                        const int ticksToBoost = 20;

                        // 蓄力后退
                        if (Timer < ticksToCharge)
                        {
                            var k = 1 / (float)ticksToCharge * Math.PI;
                            var acc = direction * (float)(-55.0f * k * k * Math.Cos(Timer * k));
                            NPC.velocity += acc;
                        }
                        // 冲刺
                        else if (Timer < ticksToCharge + ticksToBoost)
                        {
                            if (Timer == ticksToCharge)
                            {
                                var p = Projectile.NewProjectileDirect(NPC.GetSource_FromAI(), NPC.Center,
                                    Vector2.Zero, ModContent.ProjectileType<NightmareAfterimage>(), 0, 0);
                                p.netUpdate = true;
                            }
                            var acc = direction * Phase1SummonChargeSpeed / ticksToBoost;
                            NPC.velocity += acc;
                        }
                        // 召唤与发射
                        else
                        {
                            SoundEngine.PlaySound(SoundID.Roar, NPC.Center);
                            SummonMinions();
                            if (Main.netMode != NetmodeID.MultiplayerClient)
                            {
                                // 大师模式下发射更多子弹
                                int n = Main.masterMode ? 3 : 2;
                                float f = Main.masterMode ? 0.7853f : 1.0417f;
                                for (int i = -n; i <= n; ++i)
                                {
                                    if (i == 0)
                                    {
                                        continue;
                                    }
                                    var projtl = Projectile.NewProjectileDirect(NPC.GetSource_FromAI(), NPC.Center, velocityDirection.RotatedBy(i * f) * 7.0f, ModContent.ProjectileType<NightmareSpit>(), SpitDamage, 0.5f);
                                    projtl.netUpdate = true;
                                }
                            }

                            NPCUtils.PlaySound(this, ShootSound);
                            P1Action = Phase1Action.Marching;
                            Timer = 0;
                            NPC.netUpdate = true;
                        }
                        break;
                    }

                case Phase1Action.Marching:
                    {
                        var angle = velocityDirection.AngleFrom(direction);
                        var marchingDustVelocity = Main.rand.NextVector2Circular(0.5f, 0.5f);
                        marchingDustVelocity += velocityDirection;
                        for (int i = 0; i < 3; ++i)
                        {
                            Dust.NewDustDirect(NPC.position, NPC.width, NPC.height, DustID.Corruption, marchingDustVelocity.X, marchingDustVelocity.Y);
                        }

                        // 减速并切换回射击状态
                        if (speed <= Phase1AimingSpeed)
                        {
                            P1Action = direction.X > 0 ? Phase1Action.AimingLeft : Phase1Action.AimingRight;
                            Timer = 0;
                            NPC.netUpdate = true;
                        }
                        else if (Timer >= 35)
                        {
                            NPC.velocity = Math.Max(speed - 0.45f, 1E-5f) * velocityDirection;
                        }
                        break;
                    }
                case Phase1Action.FiringLaser:
                    {
                        var right = toTarget.SafeNormalize(Vector2.UnitX);
                        var up = 1.8f * new Vector2(right.Y, -right.X);
                        const int num = 12;
                        const float beamSpeed = 4.5f;
                        const float expansionSpeed = 1.2f;
                        for (int j = 0; j < num; ++j)
                        {
                            var angle = j * MathUtils.PI2 / num;
                            var velocity = beamSpeed * right + right * expansionSpeed * (float)Math.Cos(angle) + up * expansionSpeed * (float)Math.Sin(angle);
                            var proj = Projectile.NewProjectileDirect(NPC.GetSource_FromAI(), NPC.Center, velocity, ModContent.ProjectileType<NightmareSpit>(), SpitDamage, 0.0f, ai0: 1.0f);
                            proj.netUpdate = true;
                        }

                        NPCUtils.ForceSyncNPCWithAction(NPC.whoAmI, () =>
                        {
                            Timer = 0;
                            P1Action = Phase1Action.PrepareSummon;
                        });
                        break;
                    }
            }
            // 生成环境粒子
            var dustVelocity = Main.rand.NextVector2Circular(0.5f, 0.5f);
            Dust.NewDustDirect(NPC.position, NPC.width, NPC.height, DustID.Corruption, dustVelocity.X, dustVelocity.Y);
        }

        private void SummonMinions()
        {
            // 3/10(普通), 4/5 (专家) 概率召唤小兵
            if (Main.netMode != NetmodeID.MultiplayerClient && ((Main.expertMode && Main.rand.NextBool(4, 5)) || Main.rand.NextBool(3, 10)))
            {
                int weight = Main.masterMode ? 4 : Main.expertMode ? 3 : 2;
                var minions = new[]
                {
                    (NPCID.DevourerHead, 2),
                    // 必须有一个权重为 1 的小兵
                    (NPCID.EaterofSouls, 1)
                };
                while (weight > 0)
                {
                    var idx = Main.rand.Next(minions.Length);
                    while (minions[idx].Item2 > weight)
                    {
                        idx = (idx + 1) % minions.Length;
                    }
                    var npc = NPC.NewNPCDirect(NPC.GetSource_FromAI(), NPC.Center + Main.rand.NextVector2Circular(24.0f, 24.0f), minions[idx].Item1);
                    npc.netUpdate = true;
                    weight -= minions[idx].Item2;
                }
            }
        }

        private bool _onGroundBefore = false;
        private int _numPhantoms = 0;

        /// <summary>
        /// 处理第二阶段逻辑
        /// </summary>
        private void HandlePhase2()
        {
            NPCUtils.TargetIfRequired(this);
            var target = NPCUtils.GetTargetPlayer(NPC.target);
            var speed = NPC.velocity.Length();

            if (!NPC.HasValidTarget)
            {
                NPC.noTileCollide = true;
                NPC.noGravity = false;
                return;
            }
            else
            {
                NPC.noTileCollide = false;
            }

            var direction = (target.Center - NPC.Center).SafeNormalize(Vector2.Zero);
            var dist = (target.Center - NPC.Center).Length();

            // 距离过远或高度差过大，进入隐身追逐
            if ((dist > 2000.0f || NPC.Center.Y >= target.Center.Y + 700.0f) && P2Action != Phase2Action.Chasing)
            {
                P2Action = Phase2Action.Chasing;
                Timer = 0;
                NPC.netUpdate = true;
            }

            // 下砸落地粒子效果
            if (Main.netMode != NetmodeID.Server)
            {
                if (!_onGroundBefore && NPC.collideY && NPC.oldVelocity.Y > 3.0f)
                {
                    var numDusts = (int)Math.Min(Math.Pow(Math.Max(NPC.oldVelocity.Y - 7, 0.0) + 3, 2), 100);
                    for (int i = 0; i < numDusts; ++i)
                    {
                        Dust.NewDustDirect(NPC.position, NPC.width, NPC.height, DustID.CorruptSpray, NPC.velocity.X, -NPC.velocity.Y);
                    }
                }
            }

            // 累计伤害达标，生成幻影
            if (DamageTaken > NPC.lifeMax * DamageThresholdRatio)
            {
                DamageTaken = 0;
                NPC.netUpdate = true;

                if (_numPhantoms < 4)
                {
                    var phantom = NPC.NewNPCDirect(NPC.GetSource_FromAI(), NPC.Center,
                        ModContent.NPCType<NightmarePhantom>(),
                        NPC.whoAmI, NPC.whoAmI, _numPhantoms);
                    phantom.netUpdate = true;
                    ++_numPhantoms;
                }
            }

            switch (P2Action)
            {
                case Phase2Action.Targeting:
                    {
                        NPC.noGravity = false;
                        NPC.noTileCollide = false;

                        var collisionTest = Collision.TileCollision(NPC.position, 16.0f * Vector2.UnitY, NPC.width, NPC.height, false, false);

                        bool collideY = collisionTest.Y < 16.0f;

                        // 刹车
                        if (collideY)
                        {
                            NPC.velocity.X = Math.Sign(NPC.velocity.X) * Math.Min(0.0f, Math.Abs(NPC.velocity.X) - 0.4f);
                        }
                        else
                        {
                            NPC.velocity.X = Math.Sign(NPC.velocity.X) * Math.Min(0.0f, Math.Abs(NPC.velocity.X) - 0.2f);
                        }

                        // 准备起跳下砸
                        if ((collideY && Timer > 100) || Timer > 240)
                        {
                            var heightDiff = Math.Max(0.0f, NPC.Center.Y - target.Center.Y);
                            // 根据高度差决定跳跃力度
                            if (heightDiff < 200.0f)
                            {
                                NPC.velocity.Y = -16.0f;
                            }
                            else if (heightDiff < 400.0f)
                            {
                                NPC.velocity.Y = -20.0f;
                            }
                            else
                            {
                                NPC.velocity.Y = -24.0f;
                            }
                            NPC.noTileCollide = true;
                            P2Action = Phase2Action.BeforeSlam;
                            Timer = 0;
                            NPC.netUpdate = true;
                        }
                        break;
                    }

                case Phase2Action.BeforeSlam:
                    NPC.noTileCollide = true;
                    NPC.noGravity = false;
                    // 到达跳跃顶端（Y速度转正）
                    if (NPC.velocity.Y > 0.0)
                    {
                        NPC.velocity.Y = 0.0f;
                        var xDist = Math.Abs(target.Center.X - NPC.Center.X);
                        // 如果水平距离不足，先调整位置
                        if (xDist > 60.0f)
                        {
                            P2Action = Phase2Action.AdjustingSlam;
                        }
                        else
                        {
                            P2Action = Phase2Action.Slamming;
                        }
                        Timer = 0;
                        NPC.netUpdate = true;
                    }
                    break;

                case Phase2Action.AdjustingSlam:
                    NPC.noGravity = true;
                    NPC.noTileCollide = true;
                    var toTargetX = target.Center.X - NPC.Center.X;
                    // 快速水平移动对齐玩家
                    NPC.velocity.X = Math.Sign(toTargetX) * Math.Min(Math.Abs(toTargetX), 16.34f);
                    if (Math.Abs(toTargetX) < 10.0f)
                    {
                        P2Action = Phase2Action.Slamming;
                        Timer = 0;
                        NPC.netUpdate = true;
                    }
                    break;

                case Phase2Action.Chasing:
                    // 隐身并瞬移
                    if (Timer < Phase2TeleportFadeOutTime)
                    {
                        NPC.alpha = Math.Min(255, NPC.alpha + 255 / (Phase2TeleportFadeOutTime - 1));
                    }
                    else if (Timer < Phase2TeleportFadeOutTime + Phase2TeleportFadeInTime)
                    {
                        var targetPos = target.Center;
                        targetPos.Y -= 270.0f;
                        NPC.Center = targetPos;
                        NPC.alpha = Math.Max(0, NPC.alpha - 255 / (Phase2TeleportFadeInTime - 1));
                    }
                    else
                    {
                        P2Action = Phase2Action.Slamming;
                        Timer = 0;
                        NPC.netUpdate = true;

                        if (Main.netMode != NetmodeID.Server)
                        {
                            for (int i = 0; i < 23; ++i)
                            {
                                var v = Main.rand.NextVector2Circular(5.0f, 5.0f);
                                Dust.NewDustDirect(NPC.position, NPC.width, NPC.height, DustID.CorruptSpray, v.X, v.Y);
                            }
                        }
                    }
                    break;

                case Phase2Action.Slamming:
                    const int TicksToPrepare = 30;
                    NPC.velocity.X = 0;
                    NPC.noGravity = true;
                    NPC.noTileCollide = true;
                    if (Timer == 1)
                    {
                        NPCUtils.PlaySound(this, SoundID.Roar);
                    }
                    else if (Timer < TicksToPrepare)
                    {
                        // 悬停震动
                        const float k = (float)(1 / (double)TicksToPrepare * Math.PI);
                        NPC.velocity.Y = -100.0f * k * (float)Math.Cos(Timer * k);
                    }
                    else
                    {
                        // 下坠
                        NPC.velocity.Y += Phase2SlamGravity;
                        NPC.velocity.Y = Math.Min(NPC.velocity.Y, Phase2MaxFallSpeed);

                        // 接近目标高度时开启碰撞检测
                        if (NPC.position.Y + NPC.height + NPC.velocity.Y >= target.Center.Y + 2.0f)
                        {
                            NPC.noTileCollide = false;
                        }
                        else
                        {
                            NPC.noTileCollide = true;
                        }

                        bool collideY =
    Math.Abs(Collision.TileCollision(NPC.position, NPC.velocity, NPC.width, NPC.height, false, false).Y)
    < Math.Abs(NPC.velocity.Y);

                        if (collideY || Timer > 120)
                        {
                            P2Action = Phase2Action.Encircling;
                            Timer = 0;
                            NPC.netUpdate = true;
                        }
                    }
                    break;

                case Phase2Action.Encircling:
                    NPC.noTileCollide = false;
                    NPC.noGravity = false;
                    if (Timer == 105)
                    {
                        P2Action = Phase2Action.Sniping;
                        Timer = 0;
                        NPCUtils.ForceSyncNPC(NPC.whoAmI);
                    }
                    break;

                case Phase2Action.Sniping:
                    NPC.noTileCollide = false;
                    NPC.noGravity = false;
                    if (Timer == 89)
                    {
                        var projtl = Projectile.NewProjectileDirect(NPC.GetSource_FromAI(), NPC.Center, direction * Phase2SnipeBulletSpeed, ModContent.ProjectileType<NightmareSpit>(), SpitDamage, 0.5f);
                        projtl.netUpdate = true;

                        P2Action = Phase2Action.Marching;
                        Timer = 0;
                        NPC.netUpdate = true;
                    }
                    break;

                case Phase2Action.Marching:
                    NPC.noTileCollide = true;
                    NPC.noGravity = true;
                    // 短暂的冲刺调整
                    if (Timer == 15)
                    {
                        NPC.velocity = direction * 2.0f;
                    }
                    else if (15 < Timer && Timer < 45)
                    {
                        NPC.velocity = NPC.velocity.SafeNormalize(Vector2.Zero) * Math.Min(NPC.velocity.Length() + 2.0f, 21.0f);
                    }
                    else if (Timer == 50)
                    {
                        P2Action = Phase2Action.Targeting;
                        Timer = 0;
                        NPC.netUpdate = true;
                    }
                    break;
            }
            _onGroundBefore = NPC.collideY;
        }

        #endregion

        #region Events

        private void onHit()
        {
            // 受击时概率切换回准备状态
            if (CurrentState == BossState.Phase1 && (P1Action == Phase1Action.AimingLeft || P1Action == Phase1Action.AimingRight))
            {
                NPCUtils.ForceSyncNPCWithAction(NPC.whoAmI, () =>
                {
                    if (Main.rand.NextBool(15))
                    {
                        P1Action = Phase1Action.PrepareSummon;
                    }
                });
            }
        }

        public override void HitEffect(NPC.HitInfo hit)
        {
            DamageTaken += hit.Damage;
            onHit();
        }

        public override void OnKill()
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
                return;

            LuxcinderWorld.downedNightmareCore = true;

            // 阶段 4 对话里提到的“古老吊坠”：由 Boss 掉落，后续去微光湖净化并归还。
            Item.NewItem(NPC.GetSource_Loot(), NPC.getRect(), ModContent.ItemType<Lostancientpendant>(), 1);

            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.WorldData);
        }
        #endregion
    }
}
