using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.Audio;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using Luxcinder.Content.NPCs;
using Luxcinder.Content.NPCs.Bosses.NightmareCore.LinkedEntities;
using Luxcinder.Content.Projectiles.Bosses.NightmareCore;
using Luxcinder.Content.Items.Mission;
using System.Globalization;
using Spine;

namespace Luxcinder.Content.NPCs.Bosses.NightmareCore
{
    // [AutoloadBossHead] // 涓存椂绂佺敤锛氬ご閮ㄨ创鍥炬枃浠舵崯鍧忥紙460 B锛?
    public class NightmareCore : ModNPC
    {
        #region Enums & State Management

        /// <summary>
        /// Boss 鐨勪富瑕佺姸鎬?
        /// </summary>
        public enum BossState
        {
            Spawning, // 鍑虹敓
            Phase1,   // 绗竴闃舵
            Phase2,   // 绗簩闃舵
            Dying,    // 姝讳骸
        }

        /// <summary>
        /// 绗竴闃舵鐨勫叿浣撹涓?
        /// </summary>
        public enum Phase1Action
        {
            Chasing,        // 杩介€愮帺瀹讹紙褰撹窛绂昏繃杩滄椂锛?
            AimingLeft,     // 鍦ㄥ乏渚х瀯鍑嗗皠鍑?
            AimingRight,    // 鍦ㄥ彸渚х瀯鍑嗗皠鍑?
            BeforeSummon,   // 鍙敜鍓嶇殑鍑嗗锛堝噺閫燂級
            Summoning,      // 鍙敜浠嗕粠骞跺啿鍒?
            Marching,       // 绉诲姩璋冩暣锛堟挙閫€/娓歌蛋锛?
            PrepareSummon,   // 鍑嗗杩涘叆鍙敜鐘舵€侊紙杩滅鐜╁锛?
            FiringLaser,      // 鍙戝皠鍏夋潫
        }

        /// <summary>
        /// 绗簩闃舵鐨勫叿浣撹涓?
        /// </summary>
        public enum Phase2Action
        {
            Targeting,      // 瀵绘壘鐩爣骞跺噯澶囪烦璺冧笅鐮?
            Chasing,        // 闅愯韩杩介€愶紙褰撹窛绂昏繃杩滄椂锛?
            Slamming,       // 涓嬬牳鏀诲嚮
            AdjustingSlam,  // 涓嬬牳鍓嶇殑姘村钩浣嶇疆璋冩暣
            BeforeSlam,     // 涓嬬牳鍓嶇殑鐭殏婊炵┖
            Encircling,     // 鐜粫鐜╁骞跺湪鍛ㄥ洿鐢熸垚骞诲奖
            Sniping,        // 鐙欏嚮妯″紡
            Marching,       // 闃舵鍒囨崲闂寸殑绉诲姩璋冩暣
        }

        // 浣跨敤灞炴€у皝瑁?ai 鏁扮粍锛屾彁楂樹唬鐮佸彲璇绘€?

        /// <summary>
        /// ai[0]: Boss 鐨勪富瑕佺姸鎬?<see cref="BossState"/>
        /// </summary>
        private BossState CurrentState
        {
            get => (BossState)NPC.ai[0];
            set => NPC.ai[0] = (float)value;
        }

        /// <summary>
        /// ai[1]: 绗竴闃舵瀛愮姸鎬?<see cref="Phase1Action"/>
        /// </summary>
        private Phase1Action P1Action
        {
            get => (Phase1Action)NPC.ai[1];
            set => NPC.ai[1] = (float)value;
        }

        /// <summary>
        /// ai[1]: 绗簩闃舵瀛愮姸鎬?<see cref="Phase2Action"/>
        /// </summary>
        private Phase2Action P2Action
        {
            get => (Phase2Action)NPC.ai[1];
            set => NPC.ai[1] = (float)value;
        }

        /// <summary>
        /// ai[2]: 绱鍙楀埌鐨勪激瀹筹紝鐢ㄤ簬瑙﹀彂鐗规畩鏈哄埗
        /// </summary>
        private int DamageTaken
        {
            get => (int)NPC.ai[2];
            set => NPC.ai[2] = value;
        }

        /// <summary>
        /// ai[3]: 閫氱敤璁℃椂鍣?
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

        // Phase 1 甯搁噺
        private const float Phase1AimingSpeed = 6.0f;
        private const float Phase1ChaseSpeed = 19.0f;
        private const float Phase1ChaseLerp = 0.037f;
        private const float Phase1ChaseDistStart = 850f;
        private const float Phase1ChaseDistEnd = 320f;
        private const float Phase1SummonChargeSpeed = 16.0f;

        // Phase 2 甯搁噺
        private const int Phase2TeleportFadeOutTime = 30;
        private const int Phase2TeleportFadeInTime = 60;
        private const float Phase2SnipeBulletSpeed = 13.0f;
        private const float Phase2MaxFallSpeed = 20.0f;
        private const float Phase2SlamGravity = 0.8f;

        // 浼ゅ闃堝€兼瘮渚?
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
            // 鍑虹敓闃舵涓嶅彲閫犳垚浼ゅ
            return CurrentState != BossState.Spawning && base.CanHitPlayer(target, ref cooldownSlot);
        }

        #endregion

        #region Phase Logic
        /// <summary>
        /// 澶勭悊鍏卞悓 AI 閫昏緫
        /// </summary>
        private void HandleCommonAI()
        {
            ++Timer;
            var angle = Math.Atan2(NPC.velocity.X, 21.0);
            NPC.rotation = MathHelper.Lerp(NPC.rotation, (float)angle, 0.05f);
        }

        /// <summary>
        /// 澶勭悊鍑虹敓闃舵閫昏緫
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
        /// 澶勭悊绗竴闃舵閫昏緫
        /// </summary>
        private void HandlePhase1()
        {
            // 鍗婅杩涘叆浜岄樁娈?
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

            // 濡傛灉娌℃湁鐩爣锛岄绂诲睆骞?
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

            // 璺濈杩囪繙寮哄埗杩涘叆杩介€愭ā寮?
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
            // 璺濈瓒冲杩戯紝缁撴潫杩介€愶紝闅忔満閫夋嫨灏勫嚮浣嶇疆
            else if (dist <= Phase1ChaseDistEnd && P1Action == Phase1Action.Chasing)
            {
                NPCUtils.ForceSyncNPCWithAction(NPC.whoAmI, () =>
                {
                    P1Action = Main.rand.NextBool() ? Phase1Action.AimingLeft : Phase1Action.AimingRight;
                });
            }

            // 绱浼ゅ杈惧埌闃堝€硷紝鐢熸垚 DazedGrasp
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
                    // 闈犺繎鐩爣鏃跺噺閫?
                    if (dist < 320.0f)
                    {
                        NPC.velocity = Vector2.Lerp(NPC.velocity, -direction * 15.0f, 0.05f);
                    }
                    // 鍑嗗瀹屾瘯锛岃繘鍏ュ彫鍞ゅ墠鎽?
                    else
                    {
                        P1Action = Phase1Action.BeforeSummon;
                        Timer = 0;
                        NPC.netUpdate = true;
                    }
                    break;

                case Phase1Action.AimingRight:
                case Phase1Action.AimingLeft:
                    // 澶勪簬鍚堥€傝搴︿笖鏃堕棿婊¤冻锛岃繘琛屽皠鍑?
                    if (Math.Abs(direction.AngleFrom(Vector2.UnitY)) < 1.4f && Timer > 150)
                    {
                        NPCUtils.PlaySound(this, ShootSound);
                        if (Main.netMode != NetmodeID.MultiplayerClient)
                        {
                            // 1/3 鐨勬鐜囧彂灏勫厜娉?
                            if (Main.rand.NextBool(3))
                            {
                                NPCUtils.ForceSyncNPCWithAction(NPC.whoAmI, () =>
                                {
                                    P1Action = Phase1Action.FiringLaser;
                                    Timer = 0;

                                });
                                goto AfterAimed;
                            }
                            // 鍙戝皠寮瑰箷
                            else
                            {
                                // 澶у笀妯″紡涓嬪脊骞曟洿澶氭洿瀵嗛泦
                                int n = Main.masterMode ? 2 : 1;
                                float f = Main.masterMode ? 0.07f : 0.7f;
                                for (int i = -n; i <= n; ++i)
                                {
                                    var projtl = Projectile.NewProjectileDirect(NPC.GetSource_FromAI(), NPC.Center, direction.RotatedBy(i * f) * 7.0f, ModContent.ProjectileType<NightmareSpit>(), SpitDamage, 0.5f);
                                    projtl.netUpdate = true;
                                }
                            }
                        }

                        // 鐘舵€佸垏鎹?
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
                        // 绉诲姩鍒扮洰鏍囦笂鏂瑰亸绉讳綅缃?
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
                        // 鍖呭惈鐢变簬姝ｅ鸡娉㈠姩浜х敓鐨勪綅绉?
                        NPC.velocity = NPC.velocity.SafeNormalize(Vector2.Zero) * Math.Min(NPC.velocity.Length(), Phase1AimingSpeed)
                                       + 0.1f * new Vector2((float)Math.Sin(Timer / 120.0), (float)Math.Sin(Timer / 120.0 + 0.2));
                    }
                    else
                    {
                        // 娌¤兘閿佸畾鐜╁锛屽彂灏勫厜娉?
                        NPCUtils.ForceSyncNPCWithAction(NPC.whoAmI, () =>
                        {
                            P1Action = Phase1Action.FiringLaser;
                            Timer = 0;
                        });
                    }
                    break;

                case Phase1Action.BeforeSummon:
                    {
                        // 鍑忛€熺洿鍒板嚑涔庡仠姝?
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

                        // 钃勫姏鍚庨€€
                        if (Timer < ticksToCharge)
                        {
                            var k = 1 / (float)ticksToCharge * Math.PI;
                            var acc = direction * (float)(-55.0f * k * k * Math.Cos(Timer * k));
                            NPC.velocity += acc;
                        }
                        // 鍐插埡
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
                        // 鍙敜涓庡彂灏?
                        else
                        {
                            SoundEngine.PlaySound(SoundID.Roar, NPC.Center);
                            SummonMinions();
                            if (Main.netMode != NetmodeID.MultiplayerClient)
                            {
                                // 澶у笀妯″紡涓嬪彂灏勬洿澶氬瓙寮?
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

                        // 鍑忛€熷苟鍒囨崲鍥炲皠鍑荤姸鎬?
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
            // 鐢熸垚鐜绮掑瓙
            var dustVelocity = Main.rand.NextVector2Circular(0.5f, 0.5f);
            Dust.NewDustDirect(NPC.position, NPC.width, NPC.height, DustID.Corruption, dustVelocity.X, dustVelocity.Y);
        }

        private void SummonMinions()
        {
            // 3/10(鏅€?, 4/5 (涓撳) 姒傜巼鍙敜灏忓叺
            if (Main.netMode != NetmodeID.MultiplayerClient && ((Main.expertMode && Main.rand.NextBool(4, 5)) || Main.rand.NextBool(3, 10)))
            {
                int weight = Main.masterMode ? 4 : Main.expertMode ? 3 : 2;
                var minions = new[]
                {
                    (NPCID.DevourerHead, 2),
                    // 蹇呴』鏈変竴涓潈閲嶄负 1 鐨勫皬鍏?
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
        /// 澶勭悊绗簩闃舵閫昏緫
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

            // 璺濈杩囪繙鎴栭珮搴﹀樊杩囧ぇ锛岃繘鍏ラ殣韬拷閫?
            if ((dist > 2000.0f || NPC.Center.Y >= target.Center.Y + 700.0f) && P2Action != Phase2Action.Chasing)
            {
                P2Action = Phase2Action.Chasing;
                Timer = 0;
                NPC.netUpdate = true;
            }

            // 涓嬬牳钀藉湴绮掑瓙鏁堟灉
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

            // 绱浼ゅ杈炬爣锛岀敓鎴愬够褰?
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

                        // 鍒硅溅
                        if (collideY)
                        {
                            NPC.velocity.X = Math.Sign(NPC.velocity.X) * Math.Min(0.0f, Math.Abs(NPC.velocity.X) - 0.4f);
                        }
                        else
                        {
                            NPC.velocity.X = Math.Sign(NPC.velocity.X) * Math.Min(0.0f, Math.Abs(NPC.velocity.X) - 0.2f);
                        }

                        // 鍑嗗璧疯烦涓嬬牳
                        if ((collideY && Timer > 100) || Timer > 240)
                        {
                            var heightDiff = Math.Max(0.0f, NPC.Center.Y - target.Center.Y);
                            // 鏍规嵁楂樺害宸喅瀹氳烦璺冨姏搴?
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
                    // 鍒拌揪璺宠穬椤剁锛圷閫熷害杞锛?
                    if (NPC.velocity.Y > 0.0)
                    {
                        NPC.velocity.Y = 0.0f;
                        var xDist = Math.Abs(target.Center.X - NPC.Center.X);
                        // 濡傛灉姘村钩璺濈涓嶈冻锛屽厛璋冩暣浣嶇疆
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
                    // 蹇€熸按骞崇Щ鍔ㄥ榻愮帺瀹?
                    NPC.velocity.X = Math.Sign(toTargetX) * Math.Min(Math.Abs(toTargetX), 16.34f);
                    if (Math.Abs(toTargetX) < 10.0f)
                    {
                        P2Action = Phase2Action.Slamming;
                        Timer = 0;
                        NPC.netUpdate = true;
                    }
                    break;

                case Phase2Action.Chasing:
                    // 闅愯韩骞剁灛绉?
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
                        // 鎮仠闇囧姩
                        const float k = (float)(1 / (double)TicksToPrepare * Math.PI);
                        NPC.velocity.Y = -100.0f * k * (float)Math.Cos(Timer * k);
                    }
                    else
                    {
                        // 涓嬪潬
                        NPC.velocity.Y += Phase2SlamGravity;
                        NPC.velocity.Y = Math.Min(NPC.velocity.Y, Phase2MaxFallSpeed);

                        // 鎺ヨ繎鐩爣楂樺害鏃跺紑鍚鎾炴娴?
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
                        projtl.ai[1] = 1f;
                        projtl.netUpdate = true;

                        P2Action = Phase2Action.Marching;
                        Timer = 0;
                        NPC.netUpdate = true;
                    }
                    break;

                case Phase2Action.Marching:
                    NPC.noTileCollide = true;
                    NPC.noGravity = true;
                    // 鐭殏鐨勫啿鍒鸿皟鏁?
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
            // 鍙楀嚮鏃舵鐜囧垏鎹㈠洖鍑嗗鐘舵€?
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

            // 闃舵 4 瀵硅瘽閲屾彁鍒扮殑鈥滃彜鑰佸悐鍧犫€濓細鐢?Boss 鎺夎惤锛屽悗缁幓寰厜婀栧噣鍖栧苟褰掕繕銆?            

            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.WorldData);
        }
        #endregion
    }
}

