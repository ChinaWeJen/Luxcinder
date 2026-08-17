#nullable enable
using System;
using System.IO;
using System.Text.Json;
using Luxcinder.Common;
using Luxcinder.Content.Items.Mission;
using Luxcinder.Content.Projectiles.Bosses.FleshSacrificedFang;
using Luxcinder.Core.BehaviorTree;
using Luxcinder.Functions.Defs;
using Luxcinder.Functions.Flow.Boss;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

// 本文件是 Boss NPC “FleshSacrificedFang”的主体实现（partial 的其中一部分）。
// 主要包含：
// - AI 状态机（追击/挥砍/恢复等）与“是否由脚本驱动”的切换逻辑
// - 运动学：水平追击、离地高度跟随、跳跃/扑击/落地恢复
// - 多足系统：落脚点规划、步态推进、二段 IK（髋-膝-足）解算与绘制辅助
// 约定：Terraria 中 1 tile = 16 px；本文件大多数速度单位为 px/tick。

namespace Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang
{
    [AutoloadBossHead]
    public partial class FleshSacrificedFang : ModNPC, IBossScriptHost
    {
        internal static bool TemporarilyDisabled => !BossContentAvailability.FleshSacrificedFang;

        public override bool IsLoadingEnabled(Mod mod) => !TemporarilyDisabled;

        // Debug：显示/切换盾击扫掠扇形（仅影响绘制与调试，不影响实际判定）。
        private static bool DebugShieldSweepEnabled;

        // Debug：防止“按键检测”在同一帧/同一 tick 内被多次处理（例如 PreDraw 与 AI 都触发）。
        private static ulong _debugHotkeyProcessedUpdate;

        #region 常量

        // 只放大“身体贴图/碰撞”（等价于外部把身体素材放大后替换进来）。
        // 注意：腿长/步态/离地/攻击半径等世界尺寸保持不变，用于验证“身体与腿”的比例。
        private const float BodyScale = 1.5f;

        // 身体本体（用于碰撞/腿部髋点参考）
        private const int BodyWidthTiles = 6;
        private const int BodyHeightTiles = 8;
        private const float BodyWidthPx = BodyWidthTiles * 16f;  
        private const float BodyHeightPx = BodyHeightTiles * 16f;

        // 离地高度：地面->身体底边（世界尺寸，不随 BodyScale 缩放）
        private const int ClearanceTiles = 10;
        private const float ClearancePx = ClearanceTiles * 16f;

        // 水平追击
        // 速度单位：px/tick。用户口径用 mph，这里按“1 tile≈1 英尺（16px）”换算：
        // 1 mph = 1.4666667 ft/s = 16px*1.4666667/60 px/tick ≈ 0.3911 px/tick
        private const float MphToPxPerTick = (16f * 1.4666667f) / 60f;
        private const float MoveMaxSpeed = 20f * MphToPxPerTick;
        private const float MoveAcceleration = 0.10f;
        private const float MoveDeceleration = 1.0f;
        private const float MoveMaxSpeedFar = 50f * MphToPxPerTick;
        private const float MoveDistanceToSpeedFactor = 0.0075f; // px -> speed
        private const float MoveAccelerationFarBonus = 0.15f;
        private const float MoveDecelerationFarBonus = 2.0f;

        // 身体高度跟随（弹簧）
        private const float HeightFollowStrength = 0.20f;
        private const float HeightMaxSpeed = 12f;

        // 腿
        private const int LegsPerSide = 3;
        private const int SideCount = 2; // 0=左，1=右
        private const int LegCount = LegsPerSide * SideCount;
        
        // 腿长
        private const float LegUpperLength = 158f;
        private const float LegLowerLength = 142f;
        private const float LegReachMargin = 18f;

        // 膝盖最大张角：150°，避免拉直
        private const float MaxKneeAngleDegrees = 150f;

        // 步态
        private const float StepTriggerDistanceBase = 48f;
        private const float StepEmergencyDistanceBase = 110f;
        private const float StepSpeed = 0.075f;
        private const float StepLift = 22f;
        private const float StepLead = 18f;
        private const float StepPredictFrames = 14f;

        // 战斗
        // 普攻命中/进入攻击判定基于“手臂两段 + 骨盾”总伸展长度（世界尺寸，不随 BodyScale 缩放）。
        private float ArmReachPx => ArmUpperLengthPx + ArmLowerLengthPx + GetShieldHitReachPx();
        private const int ChaseJumpTicks = 60 * 3; // 追击满 3 秒触发跳跃       
        private const int SlashWindupTicks = 90;
        private const int SlashActiveTicks = 26;
        private const int SlashRecoverTicks = 10;
        private const int SlashPauseTicks = 120;
        private const int AttackEnterDelayTicks = 10;
        private const int AttackExitDelayTicks = 24;
        private const float AttackMoveMaxSpeed = 2.6f;

        // 跳跃（抛体单位：px/tick）
        private const float HopGravity = 0.60f;
        private const float HopMaxVy = 34f;
        private const float HopMaxVx = 30f; // 仅用于安全限幅
        private const float HopAirSteerAccel = 2.10f;
        private const float PounceBaseHeightPx = 150f; // 空旷：低平扑击
        private const float PounceMaxHeightPx = 220f;
        private const float PounceMaxVx = 20f;
        private const float HighHopBaseHeightPx = 380f; // 有遮挡/高低差：高跳
        private const float HighHopMaxHeightPx = 720f;
        private const float HighHopMaxVx = 17f;

        // 追击喷射（去心邻域，以 Boss 为中心）
        private const float ShootFanDegrees = 90f;
        private const float ShootNotchDegrees = 30f;
        private const float ShootMinRadiusPx = 256f;
        private const float ShootMaxRadiusPx = 1920f;

        // 喷射弹道解算模式：
        // - true：只约束“落点区间”（去心邻域），用飞行时间反推初速度（更稳定，避免无解兜底导致落点漂移）
        // - false：约束“发射角扇形”，再反推速度（更接近“上方扇形喷射”的设想）
        private static bool SpraySolveByLandingRange = false;

        // SpraySolveByLandingRange 下使用：飞行时间窗口（tick）
        private const float SprayFlightTimeMinTicks = 26f;
        private const float SprayFlightTimeMaxTicks = 62f;
        private const int SprayShotsPerBurst = 12;
        private const int SprayBurstCooldownTicks = 4;
        private const float SprayGroundCastUpOffsetPx = 32f;
        private const float SprayGroundCastExtraDistPx = 520f;
        private const float SpraySpawnYOffsetBodyFactor = 0.45f;
        private const float SprayMinDxPx = 10f;
        private const float SprayAngleMinDegrees = 10f;
        private const float SprayAngleMaxDegrees = 80f;
        private const float SprayDefaultSpeed = 14f;
        private const float SprayMinSpeed = 9f;
        private const float SprayMaxSpeed = 22f;
        private const int SprayDamageDivisor = 3;
        private const float SprayKnockback = 2f;

        // 普通攻击表现（体态）
        private const float SlashWindupSwayRadians = 0.22f;
        private const float SlashBodyRotationApproach = 0.18f;

        // 腿部连接点/景深（仅影响髋点位置与绘制）
        private const float HipXBodyFactor = 0.48f; // 往里收一点（原先 0.52）
        private const float HipYBodyFactor = 0.30f;

        #endregion

        #region 状态

        // 本文件使用 tModLoader 的 NPC.ai[] 作为“轻量状态机存储”：
        // ai[0] = 当前 AIState
        // ai[1] = 状态计时器（StateTimer，单位 tick）
        // ai[2] = 当前使用的攻击手（AttackHand：0 左 / 1 右）
        // ai[3] = 追击计时器（ChaseTimer，用于触发跳跃等）
        private enum AIState
        {
            Chasing = 0,
            SlashWindup = 1,
            Slashing = 2,
            SlashRecover = 3,
            SlashPause = 4
        }

        private AIState CurrentState
        {
            get => (AIState)NPC.ai[0];
            set => NPC.ai[0] = (float)value;
        }

        // 当前状态已经持续的 tick 数。
        // 注意：StateTimer 的推进发生在 AI() 中（在 switch 之前统一 +1），因此每个状态方法可假定它单调递增。
        private int StateTimer
        {
            get => (int)NPC.ai[1];
            set => NPC.ai[1] = value;
        }

        // 0=左手，1=右手
        private int AttackHand
        {
            get => (int)NPC.ai[2];
            set => NPC.ai[2] = value;
        }

        // 追击计时（tick）
        private int ChaseTimer
        {
            get => (int)NPC.ai[3];
            set => NPC.ai[3] = value;
        }

        #endregion

        // ==== 腿/步态（运行时状态） ====
        // 首次进入世界时需要“吸附到地面”来确定初始落脚点；初始化完成前不参与步进判定。
        private bool _legsInitialized;
        // 步态时间（用于计算 tripod 相位、触发步进窗口等）。
        private float _legTime;
        // 记录上一次非 0 的水平移动方向：当 desiredX≈0 时仍需要一个“朝向”用于落脚点与髋点偏移。
        private float _cachedMoveDir = 1f;
        // 记录腿部系统上一次看到的身体中心，用于判断“无速度但被脚本/同步平移”的情况。
        private bool _legPrevCenterInitialized;
        private Vector2 _legPrevCenter;

        // ==== 支撑地面/离地高度（平滑） ====
        // “支撑地面”是由所有非抬腿的足端采样到的地面高度综合得到的一个 y 值；用于身体整体上下跟随。
        private bool _supportInitialized;
        private float _smoothedSupportGroundY;
        // “离地高度”是地面到身体底边的目标距离（世界尺寸）；用二阶系统平滑可避免上下抖动。
        private bool _clearanceInitialized;
        private float _smoothedClearancePx;

        // ==== 跳跃/落地/远程喷射 ====
        // _hopTimer>0 表示处于跳跃运动学控制中；期间腿部进入“收腿/摆动”逻辑，并且停止地面追击加速度。
        private int _hopTimer;
        // 跳跃冷却（防止连续触发）。
        private int _hopCooldown;
        // 落地后短暂“站稳”时间，用于避免刚落地又立即起跳/挥砍。
        private int _landRecoverTimer;
        // 跳跃时希望达到的水平速度（由预测落点计算）。
        private float _hopDesiredVx;
        // 喷射（Ichor）冷却。
        private int _shootCooldown;

        // ==== 近战挥砍与状态机辅助变量 ====
        // 记录本次挥砍是否已经对玩家造成过伤害：用于只结算一次命中。
        private bool _hitThisSwing;
        // “理论上可命中”的连帧计数：用于进入攻击的滞回（避免边缘抖动频繁切换）。
        private int _canHitStreak;
        // “理论上不可命中”的连帧计数：用于退出攻击的滞回。
        private int _cantHitStreak;
        // 在攻击/恢复中发现距离不够时先标记，等 Recover/Pause 结束后再回追击，避免手臂姿态瞬变。
        private bool _pendingChase;

        // ==== 步态参数（会随速度/支撑度动态调整） ====
        // 归一化速度（0..1）：反映当前追击有多“急”，用于缩放步速/步幅/抬腿高度。
        private float _gaitSpeed01;
        // 步态相位推进速度（影响 tripod 交替频率）。
        private float _gaitPhaseSpeed;
        // 每条腿抬起到落下的插值速度（基础值会被局部缩放）。
        private float _stepSpeed;
        // 抬腿高度（越大越“跨步”）。
        private float _stepLift;
        // 迈步时的前探量（落脚点沿移动方向前移）。
        private float _stepLead;
        // 预测未来若干帧的位置，用于落脚点更“踩前面”而不是踩脚下。
        private float _stepPredictFrames;

        // ==== 二阶动力学平滑（减少抖动/提升体态观感） ====
        // 对 desiredX 做二阶系统滤波：让加减速更像“有重量”的生物，而不是纯线性 Approach。
        private bool _vxDynamicsInitialized;
        private bool _visualCenterInitialized;
        private Vector2 _visualCenterWorld;

        // 二阶系统参数说明：frequency 越大反应越快；dampingRatio 越大越不振荡；responseScale 调整跟随力度。
        private readonly SecondOrderDynamics _vxDynamics = new SecondOrderDynamics(frequency: 4.2f, dampingRatio: 0.85f, responseScale: 1.0f);
        // 足端采样得到的“支撑地面”高度有离散跳变（跨台阶/踩空），用二阶系统做平滑。
        private readonly SecondOrderDynamics _supportGroundDynamics = new SecondOrderDynamics(frequency: 2.6f, dampingRatio: 1.20f, responseScale: 0.90f);
        // 离地高度也做平滑：避免身体上下“打摆子”。
        private readonly SecondOrderDynamics _clearanceDynamics = new SecondOrderDynamics(frequency: 2.3f, dampingRatio: 1.15f, responseScale: 0.85f);
        // “视觉中心”用于绘制/髋点：让身体中心带一点“惯性”，减少高速追击时的生硬。
        private readonly SecondOrderDynamics _visualCenterDynamics = new SecondOrderDynamics(frequency: 6.0f, dampingRatio: 0.90f, responseScale: 1.0f);

        // ==== 每条腿一份的数据（下标：Index(side, leg)） ====
        // 足端世界坐标（落脚点）。
        private readonly Vector2[] _footWorld = new Vector2[LegCount];
        // 本次步进的起点/终点（用于插值）。
        private readonly Vector2[] _stepFromWorld = new Vector2[LegCount];      
        private readonly Vector2[] _stepToWorld = new Vector2[LegCount];        
        // 0..1：当前步进进度。
        private readonly Vector2[] _desiredFootWorld = new Vector2[LegCount];
        private readonly float[] _stepProgress = new float[LegCount];
        // 是否正在抬腿/摆腿中。
        private readonly bool[] _stepping = new bool[LegCount];
        // 用于计算支撑地面高度的缓存（每条腿贡献一个 y）。
        private readonly float[] _supportYBuffer = new float[LegCount];
        // 步进冷却：限制同一条腿连续抬起，避免“抽搐”。
        private readonly int[] _stepCooldown = new int[LegCount];
        // 步进序号（调试/去抖）：每次启动步进 +1。
        private readonly int[] _stepId = new int[LegCount];

        private int _walkWaveGroup;
        private int _walkWaveMoveDirSign = 1;

        /// <summary>
        /// 静态配置：帧数、侦测距离、强制绘制、Boss 音乐等。
        /// </summary>
        public override void SetStaticDefaults()
        {
            Main.npcFrameCount[Type] = 7;
            NPCID.Sets.DangerDetectRange[Type] = 1600;
            NPCID.Sets.MustAlwaysDraw[Type] = true;

            // 设置 Boss 战斗背景音乐
            Music = MusicLoader.GetMusicSlot(Mod, "Assets/Music/Boss/XZJY/FleshAndBloodLament");
        }

        /// <summary>
        /// 简单循环播放贴图帧（不依赖 AI 状态）。
        /// </summary>
        public override void FindFrame(int frameHeight)
        {
            const int frameTicks = 8;
            NPC.frameCounter++;
            if (NPC.frameCounter < frameTicks)
                return;

            NPC.frameCounter = 0;
            NPC.frame.Y += frameHeight;
            if (NPC.frame.Y >= frameHeight * Main.npcFrameCount[Type])
                NPC.frame.Y = 0;
        }

        /// <summary>
        /// 动态配置：尺寸、属性、行为开关，并重置本文件内的运行时状态。
        /// 注意：大量技能/脚本相关字段在其他 partial 中声明，这里统一做“清零”。
        /// </summary>
        public override void SetDefaults()
        {
            NPC.scale = 1f;
            NPC.width = (int)MathF.Round(BodyWidthPx * BodyScale);
            NPC.height = (int)MathF.Round(BodyHeightPx * BodyScale);
            NPC.damage = 24;
            NPC.defense = Main.masterMode ? 30 : Main.expertMode ? 25 : 20;
            NPC.lifeMax = Main.masterMode ? (20000/3) : Main.expertMode ? (17500/2) : 15000;
            NPC.HitSound = SoundID.NPCHit1;
            NPC.DeathSound = SoundID.NPCDeath14;
            NPC.value = Item.buyPrice(gold: 1);
            NPC.knockBackResist = 0f;
            NPC.aiStyle = -1;

            NPC.noGravity = true;
            NPC.noTileCollide = true;
            NPC.boss = true;

            // 本文件内的运动学/步态运行时状态（每次生成/重载都需要回到初始值）。
            _legsInitialized = false;
            _legTime = 0f;
            _legPrevCenterInitialized = false;
            _legPrevCenter = Vector2.Zero;
            _walkWaveGroup = 0;
            _walkWaveMoveDirSign = 1;
            _supportInitialized = false;
            _clearanceInitialized = false;
            _hopTimer = 0;
            _hopCooldown = 0;
            _landRecoverTimer = 0;
            _hopDesiredVx = 0f;
            _shootCooldown = 0;
            _canHitStreak = 0;
            _cantHitStreak = 0;
            _pendingChase = false;

            // BossScript（脚本驱动）运行时：在单机/服务器端创建并 tick，客户端仅接收网络状态。
            _bossScriptInitialized = false;
            _bossScript = null;
            _bossScriptNetDriven = false;
            _bossScriptPhaseId = "p1";
            _bossScriptChaseSpeedFactor = 1f;
            _bossScriptStopMoving = false;
            _bossScriptSprayRemaining = 0;
            _bossScriptSprayCooldown = 0;
            _bossScriptSprayIntervalTicks = 4;
            _bossScriptBusySkill = null;
            _bossScriptSprayShotsPerBurst = 1;
            _scriptInAttackRange = true;
            _scriptCanHitStreak = 0;
            _scriptCantHitStreak = 0;
            _scriptOutOfAttackRangeTicks = 0;
            _bossDefRefreshCooldown = 0;
            _bossDef = null;

            // “易伤”/血条显示/接触伤害等通用战斗状态。
            _vulnerableTicks = 0;
            _vulnerableDamageMultiplier = 1f;
            _hideHealthBar = false;
            _contactDamageEnabled = true;

            // 二阶段与二阶段过渡动画（如果存在）。
            _isPhase2 = false;
            _phase2TransitionActive = false;
            _phase2TransitionTimer = 0;
            _phase2TransitionDuration = 0;
            _phase2TransitionInvulnTicks = 0;

            // 技能：伏击（Ambush）。
            _ambushActive = false;
            _ambushState = AmbushState.None;
            _ambushTimer = 0;
            _ambushChargesRemaining = 0;

            // 技能：缆绳/牵引射击（Tether）。
            _tetherCooldownTicks = 0;
            _tetherBusyTicks = 0;

            // 技能：破碎（Shatter）。
            _shatterCooldownTicks = 0;
            _shatterActive = false;
            _shatterState = ShatterState.None;
            _shatterTimer = 0;

            // 技能：摆荡/船锚（Ship）。
            _shipCooldownTicks = 0;
            _shipActive = false;
            _shipTimer = 0;
            _shipSwingsDone = 0;
            _shipBusyTicks = 0;

            // 技能：盛宴（Feast）。
            _feastCooldownTicks = 0;
            _feastBusyTicks = 0;
            _feastActive = false;
            _feastState = FeastState.None;
            _feastTimer = 0;

            // 技能：重型双斩（HeavyDualSlash）与“覆盖本次普通挥砍参数”的临时覆写。
            _heavySlashCooldownTicks = 0;
            _heavySlashBusyTicks = 0;
            _heavySlashActive = false;
            _heavySlashState = HeavySlashState.None;
            _heavySlashTimer = 0;
            _slashOverridesArmed = false;
            _slashWindupTicksCurrent = SlashWindupTicks;
            _slashDamageMultiplierCurrent = 1f;

            // 技能：被动泡泡（PassiveBubbles）。
            _bubblesCooldownTicks = 0;
            _bubblesAliveLastTick = 0;
            ClearBubbleCache();

            _gaitSpeed01 = 0f;
            _gaitPhaseSpeed = 1f;
            _stepSpeed = StepSpeed;
            _stepLift = StepLift;
            _stepLead = StepLead;
            _stepPredictFrames = StepPredictFrames;

            _vxDynamicsInitialized = false;
            _visualCenterInitialized = false;
            _visualCenterWorld = Vector2.Zero;

            CurrentState = AIState.Chasing;
            StateTimer = 0;
            AttackHand = 1;
            ChaseTimer = 0;
        }

        // ==== 尺寸换算（绘制/碰撞与“世界尺寸”之间的桥接） ====
        // 站立轮廓宽高比（包含腿）：3:4（用于落脚外张模板/髋点偏移）。
        private float ClearancePxScaled => ClearancePx;
        // 注意：BodyScale 仅用于身体贴图/碰撞的放大；腿长等世界尺寸保持不变（用于保持动作手感）。
        private float BodyWidthPxScaled => BodyWidthPx * BodyScale;
        private float BodyHeightPxScaled => BodyHeightPx * BodyScale;
        private float StandingHeightPxScaled => BodyHeightPxScaled + ClearancePxScaled;
        private float StandingHalfWidthPxScaled => (StandingHeightPxScaled * 3f / 4f) * 0.5f;

        // IK 使用的两段骨骼长度（这里不随 BodyScale 缩放，确保“腿长”是固定的世界尺寸）。
        private float LegUpperLengthScaled => LegUpperLength;
        private float LegLowerLengthScaled => LegLowerLength;

        // 步态参数的当前值（可能被 UpdateGaitParameters 或技能临时覆写）。
        private float StepLeadScaled => _stepLead;
        private float StepLiftScaled => _stepLift;

        // 下面这一整段是“圆形受击判定”的试验代码：
        // - 原意：用圆形替代矩形 hitbox，让巨大身体的受击更符合视觉。
        // - 现状：暂时禁用（#if false），保留以便后续继续调参或回滚对比。
#if false
        private void GetHitCircle(out Vector2 center, out float radius)
        {
            float length = MathF.Max(BodyWidthPxScaled, BodyHeightPxScaled);
            float diameter = length * 0.75f;
            center = NPC.Center;
            radius = diameter * 0.5f;
        }

        private bool IntersectsHitCircle(Rectangle other)
        {
            GetHitCircle(out Vector2 c, out float r);

            float closestX = MathHelper.Clamp(c.X, other.Left, other.Right);
            float closestY = MathHelper.Clamp(c.Y, other.Top, other.Bottom);
            float dx = c.X - closestX;
            float dy = c.Y - closestY;
            return (dx * dx + dy * dy) <= (r * r);
        }

        public override bool? CanBeHitByProjectile(Projectile projectile)
        {
            return IntersectsHitCircle(projectile.Hitbox) ? null : false;
        }

        private static readonly string[] PlayerMeleeRectMemberNames =
        {
            "itemRectangle",
            "ItemRectangle",
            "itemRect",
            "ItemRect",
            "itemHitbox",
            "ItemHitbox"
        };

        private static bool TryGetPlayerMeleeHitbox(Player player, out Rectangle hitbox)
        {
            Type t = typeof(Player);
            foreach (string name in PlayerMeleeRectMemberNames)
            {
                FieldInfo f = t.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (f != null && f.FieldType == typeof(Rectangle))
                {
                    object v = f.GetValue(player);
                    if (v is Rectangle r)
                    {
                        hitbox = r;
                        return true;
                    }
                    continue;
                }

                PropertyInfo p = t.GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (p != null && p.PropertyType == typeof(Rectangle) && p.GetIndexParameters().Length == 0)
                {
                    object v = p.GetValue(player);
                    if (v is Rectangle r)
                    {
                        hitbox = r;
                        return true;
                    }
                }
            }

            hitbox = default;
            return false;
        }

        public override bool? CanBeHitByItem(Player player, Item item)
        {
            Rectangle hitbox = player.Hitbox;
            if (TryGetPlayerMeleeHitbox(player, out Rectangle meleeHitbox))
                hitbox = meleeHitbox;

            return IntersectsHitCircle(hitbox) ? null : false;
        }
#endif

        /// <summary>
        /// Boss 主更新循环（每 tick 调用一次）。
        /// 负责：目标有效性、脚本/技能 tick、状态机推进、运动学与腿部支撑更新，以及部分绘制用的平滑缓存。
        /// </summary>
        public override void AI()
        {
            if (TemporarilyDisabled)
            {
                NPC.active = false;
                if (Main.netMode == NetmodeID.Server)
                    NetMessage.SendData(MessageID.SyncNPC, number: NPC.whoAmI);
                return;
            }

            // AI 总流程（高层概览）：
            // 1) 目标获取与撤退处理（无有效玩家时逐渐上浮并缩短 timeLeft）
            // 2) 易伤/脚本系统/技能刷新（部分逻辑位于其他 partial）
            // 3) 根据“脚本驱动 or 本地判定”确定攻击手、是否进入近战等
            // 4) 水平速度求解（追击/攻击跟随）→ 平滑 → Approach 更新 NPC.velocity.X
            // 5) 更新腿部、计算支撑地面高度 → 可能触发跳跃 → 计算离地并更新竖直运动
            // 6) 推进状态机并执行当前状态的逻辑（风起/挥砍/恢复/停顿）
            // 7) 远程喷射、视觉中心平滑、脚本忙碌状态等收尾
            if (!NPC.HasValidTarget)
                NPC.TargetClosest(false);

            Player target = Main.player[NPC.target];
            if (!target.active || target.dead)
            {
                NPC.velocity *= 0.98f;
                NPC.velocity.Y -= 0.10f;
                if (NPC.timeLeft > 30)
                    NPC.timeLeft = 30;
                return;
            }

            UpdateVulnerability();

            if (!_bossScriptInitialized && Main.netMode != NetmodeID.MultiplayerClient)
            {
                _bossScriptInitialized = true;
                if (!BossScriptService.TryCreate(Mod, BossScriptId, this, out _bossScript, out string? scriptError) &&
                    !string.IsNullOrWhiteSpace(scriptError))
                {
                    Mod.Logger.Error($"[BossScript] {BossScriptId} 加载失败（将强制撤退Boss，避免fallback隐瞒问题）：{scriptError}");
                    ForceDespawnDueToBossScriptError(scriptError);
                    return;
                }
            }

            RefreshBossDefIfNeeded();
            UpdatePassiveBubbles();

            UpdateScriptAttackRangeState(target);

            _bossScript?.Tick();
            if (Main.netMode != NetmodeID.MultiplayerClient &&
                _bossScript != null &&
                !_bossScript.IsActive)
            {
                string reason = _bossScript.LastError ?? "Script ended unexpectedly.";
                Mod.Logger.Error($"[BossScript] {BossScriptId} 脚本已结束（将强制撤退Boss，避免fallback隐瞒问题）：{reason}");
                ForceDespawnDueToBossScriptError(reason);
                return;
            }
            bool scriptDriven =
                Main.netMode == NetmodeID.MultiplayerClient ? _bossScriptNetDriven : IsBossScriptDriven;

            ResetSkillPerTickOverrides();
            UpdatePhase2TransitionSkill();
            UpdateAmbushSkill(target);
            UpdateTetherShotSkill();
            UpdateShatterSkill(target);
            UpdateShipSkill(target);
            UpdateFeastSkill();
            UpdateHeavyDualSlashSkill();

            bool isHopping = _hopTimer > 0;
            int desiredHand = scriptDriven ? AttackHand : SelectAttackHand(target);
            int reachHand = CurrentState == AIState.Chasing ? desiredHand : AttackHand;
            bool canHitTheoretically = !isHopping && CanHitTargetTheoretically(target, reachHand);
            float support01 = ComputeSupport01FromFeet();

            // 近战挥砍期关闭接触伤害：避免“贴身碰撞先触发免疫帧”导致盾击看似命中却不掉血。
            if (!_phase2TransitionActive && !_isPhase2)
            {
                _contactDamageEnabled =
                    CurrentState != AIState.SlashWindup &&
                    CurrentState != AIState.Slashing &&
                    CurrentState != AIState.SlashRecover;
            }

            if (canHitTheoretically)
            {
                _canHitStreak = Math.Min(600, _canHitStreak + 1);
                _cantHitStreak = 0;
            }
            else
            {
                _cantHitStreak = Math.Min(600, _cantHitStreak + 1);
                _canHitStreak = 0;
            }

            // 状态切换加“滞回”：避免可达边缘抖动；攻击态也会根据玩家位置微调姿态
            if (!scriptDriven && !isHopping)
            {
                if (CurrentState == AIState.Chasing)
                {
                    _pendingChase = false;
                    if (canHitTheoretically && _canHitStreak >= AttackEnterDelayTicks)
                    {
                        ConsumeSlashOverridesOrDefaults();
                        AttackHand = desiredHand;
                        CurrentState = AIState.SlashWindup;
                        StateTimer = 0;
                        _hitThisSwing = false;
                        NPC.netUpdate = true;
                    }
                }
                else
                {
                    if (!canHitTheoretically && _cantHitStreak >= AttackExitDelayTicks)
                    {
                        // 进入追击时也要把当前挥砍“做完”：先标记脱战，等 Recover/Pause 结束再回追击，避免手臂瞬间跳变
                        _pendingChase = true;
                    }
                    else if (canHitTheoretically)
                    {
                        _pendingChase = false;
                    }
                }
            }

            // 水平移动：追击速度随距离提升，上限封顶；攻击态仍允许小幅“贴身调整姿态”
            float toPlayerX = target.Center.X - NPC.Center.X;
            float absToPlayerX = MathF.Abs(toPlayerX);
            float dirToPlayer = absToPlayerX < 0.001f ? 0f : MathF.Sign(toPlayerX);

            float chaseSpeed = MathHelper.Clamp(MoveMaxSpeed + absToPlayerX * MoveDistanceToSpeedFactor, MoveMaxSpeed, MoveMaxSpeedFar);
            if (scriptDriven)
                chaseSpeed = MathHelper.Clamp(chaseSpeed * _bossScriptChaseSpeedFactor, 0f, MoveMaxSpeedFar * 1.25f);
            float chaseSpeed01 = MathHelper.Clamp((chaseSpeed - MoveMaxSpeed) / MathF.Max(0.01f, MoveMaxSpeedFar - MoveMaxSpeed), 0f, 1f);
            float accel = MoveAcceleration + chaseSpeed01 * MoveAccelerationFarBonus;
            float decel = MoveDeceleration + chaseSpeed01 * MoveDecelerationFarBonus;

            float drive = MathHelper.Lerp(0.55f, 1.00f, support01);
            accel *= drive;
            decel *= MathHelper.Lerp(0.65f, 1.05f, support01);

            float desiredX;
            if (isHopping)
            {
                // 跳跃期由 UpdateVerticalMotion 控制空中水平，不在这里“拉回”地面追击速度
                desiredX = NPC.velocity.X;
            }
            else if (CurrentState == AIState.Chasing)
            {
                desiredX = scriptDriven && _bossScriptStopMoving ? 0f : dirToPlayer * chaseSpeed;
                if (absToPlayerX < 20f)
                    desiredX = 0f;
            }
            else
            {
                desiredX = ComputeAttackFollowDesiredVx(target, AttackHand, chaseSpeed);
            }

            if (!isHopping)
                desiredX = ApplyDesiredVxDynamics(desiredX);

            if (!isHopping && _skillImmediateVelocityXActive)
            {
                desiredX = _skillImmediateVelocityX;
                NPC.velocity.X = desiredX;
            }
            else
            {
                NPC.velocity.X = Approach(NPC.velocity.X, desiredX, accel, decel);
            }

            float moveDir = MathF.Sign(desiredX);
            if (moveDir == 0f)
                moveDir = _cachedMoveDir;

            // 追击计时（用于 5 秒跳跃）
            if (!scriptDriven)
            {
                if (CurrentState == AIState.Chasing)
                    ChaseTimer++;
                else
                    ChaseTimer = 0;
            }
            else
            {
                ChaseTimer = 0;
            }

            if (_hopCooldown > 0)
                _hopCooldown--;

            // 腿 + 支撑高度
            float rawSupportGroundY = UpdateLegsAndGetSupportGroundY(target);
            float supportGroundY = SmoothSupportGroundY(rawSupportGroundY);
            bool hasSupport = !float.IsNaN(supportGroundY);

            if (!scriptDriven && _hopTimer <= 0 && _hopCooldown <= 0 && hasSupport && CurrentState == AIState.Chasing && ChaseTimer >= ChaseJumpTicks)
            {
                StartHop(target);
                ChaseTimer = 0;
            }

            // 身体离地
            float clearancePx = SmoothClearancePx(ComputeDesiredClearancePx(), hasSupport);
            UpdateVerticalMotion(hasSupport, supportGroundY, clearancePx);

            // 行为
            StateTimer++;
            switch (CurrentState)
            {
                case AIState.Chasing:
                    break;
                case AIState.SlashWindup:
                    AI_SlashWindup();
                    break;
                case AIState.Slashing:
                    AI_Slashing(target);
                    break;
                case AIState.SlashRecover:
                    AI_SlashRecover();
                    break;
                case AIState.SlashPause:
                    AI_SlashPause();
                    break;
            }

            if (!scriptDriven)
            {
                // 脱离近战后：允许边追击边喷射（但近战/跳跃时不喷射）
                bool allowSpray = !isHopping && (CurrentState == AIState.Chasing || _pendingChase) && !canHitTheoretically;
                UpdateIchorSpray(allowSpray, hasSupport ? supportGroundY : float.NaN);
            }
            else
            {
                UpdateBossScriptSpray(hasSupport ? supportGroundY : float.NaN);
            }

            if (CurrentState == AIState.Chasing)
            {
                float targetRot = MathHelper.Clamp(NPC.velocity.X * 0.020f, -0.22f, 0.22f);
                NPC.rotation = NPC.rotation.AngleTowards(targetRot, 0.05f);     
            }

            UpdateVisualCenterDynamics();

            UpdateBossScriptBusySkill(scriptDriven);

            NPC.spriteDirection = 1;
            NPC.direction = 1;
        }

        // 计算“支撑度”（0..1）：有多少条腿当前处于接地支撑状态。
        // 用途：支撑越足，地面追击的加速度/刹车越“敢给”；支撑不足时降低驱动力，减少滑步与抖动。
        private float ComputeSupport01FromFeet()
        {
            if (!_legsInitialized)
                return 1f;

            int supported = 0;
            for (int i = 0; i < LegCount; i++)
            {
                if (_stepping[i])
                    continue;
                if (Collision.SolidCollision(_footWorld[i] + new Vector2(-2f, 2f), 4, 4))
                    supported++;
            }

            return MathHelper.Clamp(supported / (float)LegCount, 0f, 1f);
        }

        // 对期望水平速度做二阶系统滤波（带“惯性”的平滑）。
        // 这样可以在追击/攻击跟随时减少速度抖动，同时保留一定的响应速度。
        private float ApplyDesiredVxDynamics(float desiredX)
        {
            const float dt = 1f / 60f;

            if (!_vxDynamicsInitialized)
            {
                _vxDynamics.Init(new Vector2(desiredX, 0f), new Vector2(0f, 0f));
                _vxDynamicsInitialized = true;
                return desiredX;
            }

            float filtered = _vxDynamics.Update(dt, new Vector2(desiredX, 0f)).X;
            filtered = MathHelper.Clamp(filtered, -MoveMaxSpeedFar * 1.10f, MoveMaxSpeedFar * 1.10f);
            float blend = CurrentState == AIState.Chasing ? 1.00f : 0.65f;
            return MathHelper.Lerp(desiredX, filtered, blend);
        }

        // 计算“视觉中心”（用于绘制与髋点参考的平滑中心）。
        // 与 NPC.Center 不同，这个点会带一点滞后/惯性，让高速移动时身体观感更自然。
        private void UpdateVisualCenterDynamics()
        {
            const float dt = 1f / 60f;

            Vector2 targetCenter = NPC.Center + NPC.velocity;
            if (!_visualCenterInitialized)
            {
                _visualCenterDynamics.Init(targetCenter, NPC.velocity);
                _visualCenterWorld = targetCenter;
                _visualCenterInitialized = true;
                return;
            }

            _visualCenterWorld = _visualCenterDynamics.Update(dt, targetCenter, NPC.velocity);

            Vector2 delta = _visualCenterWorld - NPC.Center;
            const float maxOffset = 12f;
            float lenSq = delta.LengthSquared();
            if (lenSq > maxOffset * maxOffset)
                _visualCenterWorld = NPC.Center + delta * (maxOffset / MathF.Sqrt(lenSq));
        }

        // 取当前帧用于绘制/髋点的身体中心（若视觉中心尚未初始化则回退到 NPC.Center）。
        private Vector2 GetVisualBodyCenterWorld() => _visualCenterInitialized ? _visualCenterWorld : NPC.Center;

        // 追击期的“喷射”远程压制：在无法近战命中且允许喷射时周期性发射。
        // supportGroundY 用于估算地面高度，从而计算抛射角度/落点。
        private void UpdateIchorSpray(bool allow, float supportGroundY)
        {
            if (_hopTimer > 0)
                return;

            if (_shootCooldown > 0)
                _shootCooldown--;

            if (!allow)
                return;

            if (_shootCooldown <= 0 && Main.netMode != NetmodeID.MultiplayerClient && !float.IsNaN(supportGroundY))
            {
                for (int i = 0; i < SprayShotsPerBurst; i++)
                    TryShootIchorSpray(supportGroundY);
                _shootCooldown = SprayBurstCooldownTicks;
            }
        }

        // 近战：起手前摇（蓄力/摆动身体）。到时后进入 Slashing。
        private void AI_SlashWindup()
        {
            int windup = Math.Max(1, _slashWindupTicksCurrent > 0 ? _slashWindupTicksCurrent : SlashWindupTicks);
            float t = MathHelper.Clamp(StateTimer / (float)windup, 0f, 1f);
            float sway = MathF.Sin(t * MathHelper.TwoPi) * SlashWindupSwayRadians;
            NPC.rotation = NPC.rotation.AngleTowards(sway, SlashBodyRotationApproach);

            if (StateTimer >= windup)
            {
                CurrentState = AIState.Slashing;
                StateTimer = 0;
                _hitThisSwing = false;
                NPC.netUpdate = true;
            }
        }

        // 近战：挥砍有效帧。服务器端在时间窗内做命中判定，并确保一次挥砍只结算一次伤害。
        private void AI_Slashing(Player target)
        {
            if (Main.netMode != NetmodeID.MultiplayerClient && !_hitThisSwing)
            {
                int prevTimer = Math.Max(0, StateTimer - 1);
                if (TryApplyDigShieldDamage(target, AttackHand, prevTimer, StateTimer))
                    _hitThisSwing = true;
            }

            // 让 Slashing 能走到“最后一帧”（t=1），避免到底瞬间切 Recover 导致观感像硬刹车。
            if (StateTimer > SlashActiveTicks)
            {
                CurrentState = AIState.SlashRecover;
                StateTimer = 0;
                NPC.netUpdate = true;
            }
        }

        // 近战：后摇。将身体旋回到中性姿态；结束后进入 Pause 或直接回追击（_pendingChase / 脚本驱动）。
        private void AI_SlashRecover()
        {
            NPC.rotation = NPC.rotation.AngleTowards(0f, SlashBodyRotationApproach);

            if (StateTimer >= SlashRecoverTicks)
            {
                if (IsBossScriptDriven)
                {
                    CurrentState = AIState.Chasing;
                    StateTimer = 0;
                    _pendingChase = false;
                    _hitThisSwing = false;
                    NPC.netUpdate = true;
                    return;
                }

                if (_pendingChase)
                {
                    CurrentState = AIState.Chasing;
                    StateTimer = 0;
                    _pendingChase = false;
                    _hitThisSwing = false;
                    NPC.netUpdate = true;
                    return;
                }

                CurrentState = AIState.SlashPause;
                StateTimer = 0;
                NPC.netUpdate = true;
            }
        }

        // 近战：停顿。给玩家反应窗口，也用于平滑连续挥砍的节奏。
        private void AI_SlashPause()
        {
            NPC.rotation = NPC.rotation.AngleTowards(0f, SlashBodyRotationApproach);

            if (IsBossScriptDriven)
            {
                CurrentState = AIState.Chasing;
                StateTimer = 0;
                _pendingChase = false;
                _hitThisSwing = false;
                NPC.netUpdate = true;
                return;
            }

            if (_pendingChase)
            {
                CurrentState = AIState.Chasing;
                StateTimer = 0;
                _pendingChase = false;
                _hitThisSwing = false;
                NPC.netUpdate = true;
                return;
            }

            if (StateTimer >= SlashPauseTicks)
            {
                ConsumeSlashOverridesOrDefaults();
                AttackHand = SelectAttackHand(Main.player[NPC.target]);
                CurrentState = AIState.SlashWindup;
                StateTimer = 0;
                _hitThisSwing = false;
                NPC.netUpdate = true;
            }
        }

        // 将“支撑地面高度”做平滑（原始值来自足端采样，可能因台阶/踩空而离散跳变）。
        // 返回 NaN 表示当前无法确定支撑地面（例如全腿离地/找不到地面）。
        private float SmoothSupportGroundY(float rawSupportGroundY)
        {
            if (float.IsNaN(rawSupportGroundY))
            {
                _supportInitialized = false;
                return float.NaN;
            }

            if (!_supportInitialized)
            {
                _smoothedSupportGroundY = rawSupportGroundY;
                _supportInitialized = true;
                _supportGroundDynamics.Init(new Vector2(0f, rawSupportGroundY), Vector2.Zero);
                return rawSupportGroundY;
            }

            const float maxDeltaPerTick = 10f;
            float clamped = MathHelper.Clamp(rawSupportGroundY, _smoothedSupportGroundY - maxDeltaPerTick, _smoothedSupportGroundY + maxDeltaPerTick);
            float y = _supportGroundDynamics.Update(1f / 60f, new Vector2(0f, clamped)).Y;
            _smoothedSupportGroundY = MathHelper.Clamp(y, clamped - maxDeltaPerTick * 1.5f, clamped + maxDeltaPerTick * 1.5f);
            return _smoothedSupportGroundY;
        }

        // 将“离地高度”做平滑。hasSupport=false 时会更谨慎地更新，避免在踩空/跳跃瞬间产生突兀的高度目标。
        private float SmoothClearancePx(float rawClearancePx, bool hasSupport)
        {
            if (!hasSupport)
            {
                _clearanceInitialized = false;
                return rawClearancePx;
            }

            if (!_clearanceInitialized)
            {
                _smoothedClearancePx = rawClearancePx;
                _clearanceInitialized = true;
                _clearanceDynamics.Init(new Vector2(rawClearancePx, 0f), Vector2.Zero);
                return rawClearancePx;
            }

            const float maxDeltaPerTick = 14f;
            float clamped = MathHelper.Clamp(rawClearancePx, _smoothedClearancePx - maxDeltaPerTick, _smoothedClearancePx + maxDeltaPerTick);
            float x = _clearanceDynamics.Update(1f / 60f, new Vector2(clamped, 0f)).X;
            _smoothedClearancePx = MathHelper.Clamp(x, clamped - maxDeltaPerTick * 1.25f, clamped + maxDeltaPerTick * 1.25f);
            return _smoothedClearancePx;
        }

        // 更新竖直运动：根据支撑地面高度与目标离地高度，计算期望的身体底边位置，并用弹簧式跟随实现“站稳/起伏”。
        // 跳跃期会改由 StartHop/UpdateLegsDuringHop 等逻辑控制，并在落地时进入短暂恢复。
        private void UpdateVerticalMotion(bool hasSupport, float supportGroundY, float clearancePx)
        {
            if (_hopTimer > 0)
            {
                _hopTimer--;
                // 跳跃使用独立的速度限幅：不能用 HeightMaxSpeed(12) 否则会“跳不高/跳不远”。
                NPC.velocity.Y = MathHelper.Clamp(NPC.velocity.Y + HopGravity, -HopMaxVy, HopMaxVy);
                NPC.velocity.X = Approach(NPC.velocity.X, _hopDesiredVx, HopAirSteerAccel, HopAirSteerAccel);
                NPC.velocity.X = MathHelper.Clamp(NPC.velocity.X, -HopMaxVx, HopMaxVx);

                if (_hopTimer <= 0)
                    _landRecoverTimer = 2;
                return;
            }

            if (hasSupport)
            {
                float desiredTopY = (supportGroundY - clearancePx) - NPC.height;
                float error = desiredTopY - NPC.position.Y;
                float vyTarget = MathHelper.Clamp(error * HeightFollowStrength, -HeightMaxSpeed, HeightMaxSpeed);
                NPC.velocity.Y = MathHelper.Lerp(NPC.velocity.Y, vyTarget, 0.35f);
                return;
            }

            NPC.velocity.Y = MathHelper.Clamp(NPC.velocity.Y + 0.25f, -HeightMaxSpeed, HeightMaxSpeed);
        }

        // 攻击态的“贴身微调”水平速度：不再全速追击，而是让身体尽量维持在可挥砍的最佳距离区间。
        // 这样可以避免攻击时身体过度穿模/抖动，同时让手臂 IK 更稳定。
        private float ComputeAttackFollowDesiredVx(Player target, int hand, float chaseSpeed)
        {
            // 攻击态持续逼近（方案 A）：离得越远越主动贴脸；接近到舒适距离后进入小死区，避免左右抖动。
            float toPlayerX = target.Center.X - NPC.Center.X;
            float absToPlayerX = MathF.Abs(toPlayerX);
            float dirToPlayer = absToPlayerX < 0.001f ? 0f : MathF.Sign(toPlayerX);

            float desiredAbs = MathHelper.Clamp(ArmReachPx * 0.48f, 180f, 360f);
            float error = absToPlayerX - desiredAbs;
            if (MathF.Abs(error) < 14f)
                return 0f;

            float far01 = MathHelper.Clamp(error / MathF.Max(1f, desiredAbs), 0f, 1f);
            float max = MathHelper.Lerp(AttackMoveMaxSpeed * 0.55f, MathF.Min(chaseSpeed, AttackMoveMaxSpeed * 2.1f), far01);

            float vx = dirToPlayer * MathHelper.Clamp(error * 0.020f, -max, max);

            // 挥砍期稍微收一点移动，但仍保持“贴脸压迫感”
            float stateScale = CurrentState switch
            {
                AIState.Slashing => 0.80f,
                AIState.SlashRecover => 0.88f,
                _ => 1.00f
            };

            return vx * stateScale;
        }

        // 选择本次挥砍使用哪只手：尽量用更靠近目标的一侧，减少跨身挥砍造成的姿态不自然。
        private int SelectAttackHand(Player target)
        {
            bool can0 = CanHitTargetTheoretically(target, 0);
            bool can1 = CanHitTargetTheoretically(target, 1);
            if (can0 && !can1)
                return 0;
            if (can1 && !can0)
                return 1;

            // 0=左手，1=右手：优先按“离玩家更近的手臂连接点”选手，避免在身体加宽/位移抖动时选反
            float dx0 = MathF.Abs(target.Center.X - GetArmShoulderWorld(0).X);
            float dx1 = MathF.Abs(target.Center.X - GetArmShoulderWorld(1).X);
            if (dx0 < dx1 - 6f)
                return 0;
            if (dx1 < dx0 - 6f)
                return 1;

            return target.Center.X < NPC.Center.X ? 0 : 1;
        }

        // “理论可命中”判定：只基于手臂伸展长度+盾击扫掠等几何关系，不考虑墙体遮挡/玩家无敌帧等。
        // 用途：决定是否进入近战状态机，以及是否允许在追击时进行远程喷射。
        private bool CanHitTargetTheoretically(Player target, int hand)
        {
            Vector2 shoulder = GetArmShoulderWorld(hand);
            Vector2 to = target.Center - shoulder;
            float dist = to.Length();
            return dist <= ArmReachPx * 0.92f;
        }

        // 服务器端尝试发射一次 Ichor 喷射弹幕：根据玩家相对位置与地面高度，解算一个落点与抛射角度。
        private void TryShootIchorSpray(float supportGroundY)
        {
            // “黄金雨”观感 + 抛物线弹道：从Boss上方喷出，初速度在上方扇形内随机，落点落在去心邻域
            int sideSign = Main.rand.NextBool() ? 1 : -1;

            float r = Main.rand.NextFloat(ShootMinRadiusPx, ShootMaxRadiusPx);
            float targetX = NPC.Center.X + sideSign * r;

            float maxLegReach = 0f;
            for (int i = 0; i < LegsPerSide; i++)
                maxLegReach = MathF.Max(maxLegReach, GetLegReach(i));
            float maxDist = maxLegReach + ClearancePxScaled + SprayGroundCastExtraDistPx;
            float castStartY = supportGroundY - ClearancePxScaled - SprayGroundCastUpOffsetPx;
            float targetY = FindFootPoint(new Vector2(targetX, castStartY), Vector2.UnitY, maxDist).Y;

            float lift = GetStepLiftAmount();
            Vector2 drawCenterWorld = NPC.Center - Vector2.UnitY * (lift * 2.0f);
            Vector2 spawnPos = drawCenterWorld + new Vector2(0f, -BodyHeightPxScaled * SpraySpawnYOffsetBodyFactor);
            float dx = MathF.Abs(targetX - spawnPos.X);
            float dy = targetY - spawnPos.Y;
            dx = MathF.Max(SprayMinDxPx, dx);

            const float g = FleshIchorBlob.GravityPerTick;
            Vector2 velocity;
            if (SpraySolveByLandingRange)
            {
                float tMin = MathF.Max(SprayFlightTimeMinTicks, dx / MathF.Max(0.001f, SprayMaxSpeed));
                float tMax = MathF.Min(SprayFlightTimeMaxTicks, dx / MathF.Max(0.001f, SprayMinSpeed));
                int minTicks = (int)MathF.Ceiling(MathF.Min(tMin, tMax));
                int maxTicks = (int)MathF.Floor(MathF.Max(tMin, tMax));
                if (maxTicks < minTicks)
                    maxTicks = minTicks;
                int fallbackTicks = Main.rand.Next(minTicks, maxTicks + 1);

                Vector2 best = default;
                float bestErr = float.PositiveInfinity;

                for (int attempt = 0; attempt < 6; attempt++)
                {
                    int ticks = Main.rand.Next(minTicks, maxTicks + 1);
                    if (ticks <= 0)
                        ticks = fallbackTicks;

                    float t = ticks;
                    float vx = dx / t;
                    float vy = (dy - g * t * (t + 1f) * 0.5f) / t;

                    Vector2 v0 = new Vector2(sideSign * vx, vy);
                    float speed = v0.Length();

                    float err = 0f;
                    if (speed < SprayMinSpeed)
                        err = SprayMinSpeed - speed;
                    else if (speed > SprayMaxSpeed)
                        err = speed - SprayMaxSpeed;

                    if (err < bestErr)
                    {
                        bestErr = err;
                        best = v0;
                        if (err <= 0.001f)
                            break;
                    }
                }

                velocity = best;
            }
            else
            {
                float halfFanFromUp = MathHelper.ToRadians(ShootFanDegrees * 0.5f);
                float halfNotchFromUp = MathHelper.ToRadians(ShootNotchDegrees * 0.5f);
                float offsetFromUp = Main.rand.NextFloat(halfNotchFromUp, halfFanFromUp);

                float angleFromHorizontal = MathHelper.PiOver2 - offsetFromUp;
                angleFromHorizontal = MathHelper.Clamp(angleFromHorizontal, MathHelper.ToRadians(SprayAngleMinDegrees), MathHelper.ToRadians(SprayAngleMaxDegrees));

                float cos = MathF.Cos(angleFromHorizontal);
                float sin = MathF.Sin(angleFromHorizontal);
                float tan = sin / MathF.Max(0.001f, cos);

                // 用“每 tick 先加重力再移动”的离散公式反推飞行时间，再得出初速度（更贴近实际落点）
                // dy = -dx*tan + g*t*(t+1)/2  =>  t = (-1 + sqrt(1 + 8*(dy + dx*tan)/g)) / 2
                float s = dy + dx * tan;
                float disc = 1f + (8f * MathF.Max(0f, s) / MathF.Max(0.001f, g));
                float t = disc > 0f ? (-1f + MathF.Sqrt(disc)) * 0.5f : 0f;
                t = MathF.Max(1f, t);
                float v = dx / (MathF.Max(0.001f, cos) * t);

                velocity = new Vector2(sideSign * cos * v, -sin * v);       
            }

            // Projectile.extraUpdates 会让同一 tick 内位移次数增加；这里按子步数缩放初速，保证“落点解算”与实际运动一致
            float substeps = FleshIchorBlob.ExtraUpdates + 1f;
            float substepsSafe = MathF.Max(1f, substeps);
            velocity /= substepsSafe;
            // 以 Boss 为参考系：把 Boss 当前水平速度叠加到弹幕上（伽利略变换），
            // 这样 Boss 跑动时喷射带也会随之移动，而不是“留在原地”。
            velocity.X += NPC.velocity.X / substepsSafe;

            int type = ModContent.ProjectileType<FleshIchorBlob>();
            int damage = Math.Max(1, NPC.damage / SprayDamageDivisor);
            int p = Projectile.NewProjectile(NPC.GetSource_FromAI(), spawnPos, velocity, type, damage, SprayKnockback, Main.myPlayer);
            if (p >= 0 && p < Main.maxProjectiles)
            {
                Projectile proj = Main.projectile[p];
                proj.friendly = false;
                proj.hostile = true;
                proj.tileCollide = true;
                proj.timeLeft = Math.Min(proj.timeLeft, FleshIchorBlob.DefaultTimeLeft);
            }
        }

        // 扇形判定：point 是否落在以 origin 为中心、半径 radius、朝向 centerAngle、半角 halfAngle 的扇形内。
        // 用于盾击扫掠的几何命中测试（和 DebugShieldSweep 的可视化一致）。
        private static bool IsPointInSector(Vector2 origin, Vector2 point, float radius, float centerAngle, float halfAngle)
        {
            Vector2 to = point - origin;
            float dist = to.Length();
            if (dist > radius)
                return false;
            if (dist < 0.001f)
                return true;

            float ang = to.ToRotation();
            float delta = MathHelper.WrapAngle(ang - centerAngle);
            return MathF.Abs(delta) <= halfAngle;
        }

        #region 腿/IK/绘制（后续补全）

        // 更新腿部系统，并返回当前帧推导出的“支撑地面高度”。
        // - 负责：初始化足端、触发步进、步进插值、IK 解算前的足端更新
        // - 返回：一个 y 值（世界坐标），表示身体应当跟随的地面；若无法确定则返回 NaN
        private float UpdateLegsAndGetSupportGroundY(Player target)
        {
            UpdateGaitParameters();
            _legTime += _gaitPhaseSpeed;

            Vector2 currentCenter = NPC.Center;
            Vector2 centerDelta = Vector2.Zero;
            if (_legPrevCenterInitialized)
                centerDelta = currentCenter - _legPrevCenter;
            else
            {
                _legPrevCenterInitialized = true;
                _legPrevCenter = currentCenter;
            }

            for (int i = 0; i < LegCount; i++)
            {
                if (_stepCooldown[i] > 0)
                    _stepCooldown[i]--;
            }

            // 跳跃时：落脚点不再锁在地面，否则“脚不离地 + 两段被强行拉伸”会让跳跃看起来失败。
            // 这里改为把脚点收回到身体下方（不参与支撑高度），等落地后再重新落脚。
            if (_hopTimer > 0)
            {
                UpdateLegsDuringHop();
                _legPrevCenter = currentCenter;
                return float.NaN;
            }

            if (_landRecoverTimer > 0)
            {
                _landRecoverTimer--;
                SnapFeetToGround(target);
                _legPrevCenter = currentCenter;
                return ComputeSupportGroundYFromFeet();
            }

            if (MathF.Abs(NPC.velocity.X) > 0.10f)
                _cachedMoveDir = MathF.Sign(NPC.velocity.X);
            else if (MathF.Abs(centerDelta.X) > 0.10f)
                _cachedMoveDir = MathF.Sign(centerDelta.X);
            else
            {
                float toTargetX = target.Center.X - NPC.Center.X;
                if (MathF.Abs(toTargetX) > 12f)
                    _cachedMoveDir = MathF.Sign(toTargetX);
            }
            if (_cachedMoveDir == 0f)
                _cachedMoveDir = 1f;
            float moveDir = _cachedMoveDir;

            bool canStep = MathF.Abs(NPC.velocity.X) > 0.2f;
            int stepCooldownFrames = GetStepCooldownFrames();

            for (int side = 0; side < SideCount; side++)
            {
                for (int leg = 0; leg < LegsPerSide; leg++)
                {
                    int index = Index(side, leg);
                    Vector2 desiredFoot = FindDesiredFootSmart(side, leg, moveDir, target);
                    _desiredFootWorld[index] = desiredFoot;

                    if (!_legsInitialized)
                    {
                        _footWorld[index] = desiredFoot;
                        _stepping[index] = false;
                        _stepProgress[index] = 0f;
                        _stepCooldown[index] = 0;
                        _stepId[index] = 0;
                        continue;
                    }

                    if (!canStep && !_stepping[index])
                    {
                        if (!TryProjectFootToGroundAtCurrentX(leg, index) && _stepCooldown[index] <= 0 && !IsAnyLegStepping())
                            StartStep(index, desiredFoot);
                        // supported 且空间足够时：保持“钉地”，等距离累积到阈值后再通过抬脚迈步追上。
                        continue;
                    }

                    if (_stepping[index])
                    {
                        _stepProgress[index] = MathF.Min(1f, _stepProgress[index] + _stepSpeed);
                        float t = SmoothStep(_stepProgress[index]);
                        float lift = MathF.Sin(MathHelper.Pi * _stepProgress[index]) * StepLiftScaled;

                        float sideSign = side == 0 ? -1f : 1f;
                        float outAmount = MathF.Sin(MathHelper.Pi * _stepProgress[index]) * GetSwingOut(leg);
                        Vector2 stepped =
                            Vector2.Lerp(_stepFromWorld[index], _stepToWorld[index], t)
                            + (-Vector2.UnitY * lift)
                            + (Vector2.UnitX * (sideSign * outAmount));

                        if (!IsFootSpaceClear(stepped))
                        {
                            stepped =
                                Vector2.Lerp(_stepFromWorld[index], _stepToWorld[index], t)
                                + (-Vector2.UnitY * lift);
                            if (!IsFootSpaceClear(stepped))
                                stepped = _footWorld[index];
                        }

                        _footWorld[index] = stepped;

                        if (_stepProgress[index] >= 1f)
                        {
                            _stepping[index] = false;
                            _stepProgress[index] = 0f;
                            _footWorld[index] = _stepToWorld[index];
                            _stepCooldown[index] = stepCooldownFrames;
                        }

                        continue;
                    }

                    if (!TryProjectFootToGroundAtCurrentX(leg, index) && _stepCooldown[index] <= 0 && !IsAnyLegStepping())
                        StartStep(index, desiredFoot);
                }
            }

            _legsInitialized = true;

            float maxDistToDesired = 0f;
            for (int i = 0; i < LegCount; i++)
            {
                if (_stepping[i])
                    continue;
                maxDistToDesired = MathF.Max(maxDistToDesired, Vector2.Distance(_footWorld[i], _desiredFootWorld[i]));
            }

            bool anyNeedStep = maxDistToDesired >= StepTriggerDistanceBase;

            int dirSign = moveDir >= 0f ? 1 : -1;
            if (!canStep && !anyNeedStep)
            {
                _walkWaveGroup = 0;
                _walkWaveMoveDirSign = dirSign;
            }

            if ((canStep || anyNeedStep) && !IsAnyLegStepping())
            {
                if (dirSign != _walkWaveMoveDirSign)
                {
                    _walkWaveMoveDirSign = dirSign;
                    _walkWaveGroup = 0;
                }

                if (!TryStartEmergencyStep())
                    TryStartWalkWaveGroupStep(moveDir);
            }

            _legPrevCenter = currentCenter;
            return ComputeSupportGroundYFromFeet();
        }

        // 初始化/重置：把所有足端直接“吸附”到地面上。
        // 用于第一次生成、极端情况下的修复（避免足端漂浮导致支撑高度 NaN）。
        private void SnapFeetToGround(Player target)
        {
            if (MathF.Abs(NPC.velocity.X) > 0.10f)
                _cachedMoveDir = MathF.Sign(NPC.velocity.X);
            else
            {
                float toTargetX = target.Center.X - NPC.Center.X;
                if (MathF.Abs(toTargetX) > 12f)
                    _cachedMoveDir = MathF.Sign(toTargetX);
            }
            if (_cachedMoveDir == 0f)
                _cachedMoveDir = 1f;

            float moveDir = _cachedMoveDir;
            _walkWaveGroup = 0;
            _walkWaveMoveDirSign = moveDir >= 0f ? 1 : -1;
            for (int side = 0; side < SideCount; side++)
            {
                for (int leg = 0; leg < LegsPerSide; leg++)
                {
                    int index = Index(side, leg);
                    Vector2 desiredFoot = FindDesiredFootSmart(side, leg, moveDir, target);
                    _footWorld[index] = desiredFoot;
                    _stepping[index] = false;
                    _stepProgress[index] = 0f;
                    _stepCooldown[index] = 0;
                }
            }

            _legsInitialized = true;
        }

        // 从所有“非抬腿”的足端位置推导一个代表性的支撑地面 y。
        // 实现上会做一定的鲁棒处理（例如忽略异常值），避免跨台阶时地面高度剧烈跳变。
        private float ComputeSupportGroundYFromFeet()
        {
            // 支撑高度：用中位数代替极值，抗“单条腿测地面抖动”
            int count = 0;
            for (int i = 0; i < LegCount; i++)
            {
                if (_stepping[i])
                    continue;
                _supportYBuffer[count++] = _footWorld[i].Y;
            }

            if (count <= 0)
                return float.NaN;

            Array.Sort(_supportYBuffer, 0, count);
            if ((count & 1) == 1)
                return _supportYBuffer[count / 2];
            return (_supportYBuffer[count / 2 - 1] + _supportYBuffer[count / 2]) * 0.5f;
        }

        // 跳跃期腿部更新：地面步进暂停，腿会朝“收腿/摆腿”的目标收拢，以匹配腾空姿态。
        private void UpdateLegsDuringHop()
        {
            if (MathF.Abs(NPC.velocity.X) > 0.10f)
                _cachedMoveDir = MathF.Sign(NPC.velocity.X);
            if (_cachedMoveDir == 0f)
                _cachedMoveDir = 1f;

            float moveDir = _cachedMoveDir;
            float speed01 = MathHelper.Clamp(MathF.Abs(NPC.velocity.X) / MoveMaxSpeed, 0f, 1f);
            float tuckLerp = MathHelper.Lerp(0.70f, 0.55f, speed01); // 跑得越快，脚越收（更像跃起）

            for (int side = 0; side < SideCount; side++)
            {
                float sideSign = side == 0 ? -1f : 1f;
                for (int leg = 0; leg < LegsPerSide; leg++)
                {
                    int index = Index(side, leg);
                    _stepping[index] = false;
                    _stepProgress[index] = 0f;

                    Vector2 hipWorld = GetHipWorld(side, leg);

                    float baseOut = BodyWidthPxScaled * 0.35f;
                    float fan = leg switch
                    {
                        0 => 16f,
                        1 => 0f,
                        2 => -16f,
                        _ => 0f
                    };

                    float upperScale = GetLegUpperScale(leg);
                    float lowerScale = GetLegLowerScale(leg);
                    float boneSum = (LegUpperLengthScaled * upperScale) + (LegLowerLengthScaled * lowerScale);
                    float down = MathHelper.Clamp(boneSum * tuckLerp, 86f, 220f);

                    Vector2 desiredAirFoot =
                        hipWorld
                        + new Vector2(sideSign * (baseOut + fan) - moveDir * MathHelper.Lerp(8f, 24f, speed01), down);

                    if (!_legsInitialized)
                        _footWorld[index] = desiredAirFoot;
                    else
                        _footWorld[index] = Vector2.Lerp(_footWorld[index], desiredAirFoot, 0.25f);
                }
            }

            _legsInitialized = true;
        }
        // 计算目标离地高度（地面 -> 身体底边）。
        // 会综合当前速度、跳跃/落地恢复、技能状态等（部分状态在其他 partial 中）。
        private float ComputeDesiredClearancePx()
        {
            float desired = ClearancePxScaled;
            desired += GetStepLiftAmount() * 2.6f;

            float extra = 0f;
            for (int side = 0; side < SideCount; side++)
            {
                for (int leg = 0; leg < LegsPerSide; leg++)
                {
                    int index = Index(side, leg);
                    float legReach = GetLegReach(leg);
                    float boneSum = MathF.Max(4f, legReach - LegReachMargin);
                    float minComfort = boneSum * 0.72f;

                    Vector2 hip = GetHipWorld(side, leg);
                    float reach = Vector2.Distance(hip, _footWorld[index]);
                    if (reach < minComfort)
                        extra = MathF.Max(extra, (minComfort - reach));
                }
            }

            return desired + extra;
        }
        // 触发一次跳跃/扑击：根据玩家位置与地形，计算一段抛体运动所需的初速度与持续时间。
        // 只应在服务器端调用（客户端通过同步的 NPC.velocity/ai 等复现）。
        private void StartHop(Player target)
        {
            _landRecoverTimer = 0;
            _vxDynamicsInitialized = false;

            float vx, vy;
            int ticks;
            Vector2 predicted;

            // 空旷：低平扑击；有遮挡：高跳（两者都按“预测落点”反推初速度）
            ComputeHopToPredictedTarget(
                target,
                minHeightPx: PounceBaseHeightPx,
                maxHeightPx: PounceMaxHeightPx,
                maxVx: PounceMaxVx,
                out vx,
                out vy,
                out ticks,
                out predicted);

            bool targetHigh = target.Center.Y < NPC.Center.Y - 180f;
            bool usePounce =
                !targetHigh
                && ticks >= 1
                && ComputeHopHeightPx(ticks) <= PounceMaxHeightPx
                && IsPounceCorridorClear(predicted);
            if (!usePounce)
            {
                ComputeHopToPredictedTarget(
                    target,
                    minHeightPx: HighHopBaseHeightPx,
                    maxHeightPx: HighHopMaxHeightPx,
                    maxVx: HighHopMaxVx,
                    out vx,
                    out vy,
                    out ticks,
                    out predicted);
            }

            _hopTimer = Math.Max(28, ticks);
            _hopCooldown = 80;
            _hopDesiredVx = vx;
            NPC.velocity = new Vector2(vx, vy);
        }

        // 给定上升持续 ticks，计算抛体在“离地”方向的理论最高点（用于决定本次跳跃更像“低平扑击”还是“高跳”）。
        private static float ComputeHopHeightPx(int ticks)
        {
            float t = MathF.Max(1f, ticks);
            return HopGravity * t * t / 8f;
        }

        // 预测玩家在 t tick 后的位置：用于跳跃落点/抛射等“提前量”计算。
        private Vector2 PredictTargetPosition(Player target, float t)
        {
            Vector2 predicted = target.Center + target.velocity * t;

            // 若玩家在“远离 Boss 的方向”持续奔跑，稍微加一点超前量，减少落点差一截的情况
            float vx = target.velocity.X;
            float dx = predicted.X - NPC.Center.X;
            bool movingAway = vx != 0f && dx != 0f && MathF.Sign(vx) == MathF.Sign(dx);
            if (movingAway)
            {
                float speed01 = MathHelper.Clamp(MathF.Abs(vx) / 10f, 0f, 1f);
                float lead = MathHelper.Lerp(0f, 160f, speed01);
                predicted.X += MathF.Sign(vx) * lead;
            }

            return predicted;
        }

        // 计算跳跃到“预测落点”的参数：给出目标初速度/持续时间等，并根据地形/高度限制做修正。
        // 这是 StartHop 的核心几何/运动学解算。
        private void ComputeHopToPredictedTarget(
            Player target,
            float minHeightPx,
            float maxHeightPx,
            float maxVx,
            out float vx0,
            out float vy0,
            out int ticks,
            out Vector2 predictedAtLand)
        {
            float tMin = MathF.Sqrt(MathF.Max(1f, 8f * minHeightPx / HopGravity));
            float tMax = MathF.Sqrt(MathF.Max(tMin, 8f * maxHeightPx / HopGravity));

            float t = tMin;
            for (int i = 0; i < 3; i++)
            {
                Vector2 predicted = PredictTargetPosition(target, t);
                float dx = predicted.X - NPC.Center.X;
                float needT = MathF.Abs(dx) / MathF.Max(0.01f, maxVx);
                float tNew = MathHelper.Clamp(MathF.Max(tMin, needT), tMin, tMax);
                if (MathF.Abs(tNew - t) < 0.50f)
                {
                    t = tNew;
                    break;
                }
                t = tNew;
            }

            predictedAtLand = PredictTargetPosition(target, t);
            float dxFinal = predictedAtLand.X - NPC.Center.X;

            vx0 = MathHelper.Clamp(dxFinal / MathF.Max(1f, t), -maxVx, maxVx);
            vy0 = -HopGravity * t / 2f;
            ticks = (int)MathF.Ceiling(t);
        }

        // 检查“扑击走廊”是否畅通：从起跳到落点的路径上是否有明显的实体阻挡。
        // 用于决定本次跳跃是低平扑击还是改为更高的抛物线（越障）。
        private bool IsPounceCorridorClear(Vector2 predictedAtLand)
        {
            Vector2 a = NPC.Center;
            Vector2 b = new Vector2(predictedAtLand.X, NPC.Center.Y);

            if (!Collision.CanHitLine(a, 2, 2, b, 2, 2))
                return false;

            int samples = 10;
            int w = (int)MathF.Max(16f, NPC.width * 0.80f);
            int h = (int)MathF.Max(16f, NPC.height * 0.55f);
            Vector2 half = new Vector2(w * 0.5f, h * 0.5f);

            for (int i = 1; i <= samples; i++)
            {
                float t = i / (float)(samples + 1);
                Vector2 p = Vector2.Lerp(a, b, t);
                if (Collision.SolidCollision(p - half, w, h))
                    return false;
            }

            return true;
        }

        // 将 (side, leg) 映射为数组下标：side=0 左 / 1 右；leg=0..LegsPerSide-1。
        private static int Index(int side, int leg) => side * LegsPerSide + leg;

        // 计算某条腿的髋关节世界坐标（用于 IK 解算的根节点）。
        // 这是“物理/判定”意义上的髋点（受 NPC.Center 与缩放等影响）。
        private Vector2 GetHipWorld(int side, int leg)
        {
            float sideSign = side == 0 ? -1f : 1f;

            // 脚的轮廓宽高比已由 StandingHalfWidthPxScaled 控制；
            // 髋点更靠近身体本体边缘，同时保持足够低以避免“被迫拉直”     
            float hipX = sideSign * (BodyWidthPxScaled * HipXBodyFactor);
            float hipY = BodyHeightPxScaled * HipYBodyFactor;

            return NPC.Center + new Vector2(hipX, hipY);
        }

        // 计算用于绘制的髋点：相比 GetHipWorld，会用“视觉中心”做平滑，以减少高速抖动。
        private Vector2 GetHipWorldVisual(int side, int leg)
        {
            float sideSign = side == 0 ? -1f : 1f;
            float hipX = sideSign * (BodyWidthPxScaled * HipXBodyFactor);
            float hipY = BodyHeightPxScaled * HipYBodyFactor;
            return GetVisualBodyCenterWorld() + new Vector2(hipX, hipY);
        }

        // 让前/中/后腿有不同的“景深/层级”权重：用于绘制时的缩放、颜色或前后遮挡（营造纵深感）。
        private static float GetLegDepthFactor(int leg) => leg switch
        {
            // 0 更“靠前”，2 更“靠后”：做一个简单的景深（更暗、更细）
            0 => 1.00f,
            1 => 0.82f,
            2 => 0.66f,
            _ => 1.00f
        };

        // 大腿贴图的缩放系数（按腿序号做细微差异，避免完全一致显得“机械”）。
        private static float GetLegUpperScale(int leg) => leg switch
        {
            0 => 1.08f,
            1 => 0.88f,
            2 => 0.72f,
            _ => 1.00f
        };

        // 小腿贴图的缩放系数（同上）。
        private static float GetLegLowerScale(int leg) => leg switch
        {
            0 => 1.84f,
            1 => 1.56f,
            2 => 1.14f,
            _ => 1.00f
        };

        // 计算某条腿可触及的最大范围（上/下腿长度 + 余量）。用于找地、喷射解算的最大探测距离等。
        private float GetLegReach(int leg)
        {
            float upper = LegUpperLengthScaled * GetLegUpperScale(leg);
            float lower = LegLowerLengthScaled * GetLegLowerScale(leg);
            return upper + lower + LegReachMargin;
        }

        // 给定移动方向，计算该腿“理想落脚点”（不考虑玩家位置，仅按模板/步态推进）。
        // FindDesiredFootSmart 会在此基础上做“智能修正”（例如躲开障碍、朝玩家靠近等）。
        private Vector2 FindDesiredFoot(int side, int leg, float moveDir)
        {
            float sideSign = side == 0 ? -1f : 1f;

            float baseOut = StandingHalfWidthPxScaled - 18f;
            float fan = leg switch
            {
                0 => 18f,
                1 => 0f,
                2 => -18f,
                _ => 0f
            };

            float lead = StepLeadScaled * (leg switch
            {
                0 => 1.10f,
                1 => 1.00f,
                2 => 0.90f,
                _ => 1.00f
            });

            float footX = NPC.Center.X + sideSign * (baseOut + fan) + moveDir * lead;

            float castStartY = NPC.position.Y + NPC.height + 40f;
            Vector2 start = new Vector2(footX, castStartY);
            float legReach = GetLegReach(leg);
            return FindFootPoint(start, Vector2.UnitY, legReach + ClearancePxScaled + 120f);
        }

        // 智能落脚点：在模板落脚点附近搜索一个更合理的点（更平、无阻挡、更接近目标区间）。
        private Vector2 FindDesiredFootSmart(int side, int leg, float moveDir, Player target)
        {
            float sideSign = side == 0 ? -1f : 1f;
            int index = Index(side, leg);

            float baseOut = StandingHalfWidthPxScaled - 18f;
            float fan = leg switch
            {
                0 => 18f,
                1 => 0f,
                2 => -18f,
                _ => 0f
            };

            float lead = StepLeadScaled * (leg switch
            {
                0 => 1.10f,
                1 => 1.00f,
                2 => 0.90f,
                _ => 1.00f
            });

            float predict = NPC.velocity.X * _stepPredictFrames;
            float baseX = NPC.Center.X + sideSign * (baseOut + fan) + moveDir * lead + predict;
            float castStartY = NPC.position.Y + NPC.height + 40f;
            Vector2 hip = GetHipWorld(side, leg);
            float targetOut = baseOut + fan;
            float legReach = GetLegReach(leg);
            float boneSum = MathF.Max(4f, legReach - LegReachMargin);
            float strideRange = MathHelper.Clamp(boneSum * 0.55f, 90f, 260f) * GetStepDistanceScale(leg);
            float referenceY = _supportInitialized ? _smoothedSupportGroundY : (NPC.position.Y + NPC.height + ClearancePxScaled);

            float maxDrop = 112f;
            if (target != null && target.Center.Y > NPC.Center.Y + 160f)
                maxDrop = 360f;

            float minOut = MathF.Max(18f, targetOut * 0.35f);

            Vector2 bestFoot = default;
            float bestScore = float.NegativeInfinity;

            for (int pass = 0; pass < 2; pass++)
            {
                float passMaxDrop = pass == 0 ? maxDrop : float.PositiveInfinity;
                float passMinOut = pass == 0 ? minOut : 6f;

                int seed = (NPC.whoAmI + 1) * 1000003 + (index + 1) * 9176 + (_stepId[index] + 1) * 1013 + pass * 70001;
                const int samples = 11;

                for (int i = 0; i < samples; i++)
                {
                    float u = samples <= 1 ? 0f : (i / (samples - 1f)) * 2f - 1f;
                    float jitter = HashToSignedUnit(seed + i * 199);
                    float x = baseX + u * strideRange + jitter * 14f;

                    float outward = (x - NPC.Center.X) * sideSign;
                    if (outward < passMinOut)
                        continue;

                    Vector2 start = new Vector2(x, castStartY);
                    Vector2 foot = FindFootPoint(start, Vector2.UnitY, legReach + ClearancePxScaled + 200f);

                    if (foot.Y > referenceY + passMaxDrop)
                        continue;

                    if (!IsFootSpaceClear(foot))
                        continue;

                    float reach = Vector2.Distance(hip, foot);

                    float score = 0f;
                    score += -MathF.Abs(outward - targetOut) * 0.030f;
                    score += (castStartY - foot.Y) * 0.0038f;
                    score += -MathF.Abs(x - baseX) * 0.010f;

                    float minComfort = boneSum * 0.72f;
                    float sweet = boneSum * 0.84f;
                    score += -MathF.Max(0f, minComfort - reach) * 0.22f;
                    score += -MathF.Abs(reach - sweet) * 0.020f;
                    score += -MathF.Max(0f, reach - boneSum * 0.98f) * 0.28f;

                    if (_legsInitialized)
                        score += -MathF.Abs(x - _footWorld[index].X) * 0.0034f;

                    if (_legsInitialized)
                    {
                        float minDist = float.PositiveInfinity;
                        for (int l = 0; l < LegsPerSide; l++)
                        {
                            if (l == leg)
                                continue;
                            int other = Index(side, l);
                            minDist = MathF.Min(minDist, Vector2.Distance(_footWorld[other], foot));
                        }
                        if (!float.IsPositiveInfinity(minDist))
                            score += MathF.Min(minDist, 110f) * 0.0060f;
                    }

                    if (score > bestScore)
                    {
                        bestScore = score;
                        bestFoot = foot;
                    }
                }

                if (!float.IsNegativeInfinity(bestScore))
                    break;
            }

            if (float.IsNegativeInfinity(bestScore))
            {
                if (_legsInitialized)
                    return _footWorld[index];
                return FindDesiredFoot(side, leg, moveDir);
            }

            return bestFoot;
        }

        // 判断足端周围是否“有空间落脚”（避免把脚插进实心方块里）。
        private static bool IsFootSpaceClear(Vector2 footWorld)
        {
            if (Collision.SolidCollision(footWorld + new Vector2(-4f, -8f), 8, 10))
                return false;
            if (Collision.SolidCollision(footWorld + new Vector2(-3f, -18f), 6, 10))
                return false;
            return true;
        }

        // 站立/校正用：保持当前 X 不变，把脚点投影回最近的可站立地表（只修正 Y，避免“脚随身体平移”）。
        // 返回 false 表示在可达距离内没找到可用地面（例如踩空/离地）。
        private bool TryProjectFootToGroundAtCurrentX(int leg, int index)
        {
            Vector2 foot = _footWorld[index];
            float legReach = GetLegReach(leg);
            float maxDist = legReach + ClearancePxScaled + 220f;
            float castStartY = NPC.position.Y + NPC.height + 40f;
            castStartY = MathF.Min(castStartY, foot.Y - 40f);
            Vector2 start = new Vector2(foot.X, castStartY);
            Vector2 grounded = FindFootPoint(start, Vector2.UnitY, maxDist);

            float endY = castStartY + maxDist;
            bool hitGround = grounded.Y < endY - 0.5f;
            if (!hitGround)
                return false;

            if (!IsFootSpaceClear(grounded))
                return false;

            _footWorld[index] = new Vector2(foot.X, grounded.Y);
            return true;
        }

        // 将整数种子映射为 [-1, 1] 的伪随机值（用于给不同腿一点点随机扰动）。
        private static float HashToSignedUnit(int seed)
        {
            unchecked
            {
                uint x = (uint)seed;
                x ^= x >> 16;
                x *= 0x7feb352d;
                x ^= x >> 15;
                x *= 0x846ca68b;
                x ^= x >> 16;
                return (x / (float)uint.MaxValue) * 2f - 1f;
            }
        }

        // Tripod 步态分组：把 6 条腿分成 A/B 两组交替抬起（保证任何时候至少三点支撑）。
        private bool IsAnyLegStepping()
        {
            for (int i = 0; i < LegCount; i++)
            {
                if (_stepping[i])
                    return true;
            }
            return false;
        }

        // 当前时刻是否轮到某个 tripod 组“允许抬腿”。
        private void StartStep(int index, Vector2 toWorld)
        {
            _stepping[index] = true;
            _stepFromWorld[index] = _footWorld[index];
            _stepToWorld[index] = toWorld;
            _stepProgress[index] = 0f;
            _stepId[index]++;
        }

        // 某 tripod 组是否已经有腿在抬起（用于避免同组同时抬多条导致支撑不足）。
        private static int GetWaveLegIndex(int side, int group, float moveDir)
        {
            group = Math.Clamp(group, 0, LegsPerSide - 1);
            bool movingRight = moveDir >= 0f;

            if (movingRight)
                return side == 0 ? (LegsPerSide - 1 - group) : group;

            return side == 0 ? group : (LegsPerSide - 1 - group);
        }

        private bool TryStartWalkWaveGroupStep(float moveDir)
        {
            int group = Math.Clamp(_walkWaveGroup, 0, LegsPerSide - 1);

            int leftLeg = GetWaveLegIndex(side: 0, group, moveDir);
            int rightLeg = GetWaveLegIndex(side: 1, group, moveDir);
            int leftIndex = Index(0, leftLeg);
            int rightIndex = Index(1, rightLeg);

            if (_stepCooldown[leftIndex] > 0 || _stepCooldown[rightIndex] > 0)
                return false;

            float distL = Vector2.Distance(_footWorld[leftIndex], _desiredFootWorld[leftIndex]);
            float distR = Vector2.Distance(_footWorld[rightIndex], _desiredFootWorld[rightIndex]);
            float distMax = MathF.Max(distL, distR);

            float triggerDist = GetStepTriggerDistance(group);
            float emergencyDist = GetStepEmergencyDistance(group);
            if (distMax < triggerDist && distMax < emergencyDist)
                return false;

            StartStep(leftIndex, _desiredFootWorld[leftIndex]);
            StartStep(rightIndex, _desiredFootWorld[rightIndex]);
            _walkWaveGroup = (group + 1) % LegsPerSide;
            return true;
        }

        private bool TryStartEmergencyStep()
        {
            int bestIndex = -1;
            float bestOver = 0f;

            for (int side = 0; side < SideCount; side++)
            {
                for (int leg = 0; leg < LegsPerSide; leg++)
                {
                    int index = Index(side, leg);
                    if (_stepping[index] || _stepCooldown[index] > 0)
                        continue;

                    float dist = Vector2.Distance(_footWorld[index], _desiredFootWorld[index]);
                    float emergencyDist = GetStepEmergencyDistance(leg);
                    float over = dist - emergencyDist;
                    if (over <= 0f)
                        continue;

                    if (bestIndex < 0 || over > bestOver)
                    {
                        bestIndex = index;
                        bestOver = over;
                    }
                }
            }

            if (bestIndex < 0)
                return false;

            StartStep(bestIndex, _desiredFootWorld[bestIndex]);
            return true;
        }

        // 计算步进冷却帧数：速度越快、支撑越足，冷却越短（步频更高）。
        private int GetStepCooldownFrames()
        {
            float frames = MathHelper.Lerp(14f, 7f, _gaitSpeed01);
            if (CurrentState != AIState.Chasing)
                frames *= 1.25f;
            return (int)Math.Clamp(MathF.Round(frames), 6f, 20f);
        }

        // 根据当前速度/支撑度/技能覆盖，更新步态参数（步频、抬腿高度、前探量等）。
        private void UpdateGaitParameters()
        {
            float absVx = MathF.Abs(NPC.velocity.X);
            _gaitSpeed01 = MathHelper.Clamp(absVx / MathF.Max(0.01f, MoveMaxSpeedFar), 0f, 1f);

            float chaseScale = CurrentState == AIState.Chasing ? 1.00f : 0.85f;

            _gaitPhaseSpeed = MathHelper.Lerp(0.55f, 1.65f, _gaitSpeed01) * chaseScale;
            _stepSpeed = MathHelper.Lerp(0.055f, 0.115f, _gaitSpeed01) * chaseScale;
            _stepLift = MathHelper.Lerp(18f, 30f, _gaitSpeed01) * chaseScale;
            _stepLead = MathHelper.Lerp(10f, 24f, _gaitSpeed01) * chaseScale;
            _stepPredictFrames = MathHelper.Lerp(8f, 20f, _gaitSpeed01) * chaseScale;
        }

        // 触发步进的距离阈值：当“当前足端”与“理想落脚点”的距离超过此值，就尝试抬腿。
        private float GetStepTriggerDistance(int leg)       
        {
            float t = leg / (float)(LegsPerSide - 1);       
            return StepTriggerDistanceBase + MathHelper.Lerp(0f, 24f, t);
        }

        // 紧急步进阈值：距离过大时不再等待 tripod 相位，强制抬腿追上（用于防止拖拽/拉断）。
        private float GetStepEmergencyDistance(int leg)
        {
            float t = leg / (float)(LegsPerSide - 1);
            return StepEmergencyDistanceBase + MathHelper.Lerp(0f, 28f, t);
        }

        // 落脚点的“外张”程度：不同腿序号给不同侧向偏移，让站姿更像多足生物。
        private float GetSwingOut(int leg) => (leg switch
        {
            0 => 40f,
            1 => 30f,
            2 => 34f,
            _ => 32f
        });

        // 不同腿序号的步幅缩放：中间腿通常更稳，前后腿更负责探路/推进。
        private static float GetStepDistanceScale(int leg) => leg switch
        {
            0 => 1.15f,
            1 => 1.00f,
            2 => 0.90f,
            _ => 1.00f
        };

        // 计算当前帧抬腿高度：速度更快时抬得更高，跨越台阶更稳定；落地恢复/技能期间会降低。
        private float GetStepLiftAmount()
        {
            if (!_legsInitialized)
                return 0f;

            float sum = 0f;
            int count = 0;
            for (int i = 0; i < LegCount; i++)
            {
                if (_stepping[i])
                {
                    sum += MathF.Sin(MathHelper.Pi * _stepProgress[i]);
                    count++;
                }
            }

            if (count <= 0)
                return 0f;
            return sum / count;
        }

        // 标准 smoothstep：t∈[0,1]，输出在两端速度为 0，用于抬腿插值更柔和。
        private static float SmoothStep(float t) => t * t * (3f - 2f * t);

        // 三次缓入：用于把某些参数的变化集中到后段（例如抬腿初期更慢、落脚更干脆）。
        private static float EaseInCubic(float t)
        {
            t = MathHelper.Clamp(t, 0f, 1f);
            return t * t * t;
        }

        // 沿 dir 从 startWorld 出发做“找地”扫描：遇到实心块/可站立表面则返回该点。
        // 用于落脚点/喷射落点等需要从空中往下“投影到地面”的场景。
        private static Vector2 FindFootPoint(Vector2 startWorld, Vector2 dir, float maxDist)
        {
            // 对齐原型：按 tile 扫描地表，并计算斜坡/半砖精确表面高度
            if (dir.Y <= 0f)
                return startWorld + dir * maxDist;

            float xWorld = startWorld.X;
            int tileX = (int)(xWorld / 16f);
            if (tileX < 0 || tileX >= Main.maxTilesX)
                return startWorld + dir * maxDist;

            int startTileY = Math.Clamp((int)(startWorld.Y / 16f), 0, Main.maxTilesY - 1);
            int maxTiles = (int)(maxDist / 16f) + 8;
            int endTileY = Math.Min(Main.maxTilesY - 1, startTileY + maxTiles);

            float localX = MathHelper.Clamp(xWorld - tileX * 16f, 0f, 15f);

            for (int tileY = startTileY; tileY <= endTileY; tileY++)
            {
                Tile tile = Framing.GetTileSafely(tileX, tileY);
                if (!tile.HasUnactuatedTile)
                    continue;

                int type = tile.TileType;
                bool isSolid = Main.tileSolid[type];
                bool isTopSolid = Main.tileSolidTop[type];
                if (!isSolid && !isTopSolid)
                    continue;

                float surfaceY = tileY * 16f;
                if (tile.IsHalfBlock)
                    surfaceY += 8f;

                if (isSolid)
                {
                    switch (tile.Slope)
                    {
                        case SlopeType.SlopeDownRight:
                        case SlopeType.SlopeUpLeft:
                            surfaceY += localX;
                            break;
                        case SlopeType.SlopeDownLeft:
                        case SlopeType.SlopeUpRight:
                            surfaceY += 15f - localX;
                            break;
                    }
                }

                // 让脚点略高于表面，避免被 IsFootSpaceClear 判定为嵌入
                return new Vector2(xWorld, surfaceY - 2f);
            }

            return startWorld + dir * maxDist;
        }

        // 自定义绘制：先画腿，再画身体/手臂等（身体与腿是分离贴图与 IK 计算）。
        // 返回 false 表示由本方法完全接管绘制。
        public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
        {
            UpdateDebugHotkeys();

            Texture2D bodyTex = TextureAssets.Npc[Type].Value;
            Texture2D thighTex = ModContent.Request<Texture2D>("Luxcinder/Content/Items/BOSS_Booty/FleshSacrificeFang/BloodthirstyBlade").Value;
            Texture2D shinTex = ModContent.Request<Texture2D>("Luxcinder/Content/Items/BOSS_Booty/FleshSacrificeFang/BloodInvokingBoneStaff").Value;
            Texture2D shieldTex = ModContent.Request<Texture2D>("Luxcinder/Content/Items/BOSS_Booty/FleshSacrificeFang/BloodiedBoneBow").Value;
            Texture2D daggerTex = ModContent.Request<Texture2D>("Luxcinder/Content/Items/BOSS_Booty/FleshSacrificeFang/WickedBloodDagger").Value;

            float lift = GetStepLiftAmount();
            Vector2 drawCenterWorld = GetVisualBodyCenterWorld() - Vector2.UnitY * (lift * 2.0f);

            DrawLegSide(spriteBatch, thighTex, shinTex, screenPos, side: 0, drawColor);
            DrawLegSide(spriteBatch, thighTex, shinTex, screenPos, side: 1, drawColor);

            Rectangle frame = NPC.frame;
            if (frame.Width <= 0 || frame.Height <= 0)
                frame = bodyTex.Frame(1, Main.npcFrameCount[Type], 0, 0);
            Vector2 origin = new Vector2(frame.Width * 0.5f, frame.Height * 0.5f);
            Main.EntitySpriteDraw(bodyTex, drawCenterWorld - screenPos, frame, drawColor, NPC.rotation, origin, BodyScale, SpriteEffects.None, 0);

            DrawArmsAndShields(spriteBatch, daggerTex, shieldTex, screenPos, drawColor);
            DrawDebugShieldSweep(spriteBatch, screenPos);

            return false;
        }

        // Debug：处理热键切换（例如开关盾击扫掠的可视化）。
        private static void UpdateDebugHotkeys()
        {
            if (Main.dedServ || Main.gameMenu)
                return;

            // PreDraw 可能被多次调用；同 tick 内只处理一次按键边沿。
            if (_debugHotkeyProcessedUpdate == Main.GameUpdateCount)
                return;
            _debugHotkeyProcessedUpdate = Main.GameUpdateCount;

            if (Main.keyState.IsKeyDown(Keys.F9) && !Main.oldKeyState.IsKeyDown(Keys.F9))
            {
                DebugShieldSweepEnabled = !DebugShieldSweepEnabled;
                Main.NewText($"[F9] Fang Shield Debug: {(DebugShieldSweepEnabled ? "ON" : "OFF")}", 220, 220, 80);
            }
        }

        // Debug：绘制盾击扫掠扇形与若干关键点，便于调参（角度/半径/中心）。
        private void DrawDebugShieldSweep(SpriteBatch spriteBatch, Vector2 screenPos)
        {
            if (Main.dedServ)
                return;

            if (!DebugShieldSweepEnabled)
                return;

            if (CurrentState != AIState.Slashing)
                return;

            Texture2D pixel = TextureAssets.MagicPixel.Value;
            int hand = AttackHand;

            int current = Math.Clamp(StateTimer, 0, SlashActiveTicks);
            const int samples = 18;

            // B：黄色扫过留下红色痕迹（从 0 到当前计时逐步展开，而不是全包络静态）。
            Color trail = new Color(255, 70, 70, 90);
            for (int i = 0; i <= samples; i++)
            {
                int t = (int)MathF.Round((i / (float)samples) * current);
                ShieldHitObb obb = EvaluateShieldHitObb(hand, AIState.Slashing, t);
                GetShieldHitObbCorners(obb, out Vector2 p0, out Vector2 p1, out Vector2 p2, out Vector2 p3);
                DrawLine(spriteBatch, pixel, p0 - screenPos, p1 - screenPos, 2f, trail);
                DrawLine(spriteBatch, pixel, p1 - screenPos, p2 - screenPos, 2f, trail);
                DrawLine(spriteBatch, pixel, p2 - screenPos, p3 - screenPos, 2f, trail);
                DrawLine(spriteBatch, pixel, p3 - screenPos, p0 - screenPos, 2f, trail);
            }

            // 当前命中盒（黄色）
            Color curC = new Color(255, 235, 80, 220);
            ShieldHitObb cur = EvaluateShieldHitObb(hand, AIState.Slashing, current);
            GetShieldHitObbCorners(cur, out Vector2 c0, out Vector2 c1, out Vector2 c2, out Vector2 c3);
            DrawLine(spriteBatch, pixel, c0 - screenPos, c1 - screenPos, 3f, curC);
            DrawLine(spriteBatch, pixel, c1 - screenPos, c2 - screenPos, 3f, curC);
            DrawLine(spriteBatch, pixel, c2 - screenPos, c3 - screenPos, 3f, curC);
            DrawLine(spriteBatch, pixel, c3 - screenPos, c0 - screenPos, 3f, curC);
        }

        // 用 1x1 像素贴图画一条线段（调试用）。
        private static void DrawLine(SpriteBatch sb, Texture2D pixel, Vector2 from, Vector2 to, float thickness, Color color)
        {
            Vector2 delta = to - from;
            float length = delta.Length();
            if (length <= 0.001f)
                return;

            float rotation = delta.ToRotation();
            Vector2 center = (from + to) * 0.5f;
            sb.Draw(pixel, center, new Rectangle(0, 0, 1, 1), color, rotation, new Vector2(0.5f, 0.5f), new Vector2(length, thickness), SpriteEffects.None, 0f);
        }

        // 绘制某一侧的所有腿（side=0 左 / 1 右）：先根据足端与髋点做 IK 解算，再按景深绘制大腿/小腿。
        private void DrawLegSide(SpriteBatch spriteBatch, Texture2D thighTex, Texture2D shinTex, Vector2 screenPos, int side, Color drawColor)
        {
            float sideSign = side == 0 ? -1f : 1f;
            bool flipX = side == 0;
            const float thighThicknessScale = 1.12f;
            const float shinThicknessScale = 0.90f;
            bool shinFlipX = !flipX;

            // 贴图锚点：用户提供的是“左下为原点、Y 向上”的偏移描述，需要换算到 XNA 的“左上原点、Y 向下”
            Vector2 ThighHipTex() => new Vector2(thighTex.Width, 0f); // 右上角（髋端）
            Vector2 ThighKneeTex() => TexFromBottomLeft(thighTex, new Vector2(4f, 4f)); // 左下 + (4,4)
            Vector2 ShinKneeTex() => TexFromBottomLeft(shinTex, new Vector2(shinTex.Width - 6f, shinTex.Height - 16f)); // 右上 + (-6,-16)
            Vector2 ShinFootTex() => new Vector2(0f, shinTex.Height); // 左下角（足端）

            Player target = Main.player[NPC.target];
            for (int leg = LegsPerSide - 1; leg >= 0; leg--)
            {
                int index = Index(side, leg);
                Vector2 hipWorld = GetHipWorldVisual(side, leg);
                Vector2 footWorld = _legsInitialized ? _footWorld[index] : FindDesiredFootSmart(side, leg, moveDir: 1f, target);

                float depth = GetLegDepthFactor(leg);
                Color legColor = drawColor * depth;

                float upperScale = GetLegUpperScale(leg);
                float lowerScale = GetLegLowerScale(leg);

                SolveTwoBoneIKOutward(hipWorld, footWorld, LegUpperLengthScaled * upperScale, LegLowerLengthScaled * lowerScale, NPC.Center.X, sideSign, out Vector2 kneeWorld);

                DrawAnchoredSegment(spriteBatch, thighTex, screenPos, hipWorld, kneeWorld, ThighHipTex(), ThighKneeTex(), flipX, legColor, thighThicknessScale);
                DrawAnchoredSegment(spriteBatch, shinTex, screenPos, kneeWorld, footWorld, ShinKneeTex(), ShinFootTex(), shinFlipX, legColor, shinThicknessScale);
            }
        }

        // 贴图坐标工具：把“以左下为原点”的坐标转成 XNA 的“以左上为原点”的 UV/像素坐标。
        private static Vector2 TexFromBottomLeft(Texture2D tex, Vector2 bottomLeftSpace)
        {
            return new Vector2(bottomLeftSpace.X, tex.Height - bottomLeftSpace.Y);
        }

        // 绘制“锚定段”：把贴图上的 (texA->texB) 映射到世界空间的 (worldA->worldB)，允许通过 scale/rotation 适配。
        // 用于绘制腿部骨骼贴图（大腿/小腿）并保持端点对齐。
        private static void DrawAnchoredSegment(SpriteBatch sb, Texture2D tex, Vector2 screenPos, Vector2 worldA, Vector2 worldB, Vector2 texA, Vector2 texB, bool flipX, Color color, float thicknessScale = 1f)
        {
            Vector2 worldDelta = worldB - worldA;
            float worldLen = worldDelta.Length();
            if (worldLen <= 0.001f)
                return;

            float w = tex.Width;
            Vector2 origin = texA;
            Vector2 texDelta = texB - texA;
            if (flipX)
            {
                // SpriteEffects.FlipHorizontally 会在绘制时把纹理坐标做镜像：
                // - 原点需要镜像到 (w - x)，才能让“逻辑锚点 texA”仍落在 worldA
                // - 但用于求朝向的 texDelta 也要同步镜像，否则会出现“关节对不齐/左右段朝向相反”
                origin.X = w - origin.X;
                texDelta.X = -texDelta.X;
            }

            float texLen = texDelta.Length();
            if (texLen <= 0.001f)
                return;

            thicknessScale = MathHelper.Clamp(thicknessScale, 0.75f, 1.30f);

            // 非均匀缩放：调节“粗细”但保证端点仍能对齐
            Vector2 scale;
            float dx = texDelta.X;
            float dy = texDelta.Y;
            float sy = thicknessScale;
            float absDx = MathF.Abs(dx);
            float absDy = MathF.Abs(dy);
            if (absDx < 0.001f || absDy < 0.001f)
            {
                float s = worldLen / texLen;
                scale = new Vector2(s, s);
            }
            else
            {
                float maxSy = (worldLen / absDy) * 0.999f;
                if (sy > maxSy)
                    sy = maxSy;

                float term = worldLen * worldLen - (sy * dy) * (sy * dy);
                if (term <= 0.0001f)
                {
                    float s = worldLen / texLen;
                    scale = new Vector2(s, s);
                }
                else
                {
                    float sx = MathF.Sqrt(term) / absDx;
                    scale = new Vector2(sx, sy);
                }
            }

            Vector2 scaledDelta = new Vector2(scale.X * dx, scale.Y * dy);
            float rotation = worldDelta.ToRotation() - scaledDelta.ToRotation();
            SpriteEffects fx = flipX ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
            sb.Draw(tex, worldA - screenPos, null, color, rotation, origin, scale, fx, 0f);
        }

        // 角度 -> 单位向量（cos, sin）。
        private static Vector2 RotVec(float angle) => new Vector2(MathF.Cos(angle), MathF.Sin(angle));

        // 三次缓出：用于让插值在末尾更慢、更“收”。
        private static float EaseOutCubic(float t)
        {
            t = MathHelper.Clamp(t, 0f, 1f);
            float u = 1f - t;
            return 1f - u * u * u;
        }

        // 二段 IK（髋-膝-足）：返回“向身体外侧弯曲”的那一个膝盖解。
        // 说明：二段 IK 通常有两个对称解（膝盖向左/向右），此处根据 bodyCenterX 与 sideSign 选外侧。
        private static void SolveTwoBoneIKOutward(Vector2 hip, Vector2 foot, float upperLen, float lowerLen, float bodyCenterX, float sideSign, out Vector2 knee)
        {
            SolveTwoBoneIKBoth(hip, foot, upperLen, lowerLen, out Vector2 kneeA, out Vector2 kneeB);

            float scoreA = (kneeA.X - bodyCenterX) * sideSign;
            float scoreB = (kneeB.X - bodyCenterX) * sideSign;

            knee = scoreA >= scoreB ? kneeA : kneeB;
        }

        // 二段 IK：同时求出两个膝盖解（kneeA/kneeB），由 SolveTwoBoneIKOutward 再做择优。
        // 会对距离做 clamp，防止超过最大伸展或折叠到不可用姿态（受 MaxKneeAngleDegrees 限制）。
        private static void SolveTwoBoneIKBoth(Vector2 hip, Vector2 foot, float upperLen, float lowerLen, out Vector2 kneeA, out Vector2 kneeB)
        {
            Vector2 toTarget = foot - hip;
            float dist = toTarget.Length();
            if (dist < 0.001f)
            {
                kneeA = hip;
                kneeB = hip;
                return;
            }

            float maxByAngle = GetMaxDistForKneeAngle(upperLen, lowerLen, MathHelper.ToRadians(MaxKneeAngleDegrees)) - 0.001f;
            float max = MathF.Min(upperLen + lowerLen - 0.001f, maxByAngle);
            float min = MathF.Abs(upperLen - lowerLen) + 0.001f;
            if (max < min + 0.001f)
                max = min + 0.001f;
            dist = MathHelper.Clamp(dist, min, max);

            Vector2 dir = toTarget / toTarget.Length();
            float baseAngle = dir.ToRotation();

            float cos = (upperLen * upperLen + dist * dist - lowerLen * lowerLen) / (2f * upperLen * dist);
            cos = MathHelper.Clamp(cos, -1f, 1f);
            float ang = MathF.Acos(cos);

            float kneeAngleA = baseAngle + ang;
            float kneeAngleB = baseAngle - ang;

            kneeA = hip + new Vector2(MathF.Cos(kneeAngleA), MathF.Sin(kneeAngleA)) * upperLen;
            kneeB = hip + new Vector2(MathF.Cos(kneeAngleB), MathF.Sin(kneeAngleB)) * upperLen;
        }

        // 在给定“膝盖角度上限”的情况下，腿端点可达到的最大髋-足距离。
        // kneeAngleRad 越小（更折），允许的最大距离越短。
        private static float GetMaxDistForKneeAngle(float upperLen, float lowerLen, float kneeAngleRad)
        {
            float cos = MathF.Cos(MathHelper.Clamp(kneeAngleRad, 0.001f, MathHelper.Pi - 0.001f));
            float d2 = upperLen * upperLen + lowerLen * lowerLen - 2f * upperLen * lowerLen * cos;
            return MathF.Sqrt(MathF.Max(0.001f, d2));
        }

        #endregion

        public override void OnKill()
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
                return;

            LuxcinderWorld.downedFleshSacrificedFang = true;

            // 阶段 4 对话里提到的“古老吊坠”：由 Boss 掉落，后续去微光湖净化并归还。
            Item.NewItem(NPC.GetSource_Loot(), NPC.getRect(), ModContent.ItemType<Lostancientpendant>(), 1);

            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.WorldData);
        }

        #region 工具

        // 以“加速/减速不同速率”的方式把 current 推向 target。
        // - 若同向且需要加速，则用 accel；否则用 decel（更快刹车）。
        // - 常用于速度/角度等逐帧收敛，避免直接赋值造成抖动。
        private static float Approach(float current, float target, float accel, float decel)
        {
            if (current == target)
                return target;

            accel = MathF.Max(0f, accel);
            decel = MathF.Max(0f, decel);

            float delta = target - current;
            float absDelta = MathF.Abs(delta);
            if (absDelta <= 0.00001f)
                return target;

            bool currentIsZero = MathF.Abs(current) <= 0.00001f;
            bool sameDir = !currentIsZero && MathF.Sign(current) == MathF.Sign(target) && MathF.Abs(target) > 0.00001f;
            float step = (currentIsZero || (sameDir && MathF.Abs(target) > MathF.Abs(current))) ? accel : decel;
            if (step <= 0.00001f)
                return current;

            if (absDelta <= step)
                return target;

            return current + MathF.Sign(delta) * step;
        }

        #endregion
    }
}
