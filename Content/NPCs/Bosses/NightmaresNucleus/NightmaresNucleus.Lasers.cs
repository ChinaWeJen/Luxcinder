using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Content.NPCs;
using Luxcinder.Content.Projectiles.Bosses.NightmaresNucleusProjectiles;

namespace Luxcinder.Content.NPCs.Bosses.NightmaresNucleus;

public partial class NightmaresNucleus
{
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

    private static void ClearAllLaserProjectiles()
    {
        int beamType = ModContent.ProjectileType<NightmareLaserBeam>();
        int telegraphType = ModContent.ProjectileType<NightmareLaserTelegraph>();
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile proj = Main.projectile[i];
            if (proj == null || !proj.active)
                continue;
            if (proj.type == beamType || proj.type == telegraphType)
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
        _breathTimer = 0;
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
        Vector2 toTarget = (target.Center - origin).SafeNormalize(Vector2.UnitX);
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
        SpawnLaserRingVfx(origin);
        SpawnLaserBeam(origin, _threeCutAngle, 0);
        SpawnLaserBeam(origin, _threeCutAngle, 1);
        SpawnLaserBeam(origin, _threeCutAngle, 2);
        _threeCutSpawned = true;
        _usedThreeCut = true;
        TrySummonGrasp();
    }

    private void EndThreeCut()
    {
        LaserPhase = (int)LaserPhaseState.TwoFrontsDelay;
        LaserTimer = 0;
        StartLaserOutro();
        NPC.netUpdate = true;
    }

    private void SpawnLaserTelegraph(Vector2 origin, float angle)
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
        proj.netUpdate = true;
    }

    private void SpawnTwoFrontsTelegraph(Vector2 origin, float firstAngle, float secondAngle)
    {
        SpawnLaserTelegraph(origin, firstAngle);
        SpawnLaserTelegraph(origin, secondAngle);
    }

    private void StartTwoFronts()
    {
        LaserPhase = (int)LaserPhaseState.TwoFronts;
        LaserTimer = 0;
        _breathTimer = 0;
        NPC.netUpdate = true;

        Vector2 origin = GetLaserOrigin();
        NPCUtils.TargetIfRequired(this);
        var target = NPCUtils.GetTargetPlayer(NPC.target);
        Vector2 toTarget = target != null ? (target.Center - origin).SafeNormalize(Vector2.UnitX) : Vector2.UnitX;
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

        _twoFrontsBaseAngle = baseAngle;
        _twoFrontsFirstStartAngle = firstStart;
        _twoFrontsSecondStartAngle = secondStart;
        _twoFrontsDirectionSign = GetTwoFrontsDirectionSign(_twoFrontsFirstStartAngle, _twoFrontsSecondStartAngle, playerAngle);
        SetupTwoFrontsApproach();
        _twoFrontsJointRotateTicks = NightmareLaserBeam.GetRotationTicks(TwoFrontsJointRotateDegrees, TwoFrontsRotateSpeedMultiplier);
        _twoFrontsTotalTicks = LaserTelegraphTicks + _twoFrontsApproachTicks + LaserTelegraphTicks + _twoFrontsJointRotateTicks + TwoFrontsJointHoldTicks;

        ClearTwoFrontsBeams();
        _twoFrontsApproachSpawned = false;
        _twoFrontsJointTelegraphSpawned = false;
        _twoFrontsJointSpawned = false;
        SpawnTwoFrontsTelegraph(origin, _twoFrontsFirstStartAngle, _twoFrontsSecondStartAngle);
        _usedTwoFronts = true;
        TrySummonGrasp();
    }

    private void SetupTwoFrontsApproach()
    {
        float gapRad = MathHelper.ToRadians(TwoFrontsMinGapDegrees);
        float delta0 = MathHelper.WrapAngle(_twoFrontsFirstStartAngle - _twoFrontsSecondStartAngle);
        float dirSign = _twoFrontsDirectionSign;
        float deltaToPos = GetDirectedAngleDelta(delta0, gapRad, dirSign);
        float deltaToNeg = GetDirectedAngleDelta(delta0, -gapRad, dirSign);
        float relativeDelta = Math.Min(deltaToPos, deltaToNeg);
        float perBeamRad = relativeDelta * 0.5f;

        _twoFrontsApproachRotateDegrees = MathHelper.ToDegrees(perBeamRad);
        _twoFrontsApproachTicks = NightmareLaserBeam.GetRotationTicks(_twoFrontsApproachRotateDegrees, TwoFrontsRotateSpeedMultiplier);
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
            SpawnLaserRingVfx(origin);
            ClearTwoFrontsBeams();
            float firstRotate = _twoFrontsDirectionSign * _twoFrontsApproachRotateDegrees;
            float secondRotate = -_twoFrontsDirectionSign * _twoFrontsApproachRotateDegrees;
            int timeLeft = _twoFrontsApproachTicks + LaserTelegraphTicks + _twoFrontsJointRotateTicks + TwoFrontsJointHoldTicks + 1;
            _twoFrontsFirstBeamId = SpawnRotatingLaser(origin, _twoFrontsFirstStartAngle, firstRotate, timeLeft);
            _twoFrontsSecondBeamId = SpawnRotatingLaser(origin, _twoFrontsSecondStartAngle, secondRotate, timeLeft);
            _twoFrontsApproachSpawned = true;
        }

        if (!_twoFrontsJointTelegraphSpawned && t >= jointTelegraphStart)
        {
            Vector2 origin = GetLaserOrigin();
            SpawnTwoFrontsTelegraph(origin, _twoFrontsFirstJointStartAngle, _twoFrontsSecondJointStartAngle);
            _twoFrontsJointTelegraphSpawned = true;
        }

        if (!_twoFrontsJointSpawned && t >= jointStart)
        {
            Vector2 origin = GetLaserOrigin();
            SpawnLaserRingVfx(origin);
            float jointRotate = _twoFrontsDirectionSign * TwoFrontsJointRotateDegrees;
            int timeLeft = _twoFrontsJointRotateTicks + TwoFrontsJointHoldTicks + 1;
            bool firstOk = TryReconfigureRotatingLaser(_twoFrontsFirstBeamId, _twoFrontsFirstJointStartAngle, jointRotate, timeLeft);
            bool secondOk = TryReconfigureRotatingLaser(_twoFrontsSecondBeamId, _twoFrontsSecondJointStartAngle, jointRotate, timeLeft);
            if (!firstOk)
                _twoFrontsFirstBeamId = SpawnRotatingLaser(origin, _twoFrontsFirstJointStartAngle, jointRotate, timeLeft);
            if (!secondOk)
                _twoFrontsSecondBeamId = SpawnRotatingLaser(origin, _twoFrontsSecondJointStartAngle, jointRotate, timeLeft);
            _twoFrontsJointSpawned = true;
        }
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

        proj.ai[0] = startAngle;
        proj.ai[1] = rotateDegrees;
        proj.ai[2] = TwoFrontsRotateSpeedMultiplier;
        proj.localAI[0] = 0f;
        proj.timeLeft = Math.Max(proj.timeLeft, timeLeft);
        proj.netUpdate = true;
        return true;
    }

    private static void ClearLaserById(int projectileId)
    {
        if (projectileId < 0 || projectileId >= Main.maxProjectiles)
            return;

        Projectile proj = Main.projectile[projectileId];
        if (proj != null && proj.active && proj.type == ModContent.ProjectileType<NightmareLaserBeam>())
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

    private void SpawnLaserRingVfx(Vector2 center)
    {
        if (Main.netMode == NetmodeID.Server)
            return;

        int dustCount = 48;
        float radius = NPC.width * 0.5f * NPC.scale;
        for (int i = 0; i < dustCount; i++)
        {
            float angle = MathHelper.TwoPi * (i / (float)dustCount);
            Vector2 unit = angle.ToRotationVector2();
            float jitter = Main.rand.NextFloat(-3f, 3f);
            Vector2 pos = center + unit * (radius + jitter);
            Vector2 vel = unit * Main.rand.NextFloat(0.4f, 1.4f);
            Dust d = Dust.NewDustPerfect(pos, DustID.PurpleTorch, vel, 140, default, 1.25f);
            d.noGravity = true;
        }
    }

    private void TrySummonGrasp()
    {
        if (_summonedGrasp || !_usedBreath || !_usedThreeCut || !_usedTwoFronts)
            return;

        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        var grasp = NPC.NewNPCDirect(NPC.GetSource_FromAI(), GetLaserOrigin(),
            ModContent.NPCType<NightmaresNucleusGrasp>());
        grasp.ai[0] = NPC.whoAmI;
        grasp.netUpdate = true;
        _summonedGrasp = true;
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
            BreathDamage,
            0f);
        proj.ai[0] = targetAngle;
        proj.ai[1] = beamType;
        proj.ai[2] = TwoFrontsRotateSpeedMultiplier;
        proj.timeLeft = LaserDurationTicks;
        proj.netUpdate = true;
    }

    private int SpawnRotatingLaser(Vector2 origin, float startAngle, float rotateDegrees, int timeLeft)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return -1;

        var proj = Projectile.NewProjectileDirect(
            NPC.GetSource_FromAI(),
            origin,
            Vector2.Zero,
            ModContent.ProjectileType<NightmareLaserBeam>(),
            BreathDamage,
            0f);
        proj.ai[0] = startAngle;
        proj.ai[1] = rotateDegrees;
        proj.ai[2] = TwoFrontsRotateSpeedMultiplier;
        proj.timeLeft = Math.Max(2, timeLeft);
        proj.netUpdate = true;
        return proj.whoAmI;
    }

    private void SpawnStaticLaser(Vector2 origin, float angle, int timeLeft)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        var proj = Projectile.NewProjectileDirect(
            NPC.GetSource_FromAI(),
            origin,
            Vector2.Zero,
            ModContent.ProjectileType<NightmareLaserBeam>(),
            BreathDamage,
            0f);
        proj.ai[0] = angle;
        proj.ai[1] = NightmareLaserBeam.StaticBeamType;
        proj.timeLeft = Math.Max(2, timeLeft);
        proj.netUpdate = true;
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
                }
                break;
            case StaticLaserState.Telegraph:
                _staticLaserTimer++;
                if (_staticLaserTimer >= LaserTelegraphTicks)
                {
                    _staticLaserTimer = 0;
                    _staticLaserState = StaticLaserState.Firing;
                    SpawnStaticBeams();
                }
                break;
            case StaticLaserState.Firing:
                _staticLaserTimer++;
                if (_staticLaserTimer >= LaserDurationTicks)
                {
                    _staticLaserTimer = 0;
                    _staticLaserState = StaticLaserState.Cooldown;
                    _staticLaserMode = 1 - _staticLaserMode;
                    ClearStaticLaserProjectiles();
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
        _staticLaserMode = 0;
        _staticLaserState = StaticLaserState.Cooldown;
        _staticLaserInitialized = false;
    }

    private void InitializeStaticLaserState()
    {
        _staticLaserInitialized = true;
        _staticLaserTimer = 0;
        _staticLaserMode = 0;
        _staticLaserState = StaticLaserState.Cooldown;
        ResetStaticLaserIds();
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
        float[] angles = _staticLaserMode == 0 ? StaticCrossAngles : StaticXAngles;
        for (int i = 0; i < angles.Length; i++)
            _staticTelegraphIds[i] = SpawnStaticTelegraph(origin, angles[i]);
    }

    private void SpawnStaticBeams()
    {
        Vector2 origin = GetLaserOrigin();
        SpawnLaserRingVfx(origin);
        float[] angles = _staticLaserMode == 0 ? StaticCrossAngles : StaticXAngles;
        for (int i = 0; i < angles.Length; i++)
            _staticBeamIds[i] = SpawnStaticBeam(origin, angles[i]);
    }

    private int SpawnStaticTelegraph(Vector2 origin, float angle)
    {
        var proj = Projectile.NewProjectileDirect(
            NPC.GetSource_FromAI(),
            origin,
            Vector2.Zero,
            ModContent.ProjectileType<NightmareLaserTelegraph>(),
            0,
            0f);
        proj.ai[0] = angle;
        proj.timeLeft = LaserTelegraphTicks + 1;
        proj.netUpdate = true;
        return proj.whoAmI;
    }

    private int SpawnStaticBeam(Vector2 origin, float angle)
    {
        var proj = Projectile.NewProjectileDirect(
            NPC.GetSource_FromAI(),
            origin,
            Vector2.Zero,
            ModContent.ProjectileType<NightmareLaserBeam>(),
            BreathDamage,
            0f);
        proj.ai[0] = angle;
        proj.ai[1] = NightmareLaserBeam.StaticBeamType;
        proj.timeLeft = LaserDurationTicks;
        proj.netUpdate = true;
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

    private static void ClearStaticProjectileById(int id, int expectedType, bool requireStaticBeam)
    {
        if (id < 0 || id >= Main.maxProjectiles)
            return;

        Projectile proj = Main.projectile[id];
        if (proj == null || !proj.active || proj.type != expectedType)
            return;
        if (requireStaticBeam && (int)proj.ai[1] != NightmareLaserBeam.StaticBeamType)
            return;
        proj.Kill();
    }
}
