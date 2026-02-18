using Microsoft.Xna.Framework;
using System.IO;
using Luxcinder.Content.Items.Mission;
using Luxcinder.Content.Items.BOSS_Booty.GolemScorpionItems;
using Luxcinder.Content.Tiles.Building.AncientDeepLightPortal;
using Luxcinder.Content.Effects;
using Luxcinder.Content.Projectiles.Bosses.GolemScorpionProjectiles;
using Luxcinder.Content.NPCs.Bosses.GolemScorpion.UI;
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
        // 用户更新的贴图为 41 帧（0~40），新增段落 25~40 对应“天降石碎”技能序列。
        public override string Texture => "Luxcinder/Content/NPCs/Bosses/GolemScorpion/GolemScorpion";

        #region 常量定义

        // 召唤/出生氛围特效的渐入时长（tick）。
        // 该值会被 `GolemScorpionSummonEffectSystem` 读取，避免“跨文件魔法同步”。
        public const float SummonEffectFadeInTicks = 60f;

        // 动画帧配置
        private const int SpawnFrameCount = 15;     // 出生动画帧数
        private const int IdleFrameCount = 5;       // 待机动画帧数
        private const int AttackFrameCount = 5;     // 攻击动画帧数
        private const int SkyShatterFrameCount = 16; // 天降石碎动画帧数（贴图帧 25~40）
        private const int TotalFrameCount = SpawnFrameCount + IdleFrameCount + AttackFrameCount + SkyShatterFrameCount; // 总帧数

        // -------- 属性（对标“克苏鲁之眼”阶段；保持略弱，但别像打小怪）--------
        // 说明：这里设定的是“单人基准值”，联机会在 ApplyDifficultyAndPlayerScaling 里再做温和的血量缩放。
        private const int ClassicLifeMax = 2200;
        private const int ClassicDamage = 15;
        private const int ClassicDefense = 8;

        private const int ExpertLifeMax = 3000;
        private const int ExpertDamage = 23;
        private const int ExpertDefense = 10;

        private const int MasterLifeMax = 3800;
        private const int MasterDamage = 34;
        private const int MasterDefense = 12;

        // 传奇（通常是“受虐/天顶”等种子 + 大师）：比大师更强一点，但仍保持“略弱于克眼”的定位。
        private const int LegendaryLifeMax = 4400;
        private const int LegendaryDamage = 40;
        private const int LegendaryDefense = 14;

        // 动画起始帧索引
        private const int SpawnFrameStart = 0;
        private const int IdleFrameStart = SpawnFrameCount;
        private const int AttackFrameStart = SpawnFrameCount + IdleFrameCount;
        private const int SkyShatterFrameStart = AttackFrameStart + AttackFrameCount; // 新增技能段：贴图帧 25~40

        // 动画速度（每多少 tick 切换一帧）
        // 需求：贴图播放速度 -50%（更慢）=> tick/帧 *2
        private const int SpawnAnimSpeed = 12;
        private const int IdleAnimSpeed = 20;
        private const int AttackAnimSpeed = 10;
        private const int SkyShatterAnimSpeed = 8; // 天降碎石贴图播放速度 -50%
        private const int SkyShatterProjectileFireGlobalFrame = 30; // 播放到第 30 帧时发射碎片（全局帧索引）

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
        private const float ChargeOvershootDistance = 96f; // 贯穿：越过玩家的距离（像“身位”）
        private const int ChargeMaxTicks = 140;
        private const int ChargeWindupTicks = 16;
        private const int ChargeAccelTicks = 18;
        private const int RetreatSteerInTicks = 18;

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

        // 防卡墙：当 Boss 长时间“在动但动不了”，强制用一次钻地袭击脱困
        private const int UnstuckDetectTicks = 72; // 1.2s
        private const int UnstuckCooldownTicks = 180; // 3s，避免连续抽风
        private const float UnstuckVelocityThreshold = 1.10f;
        private const float UnstuckMoveThreshold = 0.75f;
        private const int UnstuckSolidCollisionTicks = 24; // 若卡进实体方块，允许更快触发

        // 脱战/追击：玩家跑出一屏时 Boss 直接钻地跟进；太远则消失（不掉落，只是撤退）
        private const float DedicatedServerOneScreenRadiusPixels = 1400f;
        private const float OffscreenRelocateTriggerScreens = 1.05f;
        private const int OffscreenRelocateCooldownTicks = 90; // 1.5s，避免连续钻地刷屏
        private const float TooFarDespawnScreens = 4.0f;
        private const int TooFarDespawnDelayTicks = 180; // 3s，避免短暂拉远就消失

        // 冲刺跳跃：钻地伏击的“空中简化版”，直接抛物线跳到玩家头顶附近并砸地
        private const int DashLeapCooldownMinTicks = 6 * 60;
        private const int DashLeapCooldownMaxTicks = 10 * 60;
        private const int DashLeapWindupTicks = 14;
        private const int DashLeapMinFlightTicks = 34;
        private const int DashLeapMaxFlightTicks = 52;
        // 小跳整体速度 -30%（更给玩家容错）
        private const float DashLeapGravity = 0.36f * 0.70f;
        private const float DashLeapMaxFallSpeed = 16.5f * 0.70f;
        private const float DashLeapMaxHorizSpeed = 7.2f * 0.70f;
        private const float DashLeapMinUpSpeed = 8.5f * 0.70f;
        private const float DashLeapMaxUpSpeed = 18.5f * 0.70f;
        private const float DashLeapTriggerMinRange = 240f;
        private const float DashLeapTriggerMaxRange = 720f;

        // “双峰随机”落点：偶尔偏精准，其余为“身位范围”的容错落点
        private const float DualPeakPreciseChanceClassic = 0.18f;
        private const float DualPeakPreciseChanceExpert = 0.22f;
        private const float DualPeakPreciseChanceMaster = 0.28f;
        private const float DualPeakPreciseChanceLegendary = 0.33f;

        private const float DualPeakPreciseRadiusTiles = 1.25f;
        private const float DualPeakForgivingRadiusTiles = 4.0f;
        private const float DualPeakForgivingMinOffsetTiles = 1.5f;

        // 超远“浮空撞击”：50% 以下每 10 秒左右一次
        // 1) 蓄力期：轻轻慢慢浮空，身边一圈石粒子环绕
        // 2) 起手：倾斜 45° 用贴图底部冲出去撞击玩家
        // 3) 飞行：慢慢回正，直到撞到地面收招
        private const float LongArcDashTriggerLifeRatio = 0.50f;
        private const int LongArcDashCooldownMinTicks = 9 * 60;
        private const int LongArcDashCooldownMaxTicks = 11 * 60;
        private const int LongArcDashWindupTicks = 36;
        private const int LongArcDashMinFlightTicks = 46;
        private const int LongArcDashMaxFlightTicks = 70;
        private const float LongArcDashGravity = 0.34f;
        private const float LongArcDashMaxFallSpeed = 22.0f;
        private const float LongArcDashMaxHorizSpeed = 14.0f;
        private const float LongArcDashMaxDownSpeed = 7.0f;
        private const float LongArcDashMinUpSpeed = 12.0f;
        private const float LongArcDashMaxUpSpeed = 26.0f;
        private const float LongArcDashTriggerMinRange = 620f;
        private const float LongArcDashTriggerMaxRange = 2600f;
        private const float LongArcDashDamageMul = 1.35f;
        private const float LongArcDashOvershootMinTiles = 6.0f;
        private const float LongArcDashOvershootMaxTiles = 12.0f;
        private const float LongArcDashTargetPreciseRadiusTiles = 2.0f; // 精准也别太准
        private const float LongArcDashTargetForgivingRadiusTiles = 7.0f;
        private const float LongArcDashTargetForgivingMinOffsetTiles = 2.0f;
        private const float LongArcDashPreciseChance = 0.50f;

        // 新技能：天降石碎（在贴图 25~40 段播放；到全局第 30 帧抛射碎片；结束后大跳砸地）
        private const int SkyShatterCooldownMinTicks = 9 * 60;
        private const int SkyShatterCooldownMaxTicks = 14 * 60;
        private const float SkyShatterTriggerMinRange = 280f;
        private const float SkyShatterTriggerMaxRange = 1100f;
        // 数量 -30%（原 10~25）
        private const int SkyShatterDebrisMinCount = 7;
        private const int SkyShatterDebrisMaxCount = 18;
        private const float SkyShatterDebrisHorizSpeed = 7.2f;
        private const float SkyShatterDebrisMinUpSpeed = 12.0f;
        private const float SkyShatterDebrisMaxUpSpeed = 22.0f;
        // 摔落速度：整体 +30%（通过弹幕重力/落速倍率实现）
        private const float SkyShatterDebrisFallSpeedMul = 0.78f;

        // 技能收尾：大跳砸地（降低运动速度，提高容错）
        private const int SkyShatterSlamWindupTicks = 10;
        private const int SkyShatterSlamMinFlightTicks = 72;
        private const int SkyShatterSlamMaxFlightTicks = 120;
        private const float SkyShatterSlamGravity = 0.30f * 0.85f;
        private const float SkyShatterSlamMaxFallSpeed = 22.0f * 0.80f;
        private const float SkyShatterSlamMaxHorizSpeed = 12.0f * 0.75f;
        private const float SkyShatterSlamMinUpSpeed = 18.0f * 0.85f;
        private const float SkyShatterSlamMaxUpSpeed = 30.0f * 0.85f;
        private const int DashLeapTriggerChanceDenom = 3; // 1/3 概率触发

        // 死亡尾杀（重做）：
        // 1) 缓升：从当前高度，缓慢上升到“自身上方半个屏幕”的高度（不飞出视野）
        // 2) 蓄力颤抖：从轻微到剧烈，持续较长时间
        // 3) 原地自爆：自爆效果 + 音效，然后触发慢速、少量碎石弹幕雨
        private const int DyingAscendTicks = 240;
        private const int DyingTrembleChargeTicks = 120; // 自爆前颤抖时间 再 -30%
        private const int DyingPostExplodeRainTicks = 0; // 自爆与真正死亡同帧：不再需要“自爆后阶段”
        private const int DyingDurationTicks = DyingAscendTicks + DyingTrembleChargeTicks + DyingPostExplodeRainTicks;
        private const int DyingEnterBlendTicks = 18; // 战斗 -> 尾杀接管的柔和过渡
        private const float DyingRiseHeightScreenHalfMul = 0.42f; // 飞升高度 再 -30%（上移半屏 * 0.42）

        // 尾杀：碎石雨数量与速度（偏保守，避免前期玩家无解）
        private const int DyingPreExplodeDebrisIntervalTicks = 30; // 刚进入尾杀就开始落石压迫玩家
        private const int DyingPreExplodeDebrisMinPerBurst = 3; // 数量 2~3 倍
        private const int DyingPreExplodeDebrisMaxPerBurst = 5;
        private const int DyingDebrisRainIntervalTicks = 18;
        private const int DyingDebrisRainMinPerBurst = 10; // 数量 2~3 倍
        private const int DyingDebrisRainMaxPerBurst = 9;
        private const float DyingDebrisRainFallSpeedMul = 0.364f; // 越小越慢；这里已整体 +30%

        // 技能触发血量门槛
        private const float BurrowStrikeTriggerLifeRatio = 0.70f;
        private const float SkyShatterTriggerLifeRatio = 0.40f;
        private const float DyingTremblePixelsStart = 0.8f;  // 开始：轻微颤抖
        private const float DyingTremblePixelsEnd = 14.0f;   // 临近自爆：非常剧烈
        private const float DyingTremblePosMul = 1.00f;

        // 暴走连跳机制：
        // - 30% 以下开始启用：每次“大跳砸地”后接连跳（技能期间不进行其它攻击）
        // - 10% 以下增强：从 3 连跳提升为 5 连跳
        private const float RageHopMechanicTriggerLifeRatio = 0.30f;
        private const float RageHopFrenzyTriggerLifeRatio = 0.10f;
        private const int RageHopBaseCount = 3;
        private const int RageHopFrenzyCount = 5;
        private const int RageHopWindupTicks = 10;
        private const int RageHopMinFlightTicks = 28;
        private const int RageHopMaxFlightTicks = 46;
        private const float RageHopGravity = DashLeapGravity; // 复用小跳重力，手感一致
        private const float RageHopMaxFallSpeed = DashLeapMaxFallSpeed;
        private const float RageHopMaxHorizSpeed = DashLeapMaxHorizSpeed * 1.10f; // 三连更连贯
        private const float RageHopMinUpSpeed = DashLeapMinUpSpeed * 1.05f;
        private const float RageHopMaxUpSpeed = DashLeapMaxUpSpeed * 1.05f;
        private const float RageHopTargetOffsetMaxTiles = 10.5f;
        private const float RageHopMinOffsetFromPlayerTiles = 3.0f;
        private const float RageHopAvoidSameTargetXTiles = 8.5f;

        // 二阶段：伏地突击（基础 8~15 秒一次；30% 以下每掉 5% 更频繁一点，但有下限避免过快）
        private const float Phase2LifeRatio = 0.50f;
        private const float Phase2PanicLifeRatio = 0.20f;
        private const float BurrowStrikeRageStartLifeRatio = 0.30f;
        private const float BurrowStrikeRageStepLifeRatio = 0.05f;
        private const int BurrowStrikeCooldownMinTicks = 8 * 60;
        private const int BurrowStrikeCooldownMaxTicks = 15 * 60;
        private const int BurrowStrikeCooldownRageMinFloorTicks = 6 * 60;
        private const int BurrowStrikeCooldownRageMaxFloorTicks = 9 * 60;
        // 30% 以下：伏地突击额外 +50% 频率（冷却 /1.5），并加一个更低的下限避免无限快。
        private const float BurrowStrikeLowLifeCooldownDivisor = 1.5f;
        private const int BurrowStrikeCooldownLowLifeMinFloorTicks = 4 * 60;
        private const int BurrowStrikeCooldownLowLifeMaxFloorTicks = 6 * 60;
        // 30% 以下：移速与攻击运动速度 +20%
        private const float LowLifeBoostLifeRatio = 0.30f;
        private const float LowLifeSpeedMultiplier = 1.20f;
        private const int BurrowStrikeCooldownMinReducePerStepTicks = 45;
        private const int BurrowStrikeCooldownMaxReducePerStepTicks = 75;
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
        private const float BurrowStrikeLeapUpSpeed = 14.8f;
        private const float BurrowStrikeLeapHorizontalSpeed = 5.8f;
        private const float BurrowStrikeGravity = 0.32f;
        private const float BurrowStrikeMaxFallSpeed = 16f;
        private const float BurrowStrikeTargetOffsetMinTiles = 3f;
        private const float BurrowStrikeTargetOffsetMaxTiles = 12f;
        private const float BurrowStrikeWarningSpreadX = 96f; // 预警范围 x3（原 32）
        private const float BurrowStrikeWarningSpreadY = 10f;
        // 钻地突击预警：不再是“真点 + 若干假点”，而是生成 3 个同规格预警圈，Boss 随机从其中一个破土。
        private const int BurrowStrikeWarningRingCount = 3;
        private const float BurrowStrikeWarningRingMinSeparationTiles = 18f;      // 预警圈之间尽量分散（更远一点，避免聚一坨）
        private const float BurrowStrikeWarningRingMinChangeFromLastTiles = 12f;  // 破土点尽量避免与上一次过近
        private const float BurrowStrikeWarningRingScreenMarginPixels = 90f;      // 不要贴着屏幕边缘，视觉更自然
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
            BurrowStrikeRecover = 10, // 伏地突击：收招
            ChargeWindup = 11,        // 普通冲刺：短前摇（更“像生物”而非状态机瞬切）
            DashLeapWindup = 12,      // 冲刺跳跃：短前摇
            DashLeap = 13,            // 冲刺跳跃：飞行抛物线

            SkyShatter = 14,              // 天降石碎：技能序列帧 + 抛射碎片
            SkyShatterSlamWindup = 15,    // 天降石碎：结尾大跳前摇
            SkyShatterSlam = 16,          // 天降石碎：大跳砸地

            RageHopWindup = 17,           // 10% 暴走：三连小跳前摇
            RageHop = 18,                 // 10% 暴走：三连小跳飞行

            LongArcDashWindup = 19,       // 50% 以下：超远弹射冲刺蓄力
            LongArcDash = 20,             // 50% 以下：超远弹射冲刺（抛物线贯穿，可穿墙）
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
        private float _burrowStrikeWarningSpreadX;
        private float _burrowStrikeWarningSpreadY;
        private float _burrowStrikeSurfaceX;
        private float _burrowStrikeSurfaceTopY;
        private float _burrowStrikeEmergeStartY;
        private float _burrowStrikeEmergeTargetY;
        private int _burrowStrikeWarningRingCount;
        private float _burrowStrikeWarningRingSurfaceX1;
        private float _burrowStrikeWarningRingSurfaceTopY1;
        private float _burrowStrikeWarningRingSurfaceX2;
        private float _burrowStrikeWarningRingSurfaceTopY2;
        private float _burrowStrikeWarningRingSurfaceX3;
        private float _burrowStrikeWarningRingSurfaceTopY3;
        private float _burrowStrikeWarningRingSurfaceX4;
        private float _burrowStrikeWarningRingSurfaceTopY4;
        private float _burrowStrikeLastEmergeSurfaceX = float.NaN;

        // 10% 暴走：触发与三连小跳
        private bool _rage10Triggered;
        private bool _rage10WasAbove = true;
        private int _rageHopRemaining;
        private int _rageHopFlightTotalTicks;
        private float _rageHopTargetSurfaceTopY;
        private float _rageHopTargetCenterX;
        private float _rageHopTargetCenterY;
        private float _rageHopStartVelX;
        private float _rageHopStartVelY;
        private float _rageHopLastTargetX = float.NaN;

        private float _chargeDirX;
        private float _chargeDirY;
        private float _chargeAimX;
        private float _chargeAimY;

        private int _unstuckTicks;
        private int _unstuckCooldown;
        private int _unstuckSolidTicks;
        private float _unstuckPrevCenterX;
        private float _unstuckPrevCenterY;
        private bool _unstuckHasPrevCenter;

        private int _offscreenRelocateCooldown;
        private int _tooFarTicks;
        private bool _burrowRelocateMode;

        private int _dashLeapCooldown;
        private int _dashLeapFlightTotalTicks;
        private float _dashLeapTargetCenterX;
        private float _dashLeapTargetCenterY;
        private float _dashLeapTargetSurfaceTopY;
        private float _dashLeapStartVelX;
        private float _dashLeapStartVelY;

        private int _longArcDashCooldown;
        private int _longArcDashFlightTotalTicks;
        private float _longArcDashAimSurfaceX;
        private float _longArcDashTargetSurfaceTopY;
        private float _longArcDashStartVelX;
        private float _longArcDashStartVelY;

        private int _skyShatterCooldown;
        private bool _skyShatterFired;
        private int _skySlamFlightTotalTicks;
        private float _skySlamTargetSurfaceTopY;
        private float _skySlamStartVelX;
        private float _skySlamStartVelY;

        private bool _dyingInitialized;
        private float _dyingAnchorCenterX;
        private float _dyingAnchorCenterY;
        private float _dyingStartCenterX;
        private float _dyingStartCenterY;
        private float _dyingExplodeTargetCenterY;
        private bool _dyingExploded;
        private float _dyingExplodeCenterX;
        private float _dyingExplodeCenterY;

        private bool _dialogueLifeRatioInitialized;
        private float _dialogueLastLifeRatio = 1f;
        private int _dialogueLineMask;

        #endregion

        private float GetLifeRatio()
            => NPC.lifeMax <= 0 ? 1f : NPC.life / (float)NPC.lifeMax;

        private bool IsLowLifeBoostActive()
            => NPC.active && NPC.life > 0 && GetLifeRatio() <= LowLifeBoostLifeRatio;

        private bool IsBurrowStrikeEnabled()
            => NPC.active && NPC.life > 0 && GetLifeRatio() <= BurrowStrikeTriggerLifeRatio;

        private bool IsLongArcDashEnabled()
            => NPC.active && NPC.life > 0 && GetLifeRatio() <= LongArcDashTriggerLifeRatio;

        private bool IsSkyShatterEnabled()
            => NPC.active && NPC.life > 0 && GetLifeRatio() <= SkyShatterTriggerLifeRatio;

        private bool IsRageTripleHopEnabled()
            => NPC.active && NPC.life > 0 && GetLifeRatio() <= RageHopMechanicTriggerLifeRatio;

        private int GetRageHopCountForCurrentLife()
        {
            float lifeRatio = GetLifeRatio();
            return lifeRatio <= RageHopFrenzyTriggerLifeRatio ? RageHopFrenzyCount : RageHopBaseCount;
        }

        private float GetSpeedMultiplier()
            => IsLowLifeBoostActive() ? LowLifeSpeedMultiplier : 1f;

        private void TryTriggerLifeDialogueLines()
        {
            if (Main.dedServ || Main.netMode == NetmodeID.Server)
                return;

            if (!NPC.active || NPC.lifeMax <= 0 || NPC.life <= 0)
                return;

            float now = GetLifeRatio();

            if (!_dialogueLifeRatioInitialized)
            {
                _dialogueLifeRatioInitialized = true;
                _dialogueLastLifeRatio = now;
                return;
            }

            // 出场/死亡演出期间不刷阈值台词；但保持 lastRatio 更新，避免演出后突然补触发。
            if (CurrentState == AIState.Spawning || CurrentState == AIState.Dying)
            {
                _dialogueLastLifeRatio = now;
                return;
            }

            float prev = _dialogueLastLifeRatio;
            _dialogueLastLifeRatio = now;

            TryCrossDialogue(prev, now, 0.90f, 1 << 0, "你的任何举动只会让事情变的更....复杂");
            TryCrossDialogue(prev, now, 0.60f, 1 << 1, "我绝不会让任何人...");
            TryCrossDialogue(prev, now, 0.40f, 1 << 2, "你为什么...要这么做,你根本不明白你在面对什么!");
            TryCrossDialogue(prev, now, 0.20f, 1 << 3, "......");
            TryCrossDialogue(prev, now, 0.10f, 1 << 4, "你很无.....知，很.....愚昧！！");
        }

        private void TryCrossDialogue(float prev, float now, float threshold, int bit, string text)
        {
            if ((_dialogueLineMask & bit) != 0)
                return;

            if (prev > threshold && now <= threshold)
            {
                _dialogueLineMask |= bit;
                GolemScorpionIntroDialogueSystem.RequestLine(NPC, text);
            }
        }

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

        public float GetAmbientSmokeTargetIntensity01()
        {
            if (!NPC.active)
                return 0f;

            float lifeRatio = NPC.lifeMax <= 0 ? 1f : NPC.life / (float)NPC.lifeMax;

            float intensity = 0.22f;
            if (lifeRatio <= Phase2LifeRatio)
                intensity += 0.08f;

            if (CurrentState == AIState.BurrowStrikeWarning ||
                CurrentState == AIState.BurrowStrikeEmerge ||
                CurrentState == AIState.BurrowStrikeLeap)
            {
                intensity += 0.12f;
            }
            else if (CurrentState == AIState.BurrowStrikeEnter)
            {
                intensity += 0.06f;
            }

            if (CurrentState == AIState.Spawning)
                intensity *= GetSummonEffectFade01();

            if (CurrentState == AIState.Dying)
                intensity *= 0.65f;

            return MathHelper.Clamp(intensity, 0f, 0.60f);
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

            GolemScorpionIntroDialogueSystem.RequestIntro(NPC);
            _dialogueLineMask = 0;
            _dialogueLastLifeRatio = GetLifeRatio();
            _dialogueLifeRatioInitialized = true;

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

            _skyShatterFired = false;
            if (Main.netMode != NetmodeID.MultiplayerClient)
                _skyShatterCooldown = Main.rand.Next(3 * 60, 6 * 60 + 1);

            NPC.alpha = 255; // 完全透明
            NPC.velocity = Vector2.Zero;

            NPC.netUpdate = true;
        }

        public override void SetDefaults()
        {
            NPC.width = 76;
            NPC.height = 136;
            DrawOffsetY = 34; // 为了适配贴图留白
            ApplyStatsForCurrentDifficulty(numPlayers: 1);
            NPC.HitSound = SoundID.NPCHit5;
            NPC.DeathSound = SoundID.NPCDeath7;
            NPC.value = 0f;
            NPC.knockBackResist = 0f; // Boss：不吃击退更符合“克眼”定位
            NPC.aiStyle = -1;
            NPC.noGravity = true;       // 蝙蝠飞行，无重力
            NPC.noTileCollide = false;  // 不穿墙

            NPC.boss = true;
        }

        public override void ApplyDifficultyAndPlayerScaling(int numPlayers, float balance, float bossAdjustment)
        {
            // 这里不依赖 balance/bossAdjustment（它们的具体含义在不同版本/配置可能变化），
            // 直接按游戏难度给出清晰的“目标属性”，再对联机做温和缩放，方便调参和复现。
            ApplyStatsForCurrentDifficulty(numPlayers);
        }

        private void ApplyStatsForCurrentDifficulty(int numPlayers)
        {
            int lifeMax;
            int damage;
            int defense;

            if (IsLegendaryLikeDifficulty())
            {
                lifeMax = LegendaryLifeMax;
                damage = LegendaryDamage;
                defense = LegendaryDefense;
            }
            else if (Main.masterMode)
            {
                lifeMax = MasterLifeMax;
                damage = MasterDamage;
                defense = MasterDefense;
            }
            else if (Main.expertMode)
            {
                lifeMax = ExpertLifeMax;
                damage = ExpertDamage;
                defense = ExpertDefense;
            }
            else
            {
                lifeMax = ClassicLifeMax;
                damage = ClassicDamage;
                defense = ClassicDefense;
            }

            // 联机血量缩放：温和一点，避免小 Boss 变成“沙包”。
            if (numPlayers > 1)
            {
                float mul = 1f + 0.25f * (numPlayers - 1);
                mul = MathHelper.Clamp(mul, 1f, 2.10f);
                lifeMax = (int)System.MathF.Round(lifeMax * mul);
            }

            NPC.lifeMax = lifeMax;
            NPC.damage = damage;
            NPC.defDamage = damage;
            NPC.defense = defense;
        }

        private static bool IsLegendaryLikeDifficulty()
        {
            // Terraria 的“传奇”一般来自特殊种子（受虐/天顶）叠加大师难度。
            // 这里做一个宽松判断：只要是大师 +（受虐 或 天顶）就视为传奇。
            return Main.masterMode && (Main.getGoodWorld || Main.zenithWorld);
        }

        public override void SendExtraAI(BinaryWriter writer)
        {
            writer.Write(_phase2Initialized);
            writer.Write(_burrowStrikeCooldown);
            writer.Write(_burrowStrikeWarningTotalTicks);
            writer.Write(_burrowStrikeWarningSpreadX);
            writer.Write(_burrowStrikeWarningSpreadY);
            writer.Write(_dashLeapCooldown);
            writer.Write(_dashLeapFlightTotalTicks);
            writer.Write(_dashLeapTargetCenterX);
            writer.Write(_dashLeapTargetCenterY);
            writer.Write(_dashLeapTargetSurfaceTopY);
            writer.Write(_dashLeapStartVelX);
            writer.Write(_dashLeapStartVelY);
            writer.Write(_burrowRelocateMode);
            writer.Write(_burrowStrikeSurfaceX);
            writer.Write(_burrowStrikeSurfaceTopY);
            writer.Write(_burrowStrikeEmergeStartY);
            writer.Write(_burrowStrikeEmergeTargetY);
            writer.Write(_burrowStrikeWarningRingCount);
            writer.Write(_burrowStrikeWarningRingSurfaceX1);
            writer.Write(_burrowStrikeWarningRingSurfaceTopY1);
            writer.Write(_burrowStrikeWarningRingSurfaceX2);
            writer.Write(_burrowStrikeWarningRingSurfaceTopY2);
            writer.Write(_burrowStrikeWarningRingSurfaceX3);
            writer.Write(_burrowStrikeWarningRingSurfaceTopY3);
            writer.Write(_burrowStrikeWarningRingSurfaceX4);
            writer.Write(_burrowStrikeWarningRingSurfaceTopY4);
            writer.Write(_chargeDirX);
            writer.Write(_chargeDirY);
            writer.Write(_chargeAimX);
            writer.Write(_chargeAimY);
            writer.Write(_skyShatterCooldown);
            writer.Write(_skySlamFlightTotalTicks);
            writer.Write(_skySlamTargetSurfaceTopY);
            writer.Write(_skySlamStartVelX);
            writer.Write(_skySlamStartVelY);
            writer.Write(_dyingInitialized);
            writer.Write(_dyingAnchorCenterX);
            writer.Write(_dyingAnchorCenterY);
            writer.Write(_dyingStartCenterX);
            writer.Write(_dyingStartCenterY);
            writer.Write(_dyingExplodeTargetCenterY);
            writer.Write(_dyingExploded);
            writer.Write(_dyingExplodeCenterX);
            writer.Write(_dyingExplodeCenterY);
            writer.Write(_rage10Triggered);
            writer.Write(_rageHopRemaining);
            writer.Write(_rageHopFlightTotalTicks);
            writer.Write(_rageHopTargetSurfaceTopY);
            writer.Write(_rageHopTargetCenterX);
            writer.Write(_rageHopTargetCenterY);
            writer.Write(_rageHopStartVelX);
            writer.Write(_rageHopStartVelY);
            writer.Write(_rageHopLastTargetX);
            writer.Write(_longArcDashCooldown);
            writer.Write(_longArcDashFlightTotalTicks);
            writer.Write(_longArcDashAimSurfaceX);
            writer.Write(_longArcDashTargetSurfaceTopY);
            writer.Write(_longArcDashStartVelX);
            writer.Write(_longArcDashStartVelY);
        }

        public override void ReceiveExtraAI(BinaryReader reader)
        {
            _phase2Initialized = reader.ReadBoolean();
            _burrowStrikeCooldown = reader.ReadInt32();
            _burrowStrikeWarningTotalTicks = reader.ReadInt32();
            _burrowStrikeWarningSpreadX = reader.ReadSingle();
            _burrowStrikeWarningSpreadY = reader.ReadSingle();
            _dashLeapCooldown = reader.ReadInt32();
            _dashLeapFlightTotalTicks = reader.ReadInt32();
            _dashLeapTargetCenterX = reader.ReadSingle();
            _dashLeapTargetCenterY = reader.ReadSingle();
            _dashLeapTargetSurfaceTopY = reader.ReadSingle();
            _dashLeapStartVelX = reader.ReadSingle();
            _dashLeapStartVelY = reader.ReadSingle();
            _burrowRelocateMode = reader.ReadBoolean();
            _burrowStrikeSurfaceX = reader.ReadSingle();
            _burrowStrikeSurfaceTopY = reader.ReadSingle();
            _burrowStrikeEmergeStartY = reader.ReadSingle();
            _burrowStrikeEmergeTargetY = reader.ReadSingle();
            _burrowStrikeWarningRingCount = reader.ReadInt32();
            _burrowStrikeWarningRingSurfaceX1 = reader.ReadSingle();
            _burrowStrikeWarningRingSurfaceTopY1 = reader.ReadSingle();
            _burrowStrikeWarningRingSurfaceX2 = reader.ReadSingle();
            _burrowStrikeWarningRingSurfaceTopY2 = reader.ReadSingle();
            _burrowStrikeWarningRingSurfaceX3 = reader.ReadSingle();
            _burrowStrikeWarningRingSurfaceTopY3 = reader.ReadSingle();
            _burrowStrikeWarningRingSurfaceX4 = reader.ReadSingle();
            _burrowStrikeWarningRingSurfaceTopY4 = reader.ReadSingle();
            _chargeDirX = reader.ReadSingle();
            _chargeDirY = reader.ReadSingle();
            _chargeAimX = reader.ReadSingle();
            _chargeAimY = reader.ReadSingle();
            _skyShatterCooldown = reader.ReadInt32();
            _skySlamFlightTotalTicks = reader.ReadInt32();
            _skySlamTargetSurfaceTopY = reader.ReadSingle();
            _skySlamStartVelX = reader.ReadSingle();
            _skySlamStartVelY = reader.ReadSingle();
            _dyingInitialized = reader.ReadBoolean();
            _dyingAnchorCenterX = reader.ReadSingle();
            _dyingAnchorCenterY = reader.ReadSingle();
            _dyingStartCenterX = reader.ReadSingle();
            _dyingStartCenterY = reader.ReadSingle();
            _dyingExplodeTargetCenterY = reader.ReadSingle();
            _dyingExploded = reader.ReadBoolean();
            _dyingExplodeCenterX = reader.ReadSingle();
            _dyingExplodeCenterY = reader.ReadSingle();
            _rage10Triggered = reader.ReadBoolean();
            _rageHopRemaining = reader.ReadInt32();
            _rageHopFlightTotalTicks = reader.ReadInt32();
            _rageHopTargetSurfaceTopY = reader.ReadSingle();
            _rageHopTargetCenterX = reader.ReadSingle();
            _rageHopTargetCenterY = reader.ReadSingle();
            _rageHopStartVelX = reader.ReadSingle();
            _rageHopStartVelY = reader.ReadSingle();
            _rageHopLastTargetX = reader.ReadSingle();
            _longArcDashCooldown = reader.ReadInt32();
            _longArcDashFlightTotalTicks = reader.ReadInt32();
            _longArcDashAimSurfaceX = reader.ReadSingle();
            _longArcDashTargetSurfaceTopY = reader.ReadSingle();
            _longArcDashStartVelX = reader.ReadSingle();
            _longArcDashStartVelY = reader.ReadSingle();
        }

        public override void AI()
        {
            // 确保有目标
            if (!NPC.HasValidTarget)
            {
                NPC.TargetClosest(true);
            }

            Player target = Main.player[NPC.target];

            TryTriggerLifeDialogueLines();

            if (Main.netMode != NetmodeID.MultiplayerClient)
                TryInitPhase2();

            if (_burrowStrikeCooldown > 0 && CurrentState != AIState.Dying)
                _burrowStrikeCooldown--;

            if (_unstuckCooldown > 0 && CurrentState != AIState.Dying)
                _unstuckCooldown--;

            if (_dashLeapCooldown > 0 && CurrentState != AIState.Dying)
                _dashLeapCooldown--;

            if (_longArcDashCooldown > 0 && CurrentState != AIState.Dying)
                _longArcDashCooldown--;

            if (_skyShatterCooldown > 0 && CurrentState != AIState.Dying)
                _skyShatterCooldown--;

            if (_offscreenRelocateCooldown > 0 && CurrentState != AIState.Dying)
                _offscreenRelocateCooldown--;

            // 攻击冷却：全局递减（让“拉开—靠近—冲刺”的节奏更规律）
            if (AttackCooldown > 0 && CurrentState != AIState.Dying)
                AttackCooldown--;

            // 10% 暴走触发：血量“到 10%”那一刻只触发一次（服务器/单机权威端）
            if (Main.netMode != NetmodeID.MultiplayerClient && !_rage10Triggered && NPC.life > 0 && NPC.lifeMax > 0)
            {
                float lifeRatio = GetLifeRatio();
                bool above = lifeRatio > RageHopFrenzyTriggerLifeRatio;
                if (_rage10WasAbove && !above)
                {
                    _rage10Triggered = true;

                    // 尽量让“大跳砸地 -> 三连小跳”更快到来：解除一些节奏性冷却
                    AttackCooldown = 0;
                    _skyShatterCooldown = 0;

                    NPC.netUpdate = true;
                }

                _rage10WasAbove = above;
            }

            if (Main.netMode != NetmodeID.MultiplayerClient && TryHandleOffscreenRelocateOrDespawn())
                return;

            if (Main.netMode != NetmodeID.MultiplayerClient && TryStartUnstuckBurrowStrike(target))
                return;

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
                case AIState.ChargeWindup:
                    AI_ChargeWindup(target);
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
                case AIState.DashLeapWindup:
                    AI_DashLeapWindup(target);
                    break;
                case AIState.DashLeap:
                    AI_DashLeap(target);
                    break;
                case AIState.SkyShatter:
                    AI_SkyShatter(target);
                    break;
                case AIState.SkyShatterSlamWindup:
                    AI_SkyShatterSlamWindup(target);
                    break;
                case AIState.SkyShatterSlam:
                    AI_SkyShatterSlam(target);
                    break;
                case AIState.RageHopWindup:
                    AI_RageHopWindup(target);
                    break;
                case AIState.RageHop:
                    AI_RageHop(target);
                    break;
                case AIState.LongArcDashWindup:
                    AI_LongArcDashWindup(target);
                    break;
                case AIState.LongArcDash:
                    AI_LongArcDash(target);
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
            else if (CurrentState == AIState.Idle ||
                     CurrentState == AIState.Attacking ||
                     CurrentState == AIState.Retreating ||
                     CurrentState == AIState.Charging ||
                     CurrentState == AIState.ChargeWindup ||
                     CurrentState == AIState.DashLeapWindup ||
                     CurrentState == AIState.DashLeap ||
                     CurrentState == AIState.LongArcDashWindup ||
                     CurrentState == AIState.SkyShatter ||
                     CurrentState == AIState.SkyShatterSlamWindup ||
                      CurrentState == AIState.SkyShatterSlam)
            {
                // 常规行动：始终面朝玩家，不跟着移动方向“转头”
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

        private bool TryStartUnstuckBurrowStrike(Player target)
        {
            if (target == null || !target.active)
            {
                _unstuckTicks = 0;
                _unstuckSolidTicks = 0;
                _unstuckHasPrevCenter = false;
                return false;
            }

            if (_unstuckCooldown > 0)
                return false;

            if (CurrentState == AIState.Spawning ||
                CurrentState == AIState.Dying ||
                CurrentState == AIState.BurrowStrikeEnter ||
                CurrentState == AIState.BurrowStrikeWarning ||
                CurrentState == AIState.BurrowStrikeEmerge ||
                CurrentState == AIState.BurrowStrikeLeap ||
                CurrentState == AIState.BurrowStrikeRecover ||
                CurrentState == AIState.DashLeapWindup ||
                CurrentState == AIState.DashLeap ||
                CurrentState == AIState.LongArcDashWindup ||
                CurrentState == AIState.LongArcDash ||
                CurrentState == AIState.SkyShatter ||
                CurrentState == AIState.SkyShatterSlamWindup ||
                CurrentState == AIState.SkyShatterSlam ||
                CurrentState == AIState.RageHopWindup ||
                CurrentState == AIState.RageHop)
            {
                _unstuckTicks = 0;
                _unstuckSolidTicks = 0;
                _unstuckHasPrevCenter = false;
                return false;
            }

            bool solid = Collision.SolidCollision(NPC.position, NPC.width, NPC.height);
            _unstuckSolidTicks = solid ? _unstuckSolidTicks + 1 : 0;

            Vector2 c = NPC.Center;
            Vector2 prev = _unstuckHasPrevCenter ? new Vector2(_unstuckPrevCenterX, _unstuckPrevCenterY) : c;
            _unstuckPrevCenterX = c.X;
            _unstuckPrevCenterY = c.Y;
            _unstuckHasPrevCenter = true;

            float movedSq = Vector2.DistanceSquared(c, prev);
            bool tryingToMove = NPC.velocity.LengthSquared() >= UnstuckVelocityThreshold * UnstuckVelocityThreshold;
            bool barelyMoved = movedSq <= UnstuckMoveThreshold * UnstuckMoveThreshold;
            bool hitTile = NPC.collideX || NPC.collideY;
            bool softTrying = NPC.velocity.LengthSquared() >= 0.35f * 0.35f;
            bool stuckSignal =
                _unstuckSolidTicks >= UnstuckSolidCollisionTicks ||
                (barelyMoved && (tryingToMove || (hitTile && softTrying)));

            _unstuckTicks = stuckSignal ? _unstuckTicks + 1 : 0;
            if (_unstuckTicks < UnstuckDetectTicks)
                return false;

            _unstuckTicks = 0;
            _unstuckSolidTicks = 0;
            _unstuckHasPrevCenter = false;
            _unstuckCooldown = UnstuckCooldownTicks;

            int faceDir = target.Center.X >= NPC.Center.X ? 1 : -1;
            NPC.direction = faceDir;
            NPC.spriteDirection = faceDir;

            StartBurrowStrike(target);
            return CurrentState == AIState.BurrowStrikeEnter;
        }

        private static float GetOneScreenRadiusPixels()
        {
            if (Main.dedServ)
                return DedicatedServerOneScreenRadiusPixels;

            float zoom = Main.GameViewMatrix.Zoom.X;
            if (zoom < 0.35f)
                zoom = 0.35f;
            else if (zoom > 2.75f)
                zoom = 2.75f;

            float w = Main.screenWidth / zoom;
            float h = Main.screenHeight / zoom;
            float diag = System.MathF.Sqrt(w * w + h * h);

            // 用“略大于半对角线”近似“一屏外”（避免边缘刚出屏就触发）
            return diag * 0.55f;
        }

        private static void GetApproxViewHalfExtentsPixels(out float halfW, out float halfH)
        {
            // 服务端没有“屏幕”的概念：用一个稳定的近似值，保证尾杀不会跑得离玩家太远。
            if (Main.dedServ || Main.netMode == NetmodeID.Server)
            {
                halfW = 640f;
                halfH = 360f;
                return;
            }

            float zoom = Main.GameViewMatrix.Zoom.X;
            if (zoom < 0.35f)
                zoom = 0.35f;
            else if (zoom > 2.75f)
                zoom = 2.75f;

            halfW = (Main.screenWidth / zoom) * 0.5f;
            halfH = (Main.screenHeight / zoom) * 0.5f;
            if (halfW < 320f) halfW = 320f;
            if (halfH < 240f) halfH = 240f;
        }

        private bool TryHandleOffscreenRelocateOrDespawn()
        {
            if (CurrentState == AIState.Spawning ||
                CurrentState == AIState.Dying ||
                CurrentState == AIState.BurrowStrikeEnter ||
                CurrentState == AIState.BurrowStrikeWarning ||
                CurrentState == AIState.BurrowStrikeEmerge ||
                CurrentState == AIState.BurrowStrikeLeap ||
                CurrentState == AIState.BurrowStrikeRecover ||
                CurrentState == AIState.DashLeapWindup ||
                CurrentState == AIState.DashLeap ||
                CurrentState == AIState.SkyShatter ||
                CurrentState == AIState.SkyShatterSlamWindup ||
                CurrentState == AIState.SkyShatterSlam ||
                CurrentState == AIState.RageHopWindup ||
                CurrentState == AIState.RageHop)
            {
                _tooFarTicks = 0;
                return false;
            }

            Player closest = null;
            float minDistSq = float.MaxValue;
            for (int i = 0; i < Main.maxPlayers; i++)
            {
                Player p = Main.player[i];
                if (p == null || !p.active || p.dead)
                    continue;

                float d2 = Vector2.DistanceSquared(NPC.Center, p.Center);
                if (d2 < minDistSq)
                {
                    minDistSq = d2;
                    closest = p;
                }
            }

            if (closest == null)
            {
                _tooFarTicks++;
                if (_tooFarTicks >= 60)
                {
                    NPC.noTileCollide = true;
                    NPC.dontTakeDamage = true;
                    NPC.damage = 0;
                    NPC.alpha = System.Math.Min(255, NPC.alpha + 18);
                    NPC.timeLeft = System.Math.Min(NPC.timeLeft, 45);
                    NPC.netUpdate = true;
                    return true;
                }

                return false;
            }

            float oneScreen = GetOneScreenRadiusPixels();
            float dist = System.MathF.Sqrt(minDistSq);
            float offscreen = oneScreen * OffscreenRelocateTriggerScreens;
            float tooFar = oneScreen * TooFarDespawnScreens;

            if (dist >= tooFar)
                _tooFarTicks++;
            else
                _tooFarTicks = 0;

            if (_tooFarTicks >= TooFarDespawnDelayTicks)
            {
                NPC.noTileCollide = true;
                NPC.dontTakeDamage = true;
                NPC.damage = 0;
                NPC.velocity *= 0.96f;
                // “钻地消失”的方向感：向下沉
                NPC.velocity += new Vector2(0f, 0.25f);
                NPC.alpha = System.Math.Min(255, NPC.alpha + 12);
                NPC.timeLeft = System.Math.Min(NPC.timeLeft, 45);
                NPC.netUpdate = true;
                return true;
            }

            // 太远了就别追击钻地了：按照“撤退消失”处理
            if (dist >= tooFar)
                return false;

            if (_offscreenRelocateCooldown > 0)
                return false;

            if (dist < offscreen)
                return false;

            // 跑出一屏：直接钻地，快速跟进到玩家附近（不带攻击抛物线）
            StartBurrowRelocate(closest);
            _offscreenRelocateCooldown = OffscreenRelocateCooldownTicks;
            return CurrentState == AIState.BurrowStrikeEnter;
        }

        /// <summary>
        /// 出生状态 AI - 播放出生动画后进入待机
        /// </summary>
        private void AI_Spawning()
        {
            // 出场演出期不造成伤害：避免刷在玩家附近时出现“透明期贴脸刮伤”的不公平体验。
            NPC.damage = 0;
            NPC.dontTakeDamage = true;
            NPC.noGravity = true;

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
                NPC.dontTakeDamage = false;
                NPC.damage = NPC.defDamage;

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

            float speedMul = GetSpeedMultiplier();

            Vector2 toPlayer = target.Center - NPC.Center;
            float distance = toPlayer.Length();

            // 10% 暴走：10% 以下优先用“天降石碎”制造大跳，落地后接三连小跳
            if (IsRageTripleHopEnabled() &&
                IsSkyShatterEnabled() &&
                _skyShatterCooldown <= 0 &&
                AttackCooldown <= 0 &&
                Main.netMode != NetmodeID.MultiplayerClient)
            {
                StartSkyShatter(target);
                return;
            }

            // 50% 以下：每 10 秒左右一次的超远弹射冲刺（给远程玩家压力，同时不追求必中）
            if (IsLongArcDashEnabled() &&
                _longArcDashCooldown <= 0 &&
                AttackCooldown <= 0 &&
                distance >= LongArcDashTriggerMinRange &&
                distance <= LongArcDashTriggerMaxRange &&
                Main.netMode != NetmodeID.MultiplayerClient)
            {
                StartLongArcDash(target);
                return;
            }

            if (IsBurrowStrikeEnabled() && _burrowStrikeCooldown <= 0)
            {
                // 二阶段：距离较远时优先用“天降石碎”压制远程玩家，否则继续使用伏地突击。
                if (IsSkyShatterEnabled() &&
                    _skyShatterCooldown <= 0 &&
                    AttackCooldown <= 0 &&
                    distance >= SkyShatterTriggerMinRange &&
                    distance <= SkyShatterTriggerMaxRange &&
                    distance >= 520f &&
                    Main.netMode != NetmodeID.MultiplayerClient)
                {
                    StartSkyShatter(target);
                    return;
                }

                StartBurrowStrike(target);
                return;
            }

            Vector2 desiredVel = Vector2.Zero;
            if (AttackCooldown <= 0)
            {
                if (IsSkyShatterEnabled() &&
                    _skyShatterCooldown <= 0 &&
                    distance >= SkyShatterTriggerMinRange &&
                    distance <= SkyShatterTriggerMaxRange &&
                    Main.netMode != NetmodeID.MultiplayerClient)
                {
                    StartSkyShatter(target);
                    return;
                }

                // 冲刺跳跃：中距离时偶尔用一次“抛物线砸地”，作为钻地伏击的简化版
                if (_dashLeapCooldown <= 0 &&
                    distance >= DashLeapTriggerMinRange &&
                    distance <= DashLeapTriggerMaxRange &&
                    Main.netMode != NetmodeID.MultiplayerClient &&
                    Main.rand.NextBool(DashLeapTriggerChanceDenom))
                {
                    StartDashLeap(target);
                    return;
                }

                // “靠近 -> 冲刺”：先靠近到一个合理距离，再触发普通冲刺
                if (distance > ChargeStartRange)
                {
                    Vector2 dir = toPlayer.SafeNormalize(Vector2.Zero);
                    float verticalOffset = (float)System.Math.Sin(OscillationPhase) * VerticalOscillation;
                    dir.Y += verticalOffset;
                    dir = dir.SafeNormalize(Vector2.Zero);
                    desiredVel = dir * (MaxSpeed * speedMul);
                }
                else
                {
                    StartChargeWindup(target);
                    return;
                }
            }
            else
            {
                // 平时不“蹭”玩家：围绕一个“舒适环带”平滑调整，不要突然停/突然掉头
                float center = (IdleSpacingMinRange + IdleSpacingMaxRange) * 0.5f;
                float half = System.Math.Max(1f, (IdleSpacingMaxRange - IdleSpacingMinRange) * 0.5f);
                float n = (distance - center) / half; // [-1,1] 附近
                float strength = MathHelper.Clamp(System.Math.Abs(n), 0f, 1f);

                if (strength > 0.02f)
                {
                    Vector2 dir = (n < 0f ? -toPlayer : toPlayer).SafeNormalize(Vector2.Zero);
                    float verticalOffset = (float)System.Math.Sin(OscillationPhase) * VerticalOscillation;
                    dir.Y += verticalOffset;
                    dir = dir.SafeNormalize(Vector2.Zero);
                    desiredVel = dir * (MaxSpeed * strength * speedMul);
                }
            }

            if (desiredVel != Vector2.Zero)
            {
                NPC.velocity = Vector2.Lerp(NPC.velocity, desiredVel, IdleVelocityLerp);
            }
            else
            {
                NPC.velocity *= 0.92f;
            }

            NPC.velocity *= GeneralDamping;
        }

        private void StartChargeWindup(Player target)
        {
            // 预先锁定冲刺方向与贯穿终点：前摇期间不再“临时改主意”，动作更柔和也更可读
            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                Vector2 dir = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitX);
                _chargeDirX = dir.X;
                _chargeDirY = dir.Y;

                Vector2 aim = target.Center + dir * ChargeOvershootDistance;
                _chargeAimX = aim.X;
                _chargeAimY = aim.Y;
            }

            CurrentState = AIState.ChargeWindup;
            StateTimer = 0f;

            Vector2 dirCached = new Vector2(_chargeDirX, _chargeDirY);
            if (dirCached.LengthSquared() < 0.001f)
                dirCached = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitX);
            dirCached = dirCached.SafeNormalize(Vector2.UnitX);

            // 轻微后坐 + 压低惯性，避免“瞬切开冲”
            NPC.velocity = Vector2.Lerp(NPC.velocity, -dirCached * 1.1f, 0.35f);
            NPC.netUpdate = true;
        }

        private void BeginCharge(Player target)
            => BeginChargeInternal(target, recomputeAimOnServer: true);

        private void BeginChargeInternal(Player target, bool recomputeAimOnServer)
        {
            if (Main.netMode != NetmodeID.MultiplayerClient && recomputeAimOnServer)
            {
                Vector2 dir = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitX);
                _chargeDirX = dir.X;
                _chargeDirY = dir.Y;

                Vector2 aim = target.Center + dir * ChargeOvershootDistance;
                _chargeAimX = aim.X;
                _chargeAimY = aim.Y;
            }
            else if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                Vector2 dir = new Vector2(_chargeDirX, _chargeDirY);
                if (dir.LengthSquared() < 0.001f)
                {
                    dir = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitX);
                    _chargeDirX = dir.X;
                    _chargeDirY = dir.Y;

                    Vector2 aim = target.Center + dir * ChargeOvershootDistance;
                    _chargeAimX = aim.X;
                    _chargeAimY = aim.Y;
                }
            }

            CurrentState = AIState.Charging;
            StateTimer = 0f;

            Vector2 chargeDir = new Vector2(_chargeDirX, _chargeDirY);
            if (chargeDir.LengthSquared() < 0.001f)
                chargeDir = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitX);

            NPC.velocity = chargeDir.SafeNormalize(Vector2.UnitX) * (ChargeSpeed * 0.35f * GetSpeedMultiplier());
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

                case AIState.SkyShatter:
                    {
                        int f = (int)(StateTimer / SkyShatterAnimSpeed);
                        f = System.Math.Clamp(f, 0, SkyShatterFrameCount - 1);
                        frameIndex = SkyShatterFrameStart + f;
                    }
                    break;

                case AIState.Dying:
                    {
                        // 尾杀：使用“天降碎石”序列帧循环播放（更有“怒意/崩坏”感）
                        int f = (int)(StateTimer / SkyShatterAnimSpeed) % SkyShatterFrameCount;
                        frameIndex = SkyShatterFrameStart + f;
                    }
                    break;

                case AIState.Attacking:
                case AIState.ChargeWindup:
                case AIState.Charging:
                case AIState.BurrowStrikeEnter:
                case AIState.BurrowStrikeWarning:
                case AIState.BurrowStrikeEmerge:
                case AIState.BurrowStrikeLeap:
                case AIState.BurrowStrikeRecover:
                case AIState.DashLeapWindup:
                case AIState.DashLeap:
                case AIState.SkyShatterSlamWindup:
                case AIState.SkyShatterSlam:
                case AIState.RageHopWindup:
                case AIState.RageHop:
                case AIState.LongArcDashWindup:
                case AIState.LongArcDash:
                    // 攻击类状态可能持续更久：攻击动画循环播放，避免卡在最后一帧
                    int attackFrame = (int)(StateTimer / AttackAnimSpeed) % AttackFrameCount;
                    frameIndex = AttackFrameStart + attackFrame;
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
                away = new Vector2(NPC.Center.X >= target.Center.X ? 1f : -1f, 0f);

            Vector2 desiredVel = away.SafeNormalize(Vector2.Zero) * (RetreatSpeed * GetSpeedMultiplier());
            float rampT = MathHelper.Clamp(StateTimer / RetreatSteerInTicks, 0f, 1f);
            float ease = rampT * rampT * (3f - 2f * rampT);
            float steer = MathHelper.Lerp(0.03f, RetreatVelocityLerp, ease);
            NPC.velocity = Vector2.Lerp(NPC.velocity, desiredVel, steer);
            NPC.velocity *= GeneralDamping;

            if (StateTimer >= RetreatDurationTicks)
            {
                CurrentState = AIState.Idle;
                StateTimer = 0;

                NPC.netUpdate = true;
            }
        }

        private void AI_ChargeWindup(Player target)
        {
            EnsureNormalCombatPhysics();
            StateTimer++;

            Vector2 dir = new Vector2(_chargeDirX, _chargeDirY);
            if (dir.LengthSquared() < 0.001f)
                dir = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitX);
            dir = dir.SafeNormalize(Vector2.UnitX);

            float t = MathHelper.Clamp(StateTimer / ChargeWindupTicks, 0f, 1f);
            float ease = t * t * (3f - 2f * t);

            float damp = MathHelper.Lerp(0.82f, 0.92f, ease);
            NPC.velocity *= damp;
            NPC.velocity += (-dir) * MathHelper.Lerp(0.10f, 0f, ease);
            NPC.velocity *= GeneralDamping;

            if (Main.netMode != NetmodeID.Server)
            {
                if (StateTimer == 1f)
                    SoundEngine.PlaySound(SoundID.Item36 with { Volume = 0.32f, Pitch = -0.20f }, NPC.Center);

                if (StateTimer % 4f == 0f)
                {
                    Vector2 basePos = NPC.Bottom + new Vector2(Main.rand.NextFloat(-NPC.width * 0.35f, NPC.width * 0.35f), Main.rand.NextFloat(-10f, 2f));
                    Vector2 vel =
                        -dir.RotatedByRandom(0.45f) * Main.rand.NextFloat(0.8f, 2.0f) +
                        new Vector2(0f, Main.rand.NextFloat(-1.4f, -0.2f));
                    int d = Dust.NewDust(basePos, 6, 6, DustID.Smoke, vel.X, vel.Y, Alpha: 150, newColor: default, Scale: Main.rand.NextFloat(1.0f, 1.35f));
                    Main.dust[d].noGravity = true;
                    Main.dust[d].fadeIn = 1.05f;
                }
            }

            if (StateTimer < ChargeWindupTicks)
                return;

            BeginChargeInternal(target, recomputeAimOnServer: false);
        }

        private void AI_Charging(Player target)
        {
            EnsureNormalCombatPhysics();
            StateTimer++;

            Vector2 dir = new Vector2(_chargeDirX, _chargeDirY);
            if (dir.LengthSquared() < 0.001f)
                dir = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitX);

            dir = dir.SafeNormalize(Vector2.UnitX);
            float accelT = MathHelper.Clamp(StateTimer / ChargeAccelTicks, 0f, 1f);
            float accelEase = accelT * accelT * (3f - 2f * accelT);
            float speed = MathHelper.Lerp(ChargeSpeed * 0.35f, ChargeSpeed, accelEase) * GetSpeedMultiplier();
            NPC.velocity = dir * speed;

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

            NPC.dontTakeDamage = true;
            NPC.damage = 0;
            NPC.noGravity = true;
            NPC.noTileCollide = true;
            NPC.rotation = 0f;
            NPC.alpha = 0;

            Player target = null;
            if (NPC.HasValidTarget)
            {
                Player p = Main.player[NPC.target];
                if (p != null && p.active)
                    target = p;
            }

            // 朝向：始终面向玩家（只看相对位置，不看速度/旋转，避免颤抖时疯狂左右翻转）。
            int dir = DyingLockedSpriteDirection;
            if (target != null)
                dir = (target.Center.X >= NPC.Center.X) ? 1 : -1;
            if (dir == 0)
                dir = 1;
            DyingLockedSpriteDirection = dir;
            NPC.direction = dir;
            NPC.spriteDirection = dir;

            GetApproxViewHalfExtentsPixels(out float halfW, out float halfH);

            // 关键：只有“单机”（本地有屏幕且是权威端）才允许用屏幕矩形夹位置，避免多人客户端夹持导致抖动。
            bool canUseScreenClamp = !Main.dedServ && Main.netMode == NetmodeID.SinglePlayer;
            float viewW = halfW * 2f;
            float viewH = halfH * 2f;
            float zoom = 1f;
            if (canUseScreenClamp)
            {
                zoom = Main.GameViewMatrix.Zoom.X;
                if (zoom < 0.35f) zoom = 0.35f;
                else if (zoom > 2.75f) zoom = 2.75f;
                viewW = Main.screenWidth / zoom;
                viewH = Main.screenHeight / zoom;
            }

            float halfNpcW = NPC.width * 0.5f;
            float halfNpcH = NPC.height * 0.5f;

            if (!_dyingInitialized)
            {
                Vector2 start = NPC.Center;
                _dyingStartCenterX = start.X;
                _dyingStartCenterY = start.Y;
                _dyingExplodeTargetCenterY = _dyingStartCenterY - halfH * DyingRiseHeightScreenHalfMul; // 上方半个屏幕 * 0.6（-40%）
                _dyingAnchorCenterX = _dyingStartCenterX;
                _dyingAnchorCenterY = _dyingStartCenterY;
                _dyingExploded = false;
                _dyingExplodeCenterX = 0f;
                _dyingExplodeCenterY = 0f;
                _dyingInitialized = true;
                NPC.netUpdate = true;
            }

            int ascendEnd = DyingAscendTicks;
            int explodeTick = DyingAscendTicks + DyingTrembleChargeTicks;
            int endTick = DyingDurationTicks;
            int ticks = (int)StateTimer;

            const float moveMul = 0.50f; // 你要求的：升空速度 -50%

            if (!_dyingExploded)
            {
                // 缓升到“上方半个屏幕”
                if (ticks <= ascendEnd)
                {
                    float t = MathHelper.Clamp(StateTimer / (float)System.Math.Max(1, ascendEnd), 0f, 1f);
                    float ease = t * t * (3f - 2f * t);
                    _dyingAnchorCenterY = MathHelper.Lerp(_dyingStartCenterY, _dyingExplodeTargetCenterY, ease);
                }
                else
                {
                    _dyingAnchorCenterY = MathHelper.Lerp(_dyingAnchorCenterY, _dyingExplodeTargetCenterY, 0.06f * moveMul);
                }

                // 横向：不追着玩家跑，优先保持“被击败的那一侧”的空间感。
                // 只通过后面的 clamp 保证始终可见，避免出现“Boss 在右边被击败却飞到左边”的违和位移。

                // 夹持：单机用屏幕矩形；其它情况用目标玩家附近范围夹持（服务端可用）
                if (canUseScreenClamp)
                {
                    float marginX = System.MathF.Max(halfNpcW + 30f, 140f / zoom);
                    float marginY = System.MathF.Max(halfNpcH + 30f, 120f / zoom);
                    marginX = System.MathF.Min(marginX, viewW * 0.45f);
                    marginY = System.MathF.Min(marginY, viewH * 0.45f);

                    float minX = Main.screenPosition.X + marginX;
                    float maxX = Main.screenPosition.X + viewW - marginX;
                    float minY = Main.screenPosition.Y + marginY;
                    float maxY = Main.screenPosition.Y + viewH - marginY;
                    float clampX = MathHelper.Clamp(_dyingAnchorCenterX, minX, maxX);
                    float clampY = MathHelper.Clamp(_dyingAnchorCenterY, minY, maxY);
                    float clampT = MathHelper.Clamp(ticks / (float)System.Math.Max(1, DyingEnterBlendTicks), 0f, 1f);
                    _dyingAnchorCenterX = MathHelper.Lerp(_dyingAnchorCenterX, clampX, clampT);
                    _dyingAnchorCenterY = MathHelper.Lerp(_dyingAnchorCenterY, clampY, clampT);
                }
                else if (target != null)
                {
                    float boundX = System.MathF.Max(240f, halfW - 140f);
                    float minX = target.Center.X - boundX;
                    float maxX = target.Center.X + boundX;
                    float minY = target.Center.Y - halfH + 110f;
                    float maxY = target.Center.Y - 120f;
                    float clampX = MathHelper.Clamp(_dyingAnchorCenterX, minX, maxX);
                    float clampY = MathHelper.Clamp(_dyingAnchorCenterY, minY, maxY);
                    float clampT = MathHelper.Clamp(ticks / (float)System.Math.Max(1, DyingEnterBlendTicks), 0f, 1f);
                    _dyingAnchorCenterX = MathHelper.Lerp(_dyingAnchorCenterX, clampX, clampT);
                    _dyingAnchorCenterY = MathHelper.Lerp(_dyingAnchorCenterY, clampY, clampT);
                }

                // 颤抖：前段轻微，蓄力段逐渐到非常剧烈（位置抖动，不改速度，避免漂移）
                float tremblePx;
                if (ticks <= ascendEnd)
                {
                    float t = MathHelper.Clamp(StateTimer / (float)System.Math.Max(1, ascendEnd), 0f, 1f);
                    tremblePx = MathHelper.Lerp(DyingTremblePixelsStart, DyingTremblePixelsStart * 2.4f, t);
                }
                else
                {
                    float t = MathHelper.Clamp((StateTimer - ascendEnd) / (float)System.Math.Max(1, DyingTrembleChargeTicks), 0f, 1f);
                    float ease = t * t * (3f - 2f * t);
                    tremblePx = MathHelper.Lerp(DyingTremblePixelsStart * 2.4f, DyingTremblePixelsEnd, ease);
                }

                float phase = StateTimer * 0.90f + NPC.whoAmI * 1.73f;
                Vector2 tremble = new Vector2(
                    (float)System.Math.Sin(phase * 4.6f) + 0.45f * (float)System.Math.Sin(phase * 9.4f),
                    (float)System.Math.Cos(phase * 3.9f) + 0.40f * (float)System.Math.Cos(phase * 8.1f)
                ) * (tremblePx * DyingTremblePosMul);

                Vector2 anchorPos = new Vector2(_dyingAnchorCenterX, _dyingAnchorCenterY);
                // 战斗 -> 尾杀：先“接管”再开始抖，避免瞬间定点 + 抖动造成闪现感
                float takeControl01 = MathHelper.Clamp(ticks / (float)System.Math.Max(1, DyingEnterBlendTicks), 0f, 1f);
                float followLerp = MathHelper.Lerp(0.06f, 0.20f, takeControl01) * (0.55f + 0.45f * moveMul);
                Vector2 baseCenter = Vector2.Lerp(NPC.Center, anchorPos, followLerp);
                float trembleFade = MathHelper.Clamp((ticks - 6) / 22f, 0f, 1f) * takeControl01;
                NPC.velocity = Vector2.Zero;
                NPC.Center = baseCenter + tremble * trembleFade;

                if (Main.netMode != NetmodeID.Server && Main.rand.NextBool(3))
                {
                    Vector2 p0 = anchorPos + Main.rand.NextVector2Circular(NPC.width * 0.35f, NPC.height * 0.35f);
                    Vector2 v0 = Main.rand.NextVector2Circular(1.6f, 1.6f) + new Vector2(0f, Main.rand.NextFloat(-1.6f, 0.1f));
                    int d = Dust.NewDust(p0, 4, 4, DustID.Smoke, v0.X, v0.Y, Alpha: 210, newColor: default, Scale: Main.rand.NextFloat(1.0f, 1.35f));
                    Main.dust[d].noGravity = true;
                }

                if (Main.netMode != NetmodeID.Server && StateTimer % 18f == 0f)
                    SoundEngine.PlaySound(SoundID.Dig with { Volume = 0.12f, Pitch = -0.40f }, anchorPos);

                if (Main.netMode != NetmodeID.Server && StateTimer % 20f == 0f)
                    ScreenShakeSystem.ShakeAt(anchorPos, strength: 0.18f + 0.55f * (tremblePx / System.Math.Max(0.01f, DyingTremblePixelsEnd)), radius: 900f);

                // 刚触发尾杀就开始“慢速落石”压迫玩家：数量少、速度慢，避免无解。
                if (Main.netMode != NetmodeID.MultiplayerClient && target != null)
                {
                    bool firstDrop = ticks == 1;
                    bool intervalDrop = ticks % DyingPreExplodeDebrisIntervalTicks == 0;
                    if (firstDrop || intervalDrop)
                    {
                        int count = Main.rand.Next(DyingPreExplodeDebrisMinPerBurst, DyingPreExplodeDebrisMaxPerBurst + 1);
                        SpawnDyingPreExplodeDebrisDrop(target, halfW, halfH, count);
                    }
                }

                // 到点自爆（一次）
                if (ticks >= explodeTick)
                {
                    _dyingExploded = true;
                    _dyingExplodeCenterX = anchorPos.X;
                    _dyingExplodeCenterY = anchorPos.Y;
                    NPC.netUpdate = true;

                    if (Main.netMode != NetmodeID.MultiplayerClient && target != null)
                    {
                        int count = Main.rand.Next(DyingDebrisRainMinPerBurst, DyingDebrisRainMaxPerBurst + 1);
                        SpawnDyingDebrisRain(anchorPos, target, halfW, halfH, count);
                    }

                    if (Main.netMode != NetmodeID.Server)
                        SpawnDyingExplosionEffects(anchorPos);
                }
            }
            else
            {
                NPC.velocity = Vector2.Zero;

                Vector2 explodeCenter = new Vector2(_dyingExplodeCenterX, _dyingExplodeCenterY);
                int sinceExplode = ticks - explodeTick;
                if (Main.netMode != NetmodeID.MultiplayerClient && sinceExplode >= 0 && sinceExplode % DyingDebrisRainIntervalTicks == 0)
                {
                    int count = Main.rand.Next(DyingDebrisRainMinPerBurst, DyingDebrisRainMaxPerBurst + 1);
                    SpawnDyingDebrisRain(explodeCenter, target, halfW, halfH, count);
                }

                if (Main.netMode != NetmodeID.Server && sinceExplode >= 0 && sinceExplode % 24 == 0)
                    SoundEngine.PlaySound(SoundID.Dig with { Volume = 0.10f, Pitch = -0.52f }, explodeCenter);
            }

            if (ticks >= endTick)
            {
                if (Main.netMode != NetmodeID.MultiplayerClient)
                {
                    NPC.life = 0;
                    NPC.checkDead();
                }
            }
        }

        private void SpawnDyingPreExplodeDebrisDrop(Player target, float halfW, float halfH, int count)
        {
            if (count <= 0 || target == null || !target.active || target.dead)
                return;

            int damage = System.Math.Max(1, (int)(NPC.defDamage * 0.55f));
            float kb = 1.1f;

            int p1 = ModContent.ProjectileType<StoneDebisBarrage1>();
            int p2 = ModContent.ProjectileType<StoneDebisBarrage2>();
            int p3 = ModContent.ProjectileType<StoneDebisBarrage3>();

            // 更广：超过整屏范围的散落
            float spreadX = System.MathF.Max(halfW * 1.35f, 900f);
            spreadX = System.MathF.Min(spreadX, 2600f);
            float minOff = System.MathF.Min(180f, spreadX * 0.22f);

            // 更高：石雨从更高处开始落下（仍然保持慢速）
            float minSpawnUp = System.MathF.Max(halfH * 0.95f, 420f);
            float maxSpawnUp = System.MathF.Max(halfH * 1.65f, 820f);
            maxSpawnUp = System.MathF.Min(maxSpawnUp, 1600f);
            if (maxSpawnUp < minSpawnUp + 80f)
                maxSpawnUp = minSpawnUp + 80f;

            for (int i = 0; i < count; i++)
            {
                int type = Main.rand.Next(3) switch
                {
                    0 => p1,
                    1 => p2,
                    _ => p3
                };

                float offX = Main.rand.NextFloat(-spreadX, spreadX);
                if (System.Math.Abs(offX) < minOff)
                    offX = minOff * (Main.rand.NextBool() ? 1f : -1f);

                float x = target.Center.X + offX;
                float y = target.Center.Y - Main.rand.NextFloat(minSpawnUp, maxSpawnUp);
                Vector2 pos = new Vector2(x, y);

                // 速度慢：主要靠弹幕自身重力下落，给玩家反应时间
                Vector2 vel = new Vector2(Main.rand.NextFloat(-0.35f, 0.35f), Main.rand.NextFloat(0.8f, 1.6f));
                Projectile.NewProjectile(NPC.GetSource_FromAI(), pos, vel, type, damage, kb, Main.myPlayer, DyingDebrisRainFallSpeedMul);
            }

            NPC.netUpdate = true;
        }

        private void SpawnDyingDebrisRain(Vector2 explodeCenter, Player target, float halfW, float halfH, int count)
        {
            if (count <= 0)
                return;

            int damage = System.Math.Max(1, (int)(NPC.defDamage * 0.60f));
            float kb = 1.2f;

            int p1 = ModContent.ProjectileType<StoneDebisBarrage1>();
            int p2 = ModContent.ProjectileType<StoneDebisBarrage2>();
            int p3 = ModContent.ProjectileType<StoneDebisBarrage3>();

            // 更广：超过整屏范围的石雨（比屏幕还宽很多）
            float spreadX = System.MathF.Max(halfW * 1.85f, 1400f);
            spreadX = System.MathF.Min(spreadX, 3200f);

            // 更高：从更高处开始落下，让“石雨”更像从天而降
            float minSpawnUp = System.MathF.Max(halfH * 0.95f, 520f);
            float maxSpawnUp = System.MathF.Max(halfH * 1.75f, 980f);
            maxSpawnUp = System.MathF.Min(maxSpawnUp, 1800f);
            if (maxSpawnUp < minSpawnUp + 80f)
                maxSpawnUp = minSpawnUp + 80f;

            float minX = explodeCenter.X - spreadX;
            float maxX = explodeCenter.X + spreadX;
            float worldMinX = 16f;
            float worldMaxX = (Main.maxTilesX - 2) * 16f;

            for (int i = 0; i < count; i++)
            {
                int type = Main.rand.Next(3) switch
                {
                    0 => p1,
                    1 => p2,
                    _ => p3
                };

                float x = Main.rand.NextFloat(minX, maxX);
                x = MathHelper.Clamp(x, worldMinX, worldMaxX);
                float y = explodeCenter.Y - Main.rand.NextFloat(minSpawnUp, maxSpawnUp);
                Vector2 pos = new Vector2(x, y);

                Vector2 vel = new Vector2(Main.rand.NextFloat(-0.9f, 0.9f), Main.rand.NextFloat(1.2f, 2.3f));
                Projectile.NewProjectile(NPC.GetSource_FromAI(), pos, vel, type, damage, kb, Main.myPlayer, DyingDebrisRainFallSpeedMul);
            }

            NPC.netUpdate = true;
        }

        private void SpawnDyingExplosionEffects(Vector2 center)
        {
            ScreenShakeSystem.ShakeAt(center, strength: 6.0f, radius: 1400f);
            SoundEngine.PlaySound(SoundID.Item14 with { Volume = 0.75f, Pitch = -0.15f }, center);
            SoundEngine.PlaySound(SoundID.DD2_ExplosiveTrapExplode with { Volume = 0.55f, Pitch = -0.05f }, center);

            for (int i = 0; i < 90; i++)
            {
                Vector2 v = Main.rand.NextVector2Circular(10.5f, 10.5f);
                int d = Dust.NewDust(center - new Vector2(16, 16), 32, 32, DustID.Smoke, v.X, v.Y, Alpha: 160, newColor: default, Scale: Main.rand.NextFloat(1.6f, 2.6f));
                Main.dust[d].noGravity = true;
            }

            for (int i = 0; i < 72; i++)
            {
                Vector2 v = Vector2.UnitX.RotatedBy(MathHelper.TwoPi * i / 72f) * Main.rand.NextFloat(6.5f, 12.5f);
                Dust.NewDustPerfect(center, DustID.Torch, v, 120, default, Main.rand.NextFloat(1.4f, 2.2f)).noGravity = true;
                Dust.NewDustPerfect(center, DustID.Stone, v * 0.85f, 160, default, Main.rand.NextFloat(1.2f, 1.9f)).noGravity = true;
            }

            // 炸开死亡碎块（Gore）
            Vector2 basePos = center - new Vector2(NPC.width * 0.5f, NPC.height * 0.5f);
            void SpawnGore<T>(float scale) where T : ModGore
            {
                Vector2 v = Main.rand.NextVector2Circular(6.5f, 6.5f) + new Vector2(0f, Main.rand.NextFloat(-5.0f, -1.2f));
                int id = Gore.NewGore(NPC.GetSource_Death(), basePos + new Vector2(Main.rand.NextFloat(0, NPC.width), Main.rand.NextFloat(0, NPC.height)), v, ModContent.GoreType<T>(), scale);
                if (id >= 0 && id < Main.maxGore)
                    Main.gore[id].timeLeft = 120 + Main.rand.Next(60);
            }

            SpawnGore<GolemScorpionDeathDebris1>(1.0f);
            SpawnGore<GolemScorpionDeathDebris2>(1.0f);
            SpawnGore<GolemScorpionDeathDebris3>(1.0f);
            SpawnGore<GolemScorpionDeathDebris4>(1.0f);
            SpawnGore<GolemScorpionDeathDebris5>(1.0f);
            SpawnGore<GolemScorpionDeathDebris6>(1.0f);
            if (Main.rand.NextBool(2)) SpawnGore<GolemScorpionDeathDebris1>(0.95f);
            if (Main.rand.NextBool(2)) SpawnGore<GolemScorpionDeathDebris4>(0.95f);
        }

        private void AI_BurrowStrikeEnter(Player target)
        {
            StateTimer++;

            NPC.dontTakeDamage = true;
            NPC.damage = 0;
            NPC.noGravity = true;
            NPC.noTileCollide = true;

            float speedMul = GetSpeedMultiplier();

            if (StateTimer == 1f)
            {
                // 先“蹦”一下，再斜着钻地：更有攻击前摇感
                NPC.velocity = new Vector2(NPC.spriteDirection * 2.2f * speedMul, -6.8f * speedMul);
            }

            if (StateTimer <= BurrowStrikeEnterHopTicks)
            {
                float hopT = MathHelper.Clamp(StateTimer / BurrowStrikeEnterHopTicks, 0f, 1f);
                NPC.rotation = MathHelper.Lerp(0f, BurrowStrikeTiltRadians * NPC.spriteDirection * 0.35f, hopT);
                NPC.alpha = 0;

                // 模拟一个短促抛物线（NPC 无重力，所以这里手动“补重力”）
                NPC.velocity.X *= 0.98f;
                NPC.velocity.Y = System.Math.Min(5.2f * speedMul, NPC.velocity.Y + 0.42f * speedMul);

                if (Main.netMode != NetmodeID.Server && StateTimer % 4f == 0f)
                    SpawnDigDustAt(NPC.Bottom, strength01: 0.18f);

                return;
            }

            float digT = MathHelper.Clamp((StateTimer - BurrowStrikeEnterHopTicks) / BurrowStrikeEnterDigTicks, 0f, 1f);
            NPC.rotation = MathHelper.Lerp(BurrowStrikeTiltRadians * NPC.spriteDirection * 0.35f, BurrowStrikeTiltRadians * NPC.spriteDirection, digT);
            NPC.alpha = (int)MathHelper.Lerp(0f, 255f, digT);

            Vector2 burrowDir = new Vector2(NPC.spriteDirection, 1f).SafeNormalize(Vector2.UnitY);
            NPC.velocity = burrowDir * (BurrowStrikeEnterSpeed * speedMul);

            if (Main.netMode != NetmodeID.Server && StateTimer % 3f == 0f)
                SpawnDigDustAt(NPC.Bottom, strength01: 0.35f + 0.35f * digT);

            if (digT < 1f)
                return;

            NPC.velocity = Vector2.Zero;
            NPC.position.X = _burrowStrikeSurfaceX - NPC.width * 0.5f;
            NPC.position.Y = _burrowStrikeEmergeStartY;
            NPC.alpha = 255;

            CurrentState = _burrowRelocateMode ? AIState.BurrowStrikeEmerge : AIState.BurrowStrikeWarning;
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

            if (_burrowRelocateMode)
            {
                // 追击钻地：不做预警，直接破土回到战场
                CurrentState = AIState.BurrowStrikeEmerge;
                StateTimer = 0;
                NPC.netUpdate = true;
                return;
            }

            int total = System.Math.Max(1, _burrowStrikeWarningTotalTicks);
            float p = MathHelper.Clamp(StateTimer / total, 0f, 1f);

            if (Main.netMode != NetmodeID.Server)
            {
                float spreadX = _burrowStrikeWarningSpreadX > 0.01f ? _burrowStrikeWarningSpreadX : BurrowStrikeWarningSpreadX;
                float spreadY = _burrowStrikeWarningSpreadY > 0.01f ? _burrowStrikeWarningSpreadY : BurrowStrikeWarningSpreadY;
                // 三个预警圈必须是“固定世界坐标”，不能随着玩家/镜头跑。
                // 之前为了“强行显示在屏幕内”对 X 做了每帧 clamp，导致预警圈跟着镜头移动，看起来像追着玩家跑。
                // 这里改为：只在进入预警的第一帧，把点重新贴到地面（防止极端情况 Y 偏移），之后全程使用固定坐标。
                if (StateTimer == 1f && _burrowStrikeWarningRingCount > 0 && target != null)
                {
                    static void FixRing(ref float x, ref float y, GolemScorpion self)
                    {
                        if (self.TryFindSurfaceTopY(x, y, out float sx, out float topY, out _))
                        {
                            x = sx;
                            y = topY;
                        }
                    }

                    FixRing(ref _burrowStrikeWarningRingSurfaceX1, ref _burrowStrikeWarningRingSurfaceTopY1, this);
                    FixRing(ref _burrowStrikeWarningRingSurfaceX2, ref _burrowStrikeWarningRingSurfaceTopY2, this);
                    FixRing(ref _burrowStrikeWarningRingSurfaceX3, ref _burrowStrikeWarningRingSurfaceTopY3, this);
                    if (_burrowStrikeWarningRingCount >= 4)
                        FixRing(ref _burrowStrikeWarningRingSurfaceX4, ref _burrowStrikeWarningRingSurfaceTopY4, this);
                }

                int rings = _burrowStrikeWarningRingCount > 0 ? _burrowStrikeWarningRingCount : BurrowStrikeWarningRingCount;
                int dustCount = 5 + (int)(10f * p);

                for (int ringIndex = 0; ringIndex < rings; ringIndex++)
                {
                    Vector2 rawSurface =
                        ringIndex == 0 ? new Vector2(_burrowStrikeWarningRingSurfaceX1, _burrowStrikeWarningRingSurfaceTopY1) :
                        ringIndex == 1 ? new Vector2(_burrowStrikeWarningRingSurfaceX2, _burrowStrikeWarningRingSurfaceTopY2) :
                        ringIndex == 2 ? new Vector2(_burrowStrikeWarningRingSurfaceX3, _burrowStrikeWarningRingSurfaceTopY3) :
                        new Vector2(_burrowStrikeWarningRingSurfaceX4, _burrowStrikeWarningRingSurfaceTopY4);

                    Vector2 surface = rawSurface;
                    for (int i = 0; i < dustCount; i++)
                    {
                        Vector2 spawnPos = surface + new Vector2(Main.rand.NextFloat(-spreadX, spreadX), Main.rand.NextFloat(-spreadY, spreadY));
                        Vector2 vel = new Vector2(Main.rand.NextFloat(-1.4f, 1.4f), Main.rand.NextFloat(-2.4f, -0.6f)) * (0.5f + 0.8f * p);
                        int d = Dust.NewDust(spawnPos, 6, 6, DustID.Stone, vel.X, vel.Y, Alpha: 130, newColor: default, Scale: 1.05f + 0.75f * p);
                        Main.dust[d].noGravity = true;
                    }

                    if (StateTimer % 20f == 0f)
                        SoundEngine.PlaySound(SoundID.Dig with { Volume = 0.18f, Pitch = -0.35f }, surface);
                }

                // 震动不绑定到“真实破土点”，避免预警泄露答案
                float shake = MathHelper.Lerp(0.35f, 0.95f, p);
                ScreenShakeSystem.ShakeAt(target.Center, strength: shake, radius: 700f);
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

            if (_burrowRelocateMode)
            {
                _burrowRelocateMode = false;

                // 追击钻地：破土后不做抛物线砸地，只是回到战场并接一个“后撤”让衔接更柔和
                NPC.velocity = Vector2.Zero;

                if (Main.netMode != NetmodeID.Server)
                {
                    Vector2 emergePos = NPC.Bottom;
                    SpawnDigDustAt(emergePos, strength01: 0.85f);
                    ScreenShakeSystem.ShakeAt(emergePos, strength: 1.2f, radius: 780f);
                    SoundEngine.PlaySound(SoundID.Dig with { Volume = 0.28f, Pitch = -0.25f }, emergePos);
                }

                if (Main.netMode != NetmodeID.MultiplayerClient)
                {
                    // 避免刚追击钻地结束就立刻再次触发伏地突击（看起来像抽搐）
                    _burrowStrikeCooldown = System.Math.Max(_burrowStrikeCooldown, 180);
                    NPC.netUpdate = true;
                }

                AttackCooldown = ChargeCooldownTicks;
                ComboCounter = 0;
                CurrentState = AIState.Retreating;
                StateTimer = 0;
                NPC.netUpdate = true;
                return;
            }

            // 让落点更贴玩家位置：按“预计落地时间”解算水平速度（尾巴砸点不再飘在周围）
            float speedMul = GetSpeedMultiplier();
            float leapUp = BurrowStrikeLeapUpSpeed * speedMul;
            float gravity = BurrowStrikeGravity * speedMul;
            float timeToLand = System.Math.Max(16f, (2f * leapUp) / System.Math.Max(0.01f, gravity));
            float predictX = target.Center.X + target.velocity.X * timeToLand * 0.80f;
            float vx = (predictX - _burrowStrikeSurfaceX) / timeToLand;
            float vxClamp = BurrowStrikeLeapHorizontalSpeed * speedMul;
            vx = MathHelper.Clamp(vx, -vxClamp, vxClamp);
            NPC.velocity = new Vector2(vx, -leapUp);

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

            float speedMul = GetSpeedMultiplier();
            NPC.velocity.Y = System.Math.Min(BurrowStrikeMaxFallSpeed * speedMul, NPC.velocity.Y + BurrowStrikeGravity * speedMul);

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
        {
            float lifeRatio = NPC.lifeMax <= 0 ? 1f : NPC.life / (float)NPC.lifeMax;
            int steps = 0;
            if (lifeRatio < BurrowStrikeRageStartLifeRatio)
            {
                steps = (int)((BurrowStrikeRageStartLifeRatio - lifeRatio) / BurrowStrikeRageStepLifeRatio);
                if (steps < 0)
                    steps = 0;
            }

            int minTicks = BurrowStrikeCooldownMinTicks - steps * BurrowStrikeCooldownMinReducePerStepTicks;
            int maxTicks = BurrowStrikeCooldownMaxTicks - steps * BurrowStrikeCooldownMaxReducePerStepTicks;

            minTicks = System.Math.Max(minTicks, BurrowStrikeCooldownRageMinFloorTicks);
            maxTicks = System.Math.Max(maxTicks, BurrowStrikeCooldownRageMaxFloorTicks);
            if (maxTicks < minTicks)
                maxTicks = minTicks;

            // 30% 以下：额外 +50% 频率（冷却 /1.5），但要有更低的地板避免无限快。
            if (lifeRatio <= LowLifeBoostLifeRatio)
            {
                minTicks = (int)System.MathF.Floor(minTicks / BurrowStrikeLowLifeCooldownDivisor);
                maxTicks = (int)System.MathF.Floor(maxTicks / BurrowStrikeLowLifeCooldownDivisor);

                minTicks = System.Math.Max(minTicks, BurrowStrikeCooldownLowLifeMinFloorTicks);
                maxTicks = System.Math.Max(maxTicks, BurrowStrikeCooldownLowLifeMaxFloorTicks);
                if (maxTicks < minTicks)
                    maxTicks = minTicks;
            }

            return Main.rand.Next(minTicks, maxTicks + 1);
        }

        private int RollBurrowWarningTicks()
            => Main.rand.Next(BurrowStrikeWarningMinTicks, BurrowStrikeWarningMaxTicks + 1);

        private void StartBurrowStrike(Player target)
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
                return;

            int baseWarningTicks = RollBurrowWarningTicks();
            _burrowStrikeWarningTotalTicks = ScaleBurrowWarningTicksByLife(baseWarningTicks);
            _burrowStrikeWarningSpreadX = BurrowStrikeWarningSpreadX * Main.rand.NextFloat(0.85f, 1.25f);
            _burrowStrikeWarningSpreadY = BurrowStrikeWarningSpreadY * Main.rand.NextFloat(0.80f, 1.45f);
            if (!TryPickBurrowStrikeWarningRings(target))
            {
                _burrowStrikeCooldown = 60;
                NPC.netUpdate = true;
                return;
            }

            _burrowRelocateMode = false;

            int faceDir = target.Center.X >= NPC.Center.X ? 1 : -1;
            NPC.direction = faceDir;
            NPC.spriteDirection = faceDir;

            CurrentState = AIState.BurrowStrikeEnter;
            StateTimer = 0;
            NPC.netUpdate = true;
        }

        private int ScaleBurrowWarningTicksByLife(int baseTicks)
        {
            baseTicks = System.Math.Max(1, baseTicks);

            // 需求：血量 <70% 后，每额外 -10% 血量预警越短，但最短不少于“本次基础值”的 30%
            float lifeRatio = GetLifeRatio();
            if (lifeRatio >= 0.70f)
                return baseTicks;

            // 70% -> 60% 记 1 档；60% -> 50% 记 2 档……（用 Ceiling 避免整档边界多算 1 次）
            int steps = (int)System.MathF.Ceiling((0.70f - lifeRatio) / 0.10f);
            steps = System.Math.Clamp(steps, 1, 16);

            float mul = 1f - 0.10f * steps;
            mul = System.MathF.Max(0.30f, mul);

            int minTicks = (int)System.MathF.Ceiling(baseTicks * 0.30f);
            int scaled = (int)System.MathF.Round(baseTicks * mul);
            scaled = System.Math.Clamp(scaled, minTicks, baseTicks);
            return System.Math.Max(1, scaled);
        }

        private void StartBurrowRelocate(Player target)
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
                return;

            if (target == null || !target.active || target.dead)
                return;

            // 选点失败就别硬钻：先给一点短冷却，避免疯狂尝试
            if (!TryPickBurrowRelocateTarget(target))
            {
                _offscreenRelocateCooldown = 45;
                NPC.netUpdate = true;
                return;
            }

            _burrowRelocateMode = true;
            _burrowStrikeWarningTotalTicks = 0;
            _burrowStrikeWarningRingCount = 0;

            int faceDir = target.Center.X >= NPC.Center.X ? 1 : -1;
            NPC.direction = faceDir;
            NPC.spriteDirection = faceDir;

            CurrentState = AIState.BurrowStrikeEnter;
            StateTimer = 0;
            NPC.netUpdate = true;
        }

        private bool TryPickBurrowRelocateTarget(Player target)
        {
            // 目标：钻出点在玩家附近（但别贴脸），并且优先“地表可站立”
            float predictedX = target.Center.X + target.velocity.X * Main.rand.NextFloat(8f, 18f);
            float baseY = target.Bottom.Y;

            for (int attempt = 0; attempt < 20; attempt++)
            {
                float sign = Main.rand.NextBool() ? 1f : -1f;
                float offTiles = Main.rand.NextFloat(6.0f, 12.0f) * sign;
                float jitter = Main.rand.NextFloat(-2.5f, 2.5f);
                float x = predictedX + (offTiles + jitter) * 16f;

                if (!TryFindSurfaceTopY(x, baseY, out float surfaceWorldX, out float surfaceTopY, out float emergeTargetY))
                    continue;

                _burrowStrikeSurfaceX = surfaceWorldX;
                _burrowStrikeSurfaceTopY = surfaceTopY;
                _burrowStrikeEmergeTargetY = emergeTargetY;
                _burrowStrikeEmergeStartY = emergeTargetY + BurrowStrikeRiseOffset;
                return true;
            }

            return false;
        }

        private int RollDashLeapCooldownTicks()
            => Main.rand.Next(DashLeapCooldownMinTicks, DashLeapCooldownMaxTicks + 1);

        private int RollLongArcDashCooldownTicks()
            => Main.rand.Next(LongArcDashCooldownMinTicks, LongArcDashCooldownMaxTicks + 1);

        private void StartLongArcDash(Player target)
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
                return;

            if (_longArcDashCooldown > 0)
                return;

            if (target == null || !target.active || target.dead)
                return;

            if (!TryPickLongArcDashTarget(target, out float aimX, out float aimSurfaceTopY))
            {
                _longArcDashCooldown = 60;
                NPC.netUpdate = true;
                return;
            }

            // “每 10 秒左右一次”：开招即进入冷却，避免被其它状态打断后瞬间再次触发
            _longArcDashCooldown = RollLongArcDashCooldownTicks();

            // 先只存目标点；真正“冲出去”的速度在蓄力结束那一刻按当前高度重新计算
            _longArcDashAimSurfaceX = aimX;
            _longArcDashTargetSurfaceTopY = aimSurfaceTopY;
            _longArcDashFlightTotalTicks = 0;
            _longArcDashStartVelX = 0f;
            _longArcDashStartVelY = 0f;

            int faceDir = target.Center.X >= NPC.Center.X ? 1 : -1;
            NPC.direction = faceDir;
            NPC.spriteDirection = faceDir;

            CurrentState = AIState.LongArcDashWindup;
            StateTimer = 0f;
            NPC.velocity *= 0.25f;
            NPC.netUpdate = true;
        }

        private bool TryPickLongArcDashTarget(Player target, out float aimSurfaceWorldX, out float aimSurfaceTopY)
        {
            aimSurfaceWorldX = 0f;
            aimSurfaceTopY = 0f;

            if (target == null || !target.active)
                return false;

            float predictedX = target.Center.X + target.velocity.X * Main.rand.NextFloat(10f, 24f);
            float baseY = target.Bottom.Y;
            float preciseChance = LongArcDashPreciseChance; // 50% 准度（精准/容错各一半）

            int dir = target.Center.X >= NPC.Center.X ? 1 : -1;
            float maxDelta = 52f * 16f; // 超远但仍以“玩家附近”落点为主，避免飞到天边看不到

            for (int attempt = 0; attempt < 28; attempt++)
            {
                bool precise = Main.rand.NextFloat() < preciseChance;
                float radius = precise ? LongArcDashTargetPreciseRadiusTiles : LongArcDashTargetForgivingRadiusTiles;
                float offTiles = Main.rand.NextFloat(-radius, radius);
                if (!precise && System.Math.Abs(offTiles) < LongArcDashTargetForgivingMinOffsetTiles)
                {
                    float sign = offTiles == 0f ? (Main.rand.NextBool() ? 1f : -1f) : System.MathF.Sign(offTiles);
                    offTiles = sign * LongArcDashTargetForgivingMinOffsetTiles;
                }

                float crossX = predictedX + offTiles * 16f;
                crossX = MathHelper.Clamp(crossX, target.Center.X - maxDelta, target.Center.X + maxDelta);

                float overshoot = Main.rand.NextFloat(LongArcDashOvershootMinTiles, LongArcDashOvershootMaxTiles) * 16f;
                float aimX = crossX + dir * overshoot;
                aimX = MathHelper.Clamp(aimX, target.Center.X - maxDelta, target.Center.X + maxDelta);

                if (!TryFindSurfaceTopY(aimX, baseY, out float sx, out float topY, out _))
                    continue;

                aimSurfaceWorldX = sx;
                aimSurfaceTopY = topY;
                return true;
            }

            return false;
        }

        private void StartDashLeap(Player target)
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
                return;

            if (_dashLeapCooldown > 0)
                return;

            if (!TryPickDashLeapTarget(target))
            {
                _dashLeapCooldown = 60;
                NPC.netUpdate = true;
                return;
            }

            float speedMul = GetSpeedMultiplier();
            float g = DashLeapGravity * speedMul;

            Vector2 start = NPC.Center;
            Vector2 end = new Vector2(_dashLeapTargetCenterX, _dashLeapTargetCenterY);
            float dx = end.X - start.X;
            float dy = end.Y - start.Y;

            float distX = System.Math.Abs(dx);
            float desiredTicks = 36f + distX / 18f;
            float maxVx = DashLeapMaxHorizSpeed * speedMul;
            int minTicksByHoriz = (int)System.MathF.Ceiling(distX / System.Math.Max(0.01f, maxVx));
            int totalTicks = (int)System.MathF.Round(MathHelper.Clamp(desiredTicks, DashLeapMinFlightTicks, DashLeapMaxFlightTicks));
            if (totalTicks < minTicksByHoriz)
                totalTicks = minTicksByHoriz;
            totalTicks = System.Math.Clamp(totalTicks, DashLeapMinFlightTicks, DashLeapMaxFlightTicks);

            // 先保证横向能到，再反推 vx（避免“跳到一半然后瞬移到目标点”）
            float vx = dx / System.Math.Max(1f, totalTicks);

            float vy = (dy - 0.5f * g * totalTicks * totalTicks) / System.Math.Max(1f, totalTicks);
            // 保证是“跳”：至少要有向上的初速度，同时限制过猛
            float minUp = -DashLeapMinUpSpeed * speedMul;
            float maxUp = -DashLeapMaxUpSpeed * speedMul;
            if (vy > minUp)
                vy = minUp;
            vy = System.Math.Max(vy, maxUp);

            _dashLeapFlightTotalTicks = totalTicks;
            _dashLeapStartVelX = vx;
            _dashLeapStartVelY = vy;

            CurrentState = AIState.DashLeapWindup;
            StateTimer = 0f;

            // 防止“前一状态的惯性”让起跳显得飘
            NPC.velocity *= 0.35f;
            NPC.netUpdate = true;
        }

        private bool TryPickDashLeapTarget(Player target)
        {
            if (target == null || !target.active)
                return false;

            // 小跳不要太“精准”：以玩家附近随机落点为主（降低预判/降低命中确定性）
            float predictedX = target.Center.X + target.velocity.X * Main.rand.NextFloat(4f, 10f);
            float baseY = target.Bottom.Y;
            float preciseChance = GetDualPeakPreciseChance();

            for (int attempt = 0; attempt < 22; attempt++)
            {
                bool precise = Main.rand.NextFloat() < preciseChance;
                float radius = precise ? DualPeakPreciseRadiusTiles : DualPeakForgivingRadiusTiles;
                float offTiles = Main.rand.NextFloat(-radius, radius);
                if (!precise)
                {
                    if (System.Math.Abs(offTiles) < DualPeakForgivingMinOffsetTiles)
                    {
                        float sign = offTiles == 0f ? (Main.rand.NextBool() ? 1f : -1f) : System.MathF.Sign(offTiles);
                        offTiles = sign * DualPeakForgivingMinOffsetTiles;
                    }
                }
                else if (Main.rand.NextBool(6))
                {
                    offTiles += Main.rand.NextFloat(-0.60f, 0.60f);
                }

                float x = predictedX + offTiles * 16f;
                float maxDelta = (BurrowStrikeTargetOffsetMaxTiles + 6.0f) * 16f;
                x = MathHelper.Clamp(x, target.Center.X - maxDelta, target.Center.X + maxDelta);
                if (!precise)
                {
                    float minOffsetPx = DualPeakForgivingMinOffsetTiles * 16f;
                    float dx = x - target.Center.X;
                    if (System.Math.Abs(dx) < minOffsetPx)
                    {
                        x = target.Center.X + (dx >= 0f ? minOffsetPx : -minOffsetPx);
                        x = MathHelper.Clamp(x, target.Center.X - maxDelta, target.Center.X + maxDelta);
                    }
                }

                if (!TryFindSurfaceTopY(x, baseY, out float surfaceWorldX, out float surfaceTopY, out float emergeTargetY))
                    continue;

                _dashLeapTargetCenterX = surfaceWorldX;
                _dashLeapTargetCenterY = emergeTargetY + NPC.height * 0.5f;
                _dashLeapTargetSurfaceTopY = surfaceTopY;
                return true;
            }

            return false;
        }

        private bool TryPickBurrowStrikeTarget(Player target)
        {
            float predictedX = target.Center.X + target.velocity.X * Main.rand.NextFloat(10f, 26f);
            float baseY = target.Bottom.Y;

            for (int attempt = 0; attempt < 18; attempt++)
            {
                float sign = Main.rand.NextBool() ? 1f : -1f;
                float offsetTiles = Main.rand.NextFloat(BurrowStrikeTargetOffsetMinTiles, BurrowStrikeTargetOffsetMaxTiles) * sign;
                float jitterTiles = Main.rand.NextFloat(-2.25f, 2.25f);
                if (Main.rand.NextBool(5))
                    jitterTiles += Main.rand.NextFloat(-3.5f, 3.5f);

                float x = predictedX + (offsetTiles + jitterTiles) * 16f;

                // 不要离玩家太远：避免“出屏外砸人”的不公平
                float maxDelta = (BurrowStrikeTargetOffsetMaxTiles + 4.0f) * 16f;
                x = MathHelper.Clamp(x, target.Center.X - maxDelta, target.Center.X + maxDelta);

                if (TryFindSurfaceTopY(x, baseY, out float surfaceWorldX, out float surfaceTopY, out float emergeTargetY))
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

        private bool TryPickBurrowStrikeWarningRings(Player target)
        {
            _burrowStrikeWarningRingCount = 0;
            _burrowStrikeWarningRingSurfaceX1 = 0f;
            _burrowStrikeWarningRingSurfaceTopY1 = 0f;
            _burrowStrikeWarningRingSurfaceX2 = 0f;
            _burrowStrikeWarningRingSurfaceTopY2 = 0f;
            _burrowStrikeWarningRingSurfaceX3 = 0f;
            _burrowStrikeWarningRingSurfaceTopY3 = 0f;
            _burrowStrikeWarningRingSurfaceX4 = 0f;
            _burrowStrikeWarningRingSurfaceTopY4 = 0f;

            if (target == null || !target.active || target.dead)
                return false;

            float predictedX = target.Center.X + target.velocity.X * Main.rand.NextFloat(10f, 26f);
            float baseY = target.Bottom.Y;

            float minX;
            float maxX;
            float zoom = 1f;
            if (Main.netMode != NetmodeID.Server)
            {
                zoom = System.Math.Max(0.01f, Main.GameViewMatrix.Zoom.X);
                float viewW = Main.screenWidth / zoom;
                minX = Main.screenPosition.X + BurrowStrikeWarningRingScreenMarginPixels;
                maxX = Main.screenPosition.X + viewW - BurrowStrikeWarningRingScreenMarginPixels;
            }
            else
            {
                // Dedicated server 没有“屏幕”概念：用“玩家附近一屏范围”的近似即可。
                float approxRange = (BurrowStrikeTargetOffsetMaxTiles + 10f) * 16f;
                minX = target.Center.X - approxRange;
                maxX = target.Center.X + approxRange;
            }

            // 再加一层“不要离玩家太远”的公平约束
            // 预警圈需要更“分散”，因此这里允许比真实破土范围略大一点（仍保证在屏幕内/玩家附近，且不会出屏砸人）。
            float maxDelta = (BurrowStrikeTargetOffsetMaxTiles + 12.0f) * 16f;
            minX = System.Math.Max(minX, target.Center.X - maxDelta);
            maxX = System.Math.Min(maxX, target.Center.X + maxDelta);
            if (maxX <= minX + 32f)
            {
                minX = target.Center.X - maxDelta;
                maxX = target.Center.X + maxDelta;
            }

            float minSepPx = BurrowStrikeWarningRingMinSeparationTiles * 16f;
            float minAwayFromPlayerPx = 3.0f * 16f;

            float ringX1 = 0f, ringTopY1 = 0f;
            float ringX2 = 0f, ringTopY2 = 0f;
            float ringX3 = 0f, ringTopY3 = 0f;
            float ringEmergeY1 = 0f, ringEmergeY2 = 0f, ringEmergeY3 = 0f;

            // 主方案：把可选范围分成三段（左/中/右），每段各取一个点，天然分散。
            int found = 0;
            float rangeW = System.Math.Max(0f, maxX - minX);
            bool useSegments = rangeW >= minSepPx * 2.35f;
            if (useSegments)
            {
                for (int seg = 0; seg < BurrowStrikeWarningRingCount; seg++)
                {
                    float segMin = MathHelper.Lerp(minX, maxX, seg / 3f);
                    float segMax = MathHelper.Lerp(minX, maxX, (seg + 1) / 3f);
                    if (segMax <= segMin + 32f)
                        continue;

                    bool got = false;
                    for (int attempt = 0; attempt < 26; attempt++)
                    {
                        float x = Main.rand.NextFloat(segMin, segMax);
                        if (Main.rand.NextBool(3))
                            x = MathHelper.Lerp(x, predictedX, 0.20f);

                        float dxFromPlayer = x - target.Center.X;
                        if (System.Math.Abs(dxFromPlayer) < minAwayFromPlayerPx)
                            x = target.Center.X + (dxFromPlayer >= 0f ? minAwayFromPlayerPx : -minAwayFromPlayerPx);

                        if (!TryFindSurfaceTopY(x, baseY, out float surfaceWorldX, out float surfaceTopY, out float emergeTargetY))
                            continue;

                        // 额外保险：如果地形导致三段最终落在很近的位置，再做一次分散检查
                        if (found >= 1 && System.Math.Abs(surfaceWorldX - ringX1) < minSepPx) continue;
                        if (found >= 2 && System.Math.Abs(surfaceWorldX - ringX2) < minSepPx) continue;

                        if (found == 0) { ringX1 = surfaceWorldX; ringTopY1 = surfaceTopY; ringEmergeY1 = emergeTargetY; }
                        else if (found == 1) { ringX2 = surfaceWorldX; ringTopY2 = surfaceTopY; ringEmergeY2 = emergeTargetY; }
                        else { ringX3 = surfaceWorldX; ringTopY3 = surfaceTopY; ringEmergeY3 = emergeTargetY; }

                        found++;
                        got = true;
                        break;
                    }

                    if (!got)
                        break;
                }
            }

            // 备用方案：随机取点 + 最小间距约束（适配极端小屏/高缩放导致范围很窄的情况）
            if (found < BurrowStrikeWarningRingCount)
            {
                found = 0;
                for (int attempt = 0; attempt < 120 && found < BurrowStrikeWarningRingCount; attempt++)
                {
                    float x = Main.rand.NextFloat(minX, maxX);
                    if (Main.rand.NextBool(2))
                        x = MathHelper.Lerp(x, predictedX, 0.55f);

                    float dxFromPlayer = x - target.Center.X;
                    if (System.Math.Abs(dxFromPlayer) < minAwayFromPlayerPx)
                        x = target.Center.X + (dxFromPlayer >= 0f ? minAwayFromPlayerPx : -minAwayFromPlayerPx);

                    if (!TryFindSurfaceTopY(x, baseY, out float surfaceWorldX, out float surfaceTopY, out float emergeTargetY))
                        continue;

                    if (found >= 1 && System.Math.Abs(surfaceWorldX - ringX1) < minSepPx) continue;
                    if (found >= 2 && System.Math.Abs(surfaceWorldX - ringX2) < minSepPx) continue;

                    if (found == 0) { ringX1 = surfaceWorldX; ringTopY1 = surfaceTopY; ringEmergeY1 = emergeTargetY; }
                    else if (found == 1) { ringX2 = surfaceWorldX; ringTopY2 = surfaceTopY; ringEmergeY2 = emergeTargetY; }
                    else { ringX3 = surfaceWorldX; ringTopY3 = surfaceTopY; ringEmergeY3 = emergeTargetY; }

                    found++;
                }
            }

            if (found < BurrowStrikeWarningRingCount)
            {
                // 兜底：至少保证能选到一个点，否则整招失效会很“抽搐”
                if (!TryPickBurrowStrikeTarget(target))
                    return false;

                ringX1 = _burrowStrikeSurfaceX;
                ringTopY1 = _burrowStrikeSurfaceTopY;
                ringEmergeY1 = _burrowStrikeEmergeTargetY;

                // 再补两个点（失败就用更近的随机偏移）
                found = 1;
                for (int attempt = 0; attempt < 60 && found < BurrowStrikeWarningRingCount; attempt++)
                {
                    float x = ringX1 + Main.rand.NextFloat(-maxDelta, maxDelta);
                    if (!TryFindSurfaceTopY(x, baseY, out float surfaceWorldX, out float surfaceTopY, out float emergeTargetY))
                        continue;
                    if (System.Math.Abs(surfaceWorldX - ringX1) < minSepPx) continue;
                    if (found >= 2 && System.Math.Abs(surfaceWorldX - ringX2) < minSepPx) continue;

                    if (found == 1) { ringX2 = surfaceWorldX; ringTopY2 = surfaceTopY; ringEmergeY2 = emergeTargetY; }
                    else { ringX3 = surfaceWorldX; ringTopY3 = surfaceTopY; ringEmergeY3 = emergeTargetY; }
                    found++;
                }

                if (found < BurrowStrikeWarningRingCount)
                    return false;
            }

            // 在三个圈里随机选择破土点，并尽量避免与上一次破土点过近
            int chosen = Main.rand.Next(0, BurrowStrikeWarningRingCount);
            float chosenX =
                chosen == 0 ? ringX1 :
                chosen == 1 ? ringX2 :
                ringX3;

            float minChangePx = BurrowStrikeWarningRingMinChangeFromLastTiles * 16f;
            if (!float.IsNaN(_burrowStrikeLastEmergeSurfaceX) &&
                System.Math.Abs(chosenX - _burrowStrikeLastEmergeSurfaceX) < minChangePx)
            {
                float d1 = System.Math.Abs(ringX1 - _burrowStrikeLastEmergeSurfaceX);
                float d2 = System.Math.Abs(ringX2 - _burrowStrikeLastEmergeSurfaceX);
                float d3 = System.Math.Abs(ringX3 - _burrowStrikeLastEmergeSurfaceX);
                if (d2 >= d1 && d2 >= d3) chosen = 1;
                else if (d3 >= d1 && d3 >= d2) chosen = 2;
                else chosen = 0;
            }

            _burrowStrikeLastEmergeSurfaceX =
                chosen == 0 ? ringX1 :
                chosen == 1 ? ringX2 :
                ringX3;

            // 存圈（客户端用于画预警）
            _burrowStrikeWarningRingCount = BurrowStrikeWarningRingCount;
            _burrowStrikeWarningRingSurfaceX1 = ringX1;
            _burrowStrikeWarningRingSurfaceTopY1 = ringTopY1;
            _burrowStrikeWarningRingSurfaceX2 = ringX2;
            _burrowStrikeWarningRingSurfaceTopY2 = ringTopY2;
            _burrowStrikeWarningRingSurfaceX3 = ringX3;
            _burrowStrikeWarningRingSurfaceTopY3 = ringTopY3;
            _burrowStrikeWarningRingSurfaceX4 = 0f;
            _burrowStrikeWarningRingSurfaceTopY4 = 0f;

            // 选真实破土点（用于后续破土/抛物线）
            if (chosen == 0)
            {
                _burrowStrikeSurfaceX = ringX1;
                _burrowStrikeSurfaceTopY = ringTopY1;
                _burrowStrikeEmergeTargetY = ringEmergeY1;
            }
            else if (chosen == 1)
            {
                _burrowStrikeSurfaceX = ringX2;
                _burrowStrikeSurfaceTopY = ringTopY2;
                _burrowStrikeEmergeTargetY = ringEmergeY2;
            }
            else
            {
                _burrowStrikeSurfaceX = ringX3;
                _burrowStrikeSurfaceTopY = ringTopY3;
                _burrowStrikeEmergeTargetY = ringEmergeY3;
            }

            _burrowStrikeEmergeStartY = _burrowStrikeEmergeTargetY + BurrowStrikeRiseOffset;
            return true;
        }

        private void AI_DashLeapWindup(Player target)
        {
            EnsureNormalCombatPhysics();
            StateTimer++;

            NPC.noTileCollide = false;
            NPC.rotation = MathHelper.Lerp(NPC.rotation, 0f, 0.12f);

            if (StateTimer == 1f && Main.netMode != NetmodeID.Server)
            {
                Vector2 p = NPC.Bottom;
                SpawnDigDustAt(p, strength01: 0.45f);
                ScreenShakeSystem.ShakeAt(p, strength: 0.7f, radius: 560f);
                SoundEngine.PlaySound(SoundID.Dig with { Volume = 0.30f, Pitch = -0.18f }, p);
            }

            // 小幅蓄力：略微向下压一下，让“起跳”更像发力
            float t = MathHelper.Clamp(StateTimer / DashLeapWindupTicks, 0f, 1f);
            NPC.velocity *= MathHelper.Lerp(0.88f, 0.96f, t);

            if (StateTimer < DashLeapWindupTicks)
                return;

            CurrentState = AIState.DashLeap;
            StateTimer = 0f;

            // 飞行阶段允许穿墙，避免“跳跃技能也被卡墙”
            NPC.noTileCollide = true;
            NPC.velocity = new Vector2(_dashLeapStartVelX, _dashLeapStartVelY);
            NPC.netUpdate = true;
        }

        private void AI_DashLeap(Player target)
        {
            EnsureNormalCombatPhysics();
            StateTimer++;

            float speedMul = GetSpeedMultiplier();
            float g = DashLeapGravity * speedMul;

            // 贴近落点时恢复碰撞，避免最后一刻“瞬移修正Y”的闪现观感
            float surfaceTopY = _dashLeapTargetSurfaceTopY;
            bool closeToGround = NPC.Bottom.Y >= surfaceTopY - 80f;
            NPC.noTileCollide = !(closeToGround && NPC.velocity.Y > 0f);

            NPC.velocity.Y = System.Math.Min(DashLeapMaxFallSpeed * speedMul, NPC.velocity.Y + g);
            NPC.velocity.X *= 0.995f;

            int total = System.Math.Max(1, _dashLeapFlightTotalTicks);
            bool landed =
                (!NPC.noTileCollide && NPC.collideY) ||
                (NPC.velocity.Y >= 0f && NPC.Bottom.Y >= surfaceTopY - 2f);

            if (!landed)
            {
                // 不允许“时间到就强制结束”：会导致砸在半空然后永远飞着
                if (StateTimer < total + 120)
                    return;

                landed = true;
            }

            // 落地：只修正 Y 到地表上方，避免“横向没到位 -> 结尾瞬移到玩家身边”的观感
            NPC.noTileCollide = false;
            float desiredTopY = _dashLeapTargetSurfaceTopY - NPC.height;
            if (NPC.position.Y > desiredTopY || StateTimer >= total + 120)
                NPC.position.Y = desiredTopY;
            NPC.velocity = new Vector2(NPC.velocity.X * 0.35f, 0f);

            if (Main.netMode != NetmodeID.Server)
            {
                Vector2 impact = NPC.Bottom;
                SpawnDigDustAt(impact, strength01: 1.0f);
                ScreenShakeSystem.ShakeAt(impact, strength: 1.6f, radius: 860f);
                SoundEngine.PlaySound(SoundID.Item70 with { Volume = 0.42f, Pitch = -0.12f }, impact);
            }

            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                _dashLeapCooldown = RollDashLeapCooldownTicks();
                NPC.netUpdate = true;
            }

            AttackCooldown = ChargeCooldownTicks;
            ComboCounter = 0;
            CurrentState = AIState.Retreating;
            StateTimer = 0f;
            NPC.netUpdate = true;
        }

        private void AI_LongArcDashWindup(Player target)
        {
            EnsureNormalCombatPhysics();
            StateTimer++;

            // “轻轻慢慢浮空”：蓄力期允许穿墙，避免卡墙导致观感糟糕
            NPC.noTileCollide = true;
            NPC.rotation = MathHelper.Lerp(NPC.rotation, 0f, 0.12f);

            float t = MathHelper.Clamp(StateTimer / LongArcDashWindupTicks, 0f, 1f);
            float ease = t * t * (3f - 2f * t);
            NPC.velocity.X = MathHelper.Lerp(NPC.velocity.X, 0f, 0.08f);
            float hoverVy = MathHelper.Lerp(-0.55f, -1.35f, ease);
            NPC.velocity.Y = MathHelper.Lerp(NPC.velocity.Y, hoverVy, 0.08f);
            NPC.velocity *= MathHelper.Lerp(0.90f, 0.96f, ease);
            NPC.velocity *= GeneralDamping;

            if (Main.netMode != NetmodeID.Server)
            {
                if (StateTimer == 1f)
                {
                    ScreenShakeSystem.ShakeAt(NPC.Center, strength: 1.0f, radius: 820f);
                    SoundEngine.PlaySound(SoundID.Dig with { Volume = 0.38f, Pitch = -0.20f }, NPC.Center);
                }

                SpawnLongArcChargeRingDust(NPC.Center, ease);
            }

            if (StateTimer < LongArcDashWindupTicks)
                return;

            // 蓄力结束那一刻，按“当前底部高度”重新计算冲刺弹道，确保浮空不会导致偏移
            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                float speedMul = GetSpeedMultiplier();
                float g = LongArcDashGravity * speedMul;

                Vector2 start = NPC.Bottom;
                Vector2 end = new Vector2(_longArcDashAimSurfaceX, _longArcDashTargetSurfaceTopY);
                float dx = end.X - start.X;
                float dy = end.Y - start.Y;
                float distX = System.MathF.Abs(dx);

                float maxVx = LongArcDashMaxHorizSpeed * speedMul;
                int minTicksByHoriz = (int)System.MathF.Ceiling(distX / System.Math.Max(0.01f, maxVx));

                float desiredTicks = MathHelper.Lerp(LongArcDashMinFlightTicks, LongArcDashMaxFlightTicks, MathHelper.Clamp(distX / 1600f, 0f, 1f));
                int totalTicks = (int)System.MathF.Round(MathHelper.Clamp(desiredTicks, LongArcDashMinFlightTicks, LongArcDashMaxFlightTicks));
                if (totalTicks < minTicksByHoriz)
                    totalTicks = minTicksByHoriz;
                totalTicks = System.Math.Clamp(totalTicks, LongArcDashMinFlightTicks, LongArcDashMaxFlightTicks);

                float vx = dx / System.Math.Max(1f, totalTicks);
                float vy = (dy - 0.5f * g * totalTicks * totalTicks) / System.Math.Max(1f, totalTicks);

                // 这是“撞击/俯冲”而非“纯跳跃”：允许初速度略向下（但也限制上抛过猛）
                float minVy = -LongArcDashMaxUpSpeed * speedMul;
                float maxVy = LongArcDashMaxDownSpeed * speedMul;
                vy = MathHelper.Clamp(vy, minVy, maxVy);

                _longArcDashFlightTotalTicks = totalTicks;
                _longArcDashStartVelX = vx;
                _longArcDashStartVelY = vy;

                int dir = vx >= 0f ? 1 : -1;
                NPC.direction = dir;
                NPC.spriteDirection = dir;
            }

            CurrentState = AIState.LongArcDash;
            StateTimer = 0f;

            // 起手：倾斜 45° 用贴图底部冲出去
            NPC.noTileCollide = true;
            NPC.rotation = BurrowStrikeTiltRadians * NPC.spriteDirection;
            NPC.velocity = new Vector2(_longArcDashStartVelX, _longArcDashStartVelY);
            NPC.netUpdate = true;
        }

        private void SpawnLongArcChargeRingDust(Vector2 center, float strength01)
        {
            strength01 = MathHelper.Clamp(strength01, 0f, 1f);
            if (StateTimer % 2f != 0f)
                return;

            int count = 6 + (int)(10f * strength01);
            float radius = MathHelper.Lerp(18f, 44f, strength01);
            float phase = StateTimer * 0.22f;
            float tangential = MathHelper.Lerp(1.0f, 2.4f, strength01);

            for (int i = 0; i < count; i++)
            {
                float a = phase + MathHelper.TwoPi * i / System.Math.Max(1, count);
                Vector2 dir = new Vector2(System.MathF.Cos(a), System.MathF.Sin(a));
                Vector2 pos = center + dir * radius + Main.rand.NextVector2Circular(1.6f, 1.6f);
                Vector2 vel = new Vector2(-dir.Y, dir.X) * tangential + Main.rand.NextVector2Circular(0.35f, 0.35f);

                int d = Dust.NewDust(pos, 2, 2, DustID.Stone, vel.X, vel.Y, Alpha: 160, newColor: default, Scale: 1.05f + 0.45f * strength01);
                Main.dust[d].noGravity = true;
                Main.dust[d].fadeIn = 1.15f;

                if (Main.rand.NextBool(5))
                {
                    int s = Dust.NewDust(pos, 2, 2, DustID.Smoke, vel.X * 0.55f, vel.Y * 0.55f, Alpha: 210, newColor: default, Scale: 0.95f + 0.55f * strength01);
                    Main.dust[s].noGravity = true;
                }
            }
        }

        private void AI_LongArcDash(Player target)
        {
            EnsureNormalCombatPhysics();
            StateTimer++;

            float speedMul = GetSpeedMultiplier();
            float g = LongArcDashGravity * speedMul;

            // 伤害更高：克眼时期的“危险技能”手感
            NPC.damage = System.Math.Max(1, (int)System.MathF.Round(NPC.defDamage * LongArcDashDamageMul));

            int dashDir = _longArcDashStartVelX >= 0f ? 1 : -1;
            if (StateTimer == 1f)
            {
                // 飞行期间不再“面朝玩家”翻转：锁定冲刺方向，避免穿过玩家后突然转身
                NPC.direction = dashDir;
                NPC.spriteDirection = dashDir;
                NPC.rotation = BurrowStrikeTiltRadians * dashDir;
            }

            float surfaceTopY = _longArcDashTargetSurfaceTopY;
            float maxValidY = (Main.maxTilesY - 10) * 16f;
            if (surfaceTopY < 160f || surfaceTopY > maxValidY)
            {
                if (target != null && target.active &&
                    TryFindSurfaceTopY(target.Center.X, target.Bottom.Y, out _, out float topY, out _))
                {
                    surfaceTopY = topY;
                }
                else if (TryFindSurfaceTopY(NPC.Center.X, NPC.Bottom.Y, out _, out float topY2, out _))
                {
                    surfaceTopY = topY2;
                }

                surfaceTopY = MathHelper.Clamp(surfaceTopY, 160f, maxValidY);
                _longArcDashTargetSurfaceTopY = surfaceTopY;
            }
            else
            {
                surfaceTopY = MathHelper.Clamp(surfaceTopY, 160f, maxValidY);
                _longArcDashTargetSurfaceTopY = surfaceTopY;
            }

            surfaceTopY = _longArcDashTargetSurfaceTopY;
            // 全程穿墙：这是“超远弹射冲刺”的卖点；落地用“Y 达到地表”判定收招
            NPC.noTileCollide = true;

            NPC.velocity.Y = System.Math.Min(LongArcDashMaxFallSpeed * speedMul, NPC.velocity.Y + g);
            NPC.velocity.X *= 0.999f;

            int total = System.Math.Max(1, _longArcDashFlightTotalTicks);
            float rotT = MathHelper.Clamp(StateTimer / total, 0f, 1f);
            NPC.rotation = MathHelper.Lerp(BurrowStrikeTiltRadians * dashDir, 0f, rotT);
            bool landed =
                (NPC.velocity.Y >= 0f && NPC.Bottom.Y >= surfaceTopY - 2f);

            if (!landed)
            {
                if (StateTimer < total + 150)
                    return;

                landed = true;
            }

            NPC.noTileCollide = false;
            NPC.rotation = 0f;
            float desiredTopY = _longArcDashTargetSurfaceTopY - NPC.height;
            if (NPC.position.Y > desiredTopY || StateTimer >= total + 150)
                NPC.position.Y = desiredTopY;
            NPC.velocity = new Vector2(NPC.velocity.X * 0.25f, 0f);

            if (Main.netMode != NetmodeID.Server)
            {
                Vector2 impact = NPC.Bottom;
                SpawnDigDustAt(impact, strength01: 1.0f);
                ScreenShakeSystem.ShakeAt(impact, strength: 2.6f, radius: 1150f);
                SoundEngine.PlaySound(SoundID.Item70 with { Volume = 0.55f, Pitch = -0.18f }, impact);
            }

            AttackCooldown = ChargeCooldownTicks;
            ComboCounter = 0;
            CurrentState = AIState.Retreating;
            StateTimer = 0f;
            NPC.netUpdate = true;
        }

        private void StartRageTripleHop(Player target)
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
                return;

            _rageHopRemaining = GetRageHopCountForCurrentLife();
            _rageHopLastTargetX = float.NaN;

            StartRageHop(target);
        }

        private void StartRageHop(Player target)
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
                return;

            if (_rageHopRemaining <= 0)
                _rageHopRemaining = GetRageHopCountForCurrentLife();

            if (!TryPickRageHopTarget(target, out float surfaceWorldX, out float surfaceTopY, out float emergeTargetY))
            {
                // 选点失败就别硬跳：回到后撤，避免 AI 卡死
                AttackCooldown = 30;
                ComboCounter = 0;
                CurrentState = AIState.Retreating;
                StateTimer = 0f;
                NPC.netUpdate = true;
                return;
            }

            _rageHopTargetCenterX = surfaceWorldX;
            _rageHopTargetCenterY = emergeTargetY + NPC.height * 0.5f;
            _rageHopTargetSurfaceTopY = surfaceTopY;
            _rageHopLastTargetX = surfaceWorldX;

            float speedMul = GetSpeedMultiplier();
            float g = RageHopGravity * speedMul;

            Vector2 start = NPC.Center;
            Vector2 end = new Vector2(_rageHopTargetCenterX, _rageHopTargetCenterY);
            float dx = end.X - start.X;
            float dy = end.Y - start.Y;
            float distX = System.MathF.Abs(dx);

            float maxVx = RageHopMaxHorizSpeed * speedMul;
            int minTicksByHoriz = (int)System.MathF.Ceiling(distX / System.Math.Max(0.01f, maxVx));
            float desiredTicks = 28f + distX / 20f;
            int totalTicks = (int)System.MathF.Round(MathHelper.Clamp(desiredTicks, RageHopMinFlightTicks, RageHopMaxFlightTicks));
            if (totalTicks < minTicksByHoriz)
                totalTicks = minTicksByHoriz;
            totalTicks = System.Math.Clamp(totalTicks, RageHopMinFlightTicks, RageHopMaxFlightTicks);

            float vx = dx / System.Math.Max(1f, totalTicks);
            float vy = (dy - 0.5f * g * totalTicks * totalTicks) / System.Math.Max(1f, totalTicks);

            float minUp = -RageHopMinUpSpeed * speedMul;
            float maxUp = -RageHopMaxUpSpeed * speedMul;
            if (vy > minUp)
                vy = minUp;
            vy = System.Math.Max(vy, maxUp);

            _rageHopFlightTotalTicks = totalTicks;
            _rageHopStartVelX = vx;
            _rageHopStartVelY = vy;

            CurrentState = AIState.RageHopWindup;
            StateTimer = 0f;
            NPC.velocity *= 0.35f;
            NPC.netUpdate = true;
        }

        private bool TryPickRageHopTarget(Player target, out float surfaceWorldX, out float surfaceTopY, out float emergeTargetY)
        {
            surfaceWorldX = 0f;
            surfaceTopY = 0f;
            emergeTargetY = 0f;

            if (target == null || !target.active)
                return false;

            float predictedX = target.Center.X + target.velocity.X * Main.rand.NextFloat(3f, 8f);
            float baseY = target.Bottom.Y;
            float preciseChance = GetDualPeakPreciseChance();

            float maxDelta = RageHopTargetOffsetMaxTiles * 16f;
            float avoidSame = RageHopAvoidSameTargetXTiles * 16f;

            for (int attempt = 0; attempt < 30; attempt++)
            {
                bool precise = Main.rand.NextFloat() < preciseChance;
                float radius = precise ? DualPeakPreciseRadiusTiles : DualPeakForgivingRadiusTiles;
                float offTiles = Main.rand.NextFloat(-radius, radius);
                if (!precise)
                {
                    if (System.Math.Abs(offTiles) < DualPeakForgivingMinOffsetTiles)
                    {
                        float sign = offTiles == 0f ? (Main.rand.NextBool() ? 1f : -1f) : System.MathF.Sign(offTiles);
                        offTiles = sign * DualPeakForgivingMinOffsetTiles;
                    }
                }
                else if (Main.rand.NextBool(6))
                {
                    offTiles += Main.rand.NextFloat(-0.60f, 0.60f);
                }

                float x = predictedX + offTiles * 16f;
                x = MathHelper.Clamp(x, target.Center.X - maxDelta, target.Center.X + maxDelta);
                if (!precise)
                {
                    float minOffsetPx = DualPeakForgivingMinOffsetTiles * 16f;
                    float dxFromPlayer = x - target.Center.X;
                    if (System.Math.Abs(dxFromPlayer) < minOffsetPx)
                    {
                        x = target.Center.X + (dxFromPlayer >= 0f ? minOffsetPx : -minOffsetPx);
                        x = MathHelper.Clamp(x, target.Center.X - maxDelta, target.Center.X + maxDelta);
                    }
                }

                if (!float.IsNaN(_rageHopLastTargetX) && System.Math.Abs(x - _rageHopLastTargetX) < avoidSame)
                    x = _rageHopLastTargetX + (x >= _rageHopLastTargetX ? avoidSame : -avoidSame);

                if (!TryFindSurfaceTopY(x, baseY, out float sx, out float topY, out float emergeY))
                    continue;

                surfaceWorldX = sx;
                surfaceTopY = topY;
                emergeTargetY = emergeY;
                return true;
            }

            return false;
        }

        private void AI_RageHopWindup(Player target)
        {
            EnsureNormalCombatPhysics();
            StateTimer++;

            NPC.noTileCollide = false;
            NPC.rotation = MathHelper.Lerp(NPC.rotation, 0f, 0.14f);
            NPC.velocity *= 0.90f;

            if (StateTimer == 1f && Main.netMode != NetmodeID.Server)
            {
                Vector2 p = NPC.Bottom;
                SpawnDigDustAt(p, strength01: 0.55f);
                ScreenShakeSystem.ShakeAt(p, strength: 0.85f, radius: 650f);
                SoundEngine.PlaySound(SoundID.Dig with { Volume = 0.32f, Pitch = -0.25f }, p);
            }

            if (StateTimer < RageHopWindupTicks)
                return;

            CurrentState = AIState.RageHop;
            StateTimer = 0f;

            NPC.noTileCollide = true;
            NPC.velocity = new Vector2(_rageHopStartVelX, _rageHopStartVelY);
            NPC.netUpdate = true;
        }

        private void AI_RageHop(Player target)
        {
            EnsureNormalCombatPhysics();
            StateTimer++;

            float speedMul = GetSpeedMultiplier();
            float g = RageHopGravity * speedMul;

            float surfaceTopY = _rageHopTargetSurfaceTopY;
            bool closeToGround = NPC.Bottom.Y >= surfaceTopY - 80f;
            NPC.noTileCollide = !(closeToGround && NPC.velocity.Y > 0f);

            NPC.velocity.Y = System.Math.Min(RageHopMaxFallSpeed * speedMul, NPC.velocity.Y + g);
            NPC.velocity.X *= 0.996f;

            int total = System.Math.Max(1, _rageHopFlightTotalTicks);
            bool landed =
                (!NPC.noTileCollide && NPC.collideY) ||
                (NPC.velocity.Y >= 0f && NPC.Bottom.Y >= surfaceTopY - 2f);

            if (!landed)
            {
                if (StateTimer < total + 120)
                    return;

                landed = true;
            }

            NPC.noTileCollide = false;
            float desiredTopY = _rageHopTargetSurfaceTopY - NPC.height;
            if (NPC.position.Y > desiredTopY || StateTimer >= total + 120)
                NPC.position.Y = desiredTopY;
            NPC.velocity = new Vector2(NPC.velocity.X * 0.35f, 0f);

            Vector2 impact = NPC.Bottom;
            if (Main.netMode != NetmodeID.Server)
            {
                SpawnDigDustAt(impact, strength01: 1.0f);
                ScreenShakeSystem.ShakeAt(impact, strength: 1.8f, radius: 900f);
                SoundEngine.PlaySound(SoundID.Item70 with { Volume = 0.46f, Pitch = -0.14f }, impact);
            }

            // 落地弹幕：3~5 个“高但不远”的抛物线碎石
            if (Main.netMode != NetmodeID.MultiplayerClient)
                SpawnRageHopLandingDebris(impact);

            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                _rageHopRemaining = System.Math.Max(0, _rageHopRemaining - 1);
                if (_rageHopRemaining > 0)
                {
                    StartRageHop(target);
                    return;
                }
            }

            AttackCooldown = ChargeCooldownTicks;
            ComboCounter = 0;
            CurrentState = AIState.Retreating;
            StateTimer = 0f;
            NPC.netUpdate = true;
        }

        private void SpawnRageHopLandingDebris(Vector2 impactPos)
        {
            int count = Main.rand.Next(3, 6);
            int damage = System.Math.Max(1, (int)(NPC.defDamage * 0.60f));
            float kb = 1.2f;

            int p1 = ModContent.ProjectileType<StoneDebisBarrage1>();
            int p2 = ModContent.ProjectileType<StoneDebisBarrage2>();
            int p3 = ModContent.ProjectileType<StoneDebisBarrage3>();

            for (int i = 0; i < count; i++)
            {
                int type = Main.rand.Next(3) switch
                {
                    0 => p1,
                    1 => p2,
                    _ => p3
                };

                Vector2 pos = impactPos + new Vector2(Main.rand.NextFloat(-8f, 8f), Main.rand.NextFloat(-10f, -2f));
                Vector2 vel = new Vector2(Main.rand.NextFloat(-1.8f, 1.8f), Main.rand.NextFloat(-16.5f, -11.0f));
                Projectile.NewProjectile(NPC.GetSource_FromAI(), pos, vel, type, damage, kb, Main.myPlayer, 0.95f);
            }

            NPC.netUpdate = true;
        }

        private int RollSkyShatterCooldownTicks()
            => Main.rand.Next(SkyShatterCooldownMinTicks, SkyShatterCooldownMaxTicks + 1);

        private void StartSkyShatter(Player target)
        {
            CurrentState = AIState.SkyShatter;
            StateTimer = 0f;
            _skyShatterFired = false;

            if (Main.netMode != NetmodeID.MultiplayerClient)
                _skyShatterCooldown = RollSkyShatterCooldownTicks();

            NPC.velocity *= 0.35f;
            NPC.netUpdate = true;
        }

        private void AI_SkyShatter(Player target)
        {
            EnsureNormalCombatPhysics();
            StateTimer++;

            if (StateTimer == 1f)
                _skyShatterFired = false;

            NPC.noTileCollide = false;
            NPC.rotation = MathHelper.Lerp(NPC.rotation, 0f, 0.12f);
            NPC.velocity *= 0.94f;

            int globalFrame = SkyShatterFrameStart + (int)(StateTimer / SkyShatterAnimSpeed);
            if (!_skyShatterFired && globalFrame >= SkyShatterProjectileFireGlobalFrame)
            {
                _skyShatterFired = true;

                if (Main.netMode != NetmodeID.MultiplayerClient)
                    SpawnSkyShatterDebris();

                if (Main.netMode != NetmodeID.Server)
                {
                    SoundEngine.PlaySound(SoundID.Item69 with { Volume = 0.45f, Pitch = -0.25f }, NPC.Top);
                    for (int i = 0; i < 18; i++)
                    {
                        Vector2 p = NPC.Top + Main.rand.NextVector2Circular(20f, 12f);
                        Vector2 v = new Vector2(Main.rand.NextFloat(-2.6f, 2.6f), Main.rand.NextFloat(-5.0f, -1.2f));
                        int d = Dust.NewDust(p, 4, 4, DustID.Stone, v.X, v.Y, Alpha: 150, newColor: default, Scale: Main.rand.NextFloat(0.9f, 1.3f));
                        Main.dust[d].noGravity = true;
                    }
                }
            }

            int duration = SkyShatterFrameCount * SkyShatterAnimSpeed;
            if (StateTimer < duration)
                return;

            StartSkyShatterSlam(target);
        }

        private void SpawnSkyShatterDebris()
        {
            int count = Main.rand.Next(SkyShatterDebrisMinCount, SkyShatterDebrisMaxCount + 1);
            int damage = System.Math.Max(1, (int)(NPC.defDamage * 0.75f));
            float kb = 1.4f;

            int p1 = ModContent.ProjectileType<StoneDebisBarrage1>();
            int p2 = ModContent.ProjectileType<StoneDebisBarrage2>();
            int p3 = ModContent.ProjectileType<StoneDebisBarrage3>();

            Vector2 basePos = NPC.Top + new Vector2(0f, -8f);
            Player target = NPC.HasValidTarget ? Main.player[NPC.target] : null;
            bool hasTarget = target != null && target.active && !target.dead;
            float dirToPlayer = hasTarget ? (target.Center.X >= NPC.Center.X ? 1f : -1f) : 0f;

            // 需求回调：
            // - “玩家头顶直接降落”的那一批：掉落速度 -40%，数量 -40%，分散度 +30%
            int overheadCount = 0;
            if (hasTarget && count > 0)
            {
                overheadCount = (int)System.MathF.Round(count * 0.72f * 0.60f);
                overheadCount = System.Math.Clamp(overheadCount, 0, count);
                if (count >= 4)
                    overheadCount = System.Math.Max(1, overheadCount);
            }
            int otherCount = System.Math.Max(0, count - overheadCount);

            float overheadFallMul = SkyShatterDebrisFallSpeedMul * 0.60f;
            float overheadTightXTiles = 5.5f * 1.30f;
            float overheadLooseXTiles = 12.0f * 1.30f;

            for (int i = 0; i < overheadCount; i++)
            {
                int type = Main.rand.Next(3) switch
                {
                    0 => p1,
                    1 => p2,
                    _ => p3
                };

                // 需求：天降碎石更偏“从玩家头顶附近落下”，但其他地方也要来一点
                Vector2 pos;
                Vector2 vel;

                if (hasTarget)
                {
                    float baseX = target.Center.X + target.velocity.X * Main.rand.NextFloat(10f, 22f);

                    // 70% 的“头顶附近”更紧凑，30% 略微分散（仍在屏幕附近）
                    float offXTiles = Main.rand.NextFloat() < 0.70f
                        ? Main.rand.NextFloat(-overheadTightXTiles, overheadTightXTiles)
                        : Main.rand.NextFloat(-overheadLooseXTiles, overheadLooseXTiles);

                    float x = baseX + offXTiles * 16f;
                    x = MathHelper.Clamp(x, 16f, (Main.maxTilesX - 2) * 16f);

                    float y = target.Center.Y - Main.rand.NextFloat(520f, 980f);
                    y = MathHelper.Clamp(y, 16f, (Main.maxTilesY - 20) * 16f);

                    pos = new Vector2(x, y);

                    // 主要是下落，带一点横向漂移（看起来更像“落石雨”而不是抛射散弹）
                    vel = new Vector2(Main.rand.NextFloat(-0.75f, 0.75f), Main.rand.NextFloat(0.20f, 1.10f));
                }
                else
                {
                    pos = basePos;
                    vel = Vector2.Zero;
                }

                Projectile.NewProjectile(NPC.GetSource_FromAI(), pos, vel, type, damage, kb, Main.myPlayer, overheadFallMul);
            }

            for (int i = 0; i < otherCount; i++)
            {
                int type = Main.rand.Next(3) switch
                {
                    0 => p1,
                    1 => p2,
                    _ => p3
                };

                Vector2 pos = basePos + Main.rand.NextVector2Circular(14f, 10f);

                // 少量维持“从Boss头顶抛射”的味道，增加变化
                Vector2 vel = new Vector2(
                    Main.rand.NextFloat(-SkyShatterDebrisHorizSpeed, SkyShatterDebrisHorizSpeed),
                    -Main.rand.NextFloat(SkyShatterDebrisMinUpSpeed, SkyShatterDebrisMaxUpSpeed)
                );

                if (hasTarget)
                    vel.X += dirToPlayer * Main.rand.NextFloat(0.4f, 1.6f);

                Projectile.NewProjectile(NPC.GetSource_FromAI(), pos, vel, type, damage, kb, Main.myPlayer, SkyShatterDebrisFallSpeedMul);
            }

            NPC.netUpdate = true;
        }

        private void StartSkyShatterSlam(Player target)
        {
            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                if (!TryPickSkyShatterSlamTarget(target, out float surfaceWorldX, out float surfaceTopY))
                {
                    CurrentState = AIState.Retreating;
                    StateTimer = 0f;
                    AttackCooldown = ChargeCooldownTicks;
                    NPC.netUpdate = true;
                    return;
                }

                _skySlamTargetSurfaceTopY = surfaceTopY;

                float speedMul = GetSpeedMultiplier();
                float g = SkyShatterSlamGravity * speedMul;

                Vector2 start = NPC.Center;
                Vector2 targetCenter = new Vector2(surfaceWorldX, surfaceTopY - NPC.height * 0.5f);
                float dx = targetCenter.X - start.X;
                float dy = targetCenter.Y - start.Y;
                float distX = System.MathF.Abs(dx);

                float maxVx = SkyShatterSlamMaxHorizSpeed * speedMul;
                int minTicksByHoriz = (int)System.MathF.Ceiling(distX / System.Math.Max(0.01f, maxVx));

                float desiredTicks = MathHelper.Lerp(SkyShatterSlamMinFlightTicks, SkyShatterSlamMaxFlightTicks, MathHelper.Clamp(distX / 960f, 0f, 1f));
                int totalTicks = (int)System.MathF.Round(MathHelper.Clamp(desiredTicks, SkyShatterSlamMinFlightTicks, SkyShatterSlamMaxFlightTicks));
                if (totalTicks < minTicksByHoriz)
                    totalTicks = minTicksByHoriz;
                totalTicks = System.Math.Clamp(totalTicks, SkyShatterSlamMinFlightTicks, SkyShatterSlamMaxFlightTicks);

                float vx = dx / System.Math.Max(1f, totalTicks);
                float vy = (dy - 0.5f * g * totalTicks * totalTicks) / System.Math.Max(1f, totalTicks);

                float minUp = -SkyShatterSlamMinUpSpeed * speedMul;
                float maxUp = -SkyShatterSlamMaxUpSpeed * speedMul;
                if (vy > minUp)
                    vy = minUp;
                vy = System.Math.Max(vy, maxUp);

                _skySlamFlightTotalTicks = totalTicks;
                _skySlamStartVelX = vx;
                _skySlamStartVelY = vy;
            }

            CurrentState = AIState.SkyShatterSlamWindup;
            StateTimer = 0f;
            NPC.velocity *= 0.35f;
            NPC.netUpdate = true;
        }

        private bool TryPickSkyShatterSlamTarget(Player target, out float surfaceWorldX, out float surfaceTopY)
        {
            surfaceWorldX = 0f;
            surfaceTopY = 0f;
            if (target == null || !target.active)
                return false;

            // 大跳落点不追求“砸头顶必中”：玩家附近随机落脚点为主，容错更高
            float predictedX = target.Center.X + target.velocity.X * Main.rand.NextFloat(6f, 12f);
            float baseY = target.Bottom.Y;
            float maxDelta = (BurrowStrikeTargetOffsetMaxTiles + 10f) * 16f;
            float preciseChance = GetDualPeakPreciseChance();

            for (int attempt = 0; attempt < 20; attempt++)
            {
                bool precise = Main.rand.NextFloat() < preciseChance;
                float radius = precise ? DualPeakPreciseRadiusTiles : DualPeakForgivingRadiusTiles;
                float offTiles = Main.rand.NextFloat(-radius, radius);
                if (!precise)
                {
                    if (System.Math.Abs(offTiles) < DualPeakForgivingMinOffsetTiles)
                    {
                        float sign = offTiles == 0f ? (Main.rand.NextBool() ? 1f : -1f) : System.MathF.Sign(offTiles);
                        offTiles = sign * DualPeakForgivingMinOffsetTiles;
                    }
                }
                else if (Main.rand.NextBool(6))
                {
                    offTiles += Main.rand.NextFloat(-0.60f, 0.60f);
                }

                float x = predictedX + offTiles * 16f;
                x = MathHelper.Clamp(x, target.Center.X - maxDelta, target.Center.X + maxDelta);
                if (!precise)
                {
                    float minOffsetPx = DualPeakForgivingMinOffsetTiles * 16f;
                    float dx = x - target.Center.X;
                    if (System.Math.Abs(dx) < minOffsetPx)
                    {
                        x = target.Center.X + (dx >= 0f ? minOffsetPx : -minOffsetPx);
                        x = MathHelper.Clamp(x, target.Center.X - maxDelta, target.Center.X + maxDelta);
                    }
                }

                if (!TryFindSurfaceTopY(x, baseY, out float sx, out float topY, out _))
                    continue;

                surfaceWorldX = sx;
                surfaceTopY = topY;
                return true;
            }

            return false;
        }

        private float GetDualPeakPreciseChance()
        {
            if (IsLegendaryLikeDifficulty())
                return DualPeakPreciseChanceLegendary;
            if (Main.masterMode)
                return DualPeakPreciseChanceMaster;
            if (Main.expertMode)
                return DualPeakPreciseChanceExpert;
            return DualPeakPreciseChanceClassic;
        }

        private void AI_SkyShatterSlamWindup(Player target)
        {
            EnsureNormalCombatPhysics();
            StateTimer++;

            NPC.noTileCollide = false;
            NPC.rotation = MathHelper.Lerp(NPC.rotation, 0f, 0.14f);
            NPC.velocity *= 0.92f;

            if (StateTimer == 1f && Main.netMode != NetmodeID.Server)
            {
                Vector2 p = NPC.Bottom;
                SpawnDigDustAt(p, strength01: 0.75f);
                ScreenShakeSystem.ShakeAt(p, strength: 1.0f, radius: 780f);
                SoundEngine.PlaySound(SoundID.Dig with { Volume = 0.35f, Pitch = -0.20f }, p);
            }

            if (StateTimer < SkyShatterSlamWindupTicks)
                return;

            CurrentState = AIState.SkyShatterSlam;
            StateTimer = 0f;

            NPC.noTileCollide = true;
            NPC.velocity = new Vector2(_skySlamStartVelX, _skySlamStartVelY);
            NPC.netUpdate = true;
        }

        private void AI_SkyShatterSlam(Player target)
        {
            EnsureNormalCombatPhysics();
            StateTimer++;

            float speedMul = GetSpeedMultiplier();
            float g = SkyShatterSlamGravity * speedMul;

            float surfaceTopY = _skySlamTargetSurfaceTopY;
            float maxValidY = (Main.maxTilesY - 10) * 16f;
            if (surfaceTopY < 160f || surfaceTopY > maxValidY)
            {
                if (target != null && target.active &&
                    TryFindSurfaceTopY(target.Center.X, target.Bottom.Y, out _, out float topY, out _))
                {
                    surfaceTopY = topY;
                }
                else if (TryFindSurfaceTopY(NPC.Center.X, NPC.Bottom.Y, out _, out float topY2, out _))
                {
                    surfaceTopY = topY2;
                }

                surfaceTopY = MathHelper.Clamp(surfaceTopY, 160f, maxValidY);
                _skySlamTargetSurfaceTopY = surfaceTopY;
            }
            else
            {
                surfaceTopY = MathHelper.Clamp(surfaceTopY, 160f, maxValidY);
                _skySlamTargetSurfaceTopY = surfaceTopY;
            }

            surfaceTopY = _skySlamTargetSurfaceTopY;
            bool closeToGround = NPC.Bottom.Y >= surfaceTopY - 96f;
            NPC.noTileCollide = !(closeToGround && NPC.velocity.Y > 0f);
            NPC.velocity.Y = System.Math.Min(SkyShatterSlamMaxFallSpeed * speedMul, NPC.velocity.Y + g);
            NPC.velocity.X *= 0.996f;

            int total = System.Math.Max(1, _skySlamFlightTotalTicks);
            bool landed =
                (!NPC.noTileCollide && NPC.collideY) ||
                (NPC.velocity.Y >= 0f && NPC.Bottom.Y >= surfaceTopY - 2f);

            if (!landed)
            {
                if (StateTimer < total + 150)
                    return;

                landed = true;
            }

            NPC.noTileCollide = false;
            float desiredTopY = _skySlamTargetSurfaceTopY - NPC.height;
            if (NPC.position.Y > desiredTopY || StateTimer >= total + 150)
                NPC.position.Y = desiredTopY;
            NPC.velocity = new Vector2(NPC.velocity.X * 0.30f, 0f);

            if (Main.netMode != NetmodeID.Server)
            {
                Vector2 impact = NPC.Bottom;
                SpawnDigDustAt(impact, strength01: 1.0f);
                ScreenShakeSystem.ShakeAt(impact, strength: 4.4f, radius: 1100f);
                SoundEngine.PlaySound(SoundID.Item70 with { Volume = 0.55f, Pitch = -0.20f }, impact);

                for (int i = 0; i < 72; i++)
                {
                    Vector2 v = Vector2.UnitX.RotatedBy(MathHelper.TwoPi * i / 72f) * Main.rand.NextFloat(7.5f, 10.5f);
                    Dust.NewDustPerfect(impact, DustID.Stone, v, 160, default, Main.rand.NextFloat(1.2f, 1.8f)).noGravity = true;
                }
            }

            // 10% 暴走：10% 以下每次“大跳砸地”后都接三连小跳（技能期间不做其他攻击）
            if (Main.netMode != NetmodeID.MultiplayerClient && IsRageTripleHopEnabled())
            {
                StartRageTripleHop(target);
                return;
            }

            AttackCooldown = ChargeCooldownTicks;
            ComboCounter = 0;
            CurrentState = AIState.Retreating;
            StateTimer = 0f;
            NPC.netUpdate = true;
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
                // 如果在钻地/渐隐期间被击杀，alpha 可能是 255；这里强制还原，确保能看到“颤抖缓升”。
                // 同时保留一点点惯性，避免画面“突然定住”。
                NPC.velocity *= 0.15f;
                NPC.alpha = 0;
                NPC.rotation = 0f;

                // 0%：尾杀台词（强制打断并清空队列）
                if (Main.netMode != NetmodeID.Server && !Main.dedServ)
                {
                    const int deathBit = 1 << 6;
                    if ((_dialogueLineMask & deathBit) == 0)
                    {
                        _dialogueLineMask |= deathBit;
                        GolemScorpionIntroDialogueSystem.RequestLine(NPC, "愿光神....保........佑万物...........", interrupt: true);
                    }
                }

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

                _dyingInitialized = false;
                _dyingAnchorCenterX = 0f;
                _dyingAnchorCenterY = 0f;
                _dyingStartCenterX = 0f;
                _dyingStartCenterY = 0f;
                _dyingExplodeTargetCenterY = 0f;
                _dyingExploded = false;
                _dyingExplodeCenterX = 0f;
                _dyingExplodeCenterY = 0f;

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

            // 专家及以上：宝藏袋
            npcLoot.Add(ItemDropRule.ByCondition(new Conditions.IsExpert(), ModContent.ItemType<GolemScorpionTreasureBag>()));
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
