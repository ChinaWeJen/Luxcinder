using System;
using Luxcinder.Common;
using Luxcinder.Content.Projectiles.Bosses.FleshSacrificedFang;
using Luxcinder.Core.BehaviorTree;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang
{
    [AutoloadBossHead]
    public class FleshSacrificedFang : ModNPC
    {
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
        private const string TuneKey = "NPC/FleshSacrificedFang/";
        private static readonly TunableFloat Tune_MoveMaxSpeedMph = LuxTuning.Float(TuneKey + "MoveMaxSpeedMph", 22f, min: 0f, max: 250f, note: "水平追击最大速度（mph）");
        private static readonly TunableFloat Tune_MoveMaxSpeedFarMph = LuxTuning.Float(TuneKey + "MoveMaxSpeedFarMph", 50f, min: 0f, max: 400f, note: "远距离水平追击最大速度（mph）");
        private static readonly TunableFloat Tune_MoveAcceleration = LuxTuning.Float(TuneKey + "MoveAcceleration", 0.10f, min: 0f, max: 5f);
        private static readonly TunableFloat Tune_MoveDeceleration = LuxTuning.Float(TuneKey + "MoveDeceleration", 1.0f, min: 0f, max: 20f);
        private static readonly TunableFloat Tune_MoveDistanceToSpeedFactor = LuxTuning.Float(TuneKey + "MoveDistanceToSpeedFactor", 0.0075f, min: 0f, max: 0.2f, note: "px -> speed");
        private static readonly TunableFloat Tune_MoveAccelerationFarBonus = LuxTuning.Float(TuneKey + "MoveAccelerationFarBonus", 0.15f, min: 0f, max: 10f);
        private static readonly TunableFloat Tune_MoveDecelerationFarBonus = LuxTuning.Float(TuneKey + "MoveDecelerationFarBonus", 2.0f, min: 0f, max: 50f);

        private static float MoveMaxSpeed => Tune_MoveMaxSpeedMph.Value * MphToPxPerTick;
        private static float MoveMaxSpeedFar => Tune_MoveMaxSpeedFarMph.Value * MphToPxPerTick;
        private static float MoveAcceleration => Tune_MoveAcceleration.Value;
        private static float MoveDeceleration => Tune_MoveDeceleration.Value;
        private static float MoveDistanceToSpeedFactor => Tune_MoveDistanceToSpeedFactor.Value;
        private static float MoveAccelerationFarBonus => Tune_MoveAccelerationFarBonus.Value;
        private static float MoveDecelerationFarBonus => Tune_MoveDecelerationFarBonus.Value;

        // 身体高度跟随（弹簧）
        private static readonly TunableFloat Tune_HeightFollowStrength = LuxTuning.Float(TuneKey + "HeightFollowStrength", 0.20f, min: 0f, max: 5f);
        private static readonly TunableFloat Tune_HeightMaxSpeed = LuxTuning.Float(TuneKey + "HeightMaxSpeed", 12f, min: 0f, max: 80f);
        private static float HeightFollowStrength => Tune_HeightFollowStrength.Value;
        private static float HeightMaxSpeed => Tune_HeightMaxSpeed.Value;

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
        private static readonly TunableFloat Tune_StepTriggerDistanceBase = LuxTuning.Float(TuneKey + "StepTriggerDistanceBase", 48f, min: 0f, max: 400f);
        private static readonly TunableFloat Tune_StepEmergencyDistanceBase = LuxTuning.Float(TuneKey + "StepEmergencyDistanceBase", 110f, min: 0f, max: 800f);
        private static readonly TunableFloat Tune_StepSpeed = LuxTuning.Float(TuneKey + "StepSpeed", 0.075f, min: 0.001f, max: 1.0f);
        private static readonly TunableFloat Tune_StepLift = LuxTuning.Float(TuneKey + "StepLift", 22f, min: 0f, max: 200f);
        private static readonly TunableFloat Tune_StepLead = LuxTuning.Float(TuneKey + "StepLead", 18f, min: 0f, max: 200f);
        private static readonly TunableFloat Tune_StepPredictFrames = LuxTuning.Float(TuneKey + "StepPredictFrames", 14f, min: 0f, max: 120f);

        private static float StepTriggerDistanceBase => Tune_StepTriggerDistanceBase.Value;
        private static float StepEmergencyDistanceBase => Tune_StepEmergencyDistanceBase.Value;
        private static float StepSpeed => Tune_StepSpeed.Value;
        private static float StepLift => Tune_StepLift.Value;
        private static float StepLead => Tune_StepLead.Value;
        private static float StepPredictFrames => Tune_StepPredictFrames.Value;

        // 战斗
        private static readonly TunableFloat Tune_HandRadiusTiles = LuxTuning.Float(TuneKey + "HandRadiusTiles", 25f, min: 0f, max: 250f);
        private static readonly TunableFloat Tune_SlashAngleDegrees = LuxTuning.Float(TuneKey + "SlashAngleDegrees", 210f, min: 0f, max: 360f);
        private static readonly TunableInt Tune_ChaseJumpTicks = LuxTuning.Int(TuneKey + "ChaseJumpTicks", 60 * 3, min: 0, max: 60 * 60);
        private static readonly TunableInt Tune_SlashWindupTicks = LuxTuning.Int(TuneKey + "SlashWindupTicks", 90, min: 1, max: 60 * 10);
        private static readonly TunableInt Tune_SlashActiveTicks = LuxTuning.Int(TuneKey + "SlashActiveTicks", 26, min: 1, max: 60 * 10);
        private static readonly TunableInt Tune_SlashRecoverTicks = LuxTuning.Int(TuneKey + "SlashRecoverTicks", 10, min: 0, max: 60 * 10);
        private static readonly TunableInt Tune_SlashPauseTicks = LuxTuning.Int(TuneKey + "SlashPauseTicks", 120, min: 0, max: 60 * 30);
        private static readonly TunableInt Tune_AttackEnterDelayTicks = LuxTuning.Int(TuneKey + "AttackEnterDelayTicks", 10, min: 0, max: 60 * 10);
        private static readonly TunableInt Tune_AttackExitDelayTicks = LuxTuning.Int(TuneKey + "AttackExitDelayTicks", 24, min: 0, max: 60 * 10);
        private static readonly TunableFloat Tune_AttackMoveMaxSpeed = LuxTuning.Float(TuneKey + "AttackMoveMaxSpeed", 2.6f, min: 0f, max: 50f);

        private static float HandRadiusTiles => Tune_HandRadiusTiles.Value;
        private static float HandRadiusPx => HandRadiusTiles * 16f;
        private static float SlashAngleDegrees => Tune_SlashAngleDegrees.Value;
        private static int ChaseJumpTicks => Tune_ChaseJumpTicks.Value;
        private static int SlashWindupTicks => Tune_SlashWindupTicks.Value;
        private static int SlashActiveTicks => Tune_SlashActiveTicks.Value;
        private static int SlashRecoverTicks => Tune_SlashRecoverTicks.Value;
        private static int SlashPauseTicks => Tune_SlashPauseTicks.Value;
        private static int AttackEnterDelayTicks => Tune_AttackEnterDelayTicks.Value;
        private static int AttackExitDelayTicks => Tune_AttackExitDelayTicks.Value;
        private static float AttackMoveMaxSpeed => Tune_AttackMoveMaxSpeed.Value;

        // 跳跃（抛体单位：px/tick）
        private static readonly TunableFloat Tune_HopGravity = LuxTuning.Float(TuneKey + "HopGravity", 0.60f, min: 0.01f, max: 10f);
        private static readonly TunableFloat Tune_HopMaxVy = LuxTuning.Float(TuneKey + "HopMaxVy", 34f, min: 0f, max: 200f);
        private static readonly TunableFloat Tune_HopMaxVx = LuxTuning.Float(TuneKey + "HopMaxVx", 30f, min: 0f, max: 200f, note: "仅用于安全限幅");
        private static readonly TunableFloat Tune_HopAirSteerAccel = LuxTuning.Float(TuneKey + "HopAirSteerAccel", 2.10f, min: 0f, max: 50f);
        private static readonly TunableFloat Tune_PounceBaseHeightPx = LuxTuning.Float(TuneKey + "PounceBaseHeightPx", 150f, min: 0f, max: 2000f, note: "空旷：低平扑击");
        private static readonly TunableFloat Tune_PounceMaxHeightPx = LuxTuning.Float(TuneKey + "PounceMaxHeightPx", 220f, min: 0f, max: 3000f);
        private static readonly TunableFloat Tune_PounceMaxVx = LuxTuning.Float(TuneKey + "PounceMaxVx", 20f, min: 0f, max: 200f);
        private static readonly TunableFloat Tune_HighHopBaseHeightPx = LuxTuning.Float(TuneKey + "HighHopBaseHeightPx", 380f, min: 0f, max: 4000f, note: "有遮挡/高低差：高跳");
        private static readonly TunableFloat Tune_HighHopMaxHeightPx = LuxTuning.Float(TuneKey + "HighHopMaxHeightPx", 720f, min: 0f, max: 6000f);
        private static readonly TunableFloat Tune_HighHopMaxVx = LuxTuning.Float(TuneKey + "HighHopMaxVx", 17f, min: 0f, max: 200f);

        private static float HopGravity => Tune_HopGravity.Value;
        private static float HopMaxVy => Tune_HopMaxVy.Value;
        private static float HopMaxVx => Tune_HopMaxVx.Value;
        private static float HopAirSteerAccel => Tune_HopAirSteerAccel.Value;
        private static float PounceBaseHeightPx => Tune_PounceBaseHeightPx.Value;
        private static float PounceMaxHeightPx => Tune_PounceMaxHeightPx.Value;
        private static float PounceMaxVx => Tune_PounceMaxVx.Value;
        private static float HighHopBaseHeightPx => Tune_HighHopBaseHeightPx.Value;
        private static float HighHopMaxHeightPx => Tune_HighHopMaxHeightPx.Value;
        private static float HighHopMaxVx => Tune_HighHopMaxVx.Value;

        // 追击喷射（去心邻域，以 Boss 为中心）
        private static readonly TunableFloat Tune_ShootFanDegrees = LuxTuning.Float(TuneKey + "ShootFanDegrees", 90f, min: 0f, max: 360f);
        private static readonly TunableFloat Tune_ShootNotchDegrees = LuxTuning.Float(TuneKey + "ShootNotchDegrees", 30f, min: 0f, max: 360f);
        private static readonly TunableFloat Tune_ShootMinRadiusPx = LuxTuning.Float(TuneKey + "ShootMinRadiusPx", 144f, min: 0f, max: 4000f);
        private static readonly TunableFloat Tune_ShootMaxRadiusPx = LuxTuning.Float(TuneKey + "ShootMaxRadiusPx", 960f, min: 0f, max: 8000f);

        private static float ShootFanDegrees => Tune_ShootFanDegrees.Value;
        private static float ShootNotchDegrees => Tune_ShootNotchDegrees.Value;
        private static float ShootMinRadiusPx => Tune_ShootMinRadiusPx.Value;
        private static float ShootMaxRadiusPx => Tune_ShootMaxRadiusPx.Value;

        // 喷射弹道解算模式：
        // - true：只约束“落点区间”（去心邻域），用飞行时间反推初速度（更稳定，避免无解兜底导致落点漂移）
        // - false：约束“发射角扇形”，再反推速度（更接近“上方扇形喷射”的设想）
        private static readonly TunableBool Tune_SpraySolveByLandingRange = LuxTuning.Bool(TuneKey + "SpraySolveByLandingRange", false);
        private static bool SpraySolveByLandingRange => Tune_SpraySolveByLandingRange.Value;

        // SpraySolveByLandingRange 下使用：飞行时间窗口（tick）
        private static readonly TunableFloat Tune_SprayFlightTimeMinTicks = LuxTuning.Float(TuneKey + "SprayFlightTimeMinTicks", 26f, min: 1f, max: 600f);
        private static readonly TunableFloat Tune_SprayFlightTimeMaxTicks = LuxTuning.Float(TuneKey + "SprayFlightTimeMaxTicks", 62f, min: 1f, max: 600f);
        private static readonly TunableInt Tune_SprayShotsPerBurst = LuxTuning.Int(TuneKey + "SprayShotsPerBurst", 12, min: 0, max: 200);
        private static readonly TunableInt Tune_SprayBurstCooldownTicks = LuxTuning.Int(TuneKey + "SprayBurstCooldownTicks", 4, min: 0, max: 60);
        private static readonly TunableFloat Tune_SprayGroundCastUpOffsetPx = LuxTuning.Float(TuneKey + "SprayGroundCastUpOffsetPx", 32f, min: 0f, max: 2000f);
        private static readonly TunableFloat Tune_SprayGroundCastExtraDistPx = LuxTuning.Float(TuneKey + "SprayGroundCastExtraDistPx", 520f, min: 0f, max: 10000f);
        private static readonly TunableFloat Tune_SpraySpawnYOffsetBodyFactor = LuxTuning.Float(TuneKey + "SpraySpawnYOffsetBodyFactor", 0.45f, min: -2f, max: 2f);
        private static readonly TunableFloat Tune_SprayMinDxPx = LuxTuning.Float(TuneKey + "SprayMinDxPx", 10f, min: 0f, max: 2000f);
        private static readonly TunableFloat Tune_SprayAngleMinDegrees = LuxTuning.Float(TuneKey + "SprayAngleMinDegrees", 10f, min: 0f, max: 90f);
        private static readonly TunableFloat Tune_SprayAngleMaxDegrees = LuxTuning.Float(TuneKey + "SprayAngleMaxDegrees", 80f, min: 0f, max: 89.99f);
        private static readonly TunableFloat Tune_SprayDefaultSpeed = LuxTuning.Float(TuneKey + "SprayDefaultSpeed", 14f, min: 0f, max: 200f);
        private static readonly TunableFloat Tune_SprayMinSpeed = LuxTuning.Float(TuneKey + "SprayMinSpeed", 9f, min: 0f, max: 200f);
        private static readonly TunableFloat Tune_SprayMaxSpeed = LuxTuning.Float(TuneKey + "SprayMaxSpeed", 22f, min: 0f, max: 400f);
        private static readonly TunableInt Tune_SprayDamageDivisor = LuxTuning.Int(TuneKey + "SprayDamageDivisor", 3, min: 1, max: 1000);
        private static readonly TunableFloat Tune_SprayKnockback = LuxTuning.Float(TuneKey + "SprayKnockback", 2f, min: 0f, max: 100f);

        private static float SprayFlightTimeMinTicks => Tune_SprayFlightTimeMinTicks.Value;
        private static float SprayFlightTimeMaxTicks => Tune_SprayFlightTimeMaxTicks.Value;
        private static int SprayShotsPerBurst => Tune_SprayShotsPerBurst.Value;
        private static int SprayBurstCooldownTicks => Tune_SprayBurstCooldownTicks.Value;
        private static float SprayGroundCastUpOffsetPx => Tune_SprayGroundCastUpOffsetPx.Value;
        private static float SprayGroundCastExtraDistPx => Tune_SprayGroundCastExtraDistPx.Value;
        private static float SpraySpawnYOffsetBodyFactor => Tune_SpraySpawnYOffsetBodyFactor.Value;
        private static float SprayMinDxPx => Tune_SprayMinDxPx.Value;
        private static float SprayAngleMinDegrees => Tune_SprayAngleMinDegrees.Value;
        private static float SprayAngleMaxDegrees => Tune_SprayAngleMaxDegrees.Value;
        private static float SprayDefaultSpeed => Tune_SprayDefaultSpeed.Value;
        private static float SprayMinSpeed => Tune_SprayMinSpeed.Value;
        private static float SprayMaxSpeed => Tune_SprayMaxSpeed.Value;
        private static int SprayDamageDivisor => Tune_SprayDamageDivisor.Value;
        private static float SprayKnockback => Tune_SprayKnockback.Value;

        // 普通攻击表现（体态/绘制）
        private const float SlashWindupSwayRadians = 0.22f;
        private const float SlashBodyRotationApproach = 0.18f;
        private const float HandRestOutwardRadians = 0.30f;
        private const float HandWindupLenScaleStart = 0.20f;
        private const float HandWindupThicknessScaleStart = 0.40f;
        private const float HandSlashFadeStartT01 = 0.75f;

        // 腿部连接点/景深（仅影响髋点位置与绘制）
        private const float HipXBodyFactor = 0.48f; // 往里收一点（原先 0.52）
        private const float HipYBodyFactor = 0.30f;

        #endregion

        #region 状态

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

        private bool _legsInitialized;
        private float _legTime;
        private float _cachedMoveDir = 1f;
        private bool _supportInitialized;
        private float _smoothedSupportGroundY;
        private bool _clearanceInitialized;
        private float _smoothedClearancePx;
        private int _hopTimer;
        private int _hopCooldown;
        private int _landRecoverTimer;
        private float _hopDesiredVx;
        private int _shootCooldown;
        private bool _hitThisSwing;
        private int _canHitStreak;
        private int _cantHitStreak;
        private bool _pendingChase;

        private float _gaitSpeed01;
        private float _gaitPhaseSpeed;
        private float _stepSpeed;
        private float _stepLift;
        private float _stepLead;
        private float _stepPredictFrames;

        private bool _vxDynamicsInitialized;
        private bool _visualCenterInitialized;
        private Vector2 _visualCenterWorld;

        private readonly SecondOrderDynamics _vxDynamics = new SecondOrderDynamics(frequency: 4.2f, dampingRatio: 0.85f, responseScale: 1.0f);
        private readonly SecondOrderDynamics _supportGroundDynamics = new SecondOrderDynamics(frequency: 2.6f, dampingRatio: 1.20f, responseScale: 0.90f);
        private readonly SecondOrderDynamics _clearanceDynamics = new SecondOrderDynamics(frequency: 2.3f, dampingRatio: 1.15f, responseScale: 0.85f);
        private readonly SecondOrderDynamics _visualCenterDynamics = new SecondOrderDynamics(frequency: 6.0f, dampingRatio: 0.90f, responseScale: 1.0f);

        private readonly Vector2[] _footWorld = new Vector2[LegCount];
        private readonly Vector2[] _stepFromWorld = new Vector2[LegCount];      
        private readonly Vector2[] _stepToWorld = new Vector2[LegCount];        
        private readonly float[] _stepProgress = new float[LegCount];
        private readonly bool[] _stepping = new bool[LegCount];
        private readonly float[] _supportYBuffer = new float[LegCount];
        private readonly int[] _stepCooldown = new int[LegCount];
        private readonly int[] _stepId = new int[LegCount];

        public override void SetStaticDefaults()
        {
            Main.npcFrameCount[Type] = 7;
            NPCID.Sets.DangerDetectRange[Type] = 1600;
            NPCID.Sets.MustAlwaysDraw[Type] = true;
        }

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

        public override void SetDefaults()
        {
            NPC.scale = 1f;
            NPC.width = (int)MathF.Round(BodyWidthPx * BodyScale);
            NPC.height = (int)MathF.Round(BodyHeightPx * BodyScale);
            NPC.damage = 24;
            NPC.defense = 10;
            NPC.lifeMax = 3000;
            NPC.HitSound = SoundID.NPCHit1;
            NPC.DeathSound = SoundID.NPCDeath14;
            NPC.value = Item.buyPrice(gold: 1);
            NPC.knockBackResist = 0f;
            NPC.aiStyle = -1;

            NPC.noGravity = true;
            NPC.noTileCollide = true;
            NPC.boss = true;

            _legsInitialized = false;
            _legTime = 0f;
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

        // 站立轮廓宽高比（包含腿）：3:4（用于落脚外张模板）
        private float ClearancePxScaled => ClearancePx;
        private float BodyWidthPxScaled => BodyWidthPx * BodyScale;
        private float BodyHeightPxScaled => BodyHeightPx * BodyScale;
        private float StandingHeightPxScaled => BodyHeightPxScaled + ClearancePxScaled;
        private float StandingHalfWidthPxScaled => (StandingHeightPxScaled * 3f / 4f) * 0.5f;
        private float LegUpperLengthScaled => LegUpperLength;
        private float LegLowerLengthScaled => LegLowerLength;
        private float StepLeadScaled => _stepLead;
        private float StepLiftScaled => _stepLift;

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

        public override void AI()
        {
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

            bool isHopping = _hopTimer > 0;
            int desiredHand = SelectAttackHand(target);
            int reachHand = CurrentState == AIState.Chasing ? desiredHand : AttackHand;
            bool canHitTheoretically = !isHopping && CanHitTargetTheoretically(target, reachHand);
            float support01 = ComputeSupport01FromFeet();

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
            if (!isHopping)
            {
                if (CurrentState == AIState.Chasing)
                {
                    _pendingChase = false;
                    if (canHitTheoretically && _canHitStreak >= AttackEnterDelayTicks)
                    {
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
                desiredX = dirToPlayer * chaseSpeed;
                if (absToPlayerX < 20f)
                    desiredX = 0f;
            }
            else
            {
                desiredX = ComputeAttackFollowDesiredVx(target, AttackHand, chaseSpeed);
            }

            if (!isHopping)
                desiredX = ApplyDesiredVxDynamics(desiredX);

            NPC.velocity.X = Approach(NPC.velocity.X, desiredX, accel, decel);  

            float moveDir = MathF.Sign(desiredX);
            if (moveDir == 0f)
                moveDir = _cachedMoveDir;

            // 追击计时（用于 5 秒跳跃）
            if (CurrentState == AIState.Chasing)
                ChaseTimer++;
            else
                ChaseTimer = 0;

            if (_hopCooldown > 0)
                _hopCooldown--;

            // 腿 + 支撑高度
            float rawSupportGroundY = UpdateLegsAndGetSupportGroundY(target);
            float supportGroundY = SmoothSupportGroundY(rawSupportGroundY);
            bool hasSupport = !float.IsNaN(supportGroundY);

            if (_hopTimer <= 0 && _hopCooldown <= 0 && hasSupport && CurrentState == AIState.Chasing && ChaseTimer >= ChaseJumpTicks)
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

            // 脱离近战后：允许边追击边喷射（但近战/跳跃时不喷射）
            bool allowSpray = !isHopping && (CurrentState == AIState.Chasing || _pendingChase) && !canHitTheoretically;
            UpdateIchorSpray(allowSpray, hasSupport ? supportGroundY : float.NaN);

            if (CurrentState == AIState.Chasing)
            {
                float targetRot = MathHelper.Clamp(NPC.velocity.X * 0.020f, -0.22f, 0.22f);
                NPC.rotation = NPC.rotation.AngleTowards(targetRot, 0.05f);     
            }

            UpdateVisualCenterDynamics();

            NPC.spriteDirection = 1;
            NPC.direction = 1;
        }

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

        private Vector2 GetVisualBodyCenterWorld() => _visualCenterInitialized ? _visualCenterWorld : NPC.Center;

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

        private void AI_SlashWindup()
        {
            float t = MathHelper.Clamp(StateTimer / (float)SlashWindupTicks, 0f, 1f);
            float sway = MathF.Sin(t * MathHelper.TwoPi) * SlashWindupSwayRadians;
            NPC.rotation = NPC.rotation.AngleTowards(sway, SlashBodyRotationApproach);

            if (StateTimer >= SlashWindupTicks)
            {
                CurrentState = AIState.Slashing;
                StateTimer = 0;
                _hitThisSwing = false;
                NPC.netUpdate = true;
            }
        }

        private void AI_Slashing(Player target)
        {
            if (Main.netMode != NetmodeID.MultiplayerClient && !_hitThisSwing)
            {
                int prevTimer = Math.Max(0, StateTimer - 1);
                float prevT = MathHelper.Clamp(prevTimer / (float)Math.Max(1, SlashActiveTicks), 0f, 1f);
                float curT = MathHelper.Clamp(StateTimer / (float)Math.Max(1, SlashActiveTicks), 0f, 1f);

                Vector2 origin = GetHandOriginWorld(AttackHand);
                float prevAngle = GetHandSwingAngle(AttackHand, prevT);
                float curAngle = GetHandSwingAngle(AttackHand, curT);
                TryApplySwingDamage(target, AttackHand, origin, prevAngle, curAngle);
            }

            if (StateTimer >= SlashActiveTicks)
            {
                CurrentState = AIState.SlashRecover;
                StateTimer = 0;
                NPC.netUpdate = true;
            }
        }

        private void AI_SlashRecover()
        {
            NPC.rotation = NPC.rotation.AngleTowards(0f, SlashBodyRotationApproach);

            if (StateTimer >= SlashRecoverTicks)
            {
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

        private void AI_SlashPause()
        {
            NPC.rotation = NPC.rotation.AngleTowards(0f, SlashBodyRotationApproach);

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
                AttackHand = SelectAttackHand(Main.player[NPC.target]);
                CurrentState = AIState.SlashWindup;
                StateTimer = 0;
                _hitThisSwing = false;
                NPC.netUpdate = true;
            }
        }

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

        private void DoSectorSlashDamage(Player target, int hand)
        {
            Vector2 to = target.Center - NPC.Center;
            float dist = to.Length();
            if (dist > HandRadiusPx)
                return;
            if (dist < 0.001f)
                return;

            // 扇形起始边与铅垂线平行：以“正上方”为起始边，左右手决定展开方向
            // - 右手：从上方起始边逆时针展开 210°
            // - 左手：从上方起始边顺时针展开 210°
            float startEdge = -MathHelper.PiOver2;
            float sweep = MathHelper.ToRadians(SlashAngleDegrees);
            float ang = to.ToRotation();
            float diff = hand == 1 ? WrapAnglePositive(ang - startEdge) : WrapAnglePositive(startEdge - ang);
            if (diff > sweep)
                return;

            if (target.immune)
                return;

            int dir = target.Center.X < NPC.Center.X ? -1 : 1;
            target.Hurt(PlayerDeathReason.ByNPC(NPC.whoAmI), NPC.damage, dir);
        }

        private static float WrapAnglePositive(float angle)
        {
            angle %= MathHelper.TwoPi;
            if (angle < 0f)
                angle += MathHelper.TwoPi;
            return angle;
        }

        private float ComputeAttackFollowDesiredVx(Player target, int hand, float chaseSpeed)
        {
            // 攻击态持续逼近（方案 A）：离得越远越主动贴脸；接近到舒适距离后进入小死区，避免左右抖动。
            float toPlayerX = target.Center.X - NPC.Center.X;
            float absToPlayerX = MathF.Abs(toPlayerX);
            float dirToPlayer = absToPlayerX < 0.001f ? 0f : MathF.Sign(toPlayerX);

            float desiredAbs = MathHelper.Clamp(HandRadiusPx * 0.42f, 180f, 320f);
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

        private int SelectAttackHand(Player target)
        {
            // 0=左手，1=右手：优先按“离玩家更近的手臂连接点”选手，避免在身体加宽/位移抖动时选反
            float dx0 = MathF.Abs(target.Center.X - GetHandOriginWorld(0).X);
            float dx1 = MathF.Abs(target.Center.X - GetHandOriginWorld(1).X);
            if (dx0 < dx1 - 6f)
                return 0;
            if (dx1 < dx0 - 6f)
                return 1;

            return target.Center.X < NPC.Center.X ? 0 : 1;
        }

        private bool CanHitTargetTheoretically(Player target, int hand)
        {
            Vector2 origin = GetHandOriginWorld(hand);
            Vector2 to = target.Center - origin;
            float dist = to.Length();
            if (dist > HandRadiusPx)
                return false;
            if (dist < 0.001f)
                return true;

            float angle = to.ToRotation();
            float start = -MathHelper.PiOver2;
            float end = start + GetHandSweepDirSign(hand) * MathHelper.ToRadians(SlashAngleDegrees);
            return IsAngleWithinSweep(angle, start, end, GetHandSweepDirSign(hand));
        }

        private Vector2 GetHandOriginWorld(int hand)
        {
            float sideSign = GetHandSideSign(hand);
            Vector2 basePos = NPC.Center + new Vector2(0f, -BodyHeightPxScaled * 0.12f);
            return basePos + new Vector2(sideSign * (BodyWidthPxScaled * 0.22f), 0f);
        }

        private static float GetHandSideSign(int hand) => hand == 0 ? -1f : 1f;

        // 角度系统是“Y 向下”：角度增大为顺时针。
        // 需求：右手顺时针挥砍 210°（从 -90° 开始往 + 方向扫）；左手相反。
        private static float GetHandSweepDirSign(int hand) => hand == 0 ? -1f : 1f;

        private static float GetHandRestAngle(int hand)
        {
            float sideSign = GetHandSideSign(hand);
            // 两手待机都应自然“向下且朝各自外侧”，这里要做左右镜像
            return MathHelper.PiOver2 - sideSign * HandRestOutwardRadians;
        }

        private static float GetHandRaisedAngle() => -MathHelper.PiOver2;

        private static float GetHandHorizontalAngle(int hand)
        {
            // 平时不显示手；出现时先从“水平外摆”开始再抬到垂直
            // 右手(1)：向右(0°)；左手(0)：向左(180°)
            return hand == 0 ? MathHelper.Pi : 0f;
        }

        private static float GetHandSwingAngle(int hand, float t01)
        {
            float t = EaseInOutCubic(MathHelper.Clamp(t01, 0f, 1f));
            float start = GetHandRaisedAngle();
            float end = start + GetHandSweepDirSign(hand) * MathHelper.ToRadians(SlashAngleDegrees);
            return start + (end - start) * t;
        }

        private static float LerpAngleShortest(float from, float to, float t)
        {
            float diff = MathHelper.WrapAngle(to - from);
            return from + diff * MathHelper.Clamp(t, 0f, 1f);
        }

        private static float LerpAngleDirected(float from, float to, float t, int dirSign)
        {
            t = MathHelper.Clamp(t, 0f, 1f);
            from = WrapAnglePositive(from);
            to = WrapAnglePositive(to);

            if (dirSign >= 0)
            {
                float delta = WrapAnglePositive(to - from);
                return from + delta * t;
            }
            else
            {
                float delta = WrapAnglePositive(from - to);
                return from - delta * t;
            }
        }

        private void TryApplySwingDamage(Player target, int hand, Vector2 origin, float prevAngle, float curAngle)
        {
            Vector2 to = target.Center - origin;
            float dist = to.Length();
            if (dist > HandRadiusPx)
                return;
            if (dist < 0.001f)
                return;

            float angle = to.ToRotation();
            int dirSign = GetHandSweepDirSign(hand) > 0f ? 1 : -1;
            if (!IsAngleWithinSweepDelta(angle, prevAngle, curAngle, dirSign))
                return;

            if (target.immune)
                return;

            int dir = target.Center.X < NPC.Center.X ? -1 : 1;
            target.Hurt(PlayerDeathReason.ByNPC(NPC.whoAmI), NPC.damage, dir);
            _hitThisSwing = true;
        }

        private static bool IsAngleWithinSweep(float angle, float startAngle, float endAngle, float dirSign)
        {
            if (dirSign >= 0f)
            {
                float total = WrapAnglePositive(endAngle - startAngle);
                float delta = WrapAnglePositive(angle - startAngle);
                return delta <= total;
            }
            else
            {
                float total = WrapAnglePositive(startAngle - endAngle);
                float delta = WrapAnglePositive(startAngle - angle);
                return delta <= total;
            }
        }

        private static bool IsAngleWithinSweepDelta(float angle, float fromAngle, float toAngle, int dirSign)
        {
            if (dirSign >= 0)
            {
                float total = WrapAnglePositive(toAngle - fromAngle);
                float delta = WrapAnglePositive(angle - fromAngle);
                return delta <= total;
            }
            else
            {
                float total = WrapAnglePositive(fromAngle - toAngle);
                float delta = WrapAnglePositive(fromAngle - angle);
                return delta <= total;
            }
        }

        private static float EaseInOutCubic(float t)
        {
            if (t < 0.5f)
                return 4f * t * t * t;
            float u = -2f * t + 2f;
            return 1f - (u * u * u) / 2f;
        }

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

        private float UpdateLegsAndGetSupportGroundY(Player target)
        {
            UpdateGaitParameters();
            _legTime += _gaitPhaseSpeed;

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
                return float.NaN;
            }

            if (_landRecoverTimer > 0)
            {
                _landRecoverTimer--;
                SnapFeetToGround(target);
                return ComputeSupportGroundYFromFeet();
            }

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

            bool canStep = MathF.Abs(NPC.velocity.X) > 0.2f;
            int stepCooldownFrames = GetStepCooldownFrames();

            for (int side = 0; side < SideCount; side++)
            {
                for (int leg = 0; leg < LegsPerSide; leg++)
                {
                    int index = Index(side, leg);
                    Vector2 desiredFoot = FindDesiredFootSmart(side, leg, moveDir, target);

                    if (!_legsInitialized)
                    {
                        _footWorld[index] = desiredFoot;
                        _stepping[index] = false;
                        _stepProgress[index] = 0f;
                        _stepCooldown[index] = 0;
                        _stepId[index] = 0;
                        continue;
                    }

                    if (!canStep)
                    {
                        _stepping[index] = false;
                        _stepProgress[index] = 0f;
                        bool supported = Collision.SolidCollision(_footWorld[index] + new Vector2(-2f, 2f), 4, 4);
                        bool embedded = !IsFootSpaceClear(_footWorld[index]);
                        if (!supported || embedded)
                            _footWorld[index] = desiredFoot;
                        else
                            _footWorld[index] = Vector2.Lerp(_footWorld[index], desiredFoot, 0.005f);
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

                    float dist = Vector2.Distance(_footWorld[index], desiredFoot);
                    bool groupA = IsTripodGroupA(side, leg);
                    bool phaseOk = IsTripodPhaseActive(groupA);
                    bool otherGroupStepping = IsAnyTripodGroupStepping(!groupA);

                    float triggerDist = GetStepTriggerDistance(leg);
                    float emergencyDist = GetStepEmergencyDistance(leg);
                    bool emergency = dist >= emergencyDist;
                    if (_stepCooldown[index] <= 0 && (emergency || (!otherGroupStepping && dist >= triggerDist && phaseOk)))
                    {
                        _stepping[index] = true;
                        _stepFromWorld[index] = _footWorld[index];
                        _stepToWorld[index] = desiredFoot;
                        _stepProgress[index] = 0f;
                        _stepId[index]++;
                    }
                    else
                    {
                        bool supported = Collision.SolidCollision(_footWorld[index] + new Vector2(-2f, 2f), 4, 4);
                        bool embedded = Collision.SolidCollision(_footWorld[index] + new Vector2(-2f, -2f), 4, 4);
                        if (!supported || embedded)
                            _footWorld[index] = desiredFoot;
                    }
                }
            }

            _legsInitialized = true;

            return ComputeSupportGroundYFromFeet();
        }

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

        private static float ComputeHopHeightPx(int ticks)
        {
            float t = MathF.Max(1f, ticks);
            return HopGravity * t * t / 8f;
        }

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

        private static int Index(int side, int leg) => side * LegsPerSide + leg;

        private Vector2 GetHipWorld(int side, int leg)
        {
            float sideSign = side == 0 ? -1f : 1f;

            // 脚的轮廓宽高比已由 StandingHalfWidthPxScaled 控制；
            // 髋点更靠近身体本体边缘，同时保持足够低以避免“被迫拉直”     
            float hipX = sideSign * (BodyWidthPxScaled * HipXBodyFactor);
            float hipY = BodyHeightPxScaled * HipYBodyFactor;

            return NPC.Center + new Vector2(hipX, hipY);
        }

        private Vector2 GetHipWorldVisual(int side, int leg)
        {
            float sideSign = side == 0 ? -1f : 1f;
            float hipX = sideSign * (BodyWidthPxScaled * HipXBodyFactor);
            float hipY = BodyHeightPxScaled * HipYBodyFactor;
            return GetVisualBodyCenterWorld() + new Vector2(hipX, hipY);
        }

        private static float GetLegDepthFactor(int leg) => leg switch
        {
            // 0 更“靠前”，2 更“靠后”：做一个简单的景深（更暗、更细）
            0 => 1.00f,
            1 => 0.82f,
            2 => 0.66f,
            _ => 1.00f
        };

        private static float GetLegUpperScale(int leg) => leg switch
        {
            0 => 1.08f,
            1 => 0.88f,
            2 => 0.72f,
            _ => 1.00f
        };

        private static float GetLegLowerScale(int leg) => leg switch
        {
            0 => 1.84f,
            1 => 1.56f,
            2 => 1.14f,
            _ => 1.00f
        };

        private float GetLegReach(int leg)
        {
            float upper = LegUpperLengthScaled * GetLegUpperScale(leg);
            float lower = LegLowerLengthScaled * GetLegLowerScale(leg);
            return upper + lower + LegReachMargin;
        }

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

        private static bool IsFootSpaceClear(Vector2 footWorld)
        {
            if (Collision.SolidCollision(footWorld + new Vector2(-4f, -8f), 8, 10))
                return false;
            if (Collision.SolidCollision(footWorld + new Vector2(-3f, -18f), 6, 10))
                return false;
            return true;
        }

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

        private static bool IsTripodGroupA(int side, int leg) => (side == 0 && leg != 1) || (side == 1 && leg == 1);

        private bool IsTripodPhaseActive(bool groupA)
        {
            float s = MathF.Sin(_legTime * 0.12f);
            return groupA ? s > 0.15f : s < -0.15f;
        }

        private bool IsAnyTripodGroupStepping(bool groupA)
        {
            for (int side = 0; side < SideCount; side++)
            {
                for (int leg = 0; leg < LegsPerSide; leg++)
                {
                    if (IsTripodGroupA(side, leg) != groupA)
                        continue;
                    if (_stepping[Index(side, leg)])
                        return true;
                }
            }
            return false;
        }

        private int GetStepCooldownFrames()
        {
            float frames = MathHelper.Lerp(14f, 7f, _gaitSpeed01);
            if (CurrentState != AIState.Chasing)
                frames *= 1.25f;
            return (int)Math.Clamp(MathF.Round(frames), 6f, 20f);
        }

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

        private float GetStepTriggerDistance(int leg)       
        {
            float t = leg / (float)(LegsPerSide - 1);       
            return StepTriggerDistanceBase + MathHelper.Lerp(0f, 24f, t);
        }

        private float GetStepEmergencyDistance(int leg)
        {
            float t = leg / (float)(LegsPerSide - 1);
            return StepEmergencyDistanceBase + MathHelper.Lerp(0f, 28f, t);
        }

        private float GetSwingOut(int leg) => (leg switch
        {
            0 => 40f,
            1 => 30f,
            2 => 34f,
            _ => 32f
        });

        private static float GetStepDistanceScale(int leg) => leg switch
        {
            0 => 1.15f,
            1 => 1.00f,
            2 => 0.90f,
            _ => 1.00f
        };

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

        private static float SmoothStep(float t) => t * t * (3f - 2f * t);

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

        public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
        {
            Texture2D bodyTex = TextureAssets.Npc[Type].Value;
            Texture2D thighTex = ModContent.Request<Texture2D>("Luxcinder/Content/Items/BOSS_Booty/FleshSacrificeFang/BloodthirstyBlade").Value;
            Texture2D shinTex = ModContent.Request<Texture2D>("Luxcinder/Content/Items/BOSS_Booty/FleshSacrificeFang/BloodInvokingBoneStaff").Value;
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

            DrawHands(spriteBatch, daggerTex, screenPos, drawColor);

            return false;
        }

        private void DrawHands(SpriteBatch spriteBatch, Texture2D daggerTex, Vector2 screenPos, Color drawColor)
        {
            float visualLen = HandRadiusPx;

            // WickedBloodDagger：斜向“左下 -> 右上”，按用户描述左下为末端（握柄端）
            Vector2 handleTex = new Vector2(0f, daggerTex.Height);
            Vector2 tipTex = new Vector2(daggerTex.Width, 0f);

            // 手臂像泰拉近战武器：平时不存在，只在攻击动作中出现
            if (CurrentState != AIState.SlashWindup && CurrentState != AIState.Slashing)
                return;

            for (int hand = 0; hand < 2; hand++)
            {
                bool active = hand == AttackHand;
                if (!active)
                    continue;

                float rest = GetHandRestAngle(hand);
                float raised = GetHandRaisedAngle();
                float end = raised + GetHandSweepDirSign(hand) * MathHelper.ToRadians(SlashAngleDegrees);

                float angle = rest;
                float alpha = 1f;
                float lenScale = 1f;
                float thicknessScale = 1f;

                if (CurrentState == AIState.SlashWindup)
                {
                    float t = MathHelper.Clamp(StateTimer / (float)Math.Max(1, SlashWindupTicks), 0f, 1f);
                    float e = EaseOutCubic(t);

                    // 前摇：水平外摆 -> 垂直举起，同时淡入、由小到大
                    float horizontal = GetHandHorizontalAngle(hand);
                    angle = LerpAngleShortest(horizontal, raised, e);

                    alpha = e;
                    lenScale = MathHelper.Lerp(HandWindupLenScaleStart, 1.00f, e);
                    thicknessScale = MathHelper.Lerp(HandWindupThicknessScaleStart, 1.00f, e);
                }
                else if (CurrentState == AIState.Slashing)
                {
                    float t = MathHelper.Clamp(StateTimer / (float)Math.Max(1, SlashActiveTicks), 0f, 1f);
                    angle = GetHandSwingAngle(hand, t);

                    // 快结束时淡出：在 210° 末端（t=1）完全消失
                    float outT = MathHelper.Clamp((t - HandSlashFadeStartT01) / MathF.Max(0.001f, 1f - HandSlashFadeStartT01), 0f, 1f);
                    alpha = 1f - SmoothStep(outT);
                }

                Vector2 originWorld = GetHandOriginWorld(hand);
                float len = visualLen * lenScale;
                if (len <= 0.001f || alpha <= 0.001f)
                    continue;

                Vector2 tipWorld = originWorld + RotVec(angle) * len;
                DrawAnchoredSegment(spriteBatch, daggerTex, screenPos, originWorld, tipWorld, handleTex, tipTex, flipX: hand == 0, drawColor * alpha, thicknessScale);
            }
        }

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

        private static Vector2 TexFromBottomLeft(Texture2D tex, Vector2 bottomLeftSpace)
        {
            return new Vector2(bottomLeftSpace.X, tex.Height - bottomLeftSpace.Y);
        }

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

        private static Vector2 RotVec(float angle) => new Vector2(MathF.Cos(angle), MathF.Sin(angle));

        private static float EaseOutCubic(float t)
        {
            t = MathHelper.Clamp(t, 0f, 1f);
            float u = 1f - t;
            return 1f - u * u * u;
        }

        private static void SolveTwoBoneIKOutward(Vector2 hip, Vector2 foot, float upperLen, float lowerLen, float bodyCenterX, float sideSign, out Vector2 knee)
        {
            SolveTwoBoneIKBoth(hip, foot, upperLen, lowerLen, out Vector2 kneeA, out Vector2 kneeB);

            float scoreA = (kneeA.X - bodyCenterX) * sideSign;
            float scoreB = (kneeB.X - bodyCenterX) * sideSign;

            knee = scoreA >= scoreB ? kneeA : kneeB;
        }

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

        private static float GetMaxDistForKneeAngle(float upperLen, float lowerLen, float kneeAngleRad)
        {
            float cos = MathF.Cos(MathHelper.Clamp(kneeAngleRad, 0.001f, MathHelper.Pi - 0.001f));
            float d2 = upperLen * upperLen + lowerLen * lowerLen - 2f * upperLen * lowerLen * cos;
            return MathF.Sqrt(MathF.Max(0.001f, d2));
        }

        #endregion

        #region 工具

        private static float Approach(float current, float target, float accel, float decel)
        {
            if (current < target)
                return MathF.Min(target, current + accel);
            if (current > target)
                return MathF.Max(target, current - decel);
            return current;
        }

        #endregion
    }
}
