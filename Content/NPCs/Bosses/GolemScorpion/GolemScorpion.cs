using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Content.Items.Mission;
using Luxcinder.Content.Tiles.Building.AncientDeepLightPortal;
using Terraria.GameContent;

namespace Luxcinder.Content.NPCs.Bosses.GolemScorpion
{
    /// <summary>
    /// 石蝎子
    /// </summary>
    [AutoloadBossHead]
    public class GolemScorpion : ModNPC
    {
        #region 常量定义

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
        private const int SpawnAnimSpeed = 6;
        private const int IdleAnimSpeed = 10;
        private const int AttackAnimSpeed = 5;

        // 移动参数
        private const float MaxSpeed = 4f;              // 最大速度（待机追踪）
        private const float Acceleration = 0.22f;       // 待机追踪加速度（用于“蝙蝠式飞行”那段速度叠加）
        private const float AttackSpeed = 8f;           // 攻击俯冲速度（保持原有攻击强度）
        private const float AttackRange = 200f;         // 进入攻击状态的距离
        private const float IdleHoverRange = 300f;      // 悬停范围
        private const float VerticalOscillation = 0.5f; // 垂直振荡幅度（仅用于“柔和飞行”）

        // 组合节奏：连续攻击若干次后后撤，再来一次较慢的远程冲刺
        private const int ComboAttacksBeforeCharge = 3;
        private const int RetreatDurationTicks = 36;
        private const float RetreatSpeed = 3.2f;
        private const int ChargeDurationTicks = 45;
        private const float ChargeSpeed = 6.0f; // 远程冲刺：比 AttackSpeed 慢一些（大前期小 Boss）

        // 追踪“柔和度”参数
        private const float IdleVelocityLerp = 0.08f;
        private const float RetreatVelocityLerp = 0.14f;
        private const float ChargeHomingLerp = 0.03f;
        private const float GeneralDamping = 0.985f;

        // 死亡演出：颤抖上升，颤抖逐渐加剧直到真正死亡
        private const int DyingDurationTicks = 120;        // 2 秒左右
        private const float DyingRiseSpeedStart = -1.2f;   // 初始上升速度（向上为负）
        private const float DyingRiseSpeedEnd = -3.6f;     // 结束上升速度
        private const float DyingShakeVelStart = 0.15f;    // 初始颤抖速度幅度
        private const float DyingShakeVelEnd = 1.35f;      // 结束颤抖速度幅度
 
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
            Dying = 5       // 死亡演出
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

        #endregion

        public override void SetStaticDefaults()
        {
            Main.npcFrameCount[Type] = TotalFrameCount;
            NPCID.Sets.DangerDetectRange[Type] = 400;
        }

        public override void OnSpawn(Terraria.DataStructures.IEntitySource source)
        {
            // 初始生成时从下方偏移并透明开始
            const float riseOffset = 48f; // 像素，从下方升起的距离
                                           // 记录起始与目标 Y 到 localAI，避免覆盖 ai 数组
            NPC.position.Y += riseOffset;
            NPC.localAI[0] = NPC.position.Y; // startY
            NPC.localAI[1] = NPC.position.Y - riseOffset; // targetY
            NPC.localAI[2] = 0f; // OscillationPhase

            CurrentState = AIState.Spawning;
            StateTimer = 0f;
            AttackCooldown = 0f;
            ComboCounter = 0;

            NPC.alpha = 255; // 完全透明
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

        public override void AI()
        {
            // 确保有目标
            if (!NPC.HasValidTarget)
            {
                NPC.TargetClosest(true);
            }

            Player target = Main.player[NPC.target];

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
            }

            // 更新朝向（根据水平速度）
            if (NPC.velocity.X > 0.1f)
                NPC.spriteDirection = 1;
            else if (NPC.velocity.X < -0.1f)
                NPC.spriteDirection = -1;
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

            if (t >= 1f)
            {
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
            StateTimer++;
            OscillationPhase += 0.05f; // 振荡相位递增

            Vector2 toPlayer = target.Center - NPC.Center;
            float distance = toPlayer.Length();

            // 目标速度：以 MaxSpeed 追踪玩家，并叠加轻微上下拍动
            if (distance > 24f)
            {
                Vector2 dir = toPlayer.SafeNormalize(Vector2.Zero);
                float verticalOffset = (float)System.Math.Sin(OscillationPhase) * VerticalOscillation;
                dir.Y += verticalOffset;
                dir = dir.SafeNormalize(Vector2.Zero);

                Vector2 desiredVel = dir * MaxSpeed;
                NPC.velocity = Vector2.Lerp(NPC.velocity, desiredVel, IdleVelocityLerp);
            }
            else
            {
                // 太近就柔和减速，避免“贴脸抖动”
                NPC.velocity *= 0.90f;
            }

            // 通用阻尼，减少突兀感
            NPC.velocity *= GeneralDamping;

            // 冷却递减
            if (AttackCooldown > 0)
                AttackCooldown--;

            // 进入攻击范围且冷却完毕时，切换到攻击状态（保持原本触发条件）
            if (distance < AttackRange && AttackCooldown <= 0)
            {
                CurrentState = AIState.Attacking;
                StateTimer = 0;

                // 原攻击逻辑：朝玩家一次俯冲
                Vector2 attackDir = toPlayer.SafeNormalize(Vector2.Zero);
                NPC.velocity = attackDir * AttackSpeed;

                NPC.netUpdate = true;
            }
        }

        /// <summary>
        /// 攻击状态 AI - 俯冲攻击（保留原攻击逻辑），结束后根据连击数插入“后撤 -> 远程冲刺”。
        /// </summary>
        private void AI_Attacking(Player target)
        {
            StateTimer++;

            // 攻击过程中逐渐减速（原行为）
            NPC.velocity *= 0.98f;

            // 攻击动画播放完毕或超时后结束
            if (StateTimer < AttackFrameCount * AttackAnimSpeed * 2)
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
            StateTimer++;

            Vector2 away = NPC.Center - target.Center;
            if (away.LengthSquared() < 0.001f)
                away = new Vector2(NPC.direction, 0f);

            Vector2 desiredVel = away.SafeNormalize(Vector2.Zero) * RetreatSpeed;
            NPC.velocity = Vector2.Lerp(NPC.velocity, desiredVel, RetreatVelocityLerp);
            NPC.velocity *= GeneralDamping;

            if (StateTimer >= RetreatDurationTicks)
            {
                CurrentState = AIState.Charging;
                StateTimer = 0;

                // 进入冲刺时给一个起始速度（后续再小幅修正方向）
                Vector2 toPlayer = (target.Center - NPC.Center).SafeNormalize(Vector2.Zero);
                NPC.velocity = toPlayer * ChargeSpeed;

                NPC.netUpdate = true;
            }
        }

        private void AI_Charging(Player target)
        {
            StateTimer++;

            // 远程冲刺：速度不快，但会轻微追踪，动作更连贯
            Vector2 toPlayer = target.Center - NPC.Center;
            Vector2 desiredVel = toPlayer.SafeNormalize(Vector2.Zero) * ChargeSpeed;
            NPC.velocity = Vector2.Lerp(NPC.velocity, desiredVel, ChargeHomingLerp);

            // 保持冲刺速度稳定（避免过度衰减导致“滑行停住”）
            float len = NPC.velocity.Length();
            if (len > ChargeSpeed)
                NPC.velocity = NPC.velocity / len * ChargeSpeed;

            if (StateTimer >= ChargeDurationTicks)
            {
                CurrentState = AIState.Idle;
                StateTimer = 0;
                AttackCooldown = 120; // 冲刺后也给一点冷却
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

            float t = MathHelper.Clamp(StateTimer / DyingDurationTicks, 0f, 1f);
            float ease = t * t; // 颤抖/上升随时间加速

            float rise = MathHelper.Lerp(DyingRiseSpeedStart, DyingRiseSpeedEnd, ease);
            float shake = MathHelper.Lerp(DyingShakeVelStart, DyingShakeVelEnd, ease);

            // 用 sin/cos 做确定性的“颤抖”，避免纯随机导致联机不同步
            float phaseA = StateTimer * 0.90f + NPC.whoAmI * 1.70f;
            float phaseB = StateTimer * 1.35f + NPC.whoAmI * 2.90f;

            float vx = (float)System.Math.Sin(phaseA) * shake;
            float vy = (float)System.Math.Cos(phaseB) * shake * 0.35f;

            NPC.velocity = new Vector2(vx, rise + vy);
            NPC.rotation = (float)System.Math.Sin(phaseA) * 0.12f * ease;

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

                NPC.netUpdate = true;
                return false;
            }

            // 演出结束后才允许真正死亡
            if (StateTimer >= DyingDurationTicks)
                return true;

            NPC.life = 1;
            return false;
        }

        public override void OnKill()
        {
            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                // 死亡时必定掉落奇怪的石头物品
                Item.NewItem(NPC.GetSource_Death(), NPC.getRect(), ModContent.ItemType<StrangeStone>());
            }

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
