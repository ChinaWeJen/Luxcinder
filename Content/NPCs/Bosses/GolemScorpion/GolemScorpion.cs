using Microsoft.Xna.Framework;
using System.IO;
using Luxcinder.Content.Items.Mission;
using Luxcinder.Content.Tiles.Building.AncientDeepLightPortal;
using Luxcinder.Content.Effects;
using Terraria;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.Audio;
using Terraria.DataStructures;

namespace Luxcinder.Content.NPCs.Bosses.GolemScorpion
{
    /// <summary>
    /// 石蝎子
    /// </summary>
    [AutoloadBossHead]
    public class GolemScorpion : ModNPC
    {
        #region 常量定义

        // 召唤/出生氛围特效的渐入时长（tick）。
        // 该值会被 `GolemScorpionSummonEffectSystem` 读取，避免“跨文件魔法同步”。
        public const float SummonEffectFadeInTicks = 60f;

        // 动画帧配置
        private const int SpawnFrameCount = 15;     // 出生动画帧数
        private const int IdleFrameCount = 5;       // 待机动画帧数
        private const int AttackFrameCount = 5;     // 攻击动画帧数
        private const int TotalFrameCount = SpawnFrameCount + IdleFrameCount + AttackFrameCount; // 总帧数

        // 动画起始帧索引
        private const int SpawnFrameStart = 0;
        private const int IdleFrameStart = SpawnFrameCount;
        private const int AttackFrameStart = SpawnFrameCount + IdleFrameCount;

        // 动画速度（每多少 tick 切换一帧）
        // 需求：贴图播放速度 -50%（更慢）=> tick/帧 *2
        private const int SpawnAnimSpeed = 12;
        private const int IdleAnimSpeed = 20;
        private const int AttackAnimSpeed = 10;

        // 行为时长（与贴图帧率解耦，避免改了贴图速度就影响攻击节奏）
        private const int AttackBehaviorDurationTicks = 50; // 原逻辑：AttackFrameCount * 5 * 2 = 50

        // 移动参数（整体移速/飞行速度 -40%）
        private const float MaxSpeed = 2.4f;            // 最大速度（待机移动）
        private const float AttackSpeed = 4.8f;         // 攻击俯冲速度（若仍使用原 Attacking）
        private const float AttackRange = 200f;         // 进入攻击状态的距离（保留：兼容旧逻辑/调参）
        private const float VerticalOscillation = 0.5f; // 垂直振荡幅度（仅用于“柔和飞行”）

        // 基础节奏：有规律地拉开 -> 靠近 -> 普通冲刺
        private const float IdleSpacingMinRange = 270f;
        private const float IdleSpacingMaxRange = 430f;
        private const float ChargeStartRange = 320f;
        private const int ChargeCooldownTicks = 90;
        private const float ChargeOvershootDistance = 140f; // 贯穿：越过玩家的距离（像“身位”）
        private const int ChargeMaxTicks = 190;

        // （旧）组合节奏：连续攻击若干次后后撤，再来一次较慢的远程冲刺（当前基础AI不再依赖它，但保留字段避免大改）
        private const int ComboAttacksBeforeCharge = 3;
        private const int RetreatDurationTicks = 36;
        private const float RetreatSpeed = 1.92f;
        private const int ChargeDurationTicks = 45;
        private const float ChargeSpeed = 3.0f; // 普通冲刺（慢速贯穿）

        // 追踪“柔和度”参数
        private const float IdleVelocityLerp = 0.08f;
        private const float RetreatVelocityLerp = 0.14f;
        private const float ChargeHomingLerp = 0.03f;
        private const float GeneralDamping = 0.985f;

        // 死亡演出：颤抖上升，颤抖逐渐加剧直到真正死亡
        // 用户反馈：上升速度降低 30%，高度/时长不变；颤抖从 10% -> 100% 最剧烈，最后一帧被击败。
        private const int DyingDurationTicks = 12;        // 2 秒左右
        private const float DyingRiseSpeedStart = -1.2f * 0.70f;   // 初始上升速度（向上为负）
        private const float DyingRiseSpeedEnd = -3.6f * 0.70f;     // 结束上升速度
        private const float DyingShakeVelStart = 0.8f * 0.40f;    // 初始颤抖速度幅度（10%）
        private const float DyingShakeVelEnd = 4f;              // 结束颤抖速度幅度（100%）

        // 二阶段：伏地突击（8~15 秒一次）
        private const float Phase2LifeRatio = 0.50f;
        private const int BurrowStrikeCooldownMinTicks = 8 * 60;
        private const int BurrowStrikeCooldownMaxTicks = 15 * 60;
        private const int BurrowStrikeWarningMinTicks = 2 * 60;
        private const int BurrowStrikeWarningMaxTicks = 3 * 60;
        private const int BurrowStrikeEnterHopTicks = 12;
        private const int BurrowStrikeEnterDigTicks = 32;
        private const int BurrowStrikeEnterTicks = BurrowStrikeEnterHopTicks + BurrowStrikeEnterDigTicks;
        private const int BurrowStrikeEmergeTicks = 24;
        private const int BurrowStrikeRecoverTicks = 22;
        private const float BurrowStrikeTiltRadians = MathHelper.PiOver4;
        private const float BurrowStrikeEnterSpeed = 8.2f;
        private const float BurrowStrikeRiseOffset = 72f;
        private const float BurrowStrikeLeapUpSpeed = 10.8f;
        private const float BurrowStrikeLeapHorizontalSpeed = 3.2f;
        private const float BurrowStrikeGravity = 0.48f;
        private const float BurrowStrikeMaxFallSpeed = 16f;
        private const float BurrowStrikeTargetOffsetMinTiles = 4f;
        private const float BurrowStrikeTargetOffsetMaxTiles = 8f;
        private const float BurrowStrikeWarningSpreadX = 96f; // 预警范围 x3（原 32）
        private const float BurrowStrikeWarningSpreadY = 10f;
        private const float BurrowStrikeFakeMinOffsetTiles = 10f;
        private const float BurrowStrikeFakeMaxOffsetTiles = 18f;
        #endregion

        #region 状态管理
 

        // 行为状态枚举
        private enum AIState
        {
            Spawning = 0,   // 出生动画
            Idle = 1,       // 待机/飞行
            Attacking = 2,  // 近距离俯冲（原攻击逻辑）
            Retreating = 3, // 后撤（给玩家喘息，避免动作生硬）
            Charging = 4,   // 远程冲刺（不太快的大前期压迫）
            Dying = 5,      // 死亡演出

            BurrowStrikeEnter = 6,   // 伏地突击：钻入
            BurrowStrikeWarning = 7, // 伏地突击：地表预警（石粒子）
            BurrowStrikeEmerge = 8,  // 伏地突击：破土而出
            BurrowStrikeLeap = 9,    // 伏地突击：抛物线砸地
            BurrowStrikeRecover = 10 // 伏地突击：收招
        }

        // 当前状态（存储在 ai[0]）
        private AIState CurrentState
        {
            get => (AIState)NPC.ai[0];
            set => NPC.ai[0] = (float)value;
        }

        // 状态计时器（存储在 ai[1]）
        private float StateTimer
        {
            get => NPC.ai[1];
            set => NPC.ai[1] = value;
        }

        // 攻击冷却（存储在 ai[2]）
        private float AttackCooldown
        {
            get => NPC.ai[2];
            set => NPC.ai[2] = value;
        }

        // 组合计数（存储在 ai[3]，用于联机同步节奏）
        private int ComboCounter
        {
            get => (int)NPC.ai[3];
            set => NPC.ai[3] = value;
        }

        // 振荡相位（存储在 localAI[2]，纯视觉用；不需要强同步）
        private float OscillationPhase
        {
            get => NPC.localAI[2];
            set => NPC.localAI[2] = value;
        }

        // 死亡演出期间锁定朝向：存储在 localAI[3]（-1/1），避免因颤抖速度导致贴图疯狂翻转
        private int DyingLockedSpriteDirection
        {
            get => (int)NPC.localAI[3];
            set => NPC.localAI[3] = value;
        }

        private bool _phase2Initialized;
        private int _burrowStrikeCooldown;
        private int _burrowStrikeWarningTotalTicks;
        private float _burrowStrikeSurfaceX;
        private float _burrowStrikeSurfaceTopY;
        private float _burrowStrikeEmergeStartY;
        private float _burrowStrikeEmergeTargetY;
        private int _burrowStrikeFakeCount;
        private float _burrowStrikeFakeSurfaceX1;
        private float _burrowStrikeFakeSurfaceTopY1;
        private float _burrowStrikeFakeSurfaceX2;
        private float _burrowStrikeFakeSurfaceTopY2;
        private int _burrowStrikeFakeStrongIndex = -1;

        private float _chargeDirX;
        private float _chargeDirY;
        private float _chargeAimX;
        private float _chargeAimY;

        #endregion

        /// <summary>
        /// 供 UI/特效系统读取：出生阶段的“渐入”进度（0~1）。非出生阶段恒为 1。
        /// </summary>
        public float GetSummonEffectFade01()
        {
            if (CurrentState != AIState.Spawning)
                return 1f;

            float t = MathHelper.Clamp(StateTimer / SummonEffectFadeInTicks, 0f, 1f);
            // smoothstep
            return t * t * (3f - 2f * t);
        }

        public override void SetStaticDefaults()
        {
            Main.npcFrameCount[Type] = TotalFrameCount;
            NPCID.Sets.DangerDetectRange[Type] = 400;
        }

        public override void OnSpawn(Terraria.DataStructures.IEntitySource source)
        {
            // 出场演出：贴地生成，并“从地底慢慢升起 + 渐显”（比较慢）
            const float riseOffset = 72f; // 像素：起始位置在地表下方的距离（越大越像“从地底出来”）

            // 演出阶段穿墙，允许从地底穿出
            NPC.noTileCollide = true;

            // 尝试把最终位置对齐到“地表/地面”上方（让演出更稳定，不依赖召唤点是否在空中）
            float targetY = NPC.position.Y;
            try
            {
                int tileX = Utils.Clamp((int)(NPC.Center.X / 16f), 10, Main.maxTilesX - 11);
                int tileY = Utils.Clamp((int)(NPC.Bottom.Y / 16f), 10, Main.maxTilesY - 11);

                int foundSolidY = -1;
                int scanEnd = System.Math.Min(tileY + 220, Main.maxTilesY - 11);
                for (int yy = tileY; yy <= scanEnd; yy++)
                {
                    if (WorldGen.SolidTile(tileX, yy))
                    {
                        foundSolidY = yy;
                        break;
                    }
                }

                if (foundSolidY != -1)
                {
                    float groundTopY = foundSolidY * 16f;
                    targetY = groundTopY - NPC.height;

                    // 若最终矩形仍与实心方块重叠，向上再抬一点，避免演出结束后卡进地面
                    for (int i = 0; i < 40 && Collision.SolidCollision(new Vector2(NPC.position.X, targetY), NPC.width, NPC.height); i++)
                    {
                        targetY -= 16f;
                    }
                }
            }
            catch
            {
                // 极端情况下（边界/异常）保持原始 targetY
            }

            float startY = targetY + riseOffset;

            // 记录起始与目标 Y 到 localAI，避免覆盖 ai 数组
            NPC.localAI[0] = startY;  // startY（地底）
            NPC.localAI[1] = targetY; // targetY（贴地）
            NPC.localAI[2] = 0f;      // OscillationPhase

            // 从地底开始
            NPC.position.Y = startY;

            CurrentState = AIState.Spawning;
            StateTimer = 0f;
            AttackCooldown = 0f;
            ComboCounter = 0;

            NPC.alpha = 255; // 完全透明
            NPC.velocity = Vector2.Zero;

            NPC.netUpdate = true;
        }

        public override void SetDefaults()
        {
            NPC.width = 76;
            NPC.height = 136;
            DrawOffsetY = 34; // 为了适配贴图留白
            NPC.damage = 8;
            NPC.defense = 10;
            NPC.lifeMax = 130;
            NPC.HitSound = SoundID.NPCHit5;
            NPC.DeathSound = SoundID.NPCDeath7;
            NPC.value = 0f;
            NPC.knockBackResist = 0.3f;
            NPC.aiStyle = -1;
            NPC.noGravity = true;       // 蝙蝠飞行，无重力
            NPC.noTileCollide = false;  // 不穿墙

            NPC.boss = true;
        }

        public override void SendExtraAI(BinaryWriter writer)
        {
            writer.Write(_phase2Initialized);
            writer.Write(_burrowStrikeCooldown);
            writer.Write(_burrowStrikeWarningTotalTicks);
            writer.Write(_burrowStrikeSurfaceX);
            writer.Write(_burrowStrikeSurfaceTopY);
            writer.Write(_burrowStrikeEmergeStartY);
            writer.Write(_burrowStrikeEmergeTargetY);
            writer.Write(_burrowStrikeFakeCount);
            writer.Write(_burrowStrikeFakeSurfaceX1);
            writer.Write(_burrowStrikeFakeSurfaceTopY1);
            writer.Write(_burrowStrikeFakeSurfaceX2);
            writer.Write(_burrowStrikeFakeSurfaceTopY2);
            writer.Write(_burrowStrikeFakeStrongIndex);
            writer.Write(_chargeDirX);
            writer.Write(_chargeDirY);
            writer.Write(_chargeAimX);
            writer.Write(_chargeAimY);
        }

        public override void ReceiveExtraAI(BinaryReader reader)
        {
            _phase2Initialized = reader.ReadBoolean();
            _burrowStrikeCooldown = reader.ReadInt32();
            _burrowStrikeWarningTotalTicks = reader.ReadInt32();
            _burrowStrikeSurfaceX = reader.ReadSingle();
            _burrowStrikeSurfaceTopY = reader.ReadSingle();
            _burrowStrikeEmergeStartY = reader.ReadSingle();
            _burrowStrikeEmergeTargetY = reader.ReadSingle();
            _burrowStrikeFakeCount = reader.ReadInt32();
            _burrowStrikeFakeSurfaceX1 = reader.ReadSingle();
            _burrowStrikeFakeSurfaceTopY1 = reader.ReadSingle();
            _burrowStrikeFakeSurfaceX2 = reader.ReadSingle();
            _burrowStrikeFakeSurfaceTopY2 = reader.ReadSingle();
            _burrowStrikeFakeStrongIndex = reader.ReadInt32();
            _chargeDirX = reader.ReadSingle();
            _chargeDirY = reader.ReadSingle();
            _chargeAimX = reader.ReadSingle();
            _chargeAimY = reader.ReadSingle();
        }

        public override void AI()
        {
            // 确保有目标
            if (!NPC.HasValidTarget)
            {
                NPC.TargetClosest(true);
            }

            Player target = Main.player[NPC.target];

            if (Main.netMode != NetmodeID.MultiplayerClient)
                TryInitPhase2();

            if (_burrowStrikeCooldown > 0 && CurrentState != AIState.Dying)
                _burrowStrikeCooldown--;

            // 攻击冷却：全局递减（让“拉开—靠近—冲刺”的节奏更规律）
            if (AttackCooldown > 0 && CurrentState != AIState.Dying)
                AttackCooldown--;

            switch (CurrentState)
            {
                case AIState.Spawning:
                    AI_Spawning();
                    break;
                case AIState.Idle:
                    AI_Idle(target);
                    break;
                case AIState.Attacking:
                    AI_Attacking(target);
                    break;
                case AIState.Retreating:
                    AI_Retreating(target);
                    break;
                case AIState.Charging:
                    AI_Charging(target);
                    break;
                case AIState.Dying:
                    AI_Dying();
                    break;
                case AIState.BurrowStrikeEnter:
                    AI_BurrowStrikeEnter(target);
                    break;
                case AIState.BurrowStrikeWarning:
                    AI_BurrowStrikeWarning(target);
                    break;
                case AIState.BurrowStrikeEmerge:
                    AI_BurrowStrikeEmerge(target);
                    break;
                case AIState.BurrowStrikeLeap:
                    AI_BurrowStrikeLeap(target);
                    break;
                case AIState.BurrowStrikeRecover:
                    AI_BurrowStrikeRecover(target);
                    break;
            }

            if (Main.netMode != NetmodeID.Server)
                SpawnPhase2AuraDust();

            // 更新朝向（根据水平速度）
            // 注意：死亡演出期间需要锁定朝向，不能跟着颤抖速度左右翻转。
            if (CurrentState == AIState.Dying)
            {
                if (DyingLockedSpriteDirection != 0)
                {
                    NPC.direction = DyingLockedSpriteDirection;
                    NPC.spriteDirection = DyingLockedSpriteDirection;
                }
            }
            else if (CurrentState == AIState.Retreating ||
                     CurrentState == AIState.Charging ||
                     (CurrentState == AIState.Idle && AttackCooldown > 0 && Vector2.Distance(target.Center, NPC.Center) < IdleSpacingMinRange))
            {
                // 躲避/冲刺：不跟着移动方向“转头”，始终面朝玩家
                int faceDir = target.Center.X >= NPC.Center.X ? 1 : -1;
                NPC.direction = faceDir;
                NPC.spriteDirection = faceDir;
            }
            else
            {
                if (NPC.velocity.X > 0.1f)
                    NPC.spriteDirection = 1;
                else if (NPC.velocity.X < -0.1f)
                    NPC.spriteDirection = -1;
            }
        }

        /// <summary>
        /// 出生状态 AI - 播放出生动画后进入待机
        /// </summary>
        private void AI_Spawning()
        {
            // 使用 localAI 存储的起始/目标 Y，实现从下方向上升和透明度渐变
            float totalTicks = SpawnFrameCount * SpawnAnimSpeed;
            StateTimer++;
            float t = MathHelper.Clamp(StateTimer / totalTicks, 0f, 1f);
            // 平滑插值（缓出）
            float smooth = 1f - (1f - t) * (1f - t);

            float startY = NPC.localAI[0];
            float targetY = NPC.localAI[1];
            NPC.position.Y = MathHelper.Lerp(startY, targetY, smooth);

            // alpha 从 255 变到 0
            NPC.alpha = (int)MathHelper.Lerp(255f, 0f, smooth);

            // 石尘：开场覆盖范围扩大（3~5 倍），更“广阔”地从地表弥散出来
            if (Main.netMode != NetmodeID.Server)
            {
                float strength = 1f - t;

                // 以前：横向范围 ~0.55*NPC.width；现在扩大 3~5 倍并加入随机系数
                float spreadMul = Main.rand.NextFloat(3f, 5f);
                float spreadX = NPC.width * 0.55f * spreadMul;

                // 以前：最多 ~8 粒；现在提升密度但仍随强度衰减，避免太离谱
                int count = (int)(8 + 26 * strength);

                for (int i = 0; i < count; i++)
                {
                    // 粒子从“地表”往上喷（使用 localAI[1] 记录的 targetY 对齐地面），避免粒子在地底生成
                    Vector2 surfaceBase = new Vector2(NPC.Center.X, NPC.localAI[1] + NPC.height);

                    // 宽范围覆盖：横向大幅扩散 + 少量纵向扰动
                    Vector2 spawnPos = surfaceBase + new Vector2(Main.rand.NextFloat(-spreadX, spreadX), Main.rand.NextFloat(-10f, 10f));

                    // 上喷速度也略扩大：中心更强，边缘更散
                    float edge = System.Math.Abs(spawnPos.X - surfaceBase.X) / System.Math.Max(1f, spreadX);
                    float edgeFactor = 1f - MathHelper.Clamp(edge, 0f, 1f) * 0.45f;

                    Vector2 vel = new Vector2(Main.rand.NextFloat(-2.0f, 2.0f), Main.rand.NextFloat(-3.8f, -1.0f))
                        * (0.9f + 0.9f * strength)
                        * edgeFactor;

                    int d = Dust.NewDust(spawnPos, 6, 6, DustID.Stone, vel.X, vel.Y, Alpha: 150, newColor: default, Scale: 1.15f + 0.75f * strength);
                    Main.dust[d].noGravity = true;
                    Main.dust[d].fadeIn = 0.9f;

                    // 额外烟雾：更频繁一点，增强“尘雾”感觉
                    if (Main.rand.NextBool(2))
                    {
                        int s = Dust.NewDust(spawnPos, 6, 6, DustID.Smoke, vel.X * 0.60f, vel.Y * 0.55f, Alpha: 200, newColor: default, Scale: 1.0f + 0.8f * strength);
                        Main.dust[s].noGravity = true;
                    }
                }

                // 偶尔发出一点低沉的石裂声
                if (StateTimer % 24f == 0f)
                {
                    SoundEngine.PlaySound(SoundID.Dig with { Volume = 0.25f, Pitch = -0.35f }, NPC.Center);
                }
            }

            if (t >= 1f)
            {
                NPC.noTileCollide = false;

                CurrentState = AIState.Idle;
                StateTimer = 0f;
                NPC.alpha = 0;
                NPC.netUpdate = true;
            }
        }

        /// <summary>
        /// 待机状态 AI - 更柔和的“蝙蝠式”追踪（不瞬间拐弯/加速）。
        /// </summary>
        private void AI_Idle(Player target)
        {
            EnsureNormalCombatPhysics();

            StateTimer++;
            OscillationPhase += 0.05f; // 振荡相位递增

            Vector2 toPlayer = target.Center - NPC.Center;
            float distance = toPlayer.Length();

            if (IsPhase2Active && _burrowStrikeCooldown <= 0)
            {
                StartBurrowStrike(target);
                return;
            }

            Vector2 desiredDir = Vector2.Zero;

            if (AttackCooldown <= 0)
            {
                // “靠近 -> 冲刺”：先靠近到一个合理距离，再触发普通冲刺
                if (distance > ChargeStartRange)
                {
                    desiredDir = toPlayer.SafeNormalize(Vector2.Zero);
                }
                else
                {
                    BeginCharge(target);
                    return;
                }
            }
            else
            {
                // 平时不“蹭”玩家：保持一个舒适间距，太近就后撤，太远再靠近
                if (distance < IdleSpacingMinRange)
                    desiredDir = (-toPlayer).SafeNormalize(Vector2.Zero);
                else if (distance > IdleSpacingMaxRange)
                    desiredDir = toPlayer.SafeNormalize(Vector2.Zero);
                else
                    desiredDir = Vector2.Zero;
            }

            if (desiredDir != Vector2.Zero)
            {
                float verticalOffset = (float)System.Math.Sin(OscillationPhase) * VerticalOscillation;
                desiredDir.Y += verticalOffset;
                desiredDir = desiredDir.SafeNormalize(Vector2.Zero);

                Vector2 desiredVel = desiredDir * MaxSpeed;
                NPC.velocity = Vector2.Lerp(NPC.velocity, desiredVel, IdleVelocityLerp);
            }
            else
            {
                NPC.velocity *= 0.92f;
            }

            NPC.velocity *= GeneralDamping;
        }

        private void BeginCharge(Player target)
        {
            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                Vector2 dir = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitX);
                _chargeDirX = dir.X;
                _chargeDirY = dir.Y;

                Vector2 aim = target.Center + dir * ChargeOvershootDistance;
                _chargeAimX = aim.X;
                _chargeAimY = aim.Y;
            }

            CurrentState = AIState.Charging;
            StateTimer = 0;

            Vector2 chargeDir = new Vector2(_chargeDirX, _chargeDirY);
            if (chargeDir.LengthSquared() < 0.001f)
                chargeDir = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitX);

            NPC.velocity = chargeDir.SafeNormalize(Vector2.UnitX) * ChargeSpeed;
            NPC.netUpdate = true;
        }

        /// <summary>
        /// 攻击状态 AI - 俯冲攻击（保留原攻击逻辑），结束后根据连击数插入“后撤 -> 远程冲刺”。
        /// </summary>
        private void AI_Attacking(Player target)
        {
            EnsureNormalCombatPhysics();
            StateTimer++;

            // 攻击过程中逐渐减速（原行为）
            NPC.velocity *= 0.98f;

            // 攻击时长固定，避免贴图帧率变化导致攻击节奏跟着变
            if (StateTimer < AttackBehaviorDurationTicks)
                return;

            // 原先这里直接回 Idle；现在：统计一次“攻击次数”，到阈值就后撤并远程冲刺
            AttackCooldown = 120; // 保持原冷却
            StateTimer = 0;

            ComboCounter++;
            if (ComboCounter >= ComboAttacksBeforeCharge)
            {
                CurrentState = AIState.Retreating;
            }
            else
            {
                CurrentState = AIState.Idle;
            }

            NPC.netUpdate = true;
        }

        public override void FindFrame(int frameHeight)
        {
            int frameIndex;

            switch (CurrentState)
            {
                case AIState.Spawning:
                    // 出生动画
                    int spawnFrame = (int)(StateTimer / SpawnAnimSpeed);
                    frameIndex = SpawnFrameStart + System.Math.Clamp(spawnFrame, 0, SpawnFrameCount - 1);
                    break;

                case AIState.Idle:
                case AIState.Retreating:
                    // 待机/后撤都用待机动画（更自然）
                    NPC.frameCounter++;
                    if (NPC.frameCounter >= IdleAnimSpeed)
                    {
                        NPC.frameCounter = 0;
                    }
                    int idleFrame = (int)(StateTimer / IdleAnimSpeed) % IdleFrameCount;
                    frameIndex = IdleFrameStart + idleFrame;
                    break;

                case AIState.Attacking:
                case AIState.Charging:
                case AIState.Dying:
                case AIState.BurrowStrikeEnter:
                case AIState.BurrowStrikeWarning:
                case AIState.BurrowStrikeEmerge:
                case AIState.BurrowStrikeLeap:
                case AIState.BurrowStrikeRecover:
                    // 俯冲/冲刺/死亡演出都用攻击动画（抖动更有“挣扎感”）
                    int attackFrame = (int)(StateTimer / AttackAnimSpeed);
                    frameIndex = AttackFrameStart + System.Math.Clamp(attackFrame, 0, AttackFrameCount - 1);
                    break;

                default:
                    frameIndex = IdleFrameStart;
                    break;
            }

            NPC.frame.Y = frameIndex * frameHeight;
        }

        private void AI_Retreating(Player target)
        {
            EnsureNormalCombatPhysics();
            StateTimer++;

            Vector2 away = NPC.Center - target.Center;
            if (away.LengthSquared() < 0.001f)
                away = new Vector2(NPC.direction, 0f);

            Vector2 desiredVel = away.SafeNormalize(Vector2.Zero) * RetreatSpeed;
            NPC.velocity = Vector2.Lerp(NPC.velocity, desiredVel, RetreatVelocityLerp);
            NPC.velocity *= GeneralDamping;

            if (StateTimer >= RetreatDurationTicks)
            {
                CurrentState = AIState.Idle;
                StateTimer = 0;

                NPC.netUpdate = true;
            }
        }

        private void AI_Charging(Player target)
        {
            EnsureNormalCombatPhysics();
            StateTimer++;

            Vector2 dir = new Vector2(_chargeDirX, _chargeDirY);
            if (dir.LengthSquared() < 0.001f)
                dir = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitX);

            dir = dir.SafeNormalize(Vector2.UnitX);
            NPC.velocity = dir * ChargeSpeed;

            Vector2 aim = new Vector2(_chargeAimX, _chargeAimY);
            float remainingAlong = Vector2.Dot(aim - NPC.Center, dir);

            if (remainingAlong <= 0f || StateTimer >= ChargeMaxTicks)
            {
                CurrentState = AIState.Retreating;
                StateTimer = 0;
                AttackCooldown = ChargeCooldownTicks;
                ComboCounter = 0;
                NPC.netUpdate = true;
            }
        }

        private void AI_Dying()
        {
            StateTimer++;

            // 死亡演出阶段：不再造成伤害，且上升穿墙避免卡地形
            NPC.dontTakeDamage = true;
            NPC.damage = 0;
            NPC.noGravity = true;
            NPC.noTileCollide = true;

            // 锁定朝向：面向玩家一次后固定，后续不允许翻转（避免颤抖速度导致贴图急速左右调转）
            // 说明：localAI 不同步，所以在客户端也做一次“懒初始化”，保证观感一致。
            if (DyingLockedSpriteDirection == 0)
            {
                int dir = NPC.spriteDirection;
                if (NPC.HasValidTarget)
                {
                    Player target = Main.player[NPC.target];
                    if (target != null && target.active)
                        dir = (target.Center.X >= NPC.Center.X) ? 1 : -1;
                }

                if (dir == 0)
                    dir = 1;

                DyingLockedSpriteDirection = dir;
            }

            NPC.direction = DyingLockedSpriteDirection;
            NPC.spriteDirection = DyingLockedSpriteDirection;

            // 锁定角度：死亡演出不允许旋转
            NPC.rotation = 0f;

            float t = MathHelper.Clamp(StateTimer / DyingDurationTicks, 0f, 1f);

            // “浮动但较快速”的颤抖：X/Y 都做快速振荡，并逐步加剧。
            float ease = t * t * (3f - 2f * t);

            float rise = MathHelper.Lerp(DyingRiseSpeedStart, DyingRiseSpeedEnd, ease);
            float shake = MathHelper.Lerp(DyingShakeVelStart, DyingShakeVelEnd, ease);

            // 确定性振荡：两组频率叠加，形成“八方颤抖”但不偏某固定方向
            float phase1 = StateTimer * 1.85f + NPC.whoAmI * 1.70f;
            float phase2 = StateTimer * 2.55f + NPC.whoAmI * 2.90f;

            float sx = (float)System.Math.Sin(phase1) * 0.75f + (float)System.Math.Sin(phase2) * 0.25f;
            float sy = (float)System.Math.Cos(phase1 * 0.9f) * 0.60f + (float)System.Math.Cos(phase2 * 1.1f) * 0.40f;

            float vx = sx * shake;
            float vy = sy * shake * 0.55f;

            NPC.velocity = new Vector2(vx, rise + vy);

            if (StateTimer >= DyingDurationTicks)
            {
                // 只有服务器/单人端真正结算死亡，避免联机客户端自己把 NPC 结算掉
                if (Main.netMode != NetmodeID.MultiplayerClient)
                {
                    NPC.life = 0;
                    NPC.checkDead();
                }
            }
        }

        private void AI_BurrowStrikeEnter(Player target)
        {
            StateTimer++;

            NPC.dontTakeDamage = true;
            NPC.damage = 0;
            NPC.noGravity = true;
            NPC.noTileCollide = true;

            if (StateTimer == 1f)
            {
                // 先“蹦”一下，再斜着钻地：更有攻击前摇感
                NPC.velocity = new Vector2(NPC.spriteDirection * 2.2f, -6.8f);
            }

            if (StateTimer <= BurrowStrikeEnterHopTicks)
            {
                float hopT = MathHelper.Clamp(StateTimer / BurrowStrikeEnterHopTicks, 0f, 1f);
                NPC.rotation = MathHelper.Lerp(0f, BurrowStrikeTiltRadians * NPC.spriteDirection * 0.35f, hopT);
                NPC.alpha = 0;

                // 模拟一个短促抛物线（NPC 无重力，所以这里手动“补重力”）
                NPC.velocity.X *= 0.98f;
                NPC.velocity.Y = System.Math.Min(5.2f, NPC.velocity.Y + 0.42f);

                if (Main.netMode != NetmodeID.Server && StateTimer % 4f == 0f)
                    SpawnDigDustAt(NPC.Bottom, strength01: 0.18f);

                return;
            }

            float digT = MathHelper.Clamp((StateTimer - BurrowStrikeEnterHopTicks) / BurrowStrikeEnterDigTicks, 0f, 1f);
            NPC.rotation = MathHelper.Lerp(BurrowStrikeTiltRadians * NPC.spriteDirection * 0.35f, BurrowStrikeTiltRadians * NPC.spriteDirection, digT);
            NPC.alpha = (int)MathHelper.Lerp(0f, 255f, digT);

            Vector2 burrowDir = new Vector2(NPC.spriteDirection, 1f).SafeNormalize(Vector2.UnitY);
            NPC.velocity = burrowDir * BurrowStrikeEnterSpeed;

            if (Main.netMode != NetmodeID.Server && StateTimer % 3f == 0f)
                SpawnDigDustAt(NPC.Bottom, strength01: 0.35f + 0.35f * digT);

            if (digT < 1f)
                return;

            NPC.velocity = Vector2.Zero;
            NPC.position.X = _burrowStrikeSurfaceX - NPC.width * 0.5f;
            NPC.position.Y = _burrowStrikeEmergeStartY;
            NPC.alpha = 255;

            CurrentState = AIState.BurrowStrikeWarning;
            StateTimer = 0;
            NPC.netUpdate = true;
        }

        private void AI_BurrowStrikeWarning(Player target)
        {
            StateTimer++;

            NPC.dontTakeDamage = true;
            NPC.damage = 0;
            NPC.noGravity = true;
            NPC.noTileCollide = true;
            NPC.alpha = 255;

            int total = System.Math.Max(1, _burrowStrikeWarningTotalTicks);
            float p = MathHelper.Clamp(StateTimer / total, 0f, 1f);

            if (Main.netMode != NetmodeID.Server)
            {
                Vector2 surface = new Vector2(_burrowStrikeSurfaceX, _burrowStrikeSurfaceTopY);
                int dustCount = 2 + (int)(6f * p);
                for (int i = 0; i < dustCount; i++)
                {
                    Vector2 spawnPos = surface + new Vector2(Main.rand.NextFloat(-BurrowStrikeWarningSpreadX, BurrowStrikeWarningSpreadX), Main.rand.NextFloat(-BurrowStrikeWarningSpreadY, BurrowStrikeWarningSpreadY));
                    Vector2 vel = new Vector2(Main.rand.NextFloat(-1.4f, 1.4f), Main.rand.NextFloat(-2.4f, -0.6f)) * (0.5f + 0.8f * p);
                    int d = Dust.NewDust(spawnPos, 6, 6, DustID.Stone, vel.X, vel.Y, Alpha: 160, newColor: default, Scale: 0.95f + 0.55f * p);
                    Main.dust[d].noGravity = true;
                }

                // 假预警：其他位置也随机冒一点石粒子（欺骗玩家），但不震屏
                // 其中有一定概率出现“强假预警”（更像真预警），逼迫玩家做判断而不是只看强度。
                if (_burrowStrikeFakeCount > 0 && StateTimer % 12f == 0f)
                {
                    int which =
                        _burrowStrikeFakeStrongIndex >= 0
                            ? _burrowStrikeFakeStrongIndex
                            : (_burrowStrikeFakeCount == 1 ? 0 : Main.rand.Next(2));

                    Vector2 fakeSurface =
                        which == 0
                            ? new Vector2(_burrowStrikeFakeSurfaceX1, _burrowStrikeFakeSurfaceTopY1)
                            : new Vector2(_burrowStrikeFakeSurfaceX2, _burrowStrikeFakeSurfaceTopY2);

                    bool strongFake = which == _burrowStrikeFakeStrongIndex;
                    float fakeSpreadX = BurrowStrikeWarningSpreadX * (strongFake ? 0.95f : 0.55f);
                    float fakeSpreadY = BurrowStrikeWarningSpreadY;
                    int fakeDustCount = strongFake ? (2 + (int)(6f * p)) : (4 + (int)(4f * p));
                    for (int i = 0; i < fakeDustCount; i++)
                    {
                        Vector2 spawnPos = fakeSurface + new Vector2(Main.rand.NextFloat(-fakeSpreadX, fakeSpreadX), Main.rand.NextFloat(-fakeSpreadY, fakeSpreadY));
                        Vector2 vel = new Vector2(Main.rand.NextFloat(-1.1f, 1.1f), Main.rand.NextFloat(-2.0f, -0.5f)) * (0.45f + 0.75f * p) * (strongFake ? 1.15f : 1f);
                        int d = Dust.NewDust(spawnPos, 6, 6, DustID.Stone, vel.X, vel.Y, Alpha: strongFake ? 160 : 190, newColor: default, Scale: (strongFake ? 0.98f : 0.85f) + 0.45f * p);
                        Main.dust[d].noGravity = true;
                    }

                    if (strongFake)
                    {
                        SpawnDigDustAt(fakeSurface, strength01: 0.25f + 0.25f * p);
                        if (StateTimer % 28f == 0f)
                            SoundEngine.PlaySound(SoundID.Dig with { Volume = 0.18f, Pitch = -0.35f }, fakeSurface);
                    }
                }

                if (StateTimer % 20f == 0f)
                    SoundEngine.PlaySound(SoundID.Dig with { Volume = 0.22f, Pitch = -0.35f }, surface);

                float shake = MathHelper.Lerp(0.4f, 1.1f, p);
                ScreenShakeSystem.ShakeAt(surface, strength: shake, radius: 700f);
            }

            if (StateTimer < total)
                return;

            CurrentState = AIState.BurrowStrikeEmerge;
            StateTimer = 0;
            NPC.position.X = _burrowStrikeSurfaceX - NPC.width * 0.5f;
            NPC.position.Y = _burrowStrikeEmergeStartY;
            NPC.velocity = Vector2.Zero;
            NPC.alpha = 255;
            NPC.rotation = BurrowStrikeTiltRadians * NPC.spriteDirection;
            NPC.netUpdate = true;
        }

        private void AI_BurrowStrikeEmerge(Player target)
        {
            StateTimer++;

            NPC.dontTakeDamage = true;
            NPC.damage = 0;
            NPC.noGravity = true;
            NPC.noTileCollide = true;

            float t = MathHelper.Clamp(StateTimer / BurrowStrikeEmergeTicks, 0f, 1f);
            float smooth = 1f - (1f - t) * (1f - t);

            NPC.position.Y = MathHelper.Lerp(_burrowStrikeEmergeStartY, _burrowStrikeEmergeTargetY, smooth);
            NPC.alpha = (int)MathHelper.Lerp(255f, 0f, smooth);
            NPC.rotation = MathHelper.Lerp(BurrowStrikeTiltRadians * NPC.spriteDirection, 0f, smooth);

            if (Main.netMode != NetmodeID.Server)
            {
                Vector2 surface = new Vector2(_burrowStrikeSurfaceX, _burrowStrikeSurfaceTopY);
                SpawnDigDustAt(surface, strength01: 0.9f);
            }

            if (t < 1f)
                return;

            NPC.noTileCollide = false;
            NPC.dontTakeDamage = false;
            NPC.damage = NPC.defDamage;
            NPC.noGravity = true;
            NPC.alpha = 0;
            NPC.rotation = 0f;

            // 让落点更贴玩家位置：按“预计落地时间”解算水平速度（尾巴砸点不再飘在周围）
            float timeToLand = System.Math.Max(16f, (2f * BurrowStrikeLeapUpSpeed) / System.Math.Max(0.01f, BurrowStrikeGravity));
            float predictX = target.Center.X + target.velocity.X * timeToLand * 0.65f;
            float vx = (predictX - _burrowStrikeSurfaceX) / timeToLand;
            vx = MathHelper.Clamp(vx, -BurrowStrikeLeapHorizontalSpeed, BurrowStrikeLeapHorizontalSpeed);
            NPC.velocity = new Vector2(vx, -BurrowStrikeLeapUpSpeed);

            CurrentState = AIState.BurrowStrikeLeap;
            StateTimer = 0;
            NPC.netUpdate = true;
        }

        private void AI_BurrowStrikeLeap(Player target)
        {
            StateTimer++;

            NPC.dontTakeDamage = false;
            NPC.damage = NPC.defDamage;
            NPC.noGravity = true;
            NPC.noTileCollide = false;
            NPC.rotation = 0f;

            NPC.velocity.Y = System.Math.Min(BurrowStrikeMaxFallSpeed, NPC.velocity.Y + BurrowStrikeGravity);

            if (!NPC.collideY || NPC.velocity.Y < 0f)
                return;

            if (Main.netMode != NetmodeID.Server)
            {
                Vector2 impactPos = NPC.Bottom;
                for (int i = 0; i < 24; i++)
                {
                    Vector2 v = new Vector2(Main.rand.NextFloat(-4.2f, 4.2f), Main.rand.NextFloat(-5.6f, -1.2f));
                    int d = Dust.NewDust(impactPos + new Vector2(-8, -8), 16, 16, DustID.Stone, v.X, v.Y, Alpha: 120, newColor: default, Scale: 1.2f);
                    Main.dust[d].noGravity = true;
                }

                SoundEngine.PlaySound(SoundID.Item70 with { Volume = 0.55f, Pitch = -0.10f }, impactPos);
                ScreenShakeSystem.ShakeAt(impactPos, strength: 4.2f, radius: 900f);
            }

            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                _burrowStrikeCooldown = RollBurrowStrikeCooldownTicks();
                NPC.netUpdate = true;
            }

            NPC.velocity = new Vector2(NPC.velocity.X * 0.35f, 0f);

            CurrentState = AIState.BurrowStrikeRecover;
            StateTimer = 0;
        }

        private void AI_BurrowStrikeRecover(Player target)
        {
            EnsureNormalCombatPhysics();
            StateTimer++;

            Vector2 desiredVel = new Vector2(0f, -2.6f);
            NPC.velocity = Vector2.Lerp(NPC.velocity, desiredVel, 0.08f);
            NPC.velocity *= 0.985f;

            if (StateTimer < BurrowStrikeRecoverTicks)
                return;

            AttackCooldown = 90;
            ComboCounter = 0;
            CurrentState = AIState.Idle;
            StateTimer = 0;
            NPC.netUpdate = true;
        }

        private bool IsPhase2Active => NPC.life > 0 && NPC.life <= NPC.lifeMax * Phase2LifeRatio;

        private void TryInitPhase2()
        {
            if (_phase2Initialized || !IsPhase2Active)
                return;

            _phase2Initialized = true;
            _burrowStrikeCooldown = RollBurrowStrikeCooldownTicks();
            NPC.netUpdate = true;
        }

        private int RollBurrowStrikeCooldownTicks()
            => Main.rand.Next(BurrowStrikeCooldownMinTicks, BurrowStrikeCooldownMaxTicks + 1);

        private int RollBurrowWarningTicks()
            => Main.rand.Next(BurrowStrikeWarningMinTicks, BurrowStrikeWarningMaxTicks + 1);

        private void StartBurrowStrike(Player target)
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
                return;

            _burrowStrikeWarningTotalTicks = RollBurrowWarningTicks();
            if (!TryPickBurrowStrikeTarget(target))
            {
                _burrowStrikeCooldown = 60;
                NPC.netUpdate = true;
                return;
            }

            PickBurrowStrikeFakeWarnings(target);

            int faceDir = target.Center.X >= NPC.Center.X ? 1 : -1;
            NPC.direction = faceDir;
            NPC.spriteDirection = faceDir;

            CurrentState = AIState.BurrowStrikeEnter;
            StateTimer = 0;
            NPC.netUpdate = true;
        }

        private bool TryPickBurrowStrikeTarget(Player target)
        {
            float offsetTiles = Main.rand.NextFloat(BurrowStrikeTargetOffsetMinTiles, BurrowStrikeTargetOffsetMaxTiles);
            float offset = offsetTiles * 16f * (Main.rand.NextBool() ? 1f : -1f);
            float desiredX = target.Center.X + offset;

            for (int attempt = 0; attempt < 6; attempt++)
            {
                float x = desiredX + Main.rand.NextFloat(-16f, 16f) * attempt;
                if (TryFindSurfaceTopY(x, target.Bottom.Y, out float surfaceWorldX, out float surfaceTopY, out float emergeTargetY))
                {
                    _burrowStrikeSurfaceX = surfaceWorldX;
                    _burrowStrikeSurfaceTopY = surfaceTopY;
                    _burrowStrikeEmergeTargetY = emergeTargetY;
                    _burrowStrikeEmergeStartY = emergeTargetY + BurrowStrikeRiseOffset;
                    return true;
                }
            }

            return false;
        }

        private void PickBurrowStrikeFakeWarnings(Player target)
        {
            _burrowStrikeFakeCount = 0;
            _burrowStrikeFakeSurfaceX1 = 0f;
            _burrowStrikeFakeSurfaceTopY1 = 0f;
            _burrowStrikeFakeSurfaceX2 = 0f;
            _burrowStrikeFakeSurfaceTopY2 = 0f;
            _burrowStrikeFakeStrongIndex = -1;

            for (int i = 0; i < 2; i++)
            {
                for (int attempt = 0; attempt < 10; attempt++)
                {
                    float offTiles = Main.rand.NextFloat(BurrowStrikeFakeMinOffsetTiles, BurrowStrikeFakeMaxOffsetTiles);
                    float x = _burrowStrikeSurfaceX + offTiles * 16f * (Main.rand.NextBool() ? 1f : -1f);
                    if (!TryFindSurfaceTopY(x, target.Bottom.Y, out float surfaceWorldX, out float surfaceTopY, out _))
                        continue;

                    if (System.Math.Abs(surfaceWorldX - _burrowStrikeSurfaceX) < 6f * 16f)
                        continue;

                    if (_burrowStrikeFakeCount >= 1 && System.Math.Abs(surfaceWorldX - _burrowStrikeFakeSurfaceX1) < 6f * 16f)
                        continue;

                    if (_burrowStrikeFakeCount == 0)
                    {
                        _burrowStrikeFakeSurfaceX1 = surfaceWorldX;
                        _burrowStrikeFakeSurfaceTopY1 = surfaceTopY;
                    }
                    else
                    {
                        _burrowStrikeFakeSurfaceX2 = surfaceWorldX;
                        _burrowStrikeFakeSurfaceTopY2 = surfaceTopY;
                    }

                    _burrowStrikeFakeCount++;
                    break;
                }
            }

            // 让“假预警”偶尔强到几乎像真预警（但仍不震屏），增加欺骗性
            if (_burrowStrikeFakeCount > 0 && Main.rand.NextBool(3))
                _burrowStrikeFakeStrongIndex = _burrowStrikeFakeCount == 1 ? 0 : Main.rand.Next(2);
        }

        private bool TryFindSurfaceTopY(float worldX, float hintWorldY, out float surfaceWorldX, out float surfaceTopY, out float emergeTargetY)
        {
            surfaceWorldX = 0f;
            surfaceTopY = 0f;
            emergeTargetY = 0f;

            int tileX = Utils.Clamp((int)(worldX / 16f), 10, Main.maxTilesX - 11);
            int tileY = Utils.Clamp((int)(hintWorldY / 16f), 10, Main.maxTilesY - 11);

            int foundSolidY = -1;
            int scanEnd = System.Math.Min(tileY + 420, Main.maxTilesY - 11);
            for (int yy = tileY; yy <= scanEnd; yy++)
            {
                if (!WorldGen.SolidOrSlopedTile(tileX, yy))
                    continue;

                foundSolidY = yy;
                break;
            }

            if (foundSolidY == -1)
                return false;

            surfaceWorldX = tileX * 16f + 8f;
            surfaceTopY = foundSolidY * 16f;
            emergeTargetY = surfaceTopY - NPC.height;

            Vector2 pos = new Vector2(surfaceWorldX - NPC.width * 0.5f, emergeTargetY);
            for (int i = 0; i < 60 && Collision.SolidCollision(pos, NPC.width, NPC.height); i++)
            {
                pos.Y -= 16f;
                emergeTargetY -= 16f;
            }

            return !Collision.SolidCollision(pos, NPC.width, NPC.height);
        }

        private void EnsureNormalCombatPhysics()
        {
            if (CurrentState == AIState.Spawning || CurrentState == AIState.Dying)
                return;

            NPC.dontTakeDamage = false;
            NPC.damage = NPC.defDamage;
            NPC.noGravity = true;
            NPC.noTileCollide = false;
            NPC.alpha = 0;
            if (CurrentState != AIState.BurrowStrikeEnter &&
                CurrentState != AIState.BurrowStrikeWarning &&
                CurrentState != AIState.BurrowStrikeEmerge)
            {
                NPC.rotation = 0f;
            }
        }

        private void SpawnPhase2AuraDust()
        {
            if (!IsPhase2Active)
                return;

            if (CurrentState == AIState.Dying ||
                CurrentState == AIState.Spawning ||
                CurrentState == AIState.BurrowStrikeEnter ||
                CurrentState == AIState.BurrowStrikeWarning ||
                CurrentState == AIState.BurrowStrikeEmerge)
            {
                return;
            }

            if (Main.rand.NextBool(3))
            {
                Vector2 p = NPC.Center + Main.rand.NextVector2Circular(NPC.width * 0.45f, NPC.height * 0.45f);
                Vector2 v = (p - NPC.Center).SafeNormalize(Vector2.UnitX) * Main.rand.NextFloat(0.6f, 1.8f);
                int d = Dust.NewDust(p, 4, 4, DustID.Stone, v.X, v.Y, Alpha: 170, newColor: default, Scale: Main.rand.NextFloat(0.75f, 1.05f));
                Main.dust[d].noGravity = true;
            }
        }

        private static void SpawnDigDustAt(Vector2 worldPos, float strength01)
        {
            strength01 = MathHelper.Clamp(strength01, 0f, 1f);
            int count = 2 + (int)(10f * strength01);
            for (int i = 0; i < count; i++)
            {
                Vector2 spawnPos = worldPos + Main.rand.NextVector2Circular(18f + 18f * strength01, 10f + 10f * strength01);
                Vector2 vel = new Vector2(Main.rand.NextFloat(-2.4f, 2.4f), Main.rand.NextFloat(-3.6f, -0.8f)) * (0.55f + 0.85f * strength01);
                int d = Dust.NewDust(spawnPos, 6, 6, DustID.Stone, vel.X, vel.Y, Alpha: 160, newColor: default, Scale: 0.95f + 0.55f * strength01);
                Main.dust[d].noGravity = true;
            }
        }

        public override bool CheckDead()
        {
            // 第一次“被打死”时，不立刻死亡，转入死亡演出
            if (CurrentState != AIState.Dying)
            {
                CurrentState = AIState.Dying;
                StateTimer = 0f;

                NPC.life = 1;
                NPC.dontTakeDamage = true;
                NPC.noTileCollide = true;
                NPC.velocity = Vector2.Zero;

                // 锁定死亡演出期间的朝向与角度：面对玩家但保持固定，不翻转也不改变角度
                int dir = NPC.spriteDirection;
                if (NPC.HasValidTarget)
                {
                    Player target = Main.player[NPC.target];
                    if (target != null && target.active)
                        dir = (target.Center.X >= NPC.Center.X) ? 1 : -1;
                }
                dir = (dir == 0) ? 1 : dir;
                DyingLockedSpriteDirection = dir;
                NPC.spriteDirection = dir;
                NPC.rotation = 0f;

                NPC.netUpdate = true;
                return false;
            }

            // 演出结束后才允许真正死亡
            if (StateTimer >= DyingDurationTicks)
                return true;

            // 演出中保持固定角度
            NPC.rotation = 0f;

            NPC.life = 1;
            return false;
        }

        public override void ModifyNPCLoot(NPCLoot npcLoot)
        {
            // 线索物品：始终只掉落“一个”世界掉落（非按玩家独立掉落）。
            // 单人：掉一个。
            // 联机：服务器生成一个，全体都能看见，但最终只有一个人能捡到（正常的世界物品行为）。
            npcLoot.Add(ItemDropRule.Common(ModContent.ItemType<StrangeStone>(), chanceDenominator: 1, minimumDropped: 1, maximumDropped: 1));
        }

        public override void OnKill()
        {
            // 这里不再手动 Item.NewItem 掉落，避免联机/演出二次结算等情况下重复掉落。

            LuxcinderWorld.strangeStoneDefeated = true;
            if (Main.netMode == NetmodeID.Server)
            {
                NetMessage.SendData(MessageID.WorldData);
            }
        }

        public override float SpawnChance(NPCSpawnInfo spawnInfo)
        {
            // 不使用原版生成系统，使用自定义生成逻辑
            return 0f;
        }
    }
}
