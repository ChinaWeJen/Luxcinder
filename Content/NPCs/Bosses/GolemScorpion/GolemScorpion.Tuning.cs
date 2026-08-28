using Microsoft.Xna.Framework;
using Luxcinder.Content.NPCs.Core.BossPhysics;
using Terraria.Audio;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.GolemScorpion
{
    // 本文件包含：GolemScorpion 的可调参数与常量定义。
    public partial class GolemScorpion : ModNPC
    {
        #region 常量定义

        // 召唤/出生氛围特效的渐入时长（tick）。
        // 该值会被 `GolemScorpionSummonEffectSystem` 读取，避免“跨文件魔法同步”。
        public const float SummonEffectFadeInTicks = 60f;

        // Boss music fade in/out (ticks)
        private const int BossMusicFadeInTicks = 90;
        private const int BossMusicFadeOutTicks = 120;

        // 动画帧配置
        private const int SpawnFrameCount = 15;     // 出生动画帧数
        private const int IdleFrameCount = 5;       // 待机动画帧数
        private const int AttackFrameCount = 5;     // 攻击动画帧数
        private const int SkyShatterFrameCount = 16; // 天降石碎动画帧数（贴图帧 25~40）
        private const int TotalFrameCount = SpawnFrameCount + IdleFrameCount + AttackFrameCount + SkyShatterFrameCount; // 总帧数

// -------- 属性（克苏鲁之眼时期，略强一档）--------
        // 参考原版克眼：经典 2800 血 / 12 防 / 接触 15~40。这里取其数值层级并“稍强”，
        // 兼顾石蝎更复杂的技能循环：血量 ≈ 克眼 +7%，防御对齐克眼，伤害取克眼接触的中上段。
        // 说明：这里设定的是“单人基准值”，联机会在 ApplyDifficultyAndPlayerScaling 里再做温和的血量缩放。
        private const int ClassicLifeMax = 3000;
        private const int ClassicDamage = 26;
        private const int ClassicDefense = 12;

        private const int ExpertLifeMax = 3900;
        private const int ExpertDamage = 34;
        private const int ExpertDefense = 13;

        private const int MasterLifeMax = 5100;
        private const int MasterDamage = 44;
        private const int MasterDefense = 15;

        // 传奇（通常是“受虐/天顶”等种子 + 大师）保留额外强度，但不改变前期 Boss 的数值层级。
        private const int LegendaryLifeMax = 5900;
        private const int LegendaryDamage = 52;
        private const int LegendaryDefense = 17;

// -------- 全局战斗倍率（集中管理，避免基础值之外继续叠乘隐性强度）--------
        // 石蝎体型硕大（76×136），纯碰撞几乎难以规避；将接触伤害压到面板的 90%，
        // 让威胁主要来自技能碎石（其伤害走 StoneDebrisDamageMul 与各技能系数，不受此项影响）。
        private const float ContactDamageMul = 0.90f;
        private const float StoneDebrisDamageMul = 1.00f;
        private const float JumpAndSkillAccuracyMul = 1.05f;
        private const float JumpAndSkillErrorMul = 1f / JumpAndSkillAccuracyMul; // 误差缩放（越小越准）
        private const float DefenseMul = 1.00f;
        private const int DefenseBonus = 0;

        // -------- 各技能的“基准伤害系数”（再乘 StoneDebrisDamageMul / ContactDamageMul）--------
        private const float SkyShatterDebrisDamageFactor = 0.15f;
        private const float DyingPreExplodeDebrisDamageFactor = 0.15f;
        private const float DyingDebrisRainDamageFactor = 0.20f;
        private const float RageHopLandingDebrisDamageFactor = 0.15f;
        private const float HeavySmashShardDamageFactor = 0.20f;

        // 跳跃落点：允许“跳过玩家/落在玩家身后”的比例（避免永远落在玩家身前）
        private const float JumpOvershootChance = 0.35f;
        private const float JumpOvershootMinTiles = 2.5f;
        private const float JumpOvershootMaxTiles = 7.5f;
        private const float JumpAscentHorizontalDrag = 0.992f;
        private const float JumpDiveMinimumHorizontalAim = 72f;
        private const float JumpDiveMinimumVerticalAim = 144f;
        private const int JumpAbortRecoveryTicks = 30;
        private const int JumpAbortPhaseWallTicks = 18;

        // -------- 回血后（post-heal）固定循环：重击 -> 1~2 小跳 -> 可选天降石碎 -> 歇息 4 秒 --------
        private const int PostHealHopChainMinCount = 1;
        private const int PostHealHopChainMaxCount = 2;
        private const int PostHealRestTicks = 4 * 60;
        private const float PostHealSkyShatterChance = 0.25f;

        // -------- 音效（受击）--------
        // 需求：更“石头感”，且与对话打字机(Tink) / Boss 已经频繁使用的 Dig 等音色不同。
        private static readonly SoundStyle StoneHitSound = new SoundStyle("Luxcinder/Assets/Sounds/Enemies/GoldenGuards/MetalImpact")
            with
            {
                Volume = 0.55f,
                Pitch = -0.48f,
                PitchVariance = 0.10f
            };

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

        // 移动参数（整体移速/飞行速度 -40%）
        private const float MaxSpeed = 2.4f;            // 最大速度（待机移动）
        private const float VerticalOscillation = 0.5f; // 垂直振荡幅度（仅用于“柔和飞行”）

        // 基础节奏：有规律地拉开 -> 靠近 -> 普通冲刺
        private const float IdleSpacingMinRange = 270f;
        private const float IdleSpacingMaxRange = 430f;
        private const float ChargeStartRange = 320f;
        private const float ChargeApproachRange = 280f;
        private const int ChargeCooldownTicks = 34;
        private const int AttackRecoveryMinTicks = 24;
        private const int AttackRecoveryMaxTicks = 42;
        private const float ChargeOvershootDistance = 96f; // 贯穿：越过玩家的距离（像“身位”）
        private const int ChargeMaxTicks = 140;
        private const int ChargeWindupTicks = 16;
        private const int ChargeAccelTicks = 18;
        private const int RetreatSteerInTicks = 18;

        // 技能结束后的短后撤与基础冲刺。
        private const int RetreatDurationTicks = 36;
        private const float RetreatSpeed = 1.92f;
        private const float ChargeSpeed = 3.0f; // 普通冲刺（慢速贯穿）

        // 通用运动求解器参数：保留 Terraria 的碰撞与网络插值，只统一加速度、刹车和转向惯性。
        private static readonly BossFlightProfile IdleMotion = new(
            maxSpeed: 3.6f,
            acceleration: 0.16f,
            braking: 0.22f,
            turningAcceleration: 0.28f,
            arrivalRadius: 120f,
            targetLeadTicks: 5f,
            lateralGrip: 0.08f);

        private static readonly BossFlightProfile RetreatMotion = new(
            maxSpeed: 3.8f,
            acceleration: 0.20f,
            braking: 0.28f,
            turningAcceleration: 0.34f,
            arrivalRadius: 72f,
            targetLeadTicks: 4f,
            lateralGrip: 0.10f);

        private static readonly BossFlightProfile ChargeMotion = new(
            maxSpeed: ChargeSpeed,
            acceleration: 0.24f,
            braking: 0.18f,
            turningAcceleration: 0.34f,
            arrivalRadius: 72f,
            targetLeadTicks: 2f,
            lateralGrip: 0.04f);

        private static readonly BossFlightProfile HighApproachMotion = new(
            maxSpeed: HighApproachBaseSpeed,
            acceleration: 0.82f,
            braking: 1.05f,
            turningAcceleration: 1.25f,
            arrivalRadius: 190f,
            targetLeadTicks: 5f,
            lateralGrip: 0.08f);

        private const float GeneralDamping = 0.985f;

        // 防卡墙：当 Boss 长时间“在动但动不了”，强制用一次钻地袭击脱困
        private const int UnstuckDetectTicks = 72; // 1.2s
        private const int UnstuckCooldownTicks = 180; // 3s，避免连续抽风
        private const float UnstuckVelocityThreshold = 1.10f;
        private const float UnstuckMoveThreshold = 0.75f;
        private const int UnstuckSolidCollisionTicks = 24; // 若卡进实体方块，允许更快触发

        // 反卡身位：意识到“前方是实心方块挡路”时，短时间强制穿墙，让玩家不能用地形无限卡 Boss
        private const int PhaseWallDurationTicks = 24;
        private const int PhaseWallCooldownTicks = 160;
        private const float PhaseWallMinSpeedToTrigger = 0.70f;
        private const float PhaseWallAheadCheckWidth = 14f;
        private const float PhaseWallAheadCheckHeightMul = 0.55f;

        // 反高空：持续占据 Boss 头顶会触发连续碎石；极端高度仍由快速贴近兜底。
        private const float OverheadPressureHeightPixels = 320f;
        private const float OverheadPressureMaxHorizontalPixels = 480f;
        private const int OverheadPressureTriggerTicks = 6 * 60;
        private const int OverheadPressureDecayPerTick = 3;
        private const int OverheadBarrageCooldownTicks = 10 * 60;
        private const int OverheadBarrageWindupTicks = 40;
        private const int OverheadBarrageShotIntervalTicks = 8;
        private const int OverheadBarrageVolleyCount = 9;
        private const int OverheadBarrageProjectilesPerVolley = 2;
        private const int OverheadBarrageRecoverTicks = 30;
        private const float OverheadBarrageProjectileSpeed = 13.0f;
        private const float OverheadBarrageSpreadRadians = 0.14f;
        private const float OverheadBarrageGravityMultiplier = 0.45f;
        private const float OverheadBarrageDamageFactor = 0.16f;

        private const float HighApproachTriggerAbovePixels = 720f;
        private const float HighApproachStopDistance = 190f;
        private const int HighApproachMaxTicks = 90;
        private const float HighApproachBaseSpeed = 18.0f;
        private const float HighApproachOffsetX = 160f;
        private const float HighApproachOffsetY = -60f;

        private const int HeavySmashBackHopDebrisCount = 5;
        private const float HeavySmashBackHopDebrisBaseHorizontalSpeed = 9.5f;
        private const float HeavySmashBackHopDebrisBaseUpSpeed = 10.5f;
        private const float HeavySmashBackHopDebrisRangeMultiplier = 1.40f;
        private const float HeavySmashBackHopDebrisHeightMultiplier = 1.30f;
        private const float HeavySmashBackHopDebrisSpreadRadians = 0.16f;

        // 脱战/追击：玩家跑出一屏时 Boss 直接钻地跟进；太远则消失（不掉落，只是撤退）
        private const float DedicatedServerOneScreenRadiusPixels = 1400f;
        private const float OffscreenRelocateTriggerScreens = 1.05f;
        private const int OffscreenRelocateCooldownTicks = 90; // 1.5s，避免连续钻地刷屏
        private const int OffscreenRelocateRetryCooldownTicks = 45;
        private const float TooFarDespawnScreens = 4.0f;
        private const int TooFarDespawnDelayTicks = 180; // 3s，避免短暂拉远就消失

        // 冲刺跳跃：钻地伏击的“空中简化版”，直接抛物线跳到玩家头顶附近并砸地
        private const int DashLeapCooldownMinTicks = 4 * 60;
        private const int DashLeapCooldownMaxTicks = 6 * 60;
        private const int DashLeapWindupTicks = 14;
        private const int DashLeapMaxFlightTicks = 52;
        // 先侧上减速，再锁定一次带误差的落点进行加速俯冲。
        private const float DashLeapGravity = 0.42f;
        private const float DashLeapMaxFallSpeed = 18.0f;
        private const float DashLeapMaxHorizSpeed = 9.0f;
        private const float DashLeapMinUpSpeed = 12.0f;
        private const float DashLeapMaxUpSpeed = 19.0f;
        private const float DashLeapDiveSpeed = 16.0f;
        private const float DashLeapDiveAcceleration = 0.82f;
        private const float DashLeapTriggerMinRange = 240f;
        private const float DashLeapTriggerMaxRange = 720f;
        private const float DashLeapTargetMaxOffsetTiles = 18f;
        private const int DashLeapTargetRetryCooldownTicks = 60;
        private const int DashLeapFlightTimeoutBufferTicks = 120;
        private const int DashLeapForcedFlightTicks = 120;
        private const float DashLeapForcedLaunchTimeDivisor = 22f;
        private const float DashLeapForcedMinHorizontalSpeed = 3.5f;
        private const float DashLeapForcedUpSpeedMultiplier = 0.82f;
        private const float DashLeapForcedScreenMarginPixels = 120f;

        // “双峰随机”落点：偶尔偏精准，其余为“身位范围”的容错落点
        private const float DualPeakPreciseChanceClassic = 0.18f;
        private const float DualPeakPreciseChanceExpert = 0.22f;
        private const float DualPeakPreciseChanceMaster = 0.28f;
        private const float DualPeakPreciseChanceLegendary = 0.33f;

        private const float DualPeakPreciseRadiusTiles = 1.25f;
        private const float DualPeakForgivingRadiusTiles = 4.0f;
        private const float DualPeakForgivingMinOffsetTiles = 1.5f;
        private const float LongArcDashTargetMaxOffsetTiles = 52f;
        private const int LongArcDashTargetRetryCooldownTicks = 60;
        private const int LongArcDashFlightTimeoutBufferTicks = 150;

        // 超远“浮空撞击”：50% 以下每 10 秒左右一次
        // 1) 蓄力期：轻轻慢慢浮空，身边一圈石粒子环绕
        // 2) 起手：倾斜 45° 用贴图底部冲出去撞击玩家
        // 3) 飞行：慢慢回正，直到撞到地面收招
        private const float LongArcDashTriggerLifeRatio = 0.60f;
        private const int LongArcDashCooldownMinTicks = 9 * 60;
        private const int LongArcDashCooldownMaxTicks = 11 * 60;
        private const int LongArcDashWindupTicks = 36;
        private const int LongArcDashMinFlightTicks = 46;
        private const int LongArcDashMaxFlightTicks = 70;
        private const float LongArcDashGravity = 0.34f;
        private const float LongArcDashMaxFallSpeed = 20.0f;
        private const float LongArcDashMaxHorizSpeed = 12.0f;
        private const float LongArcDashMaxDownSpeed = 7.0f;
        private const float LongArcDashMaxUpSpeed = 23.0f;
        private const float LongArcDashTriggerMinRange = 620f;
        private const float LongArcDashTriggerMaxRange = 2600f;
        private const float LongArcDashDamageMul = 1.20f;
        private const float LongArcDashOvershootMinTiles = 6.0f;
        private const float LongArcDashOvershootMaxTiles = 12.0f;
        private const float LongArcDashTargetPreciseRadiusTiles = 2.0f; // 精准也别太准
        private const float LongArcDashTargetForgivingRadiusTiles = 7.0f;
        private const float LongArcDashTargetForgivingMinOffsetTiles = 2.0f;
        private const float LongArcDashPreciseChance = 0.35f;

        // 新技能：天降石碎（在贴图 25~40 段播放；到全局第 30 帧抛射碎片；结束后大跳砸地）
        private const int SkyShatterCooldownMinTicks = 9 * 60;
        private const int SkyShatterCooldownMaxTicks = 14 * 60;
        private const float SkyShatterTriggerMinRange = 280f;
        private const float SkyShatterTriggerMaxRange = 1100f;
        private const int SkyShatterDebrisMinCount = 6;
        private const int SkyShatterDebrisMaxCount = 12;
        private const float SkyShatterDebrisHorizSpeed = 6.4f;
        private const float SkyShatterDebrisMinUpSpeed = 10.0f;
        private const float SkyShatterDebrisMaxUpSpeed = 18.0f;
        // 摔落速度：整体 +30%（通过弹幕重力/落速倍率实现）
        private const float SkyShatterDebrisFallSpeedMul = 0.78f;

        // 技能收尾：大跳砸地。比普通跳更重、更快，但落点仍保留随机误差。
        private const int SkyShatterSlamWindupTicks = 10;
        private const int SkyShatterSlamMaxFlightTicks = 120;
        private const float SkyShatterSlamGravity = 0.42f;
        private const float SkyShatterSlamMaxFallSpeed = 23.0f;
        private const float SkyShatterSlamMaxHorizSpeed = 12.0f;
        private const float SkyShatterSlamMinUpSpeed = 16.0f;
        private const float SkyShatterSlamMaxUpSpeed = 25.0f;
        private const float SkyShatterSlamDiveSpeed = 21.0f;
        private const float SkyShatterSlamDiveAcceleration = 0.95f;
        // 死亡尾杀（重做）：
        // 1) 缓升：从当前高度，缓慢上升到“自身上方半个屏幕”的高度（不飞出视野）
        // 2) 蓄力颤抖：从轻微到剧烈，持续较长时间
        // 3) 原地自爆：自爆效果 + 音效，然后触发慢速、少量碎石弹幕雨
        private const int DyingAscendTicks = 150;
        private const int DyingTrembleChargeTicks = 90;
        private const int DyingPostExplodeRainTicks = 240;
        private const int DyingDurationTicks = DyingAscendTicks + DyingTrembleChargeTicks + DyingPostExplodeRainTicks;
        private const int DyingEnterBlendTicks = 18; // 战斗 -> 尾杀接管的柔和过渡
        private const float DyingRiseHeightScreenHalfMul = 0.42f; // 飞升高度 再 -30%（上移半屏 * 0.42）

        // 尾杀只保留胜利演出的余压，不再用数百枚敌对碎石惩罚已经击败 Boss 的玩家。
        private const int DyingPreExplodeDebrisIntervalTicks = 30;
        private const int DyingPreExplodeDebrisMinPerBurst = 3;
        private const int DyingPreExplodeDebrisMaxPerBurst = 5;
        private const int DyingDebrisRainWavesMin = 8;
        private const int DyingDebrisRainWavesMax = 8;
        private const int DyingDebrisRainBaseTotalMin = 48;
        private const int DyingDebrisRainBaseTotalMax = 64;
        private const float DyingDebrisRainIntensityStart = 0.90f;
        private const float DyingDebrisRainIntensityEnd = 1.25f;
        private const float DyingDebrisRainTotalRampMul = 1.25f;
        private const int DyingDebrisRainMinPerWave = 6;
        private const int DyingDebrisRainMaxPerWave = 18;
        private const float DyingDebrisRainFallSpeedMul = 0.364f; // 越小越慢；这里已整体 +30%

        // 尾杀：自爆前的“多次小爆炸”（分布在 Boss 身上），让大自爆更有压迫感
        private const int DyingMicroExplosionLeadTicks = 108;
        private const int DyingMicroExplosionMin = 12;
        private const int DyingMicroExplosionMax = 18;
        private const float DyingMicroExplosionShardDamageFactor = 0.14f;

        // 技能触发血量门槛
        private const float BurrowStrikeTriggerLifeRatio = 0.90f;
        private const float SkyShatterTriggerLifeRatio = 0.40f;
        private const float HeavySmashTriggerLifeRatio = 0.20f;

        // 翻山铲击：斜插地面后，分三批将脚下碎石铲向玩家头顶。
        private const float MountainScoopTriggerLifeRatio = 0.60f;
        private const int MountainScoopCooldownMinTicks = 9 * 60;
        private const int MountainScoopCooldownMaxTicks = 13 * 60;
        private const int MountainScoopWindupTicks = 42;
        private const int MountainScoopWaveIntervalTicks = 12;
        private const int MountainScoopWaveCount = 3;
        private const int MountainScoopRecoverTicks = 34;
        private const float MountainScoopRetreatMinTiles = 8f;
        private const float MountainScoopRetreatMaxTiles = 10f;
        private const int MountainScoopTargetRetryCooldownTicks = 60;
        private const int MountainScoopRetreatTargetAttempts = 16;
        private const float MountainScoopRetreatTargetJitterTiles = 1.25f;
        private const float MountainScoopRetreatMinDistanceRatio = 0.75f;
        private const int MountainScoopRetreatMaxFlightTicks = 105;
        private const float MountainScoopRetreatGravity = 0.42f;
        private const float MountainScoopRetreatMaxFallSpeed = 18f;
        private const float MountainScoopRetreatHorizontalTimeDivisor = 34f;
        private const float MountainScoopRetreatMaxHorizontalSpeed = 10.5f;
        private const float MountainScoopRetreatMinHorizontalSpeed = 5.5f;
        private const float MountainScoopRetreatInitialUpSpeed = 12.5f;
        private const float MountainScoopRetreatDiveSpeed = 13f;
        private const float MountainScoopRetreatDiveAcceleration = 0.65f;
        private const float MountainScoopRetreatGroundMargin = 68f;
        private const int MountainScoopRetreatMinimumAscentTicks = 10;
        private const int MountainScoopAttackRecoveryTicks = 36;
        private const float MountainScoopTiltRadians = 0.52f;
        private const float MountainScoopTargetHeight = 90f;
        private const float MountainScoopDamageFactor = 0.20f;

        // 巨石冲击：石块聚合成圆形巨石，短暂蓄力后按预判方向发射。
        private const float GiantBoulderTriggerLifeRatio = 0.70f;
        private const int GiantBoulderCooldownMinTicks = 9 * 60;
        private const int GiantBoulderCooldownMaxTicks = 13 * 60;
        private const int GiantBoulderLaunchTick = 72;
        private const int GiantBoulderRecoveryTick = 104;
        private const int GiantBoulderRetryIntervalTicks = 12;
        private const int GiantBoulderMaxSpawnAttempts = 3;
        private const float GiantBoulderLaunchSpeed = 11.5f;
        private const float GiantBoulderTargetLeadTicks = 14f;
        private const float GiantBoulderDamageFactor = 0.78f;
        private const float GiantBoulderMinRange = 220f;
        private const float GiantBoulderMaxRange = 1200f;
        private const float HeavySmashMaxRange = 1200f;
        private const float MountainScoopMaxRange = 1200f;
        private const float HeavySmashTargetMaxOffsetTiles = 52f;
        private const float DyingTremblePixelsStart = 0.8f;  // 开始：轻微颤抖
        private const float DyingTremblePixelsEnd = 14.0f;   // 临近自爆：非常剧烈
        private const float DyingTremblePosMul = 1.00f;

        // 20% 以下新技能：【重击】—— 瞄准玩家位置上方蓄力，然后砸地爆散碎石
        private const int HeavySmashCooldownMinTicks = 7 * 60;
        private const int HeavySmashCooldownMaxTicks = 11 * 60;
        private const int HeavySmashTargetRetryCooldownTicks = 60;
        private const int HeavySmashJumpTicks = 48;
        private const float HeavySmashGravity = 0.34f;
        private const float HeavySmashMaxFallSpeed = 22.0f;
        private const float HeavySmashMaxHorizSpeed = 15.0f;
        private const float HeavySmashBaseUpSpeed = 26.0f;
        private const float HeavySmashMaxUpSpeed = 58.0f;
        private const int HeavySmashChargeTicks = 34;
        private const float HeavySmashHoverHeight = 520f;
        private const float HeavySmashMinimumScreenHoverOffset = 96f;
        private const float HeavySmashMinimumWorldHoverY = 160f;
        private const float HeavySmashWarnRingRadius = 220f;
        private const float HeavySmashWarnRingThickness = 40f;
        private const int HeavySmashWindupTicks = 14;
        private const float HeavySmashBackHopMinTiles = 6.0f;
        private const float HeavySmashBackHopMaxTiles = 10.0f;
        private const int HeavySmashBackHopMinTicks = 18;
        private const int HeavySmashBackHopMaxTicks = 28;
        private const float HeavySmashBackHopGravity = 0.42f;
        private const float HeavySmashBackHopMinUpSpeed = 9.0f;
        private const float HeavySmashBackHopMaxUpSpeed = 14.25f;
        private const float HeavySmashBackHopMaxFallSpeed = 18.0f;
        private const int HeavySmashBackHopLandingPauseTicks = 8;
        private const int HeavySmashLinkHopBufferTicks = 6;
        private const float HeavySmashBackHopDebrisDamageFactor = 0.15f;
        private const int HeavySmashFrenzyTargetFailureRestTicks = 30;
        private const int HeavySmashBackHopTimeoutBufferTicks = 120;
        private const int HeavySmashSlamMaxTicks = 120;
        private const float HeavySmashSlamGravity = 0.72f;
        private const float HeavySmashSlamMaxFallSpeed = 24.0f;
        private const int HeavySmashShardMinCount = 8;
        private const int HeavySmashShardMaxCount = 14;
        private const float HeavySmashShardMinHorizSpeed = 8.2f;
        private const float HeavySmashShardMaxHorizSpeed = 14.5f;
        private const float HeavySmashShardMinUpSpeed = 4.5f;
        private const float HeavySmashShardMaxUpSpeed = 10.5f;

        private const float HeavySmashDefenseMul = 1.10f;

        // ≤20%：环绕弹幕（贴身旋转，封近身走位）
        private const int OrbitShardMinCount = 2;
        private const int OrbitShardMaxCount = 4;
        private const int OrbitShardPostHealMinCount = 4;
        private const int OrbitShardPostHealMaxCount = 6;
        private const float OrbitShardDamageMul = 0.16f;
        private const float OrbitShardReleaseSpeed = 14.0f;

        // ≤3%：一次性“吼叫回血”事件（只触发一次）
        private const float RageHealTriggerLifeRatio = 0.03f;
        private const float RageHealRestoreLifeRatio = 0.10f;
        private const int RageHealTotalTicks = 120;
        private const int RageHealHealTick = 26;
        private const int RageHealRoarTick = 1;
        private const float RageHealRoarVolume = 0.825f; // 吼叫音量 +50%（原 0.55）

        // 回血演出：三圈“石尘冲击波”（从小圈扩散到几乎全屏，然后渐出）
        private const int RageHealShockwaveRingCount = 3;
        private const int RageHealShockwaveRingIntervalTicks = 7;
        private const float RageHealShockwaveStartRadius = 34f;
        private const float RageHealShockwaveRadiusStep = 12f;
        private const float RageHealShockwaveMaxRadiusScreenMul = 1.10f;
        private const int RageHealShockwaveDustCount = 96;
        private const float RageHealShockwaveSmokeChance = 0.28f;

        // ≤3% 触发回血后：只剩重击循环（重击弹幕更多）
        private const int HeavySmashPostHealShardMinCount = 10;
        private const int HeavySmashPostHealShardMaxCount = 16;

        // 暴走连跳机制：
        // - 40% 以下开始启用：每次“大跳砸地”后接连跳（技能期间不进行其它攻击）
        // - 10% 以下增强：从 2 连跳提升为 3 连跳
        private const float RageHopMechanicTriggerLifeRatio = 0.40f;
        private const float RageHopFrenzyTriggerLifeRatio = 0.10f;
        private const int RageHopBaseCount = 2;
        private const int RageHopFrenzyCount = 3;
        private const int RageHopInitialWindupTicks = 12;
        private const int RageHopChainWindupTicks = 20;
        private const int RageHopMaxFlightTicks = 46;
        private const int RageHopFlightTimeoutBufferTicks = 100;
        private const int RageHopTargetFailureCooldownTicks = 30;
        private const float RageHopGravity = DashLeapGravity;
        private const float RageHopMaxFallSpeed = DashLeapMaxFallSpeed;
        private const float RageHopMaxHorizSpeed = DashLeapMaxHorizSpeed * 1.10f;
        private const float RageHopMinUpSpeed = DashLeapMinUpSpeed * 1.05f;
        private const float RageHopMaxUpSpeed = DashLeapMaxUpSpeed * 1.05f;
        private const float RageHopDiveSpeed = 17.0f;
        private const float RageHopDiveAcceleration = 0.85f;
        private const float RageHopTargetOffsetMaxTiles = 12.0f;
        private const float RageHopAvoidSameTargetXTiles = 8.5f;

        // 二阶段：伏地突击（基础 8~15 秒一次；30% 以下每掉 5% 更频繁一点，但有下限避免过快）
        private const float Phase2LifeRatio = 0.50f;
        private const float BurrowStrikeRageStartLifeRatio = 0.30f;
        private const float BurrowStrikeRageStepLifeRatio = 0.05f;
        private const int BurrowStrikeCooldownMinTicks = 8 * 60;
        private const int BurrowStrikeCooldownMaxTicks = 15 * 60;
        private const int BurrowStrikeTargetRetryCooldownTicks = 60;
        private const int BurrowStrikeCooldownRageMinFloorTicks = 6 * 60;
        private const int BurrowStrikeCooldownRageMaxFloorTicks = 9 * 60;
        // 30% 以下：伏地突击适度加快，并设置明确冷却下限。
        private const float BurrowStrikeLowLifeCooldownDivisor = 1.25f;
        private const int BurrowStrikeCooldownLowLifeMinFloorTicks = 5 * 60;
        private const int BurrowStrikeCooldownLowLifeMaxFloorTicks = 7 * 60;
        // 40% 以下：移速与攻击运动速度 +10%
        private const float LowLifeBoostLifeRatio = 0.40f;
        private const float LowLifeSpeedMultiplier = 1.10f;
        // 30% 以下才启用额外频率，避免 40% 起就过强。
        private const float BurrowStrikeLowLifeExtraFrequencyLifeRatio = 0.30f;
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
        private const float SkyShatterSlamTargetMaxOffsetTiles = 22f;
        private const int SkyShatterSlamFlightTimeoutBufferTicks = 120;
        private const float HeavySmashTiltRadians = MathHelper.PiOver4;
        private const float LongArcDashTiltRadians = MathHelper.PiOver4;
        private const float DashLeapTiltRadians = MathHelper.PiOver4;
        #endregion
    }
}
