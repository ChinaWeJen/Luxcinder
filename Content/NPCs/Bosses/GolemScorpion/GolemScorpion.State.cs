using System;
using Luxcinder.Common.Systems;
using Microsoft.Xna.Framework;
using Luxcinder.Content.NPCs.Bosses.GolemScorpion.UI;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.GolemScorpion
{
    // 本文件包含：状态字段、阶段判定、对白触发等状态机基础设施。
    public partial class GolemScorpion : ModNPC
    {
        #region 状态管理
 

        // 行为状态枚举
        private enum AIState
        {
            Spawning = 0,   // 出生动画
            Idle = 1,       // 待机/飞行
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

            HeavySmashJump = 21,          // 20% 以下：【重击】高跳 + 位置对齐
            HeavySmashCharge = 22,        // 20% 以下：【重击】蓄力预警
            HeavySmashSlam = 23,          // 20% 以下：【重击】下砸

            FrenzyRest = 24,              // 10% 以下：连跳后歇息（1~3s），然后重击（循环）
            RageHeal = 25,                // 3% 以下：一次性“吼叫回血”演出（释放环绕弹幕 -> 回血 -> 进入只重击循环）
            HighApproach = 26,            // 玩家在极高处：快速飞行贴近玩家（替代“几倍高度跳跃”）
            HeavySmashWindup = 27,        // 重击前摇：50% 概率先后撤跳（面朝玩家），再接重击
            GiantBoulderImpact = 28,      // 巨石冲击：聚石、锁定、发射
            MountainScoopWindup = 29,     // 翻山铲击：斜插地面的蓄力
            MountainScoopDig = 30,        // 翻山铲击：分批铲起石块
            MountainScoopRecover = 31,    // 翻山铲击：拔出并回正
            MountainScoopRetreatJump = 32, // 翻山铲击：远离玩家的准备跳
            OverheadBarrageWindup = 33,   // 反高空：锁定与预警
            OverheadBarrageFire = 34,     // 反高空：连续散射碎石
            OverheadBarrageRecover = 35,  // 反高空：短暂恢复
        }

        private enum ScheduledAttack
        {
            Charge,
            DashLeap,
            BurrowStrike,
            GiantBoulder,
            SkyShatter,
            LongArcDash,
            HeavySmash,
            MountainScoop
        }

        private enum HeavySmashWindupMode
        {
            Normal,
            BackHop,
            BackHopLandingPause,
            LinkHopPause
        }

        private enum PostHealComboState
        {
            None,
            AfterSmashHops,
            FinalSmashLinkHop
        }

        // 当前状态（存储在 ai[0]）
        private AIState CurrentState
        {
            get => (AIState)NPC.ai[0];
            set => NPC.ai[0] = (float)value;
        }

        private void TransitionTo(AIState nextState)
        {
            CurrentState = nextState;
            StateTimer = 0f;
            NPC.netUpdate = true;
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

        // 兼容旧存档/旧网络包的 ai[3] 占位；当前连招由攻击导演维护。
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

        private bool _musicFadeInitialized;
        private int _musicFadeInTimer;
        private int _musicFadeOutTimer;
        private bool _musicFadingOut;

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
        private float _rageHopLandingTopY;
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
        private int _phaseWallTicks;
        private int _phaseWallCooldown;

        private int _offscreenRelocateCooldown;
        private int _tooFarTicks;
        private bool _burrowRelocateMode;

        private int _overheadPressureTicks;
        private int _overheadBarrageCooldown;
        private int _overheadBarrageShotIndex;

        private int _dashLeapCooldown;
        private int _dashLeapFlightTotalTicks;
        private float _dashLeapTargetCenterX;
        private float _dashLeapTargetCenterY;
        private float _dashLeapLandingTopY;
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
        private float _skySlamLandingTopY;
        private float _skySlamStartVelX;
        private float _skySlamStartVelY;

        private int _heavySmashCooldown;
        private int _giantBoulderCooldown;
        private int _mountainScoopCooldown;
        private int _mountainScoopDirection;
        private int _mountainScoopWaveIndex;
        private float _mountainScoopAnchorX;
        private float _mountainScoopSurfaceY;
        private float _mountainScoopTargetHeadX;
        private float _mountainScoopTargetHeadY;
        private bool _giantBoulderLaunched;
        private int _attackPatternPhase = -1;
        private int _attackPatternIndex;
        private int _heavySmashJumpTotalTicks;
        private float _heavySmashTargetSurfaceX;
        private float _heavySmashTargetSurfaceTopY;
        private float _heavySmashHoverCenterY;
        private float _heavySmashStartVelX;
        private float _heavySmashStartVelY;

        private HeavySmashWindupMode _heavySmashWindupMode;
        private int _heavySmashWindupHopTotalTicks;
        private float _heavySmashWindupHopTargetSurfaceTopY;
        private float _heavySmashWindupHopStartVelX;
        private float _heavySmashWindupHopStartVelY;
        private bool _heavySmashBackHopDebrisFired;

        private int _jumpMotionPhase;
        private int _jumpMotionTicks;
        private float _jumpMotionTargetX;
        private float _jumpMotionTargetY;
        private float _jumpMotionLandingTopY;
        private float _jumpMotionDiveDirectionX;
        private float _jumpMotionDiveDirectionY;

        private int _giantBoulderSpawnAttempts;
 
        private int _frenzyRestTotalTicks;

        private int _baseDefense;
        private int _attackDamage;
        private bool _heavySmashPhaseUnlocked;
        private int _orbitShardTargetCount;
        private int _orbitShardMaintainTicks;
        private bool _orbitImpactSpawnEnabled;
        private bool _rageHealUsed;
        private bool _postHealMode;

        // 回血后固定循环（服务器权威，联机同步）：重击 -> 小跳链 -> 天降石碎 -> 歇息
        private int _postHealHopsRemaining;
        private PostHealComboState _postHealComboState;

        // 回血后最后 5%：一次性快速二连重击，作为收尾而不是连续封锁走位。
        private bool _postHealFinalSmashTriggered;
        private int _postHealFinalSmashRemaining;
        private const float PostHealFinalSmashTriggerLifeRatio = 0.05f;
        private const int PostHealFinalSmashCount = 2;

        private bool _dyingInitialized;
        private float _dyingAnchorCenterX;
        private float _dyingAnchorCenterY;
        private float _dyingStartCenterX;
        private float _dyingStartCenterY;
        private float _dyingExplodeTargetCenterY;
        private bool _dyingExploded;
        private float _dyingExplodeCenterX;
        private float _dyingExplodeCenterY;
        private int _dyingRainWavesTotal;
        private int _dyingRainWavesSpawned;
        private int _dyingRainNextWaveTick;
        private int _dyingRainRemainingCount;

        private const int DialogueMidpointBit = 1 << 0;
        private const int DialogueRageBit = 1 << 1;
        private const int DialogueEndingBit = 1 << 2;

        private bool _phaseDialogueInitialized;
        private float _phaseDialogueLastLifeRatio = 1f;
        private int _dialogueLineMask;

        #endregion

        private static bool AllowsCombatCountermeasure(AIState state)
            => state is AIState.Idle or
                AIState.Retreating or
                AIState.Charging or
                AIState.ChargeWindup or
                AIState.FrenzyRest;

        private static bool IsMountainScoopState(AIState state)
            => state is AIState.MountainScoopRetreatJump or
                AIState.MountainScoopWindup or
                AIState.MountainScoopDig or
                AIState.MountainScoopRecover;

        private static bool IsOverheadBarrageState(AIState state)
            => state is AIState.OverheadBarrageWindup or
                AIState.OverheadBarrageFire or
                AIState.OverheadBarrageRecover;

        private static bool ShouldFaceTarget(AIState state)
            => state is AIState.Idle or
                AIState.Retreating or
                AIState.Charging or
                AIState.ChargeWindup or
                AIState.DashLeapWindup or
                AIState.RageHopWindup or
                AIState.HeavySmashWindup or
                AIState.HeavySmashJump or
                AIState.HeavySmashCharge or
                AIState.HeavySmashSlam or
                AIState.FrenzyRest or
                AIState.RageHeal or
                AIState.HighApproach or
                AIState.LongArcDashWindup or
                AIState.SkyShatter or
                AIState.SkyShatterSlamWindup or
                AIState.GiantBoulderImpact ||
                IsMountainScoopState(state) ||
                IsOverheadBarrageState(state);

        private static bool IsExclusiveActionState(AIState state)
            => state is AIState.Spawning or
                AIState.Dying or
                AIState.BurrowStrikeEnter or
                AIState.BurrowStrikeWarning or
                AIState.BurrowStrikeEmerge or
                AIState.BurrowStrikeLeap or
                AIState.BurrowStrikeRecover or
                AIState.DashLeapWindup or
                AIState.DashLeap or
                AIState.HeavySmashWindup or
                AIState.HeavySmashJump or
                AIState.HeavySmashCharge or
                AIState.HeavySmashSlam or
                AIState.LongArcDashWindup or
                AIState.LongArcDash or
                AIState.SkyShatter or
                AIState.SkyShatterSlamWindup or
                AIState.SkyShatterSlam or
                AIState.RageHopWindup or
                AIState.RageHop or
                AIState.RageHeal or
                AIState.HighApproach or
                AIState.GiantBoulderImpact ||
                IsMountainScoopState(state) ||
                IsOverheadBarrageState(state);

        private static bool SuspendsTerrainRecovery(AIState state)
            => state == AIState.FrenzyRest || IsExclusiveActionState(state);

        private static bool SuspendsOffscreenRelocation(AIState state)
            => IsExclusiveActionState(state);

        private float GetLifeRatio()
            => NPC.lifeMax <= 0 ? 1f : NPC.life / (float)NPC.lifeMax;

        private bool IsLowLifeBoostActive()
            => NPC.active && NPC.life > 0 && GetLifeRatio() <= LowLifeBoostLifeRatio;

        private bool IsBurrowStrikeEnabled()
            => NPC.active && NPC.life > 0 && GetLifeRatio() <= BurrowStrikeTriggerLifeRatio;

        private bool IsLongArcDashEnabled()
            => NPC.active && NPC.life > 0 && GetLifeRatio() <= LongArcDashTriggerLifeRatio;

        private bool IsGiantBoulderImpactEnabled()
            => NPC.active && NPC.life > 0 && GetLifeRatio() <= GiantBoulderTriggerLifeRatio;

        private bool IsSkyShatterEnabled()
            => NPC.active && NPC.life > 0 && GetLifeRatio() <= SkyShatterTriggerLifeRatio;

        private bool IsMountainScoopEnabled()
            => NPC.active && NPC.life > 0 && !_postHealMode && GetLifeRatio() <= MountainScoopTriggerLifeRatio;

        private bool IsHeavySmashEnabled()
            => NPC.active && NPC.life > 0 && (_postHealMode || _heavySmashPhaseUnlocked || GetLifeRatio() <= HeavySmashTriggerLifeRatio);

        private bool IsRageHopChainEnabled()
            => NPC.active && NPC.life > 0 && GetLifeRatio() <= RageHopMechanicTriggerLifeRatio;

        private bool IsFrenzy10Active()
            => NPC.active && NPC.life > 0 && _rage10Triggered && !_postHealMode && GetLifeRatio() <= RageHopFrenzyTriggerLifeRatio;

        private bool IsHeavySmashPhaseActive()
            => NPC.active && NPC.life > 0 && (_postHealMode || _heavySmashPhaseUnlocked || GetLifeRatio() <= HeavySmashTriggerLifeRatio);

        private void TryUnlockHeavySmashPhaseAndOrbitConfig()
        {
            if (!NPC.active || NPC.life <= 0 || NPC.lifeMax <= 0)
                return;

            bool nowUnlocked = GetLifeRatio() <= HeavySmashTriggerLifeRatio;
            if (nowUnlocked && !_heavySmashPhaseUnlocked)
            {
                _heavySmashPhaseUnlocked = true;
                _orbitShardTargetCount = 0; // 让下面按“20% 阶段”的范围重新抽一次
                _orbitImpactSpawnEnabled = true; // 首次环绕弹幕解锁：启用“落地/重击额外生成环绕弹幕”的机制（直到回血事件）
                NPC.netUpdate = true;
            }

            if (_postHealMode)
            {
                // 回血后不再拥有任何“环绕弹幕”：既不维持、也不再生成。
                if (_orbitShardTargetCount != 0)
                {
                    _orbitShardTargetCount = 0;
                    NPC.netUpdate = true;
                }
                return;
            }
            else if (_heavySmashPhaseUnlocked)
            {
                if (_orbitShardTargetCount < OrbitShardMinCount || _orbitShardTargetCount > OrbitShardMaxCount)
                    _orbitShardTargetCount = Main.rand.Next(OrbitShardMinCount, OrbitShardMaxCount + 1);
            }
        }

        private bool IsPostHealFinalSmashReady()
            => NPC.active && NPC.life > 0 && _postHealMode && !_postHealFinalSmashTriggered && GetLifeRatio() <= PostHealFinalSmashTriggerLifeRatio;

        private void BeginPostHealFinalSmash()
        {
            _postHealFinalSmashTriggered = true;
            _postHealFinalSmashRemaining = PostHealFinalSmashCount;
            _postHealComboState = PostHealComboState.None;
            _postHealHopsRemaining = 0;
            _frenzyRestTotalTicks = 0;
            AttackCooldown = 0;
            ComboCounter = 0;
            NPC.netUpdate = true;
        }

        private void ApplyDefenseForCurrentPhase()
        {
            if (_baseDefense <= 0)
                _baseDefense = NPC.defense;

            int defense = _baseDefense;
            if (IsHeavySmashPhaseActive())
                defense = (int)System.MathF.Round(defense * HeavySmashDefenseMul);

            NPC.defense = System.Math.Max(0, defense);
        }

        private int GetRageHopCountForCurrentLife()
        {
            float lifeRatio = GetLifeRatio();
            return lifeRatio <= RageHopFrenzyTriggerLifeRatio ? RageHopFrenzyCount : RageHopBaseCount;
        }

        private float GetSpeedMultiplier()
            => IsLowLifeBoostActive() ? LowLifeSpeedMultiplier : 1f;

        private int GetContactDamage(float damageMultiplier = ContactDamageMul)
            => System.Math.Max(1, (int)System.MathF.Round(_attackDamage * damageMultiplier));

        private int GetStoneDebrisDamage(float damageFactor)
            => System.Math.Max(1, (int)System.MathF.Round(_attackDamage * damageFactor));

        private void TryTriggerPhaseDialogueLines()
        {
            if (Main.dedServ || Main.netMode == NetmodeID.Server)
                return;

            if (!NPC.active || NPC.lifeMax <= 0 || NPC.life <= 0)
                return;

            float now = GetLifeRatio();

            if (!_phaseDialogueInitialized)
            {
                _phaseDialogueInitialized = true;
                _phaseDialogueLastLifeRatio = now;
                return;
            }

            // 出场/死亡演出期间不刷阈值台词；但保持 lastRatio 更新，避免演出后突然补触发。
            if (CurrentState == AIState.Spawning || CurrentState == AIState.Dying)
            {
                _phaseDialogueLastLifeRatio = now;
                return;
            }

            float prev = _phaseDialogueLastLifeRatio;
            _phaseDialogueLastLifeRatio = now;

            TryCrossDialogue(prev, now, 0.50f, DialogueMidpointBit, GetLocalizedLine(
                "Mods.Luxcinder.Bosses.GolemScorpion.Lines.Midpoint",
                "这扇门不再允许开启。离开这里。",
                "This gate will not be opened again. Leave this place."));
            TryCrossDialogue(prev, now, RageHopFrenzyTriggerLifeRatio, DialogueRageBit, GetLocalizedLine(
                "Mods.Luxcinder.Bosses.GolemScorpion.Lines.Rage",
                "我被托付的使命……咔咔……不能失败！",
                "The mission entrusted to me... krrk... cannot be allowed to fail!"));
        }

        private static string GetLocalizedLine(string key, string zhFallback, string enFallback)
        {
            bool isZh = LuxcinderLanguageSystem.CultureName.StartsWith("zh");
            string value = Language.GetTextValue(key);
            if (string.IsNullOrWhiteSpace(value) || value == key)
                return isZh ? zhFallback : enFallback;

            return value;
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

    }
}
