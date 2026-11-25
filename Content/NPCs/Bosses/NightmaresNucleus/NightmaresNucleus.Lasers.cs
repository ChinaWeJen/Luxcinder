using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Luxcinder.Content.NPCs;
using Luxcinder.Content.NPCs.Bosses.NightmaresNucleus.LinkedEntities;
using Luxcinder.Content.Projectiles.Bosses.NightmaresNucleusProjectiles;

namespace Luxcinder.Content.NPCs.Bosses.NightmaresNucleus;

public partial class NightmaresNucleus
{
    private const float StaticLaserRotationSpeedMultiplier = 2f;
    private float _twoFrontsSpeedMultiplier;
    private enum StaticLaserState
    {
        Cooldown,
        Telegraph,
        Firing
    }

    private static readonly float[] StaticCrossAngles =
    {
        0f,
        MathHelper.PiOver2,
        MathHelper.Pi,
        MathHelper.Pi + MathHelper.PiOver2
    };

    private static readonly float[] StaticXAngles =
    {
        MathHelper.PiOver4,
        MathHelper.PiOver4 * 3f,
        MathHelper.PiOver4 * 5f,
        MathHelper.PiOver4 * 7f
    };

    private void StopLaserAttack()
    {
        if (IsLaserVisualActive)
        {
            ClearAllLaserProjectiles();
            ClearTwoFrontsBeams();
            LaserPhase = (int)LaserPhaseState.Cooldown;
            LaserTimer = 0;
            _laserOutroTicks = 0;
            _threeCutSpawned = false;
            _twoFrontsApproachSpawned = false;
            _twoFrontsJointTelegraphSpawned = false;
            _twoFrontsJointSpawned = false;
            NPC.netUpdate = true;
        }
    }

    private void ClearAllLaserProjectiles()
    {
        int beamType = ModContent.ProjectileType<NightmareLaserBeam>();
        int telegraphType = ModContent.ProjectileType<NightmareLaserTelegraph>();
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile proj = Main.projectile[i];
            if (proj == null || !proj.active)
                continue;
            bool ownedBeam = proj.type == beamType
                && proj.ModProjectile is NightmareLaserBeam beam
                && beam.IsOwnedBy(NPC.whoAmI);
            bool ownedTelegraph = proj.type == telegraphType
                && proj.ModProjectile is NightmareLaserTelegraph telegraph
                && telegraph.IsOwnedBy(NPC.whoAmI);
            if (ownedBeam || ownedTelegraph)
                proj.Kill();
        }
    }

    private void ClearOwnedAttackProjectiles()
    {
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile proj = Main.projectile[i];
            if (proj == null || !proj.active)
                continue;

            if (proj.ModProjectile is INightmaresNucleusOwnedProjectile owned
                && owned.SourceBossId == NPC.whoAmI)
                proj.Kill();
        }
    }

    private void UpdateLaserAttack()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        if (!_laserInitialized)
        {
            _laserInitialized = true;
            LaserPhase = (int)LaserPhaseState.Cooldown;
            LaserTimer = 0;
            NPC.netUpdate = true;
        }

        if (!IsLaserActive && _laserOutroTicks > 0)
            _laserOutroTicks--;

        switch ((LaserPhaseState)LaserPhase)
        {
            case LaserPhaseState.Cooldown:
                LaserTimer++;
                if (LaserTimer >= LaserCooldownTicks)
                    StartThreeCut();
                break;
            case LaserPhaseState.ThreeCut:
                LaserTimer++;
                if (!_threeCutSpawned && LaserTimer >= LaserTelegraphTicks)
                    SpawnThreeCutBeams();
                if (LaserTimer >= LaserTelegraphTicks + LaserDurationTicks)
                    EndThreeCut();
                break;
            case LaserPhaseState.TwoFrontsDelay:
                LaserTimer++;
                if (LaserTimer >= TwoFrontsDelayTicks)
                    StartTwoFronts();
                break;
            case LaserPhaseState.TwoFronts:
                UpdateTwoFrontsSequence();
                LaserTimer++;
                if (LaserTimer >= _twoFrontsTotalTicks)
                    EndTwoFronts();
                break;
        }
    }

    private void StartThreeCut()
    {
        LaserPhase = (int)LaserPhaseState.ThreeCut;
        LaserTimer = 0;
        _threeCutSpawned = false;
        NPC.netUpdate = true;

        NPCUtils.TargetIfRequired(this);
        var target = NPCUtils.GetTargetPlayer(NPC.target);
        if (target == null)
        {
            _threeCutSpawned = true;
            return;
        }

        Vector2 origin = GetLaserOrigin();
        Vector2 toTarget = (GetAdaptiveAimPosition(target) - origin).SafeNormalize(Vector2.UnitX);
        float targetAngle = toTarget.ToRotation();
        float quantizedAngle = QuantizeToCardinal(targetAngle);
        _threeCutAngle = quantizedAngle;
        SpawnThreeCutTelegraph(origin, _threeCutAngle);
    }

    private void SpawnThreeCutTelegraph(Vector2 origin, float middleAngle)
    {
        SpawnLaserTelegraph(origin, middleAngle - MathHelper.PiOver2);
        SpawnLaserTelegraph(origin, middleAngle);
        SpawnLaserTelegraph(origin, middleAngle + MathHelper.PiOver2);
    }

    private void SpawnThreeCutBeams()
    {
        Vector2 origin = GetLaserOrigin();
        SpawnLaserBeam(origin, _threeCutAngle, 0);
        SpawnLaserBeam(origin, _threeCutAngle, 1);
        SpawnLaserBeam(origin, _threeCutAngle, 2);
        _threeCutSpawned = true;
    }

    private void EndThreeCut()
    {
        LaserPhase = (int)LaserPhaseState.TwoFrontsDelay;
        LaserTimer = 0;
        StartLaserOutro();
        NPC.netUpdate = true;
    }

    private void SpawnLaserTelegraph(Vector2 origin, float angle, bool isDecoy = false)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        var proj = Projectile.NewProjectileDirect(
            NPC.GetSource_FromAI(),
            origin,
            Vector2.Zero,
            ModContent.ProjectileType<NightmareLaserTelegraph>(),
            0,
            0f);
        proj.ai[0] = angle;
        proj.timeLeft = LaserTelegraphTicks + 1;
        if (proj.ModProjectile is NightmareLaserTelegraph telegraph)
            telegraph.BindToBoss(NPC.whoAmI, isDecoy);
    }

    /// <summary>?�形填�?预警：在 from?�to 之间??segments ?�诱饵线，�??�横?��??�区??/summary>
    private void SpawnTelegraphFan(Vector2 origin, float fromAngle, float toAngle, int segments)
    {
        float delta = MathHelper.WrapAngle(toAngle - fromAngle);
        for (int i = 1; i <= segments; i++)
        {
            float t = i / (float)(segments + 1);
            SpawnLaserTelegraph(origin, fromAngle + delta * t, isDecoy: true);
        }
    }

    private void SpawnTwoFrontsTelegraph(Vector2 origin, float firstAngle, float secondAngle,
        float firstEndAngle = float.NaN, float secondEndAngle = float.NaN)
    {
        SpawnLaserTelegraph(origin, firstAngle);
        SpawnLaserTelegraph(origin, secondAngle);

        if (!float.IsNaN(firstEndAngle))
            SpawnTelegraphFan(origin, firstAngle, firstEndAngle, 6);
        if (!float.IsNaN(secondEndAngle))
            SpawnTelegraphFan(origin, secondAngle, secondEndAngle, 6);
    }

    private void StartTwoFronts()
    {
        LaserPhase = (int)LaserPhaseState.TwoFronts;
        LaserTimer = 0;
        NPC.netUpdate = true;

        Vector2 origin = GetLaserOrigin();
        NPCUtils.TargetIfRequired(this);
        var target = NPCUtils.GetTargetPlayer(NPC.target);
        Vector2 toTarget = target != null ? (GetAdaptiveAimPosition(target) - origin).SafeNormalize(Vector2.UnitX) : Vector2.UnitX;
        // ?��?角速度?�玩家到激?��??��?距离补偿：�??�平?�转?�样?��?走�??��?，慢一?��??�平
        float distance = target != null ? Vector2.Distance(target.Center, origin) : 500f;
        _twoFrontsSpeedMultiplier = CalculateTwoFrontsSpeedMultiplier(distance,
            (NucleusPhase)_combatPhase == NucleusPhase.SecondPhase);
        float spread = MathHelper.ToRadians(TwoFrontsStartSpreadDegrees);
        float playerAngle = toTarget.ToRotation();
        float baseAngle = playerAngle;
        float firstStart = baseAngle + spread;
        float secondStart = baseAngle - spread;
        if (!IsAngleWithinSmallerArc(firstStart, secondStart, playerAngle))
        {
            baseAngle = MathHelper.WrapAngle(baseAngle + MathHelper.Pi);
            firstStart = baseAngle + spread;
            secondStart = baseAngle - spread;
        }

        _twoFrontsFirstStartAngle = firstStart;
        _twoFrontsSecondStartAngle = secondStart;
        _twoFrontsDirectionSign = GetTwoFrontsDirectionSign(_twoFrontsFirstStartAngle, _twoFrontsSecondStartAngle, playerAngle);
        SetupTwoFrontsApproach();
        _twoFrontsJointRotateTicks = NightmareLaserBeam.GetRotationTicks(TwoFrontsJointRotateDegrees, TwoFrontsSpeedMultiplier);
        _twoFrontsTotalTicks = LaserTelegraphTicks + _twoFrontsApproachTicks + LaserTelegraphTicks + _twoFrontsJointRotateTicks + TwoFrontsJointHoldTicks;

        ClearTwoFrontsBeams();
        _twoFrontsApproachSpawned = false;
        _twoFrontsJointTelegraphSpawned = false;
        _twoFrontsJointSpawned = false;
        SpawnTwoFrontsTelegraph(origin, _twoFrontsFirstStartAngle, _twoFrontsSecondStartAngle,
            _twoFrontsFirstJointStartAngle, _twoFrontsSecondJointStartAngle);
    }

    private void SetupTwoFrontsApproach()
    {
        float gapDegrees = (NucleusPhase)_combatPhase == NucleusPhase.SecondPhase
            ? 34f
            : TwoFrontsMinGapDegrees;
        float gapRad = MathHelper.ToRadians(gapDegrees);
        float delta0 = MathHelper.WrapAngle(_twoFrontsFirstStartAngle - _twoFrontsSecondStartAngle);
        float dirSign = _twoFrontsDirectionSign;
        float deltaToPos = GetDirectedAngleDelta(delta0, gapRad, dirSign);
        float deltaToNeg = GetDirectedAngleDelta(delta0, -gapRad, dirSign);
        float relativeDelta = Math.Min(deltaToPos, deltaToNeg);
        float perBeamRad = relativeDelta * 0.5f;

        _twoFrontsApproachRotateDegrees = MathHelper.ToDegrees(perBeamRad);
        _twoFrontsApproachTicks = NightmareLaserBeam.GetRotationTicks(_twoFrontsApproachRotateDegrees, TwoFrontsSpeedMultiplier);
        _twoFrontsFirstJointStartAngle = _twoFrontsFirstStartAngle + dirSign * perBeamRad;
        _twoFrontsSecondJointStartAngle = _twoFrontsSecondStartAngle - dirSign * perBeamRad;
    }

    private void UpdateTwoFrontsSequence()
    {
        int t = LaserTimer;
        int approachStart = LaserTelegraphTicks;
        int jointTelegraphStart = LaserTelegraphTicks + _twoFrontsApproachTicks;
        int jointStart = jointTelegraphStart + LaserTelegraphTicks;

        if (!_twoFrontsApproachSpawned && t >= approachStart)
        {
            Vector2 origin = GetLaserOrigin();
            ClearTwoFrontsBeams();
            float firstRotate = _twoFrontsDirectionSign * _twoFrontsApproachRotateDegrees;
            float secondRotate = -_twoFrontsDirectionSign * _twoFrontsApproachRotateDegrees;
            int timeLeft = _twoFrontsApproachTicks + LaserTelegraphTicks + _twoFrontsJointRotateTicks + TwoFrontsJointHoldTicks + 1;
            _twoFrontsFirstBeamId = SpawnRotatingLaser(origin, _twoFrontsFirstStartAngle, firstRotate, timeLeft, emitOriginRing: true);
            _twoFrontsSecondBeamId = SpawnRotatingLaser(origin, _twoFrontsSecondStartAngle, secondRotate, timeLeft, emitOriginRing: false);
            _twoFrontsApproachSpawned = true;
        }

        if (!_twoFrontsJointTelegraphSpawned && t >= jointTelegraphStart)
        {
            Vector2 origin = GetLaserOrigin();
            SpawnTwoFrontsTelegraph(origin, _twoFrontsFirstJointStartAngle, _twoFrontsSecondJointStartAngle,
                _twoFrontsFirstJointStartAngle + MathHelper.ToRadians(_twoFrontsDirectionSign * TwoFrontsJointRotateDegrees),
                _twoFrontsSecondJointStartAngle + MathHelper.ToRadians(_twoFrontsDirectionSign * TwoFrontsJointRotateDegrees));
            _twoFrontsJointTelegraphSpawned = true;
            TriggerTwoFrontsDirectionPrompt();
        }

        if (!_twoFrontsJointSpawned && t >= jointStart)
        {
            Vector2 origin = GetLaserOrigin();
            float jointRotate = _twoFrontsDirectionSign * TwoFrontsJointRotateDegrees;
            int timeLeft = _twoFrontsJointRotateTicks + TwoFrontsJointHoldTicks + 1;
            bool firstOk = TryReconfigureRotatingLaser(_twoFrontsFirstBeamId, _twoFrontsFirstJointStartAngle, jointRotate, timeLeft);
            bool secondOk = TryReconfigureRotatingLaser(_twoFrontsSecondBeamId, _twoFrontsSecondJointStartAngle, jointRotate, timeLeft);
            if (!firstOk)
                _twoFrontsFirstBeamId = SpawnRotatingLaser(origin, _twoFrontsFirstJointStartAngle, jointRotate, timeLeft, emitOriginRing: true);
            if (!secondOk)
                _twoFrontsSecondBeamId = SpawnRotatingLaser(origin, _twoFrontsSecondJointStartAngle, jointRotate, timeLeft, emitOriginRing: false);
            _twoFrontsJointSpawned = true;
        }
    }

    private void TriggerTwoFrontsDirectionPrompt()
    {
        _twoFrontsDirectionPromptSign = (sbyte)(_twoFrontsDirectionSign >= 0f ? 1 : -1);
        _twoFrontsDirectionPromptSerial++;
        NPC.netUpdate = true;

        if (Main.netMode == NetmodeID.SinglePlayer)
            ShowTwoFrontsDirectionPrompt();
    }

    private void ShowTwoFrontsDirectionPrompt()
    {
        Player player = Main.LocalPlayer;
        if (player == null || !IsEncounterPlayer(player))
            return;

        string directionKey = _twoFrontsDirectionPromptSign > 0 ? "Clockwise" : "CounterClockwise";
        string text = Language.GetTextValue($"{TextKeyRoot}.TwoFrontsDirection.{directionKey}");
        CombatText.NewText(player.Hitbox, new Color(230, 165, 255), text, dramatic: true);
    }

    private void EndTwoFronts()
    {
        ClearTwoFrontsBeams();
        LaserPhase = (int)LaserPhaseState.Cooldown;
        LaserTimer = 0;
        StartLaserOutro();
        NPC.netUpdate = true;
    }

    private void ClearTwoFrontsBeams()
    {
        ClearLaserById(_twoFrontsFirstBeamId);
        ClearLaserById(_twoFrontsSecondBeamId);
        _twoFrontsFirstBeamId = -1;
        _twoFrontsSecondBeamId = -1;
    }

    private bool TryReconfigureRotatingLaser(int projectileId, float startAngle, float rotateDegrees, int timeLeft)
    {
        if (projectileId < 0 || projectileId >= Main.maxProjectiles)
            return false;

        Projectile proj = Main.projectile[projectileId];
        if (proj == null || !proj.active)
            return false;

        if (proj.type != ModContent.ProjectileType<NightmareLaserBeam>())
            return false;
        if (proj.ModProjectile is not NightmareLaserBeam beam || !beam.IsOwnedBy(NPC.whoAmI))
            return false;

        beam.ReconfigureRotation(startAngle, rotateDegrees, TwoFrontsSpeedMultiplier, timeLeft);
        return true;
    }

    private void ClearLaserById(int projectileId)
    {
        if (projectileId < 0 || projectileId >= Main.maxProjectiles)
            return;

        Projectile proj = Main.projectile[projectileId];
        if (proj != null
            && proj.active
            && proj.type == ModContent.ProjectileType<NightmareLaserBeam>()
            && proj.ModProjectile is NightmareLaserBeam beam
            && beam.IsOwnedBy(NPC.whoAmI))
            proj.Kill();
    }

    private void StartLaserOutro()
    {
        int cycleTicks = LaserAttackFrameCount * LaserAttackFrameTicks;
        int mod = _laserAnimCounter % cycleTicks;
        _laserOutroTicks = mod == 0 ? 0 : cycleTicks - mod;
    }

    private Vector2 GetLaserOrigin()
    {
        return NPC.Center + new Vector2(-5f, NPC.height * LaserOriginOffsetY);
    }

    private static float GetDirectedAngleDelta(float fromAngle, float toAngle, float dirSign)
    {
        float delta = MathHelper.WrapAngle(toAngle - fromAngle);
        if (dirSign > 0f)
        {
            if (delta < 0f)
                delta += MathHelper.TwoPi;
            return delta;
        }

        if (delta > 0f)
            delta -= MathHelper.TwoPi;
        return -delta;
    }

    private static bool IsAngleWithinSmallerArc(float firstAngle, float secondAngle, float targetAngle)
    {
        float ccw = MathHelper.WrapAngle(firstAngle - secondAngle);
        if (ccw < 0f)
            ccw += MathHelper.TwoPi;

        if (ccw <= MathHelper.Pi)
            return IsAngleWithinArcCCW(secondAngle, firstAngle, targetAngle);

        return IsAngleWithinArcCCW(firstAngle, secondAngle, targetAngle);
    }

    private static bool IsAngleWithinArcCCW(float startAngle, float endAngle, float targetAngle)
    {
        float arc = GetArcCCW(startAngle, endAngle);

        float toTarget = MathHelper.WrapAngle(targetAngle - startAngle);
        if (toTarget < 0f)
            toTarget += MathHelper.TwoPi;

        return toTarget <= arc;
    }

    private static float GetArcCCW(float startAngle, float endAngle)
    {
        float arc = MathHelper.WrapAngle(endAngle - startAngle);
        if (arc < 0f)
            arc += MathHelper.TwoPi;
        return arc;
    }

    private static float GetTwoFrontsDirectionSign(float firstAngle, float secondAngle, float playerAngle)
    {
        if (IsPlayerInClosingArc(firstAngle, secondAngle, playerAngle, -1f))
            return -1f;
        if (IsPlayerInClosingArc(firstAngle, secondAngle, playerAngle, 1f))
            return 1f;
        return -1f;
    }

    private static bool IsPlayerInClosingArc(float firstAngle, float secondAngle, float playerAngle, float dirSign)
    {
        float step = MathHelper.ToRadians(1f);
        float firstStep = firstAngle + dirSign * step;
        float secondStep = secondAngle - dirSign * step;

        float arcFromSecond = GetArcCCW(secondAngle, firstAngle);
        float arcFromSecondStep = GetArcCCW(secondStep, firstStep);
        bool arcFromSecondShrinks = arcFromSecondStep < arcFromSecond;

        if (arcFromSecondShrinks)
            return IsAngleWithinArcCCW(secondAngle, firstAngle, playerAngle);

        return IsAngleWithinArcCCW(firstAngle, secondAngle, playerAngle);
    }

    private static float QuantizeToCardinal(float angle)
    {
        float best = 0f;
        float min = float.MaxValue;
        float[] options = { 0f, MathHelper.PiOver2, MathHelper.Pi, MathHelper.Pi + MathHelper.PiOver2 };
        foreach (float opt in options)
        {
            float d = Math.Abs(MathHelper.WrapAngle(angle - opt));
            if (d < min)
            {
                min = d;
                best = opt;
            }
        }
        return best;
    }

    private void SpawnLaserBeam(Vector2 origin, float targetAngle, int beamType)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        var proj = Projectile.NewProjectileDirect(
            NPC.GetSource_FromAI(),
            origin,
            Vector2.Zero,
            ModContent.ProjectileType<NightmareLaserBeam>(),
            LaserDamage,
            0f);
        proj.ai[0] = targetAngle;
        proj.ai[1] = beamType;
        proj.ai[2] = NightmareLaserBeam.FixedThreeCutMode;
        proj.timeLeft = LaserDurationTicks;
        if (proj.ModProjectile is NightmareLaserBeam beam)
            beam.BindToBoss(NPC.whoAmI, emitOriginRing: beamType == 1);
    }

    private int SpawnRotatingLaser(Vector2 origin, float startAngle, float rotateDegrees, int timeLeft, bool emitOriginRing)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return -1;

        var proj = Projectile.NewProjectileDirect(
            NPC.GetSource_FromAI(),
            origin,
            Vector2.Zero,
            ModContent.ProjectileType<NightmareLaserBeam>(),
            LaserDamage,
            0f);
        proj.ai[0] = startAngle;
        proj.ai[1] = rotateDegrees;
        proj.ai[2] = TwoFrontsSpeedMultiplier;
        proj.timeLeft = Math.Max(2, timeLeft);
        if (proj.ModProjectile is NightmareLaserBeam beam)
            beam.BindToBoss(NPC.whoAmI, emitOriginRing);
        return proj.whoAmI;
    }

    /// <summary>
    /// 二阶段扫射角速度：基础值再按玩家到原点的距离补偿（越远角速度越低），
    /// 让外圈站位的切向速度不至于翻倍。
    /// </summary>
    private static float CalculateTwoFrontsSpeedMultiplier(float distance, bool finalPhase)
    {
        float baseSpeed = finalPhase ? 0.46f : TwoFrontsRotateSpeedMultiplier;
        return baseSpeed * 500f / MathHelper.Clamp(distance, 500f, 850f);
    }

    /// <summary>
    /// 使用缓存的扫射角速度；未经历 Begin（重连/中途同步）时按默认距离兜底，
    /// 避免取到 0 导致激光完全不转。
    /// </summary>
    private float TwoFrontsSpeedMultiplier => _twoFrontsSpeedMultiplier > 0f
        ? _twoFrontsSpeedMultiplier
        : CalculateTwoFrontsSpeedMultiplier(600f, (NucleusPhase)_combatPhase == NucleusPhase.SecondPhase);

    private static Vector2 GetAdaptiveAimPosition(Player target)
    {
        Vector2 lead = target.velocity * 18f;
        if (lead.LengthSquared() > 240f * 240f)
            lead = lead.SafeNormalize(Vector2.Zero) * 240f;
        return target.Center + lead;
    }

    private void UpdateStaticLaserAttack()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        if (!_staticLaserInitialized)
            InitializeStaticLaserState();

        switch (_staticLaserState)
        {
            case StaticLaserState.Cooldown:
                _staticLaserTimer++;
                if (_staticLaserTimer >= LaserCooldownTicks)
                {
                    _staticLaserTimer = 0;
                    _staticLaserState = StaticLaserState.Telegraph;
                    SpawnStaticTelegraphs();
                    NPC.netUpdate = true;
                }
                break;
            case StaticLaserState.Telegraph:
                _staticLaserTimer++;
                if (_staticLaserTimer >= LaserTelegraphTicks)
                {
                    _staticLaserTimer = 0;
                    _staticLaserState = StaticLaserState.Firing;
                    SpawnStaticBeams();
                    NPC.netUpdate = true;
                }
                break;
            case StaticLaserState.Firing:
                _staticLaserTimer++;
                if (_staticLaserTimer >= StaticLaserSequenceTicks)
                {
                    _staticLaserTimer = 0;
                    _staticLaserState = StaticLaserState.Cooldown;
                    _staticLaserMode = 1 - _staticLaserMode;
                    ClearStaticLaserProjectiles();
                    NPC.netUpdate = true;
                }
                else if (_staticLaserTimer % StaticLaserSwitchTicks == StaticLaserSwitchTicks - StaticRotateTelegraphLead)
                {
                    // 45° ?�转?��??��??��??��?警线（�??��??�没?��?
                    SpawnStaticRotationTelegraphs();
                    NPC.netUpdate = true;
                }
                else if (_staticLaserTimer % StaticLaserSwitchTicks == 0)
                {
                    RotateStaticBeamsToNextPattern();
                    NPC.netUpdate = true;
                }
                break;
        }
    }

    private void StopStaticLaserAttack()
    {
        if (!_staticLaserInitialized)
            return;

        ClearStaticLaserProjectiles();
        _staticLaserTimer = 0;
        _staticLaserState = StaticLaserState.Cooldown;
        _staticLaserInitialized = false;
        if (Main.netMode != NetmodeID.MultiplayerClient)
            NPC.netUpdate = true;
    }

    private void InitializeStaticLaserState()
    {
        _staticLaserInitialized = true;
        _staticLaserTimer = 0;
        _staticLaserState = StaticLaserState.Cooldown;
        ResetStaticLaserIds();
        NPC.netUpdate = true;
    }

    private void ResetStaticLaserIds()
    {
        for (int i = 0; i < _staticTelegraphIds.Length; i++)
            _staticTelegraphIds[i] = -1;
        for (int i = 0; i < _staticBeamIds.Length; i++)
            _staticBeamIds[i] = -1;
    }

    private void SpawnStaticTelegraphs()
    {
        ResetStaticLaserIds();
        Vector2 origin = GetLaserOrigin();
        for (int i = 0; i < StaticCrossAngles.Length; i++)
        {
            _staticTelegraphIds[i] = SpawnStaticTelegraph(origin, StaticCrossAngles[i]);
            _staticTelegraphIds[i + StaticCrossAngles.Length] = SpawnStaticTelegraph(origin, StaticXAngles[i]);
        }
    }

    private void SpawnStaticBeams()
    {
        Vector2 origin = GetLaserOrigin();
        float[] angles = _staticLaserMode == 0 ? StaticCrossAngles : StaticXAngles;
        for (int i = 0; i < angles.Length; i++)
            _staticBeamIds[i] = SpawnStaticBeam(origin, angles[i], i);
    }

    private void RotateStaticBeamsToNextPattern()
    {
        int nextMode = 1 - _staticLaserMode;
        float rotationDegrees = nextMode == 1 ? 45f : -45f;
        for (int i = 0; i < _staticBeamIds.Length; i++)
        {
            int beamId = _staticBeamIds[i];
            if (beamId < 0 || beamId >= Main.maxProjectiles)
                continue;

            Projectile projectile = Main.projectile[beamId];
            if (!projectile.active
                || projectile.ModProjectile is not NightmareLaserBeam beam
                || !beam.IsOwnedBy(NPC.whoAmI)
                || !beam.IsStaticBeam)
                continue;

            beam.ReconfigureRotation(
                projectile.rotation,
                rotationDegrees,
                StaticLaserRotationSpeedMultiplier,
                timeLeft: 2);
        }

        _staticLaserMode = nextMode;
    }

    private int SpawnStaticTelegraph(Vector2 origin, float angle, int? timeLeft = null, bool isDecoy = false)
    {
        var proj = Projectile.NewProjectileDirect(
            NPC.GetSource_FromAI(),
            origin,
            Vector2.Zero,
            ModContent.ProjectileType<NightmareLaserTelegraph>(),
            0,
            0f);
        proj.ai[0] = angle;
        proj.timeLeft = timeLeft ?? (LaserTelegraphTicks + 1);
        if (proj.ModProjectile is NightmareLaserTelegraph telegraph)
            telegraph.BindToBoss(NPC.whoAmI, isDecoy);
        return proj.whoAmI;
    }

    /// <summary>?�态�???45° ?��??��??��?警�??��?一套图案铺线�?/summary>
    private void SpawnStaticRotationTelegraphs()
    {
        Vector2 origin = GetLaserOrigin();
        int nextMode = 1 - _staticLaserMode;
        float[] angles = nextMode == 0 ? StaticCrossAngles : StaticXAngles;
        for (int i = 0; i < angles.Length; i++)
            SpawnStaticTelegraph(origin, angles[i], StaticRotateTelegraphLead + 6, isDecoy: true);
    }

    private int SpawnStaticBeam(Vector2 origin, float angle, int beamIndex)
    {
        var proj = Projectile.NewProjectileDirect(
            NPC.GetSource_FromAI(),
            origin,
            Vector2.Zero,
            ModContent.ProjectileType<NightmareLaserBeam>(),
            LaserDamage,
            0f);
        proj.ai[0] = angle;
        proj.ai[1] = 0f;
        proj.ai[2] = StaticLaserRotationSpeedMultiplier;
        proj.timeLeft = StaticLaserSequenceTicks + 1;
        if (proj.ModProjectile is NightmareLaserBeam beam)
            beam.BindToBoss(
                NPC.whoAmI,
                emitOriginRing: beamIndex == 0,
                staticPatternBeam: true);
        return proj.whoAmI;
    }

    private void ClearStaticLaserProjectiles()
    {
        int beamType = ModContent.ProjectileType<NightmareLaserBeam>();
        int telegraphType = ModContent.ProjectileType<NightmareLaserTelegraph>();
        for (int i = 0; i < _staticTelegraphIds.Length; i++)
            ClearStaticProjectileById(_staticTelegraphIds[i], telegraphType, requireStaticBeam: false);
        for (int i = 0; i < _staticBeamIds.Length; i++)
            ClearStaticProjectileById(_staticBeamIds[i], beamType, requireStaticBeam: true);
        ResetStaticLaserIds();
    }

    private void ClearStaticBeamProjectiles()
    {
        int beamType = ModContent.ProjectileType<NightmareLaserBeam>();
        for (int i = 0; i < _staticBeamIds.Length; i++)
        {
            ClearStaticProjectileById(_staticBeamIds[i], beamType, requireStaticBeam: true);
            _staticBeamIds[i] = -1;
        }
    }

    private void ClearStaticProjectileById(int id, int expectedType, bool requireStaticBeam)
    {
        if (id < 0 || id >= Main.maxProjectiles)
            return;

        Projectile proj = Main.projectile[id];
        if (proj == null || !proj.active || proj.type != expectedType)
            return;
        if (proj.ModProjectile is NightmareLaserBeam beam)
        {
            if (!beam.IsOwnedBy(NPC.whoAmI) || (requireStaticBeam && !beam.IsStaticBeam))
                return;
        }
        else if (proj.ModProjectile is NightmareLaserTelegraph telegraph)
        {
            if (!telegraph.IsOwnedBy(NPC.whoAmI))
                return;
        }
        else
        {
            return;
        }
        proj.Kill();
    }
}
