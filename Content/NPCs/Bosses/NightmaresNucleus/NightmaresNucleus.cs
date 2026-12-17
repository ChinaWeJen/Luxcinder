using Microsoft.Xna.Framework;
using Terraria.ModLoader;
using Luxcinder.Common;
using Luxcinder.Content.NPCs;

namespace Luxcinder.Content.NPCs.Bosses.NightmaresNucleus
{
    [AutoloadBossHead]
    public partial class NightmaresNucleus : ModNPC
    {
        public override bool IsLoadingEnabled(Mod mod) => BossContentAvailability.NightmaresNucleus;

        public override string BossHeadTexture => "Luxcinder/Content/NPCs/Bosses/NightmaresNucleus/NightmaresNucleusHead";

        private const int FrameCount = 10;
        private const int FrameWidth = 206;
        private const int FrameHeight = 474;
        private const int FrameTicks = 10;
        private const float BossDrawOffsetX = 0f;
        private const float BossDrawOffsetY = 0f;
        private const float UnderLayerOffsetX = 0f;
        private const float UnderLayerOffsetY = 0f;
        private const float UnderLayerScale = 1f;
        private const string UnderLayerTexturePath = "Luxcinder/Content/NPCs/Bosses/NightmaresNucleus/UndersideOfTheEye";
        private const string EyeBallTexturePath = "Luxcinder/Content/NPCs/Bosses/NightmaresNucleus/EyeBall";
        private const string PupilTexturePath = "Luxcinder/Content/NPCs/Bosses/NightmaresNucleus/Pupil";
        private const string WormholePupilTexturePath = "Luxcinder/Content/NPCs/Bosses/NightmaresNucleus/WormholePupil";
        private const string ReviveEyeTexturePath = "Luxcinder/Content/NPCs/Bosses/NightmaresNucleus/NightmareCoreRevive";
        private const string BlinkEyeTexturePath = "Luxcinder/Content/NPCs/Bosses/NightmaresNucleus/NightmareCoreBlink";
        private const int WormholePupilFrameCount = 16;
        private const int WormholePupilFrameTicks = 4;
        private const int WormholePupilSnipeFrameCount = WormholePupilFrameCount;
        private const int WormholePupilSnipeFrameTicks = 4;
        private static readonly int[] WormholePupilSnipeSequence = { 0, 1, 2, 1, 0 };
        private const int ReviveEyeFrameCount = 3;
        private const int ReviveEyeFrameTicks = 12;
        private const int BlinkEyeFrameCount = 3;
        private const int BlinkEyeFrameTicks = 50;
        private const int AwakeningShriekTicks = 30;
        private const int AwakeningTextureSwapEnd = 180;
        private const int AwakeningPupilStart = 300;
        private const int AwakeningTotalTicks = 420;
        private const float EyeBallBaseOffsetX = 0f;
        private const float EyeBallBaseOffsetY = 0f;
        private const float PupilBaseOffsetX = 0f;
        private const float PupilBaseOffsetY = 0f;
        private const float EyeBallTrackRadius = 10f;
        private const float PupilTrackRadius = 16f;
        private const float EyeBallFollowSpeed = 0.08f;
        private const float PupilFollowSpeed = 0.12f;
        private const float EyeBallCenteringSpeed = 0.025f;
        private const float PupilCenteringSpeed = 0.04f;
        private const float PupilSlideInDistance = 60f;
        private const float EyeBallHitKick = 3f;
        private const float PupilHitKick = 5f;
        private const float HitKickDamageScale = 60f;
        private const float HitKickMinScale = 0.5f;
        private const float HitKickMaxScale = 2.5f;
        private const int LaserCooldownTicks = 360; // 6 seconds
        private const int LaserDurationTicks = 210; // 3.5 seconds
        private const int LaserTelegraphTicks = 60; // 1 second
        private const int StaticLaserSwitchTicks = 25; // 原 24；激光速度 ×0.8 后 45° 转向约需 25t
        private const int StaticRotateTelegraphLead = 9;
        private const int StaticLaserSequenceTicks = 180;
        private const int TwoFrontsDelayTicks = 120; // 2 seconds
        private const float TwoFrontsRotateSpeedMultiplier = 0.45f;
        private const float TwoFrontsMinGapDegrees = 45f;
        private const float TwoFrontsStartSpreadDegrees = 115f; // total 230 degrees
        private const float TwoFrontsJointRotateDegrees = 105f;
        private const int TwoFrontsJointHoldTicks = 54;
        private const int LaserAttackFrameCount = 11;
        private const int LaserAttackFrameTicks = 5;
        private const string LaserAttackTexturePath = "Luxcinder/Content/NPCs/Bosses/NightmaresNucleus/NightmareCoreLaserAttack";
        private const float LaserOriginOffsetY = 0.18f;
        private const int HeartbeatCycleTicks = 180;
        private const int HeartbeatPrimaryTicks = 18;
        private const int HeartbeatSecondaryStart = 32;
        private const int HeartbeatSecondaryTicks = 10;
        private const float HeartbeatAmplitude = 4f;
        private const float HeartbeatSecondaryAmplitude = 2f;
        private const float HitCircleOffsetX = 0f;
        private const float HitCircleOffsetY = -73f;
        private const float HitCircleRadius = 92.7f;

        /// <summary>二阶段起始血线（新案：全程只有 2 个战斗阶段）。</summary>
        private const float SecondPhaseHealthRatio = 0.5f;

        private const int BreathIntervalTicks = 220;
        private const float BreathSpeed = 7.2f;
        public const float BreathSpawnOffsetX = 0f;
        public const float BreathSpawnOffsetY = -52f;
        // 最终基础伤害：这里写多少就掉多少，外部没有任何全局减免。
        // 梦魇核心的所有射弹（含关联小怪射弹）统一 50/70/100（经典/专家/大师）。
        private const int ProjectileDamageClassic = 50;
        private const int ProjectileDamageExpert = 70;
        private const int ProjectileDamageMaster = 100;

        /// <summary>所有梦魇核心射弹统一取这个伤害档。</summary>
        internal static int ProjectileDamage => NPCUtils.DifficultyValue(ProjectileDamageClassic, ProjectileDamageExpert, ProjectileDamageMaster);

        private static int BreathDamage => ProjectileDamage;

        /// <summary>激光行伤害基准。</summary>
        private static int LaserDamage => ProjectileDamage;

        private const float DecayedCrystalSpawnOffsetY = 120f;
        private const int DecayedStarfireMinTravelTicks = 60;
        private const int DecayedStarfireMaxTravelTicks = 180;
        private const int DecayedStarfirePauseTicks = 43;
        private const int DecayedStarfireMinCount = 1;
        private const int DecayedStarfireMaxCount = 3;
        private const float DecayedStarfireLaunchSpeed = 3.6f;
        private static int DecayedStarfireDamage => BreathDamage;

        private int _laserAnimCounter;
        private bool _laserInitialized;
        private bool _isAnchored;
        private int _combatPhase;
        private int _reviveEyeFrame;
        private bool _reviveEyeOpened;
        private int _blinkEyeFrame;
        private bool _blinkEyeOpened;
        private bool _awakeningInitialized;
        private bool _awakeningStarted;
        private bool _awakeningComplete;

        /// <summary>遭遇战危险阶段（新场地毒雾/危险视觉用）：苏醒完成且未进入死亡演出。</summary>
        internal bool IsEncounterHazardActive => _awakeningComplete && !_deathSequenceStarted;
        private int _awakeningTicks;
        private int _awakeningJoltIndex;
        private float _pupilEmergence;
        private Vector2 _detachedEyeVelocity;
        private Vector2 _detachedEyeInitialPos;
        private Vector2 _detachedPupilInitialPos;
        private bool _spawnedRottenLair;
        private int _pupilSnipeFrameIndex;
        private int _pupilSnipeFrameCounter;
        private bool _pupilSnipeActive;
        private int _pupilFullFrame;
        private int _pupilFullFrameCounter;
        private bool _pupilFullActive;
        private int _rangedAttackSyncId;
        private int _lastRangedAttackSyncId;
        private bool _rangedAttackWasDecayed;
        private int _devourerLockTicks;
        private bool _threeCutSpawned;
        private float _threeCutAngle;
        private float _twoFrontsFirstStartAngle;
        private float _twoFrontsSecondStartAngle;
        private float _twoFrontsFirstJointStartAngle;
        private float _twoFrontsSecondJointStartAngle;
        private float _twoFrontsApproachRotateDegrees;
        private int _twoFrontsApproachTicks;
        private int _twoFrontsJointRotateTicks;
        private int _twoFrontsTotalTicks;
        private bool _twoFrontsApproachSpawned;
        private bool _twoFrontsJointTelegraphSpawned;
        private bool _twoFrontsJointSpawned;
        private int _twoFrontsFirstBeamId = -1;
        private int _twoFrontsSecondBeamId = -1;
        private float _twoFrontsDirectionSign;
        private int _twoFrontsDirectionPromptSerial;
        private int _lastTwoFrontsDirectionPromptSerial;
        private sbyte _twoFrontsDirectionPromptSign;
        private Vector2 _lastHitKickDir = Vector2.Zero;
        private int _laserOutroTicks;
        private int _staticLaserTimer;
        private bool _staticLaserInitialized;
        private int _staticLaserMode;
        private StaticLaserState _staticLaserState;
        private readonly int[] _staticTelegraphIds = { -1, -1, -1, -1, -1, -1, -1, -1 };
        private readonly int[] _staticBeamIds = { -1, -1, -1, -1 };

        private int LaserTimer
        {
            get => (int)NPC.ai[3];
            set => NPC.ai[3] = value;
        }

        private enum LaserPhaseState
        {
            Cooldown,
            ThreeCut,
            TwoFrontsDelay,
            TwoFronts
        }

        private int LaserPhase
        {
            get => (int)NPC.ai[2];
            set => NPC.ai[2] = value;
        }

        private bool IsLaserActive => LaserPhase == (int)LaserPhaseState.ThreeCut || LaserPhase == (int)LaserPhaseState.TwoFronts;
        private bool IsStaticLaserActive => _staticLaserInitialized && _staticLaserState != StaticLaserState.Cooldown;
        private bool IsLaserVisualActive => IsLaserActive || IsStaticLaserActive || _specialLaserActive || _laserOutroTicks > 0;
        internal bool IsEyeAwake => _awakeningComplete;
        public bool IsAwakeningCinematicActive => NPC.active && _awakeningStarted && !_awakeningComplete;

        internal int CombatPhase => _combatPhase;

        /// <summary>二阶段（半血后）且尚未进入死亡演出：场地镜头锁定只在此时生效。</summary>
        internal bool IsSecondPhaseCombat => NPC.active && !_deathSequenceStarted
            && (NucleusPhase)_combatPhase == NucleusPhase.SecondPhase;

        /// <summary>新案：战斗只有两个阶段（巢穴分离结束后进入一阶段，半血进二阶段）。</summary>
        private enum NucleusPhase
        {
            LairSeparation,
            FirstPhase,
            SecondPhase
        }
        private Vector2 AnchorPosition
        {
            get => new Vector2(NPC.ai[0], NPC.ai[1]);
            set
            {
                NPC.ai[0] = value.X;
                NPC.ai[1] = value.Y;
            }
        }

        private Vector2 EyeBallOffset
        {
            get => new Vector2(NPC.localAI[0], NPC.localAI[1]);
            set
            {
                NPC.localAI[0] = value.X;
                NPC.localAI[1] = value.Y;
            }
        }

        private Vector2 PupilOffset
        {
            get => new Vector2(NPC.localAI[2], NPC.localAI[3]);
            set
            {
                NPC.localAI[2] = value.X;
                NPC.localAI[3] = value.Y;
            }
        }
    }
}






