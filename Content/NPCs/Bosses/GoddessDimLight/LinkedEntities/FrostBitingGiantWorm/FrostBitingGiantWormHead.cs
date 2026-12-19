using System;
using Luxcinder.Content.NPCs.LinkedEntities;
using Luxcinder.Core.Physics;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.GoddessDimLight.LinkedEntities;

[AutoloadBossHead]
internal sealed partial class FrostBitingGiantWormHead : BaseWormHead<FrostBitingGiantWormBody, FrostBitingGiantWormTail>
{
    public override bool IsLoadingEnabled(Mod mod) => BossContentAvailability.FrostBitingGiantWorm;
    public override string Texture =>
        "Luxcinder/Content/NPCs/Bosses/GoddessDimLight/LinkedEntities/FrostBitingGiantWorm/FrostBitingGiantWormHead";
    public static int Life => Main.masterMode ? 6000 : Main.expertMode ? 6000 : 8000;
    // 66 body segments: the ~3,221 px head-to-tail chain wraps ~288° / 330° / 385° around the player
    // at the 40 / 35 / 30 tile orbit radii, so real body-emitted volleys cover enough arc for the
    // <=120 degree dodge-gap rule to hold without moving the emitters off the body.
    internal const int BodySegmentCountValue = 66;
    internal const int HeadHeight = 90;
    internal const int BodyHeight = 52;
    internal const int TailHeight = 92;
    internal const float DrawScale = 0.75f;
    internal const float ChainSpacingFactor = 0.4572f;
    internal const float BodySpacing = BodyHeight * 2f * ChainSpacingFactor;
    internal const float FirstBodySpacing = (HeadHeight + BodyHeight) * ChainSpacingFactor;
    internal const float TrailCoverage = FirstBodySpacing + (BodySegmentCountValue - 1) * BodySpacing
        + (BodyHeight + TailHeight) * ChainSpacingFactor + 280f;
    private const int DeathDuration = 180;

    private enum AttackState : byte
    {
        Burrowing, SpikePositioning, SpikeWindup, SpikeCharging, SpikeDiving, Dying, CrossingTurn, BreachLeap,
        FrostOrbit, FrostSkyStrike, FrostArcDive
    }

    private AttackState _state;
    private int _stateTimer;
    private int _attackSide = 1;
    private int _comboSequence;
    private int _passIndex;
    private bool _segmentsSpawned;
    private FrostWormAttackProfile _profile;
    private Vector2 _stagingPoint;
    private Vector2 _chargeAnchor;
    private Vector2 _chargeOrigin;
    private Vector2 _chargeDirection = -Vector2.UnitY;
    private float _chargeLength;
    private bool _aimLocked;
    private Vector2 _windupStart;
    private Vector2 _windupEntryVelocity;
    private Vector2 _windupNormal;
    private Vector2 _diveStart;
    private Vector2 _diveEnd;
    private Vector2 _diveEntryVelocity;
    private Vector2 _diveExitVelocity;
    private PhysicsSteering2D _steering;
    private PhysicsDistanceTrail2D _bodyTrail;
    private Vector2 _contactStart;
    private bool _headContact;
    private bool _escaping;
    private int _snapshotTimer;
    private PhysicsTurn2D _turn;
    private Vector2 _incomingVelocity;
    private Vector2 _pathWave;
    private Vector2 _pathArch;
    private float _surfaceY;
    private float _swimClock;
    private float _tailDeflection;
    private DampedSpring2D _tailSpring;
    private int _lockedAimTicks;
    private float _chargeTravel;
    private bool _pathNeedsRebase;
    private bool _windupNeedsRebase;
    private bool _legacyOpeningSkills;
    private bool _encounterRetreated;

    internal bool IsDying => _state == AttackState.Dying;
    protected override bool IsAuthority => Main.netMode != NetmodeID.MultiplayerClient;

    public override void SetDefaults()
    {
        NPC.aiStyle = -1;
        NPC.width = 64;
        NPC.height = HeadHeight;
        NPC.scale = DrawScale;
        NPC.lifeMax = Life;
        NPC.defense = 5;
        NPC.damage = 36;
        NPC.knockBackResist = 0f;
        NPC.lavaImmune = true;
        NPC.noGravity = true;
        NPC.noTileCollide = true;
        NPC.behindTiles = true;
        NPC.npcSlots = 6f;
        NPC.boss = true;
        NPC.netAlways = true;
        NPC.DeathSound = SoundID.NPCDeath7;
        NPC.value = Item.buyPrice(gold: 4, silver: 50);
    }

    public override void AI()
    {
        EnsureMotion();
        EnsureSegmentsSpawned();
        _incomingVelocity = NPC.velocity;
        _contactStart = NPC.Center;
        _headContact = false;
        if (IsAuthority && ++_snapshotTimer >= 30)
        {
            _snapshotTimer = 0;
            NPC.netUpdate = true;
        }

        if (IsDying)
        {
            _stateTimer++;
            UpdateDying();
            FinishMotion();
            return;
        }
        VerifyChainBase(BodySegmentCount + 1, BodyType, TailType);
        if (!TryGetTarget(out Player target))
        {
            _escaping = true;
            NPC.velocity = _steering.UpdateVelocity(NPC.velocity, Vector2.UnitY * 16f, 0.06f, 0.9f, 0.14f);
            NPC.timeLeft = Math.Min(NPC.timeLeft, 120);
            FinishMotion();
            return;
        }
        if (_escaping)
        {
            _escaping = false;
            SetState(AttackState.Burrowing);
        }
        UpdateEncounterRetreat(target);
        NPC.timeLeft = 1800;
        // Solo-phase skill: release the dormant FrostOrbit -> FrostSkyStrike combo once when the
        // Goddess withdraws in duo phase 2. The legacy flag keeps the standalone worm test hook.
        if (IsAuthority && !_openingAttackDone && _state == AttackState.Burrowing
            && ((_legacyOpeningSkills && _comboSequence == 0) || IsWormSoloPhaseActive()))
            BeginFrostOrbit(target);
        _stateTimer++;
        switch (_state)
        {
            case AttackState.Burrowing: UpdateBurrowing(target); break;
            case AttackState.SpikePositioning: UpdateSpikePositioning(target); break;
            case AttackState.SpikeWindup: UpdateSpikeWindup(target); break;
            case AttackState.SpikeCharging: UpdateSpikeCharging(target); break;
            case AttackState.CrossingTurn: UpdateCrossingTurn(target); break;
            case AttackState.SpikeDiving: UpdateSpikeDiving(); break;
            case AttackState.BreachLeap: UpdateBreachLeap(); break;
            case AttackState.FrostOrbit: UpdateFrostOrbit(target); break;
            case AttackState.FrostSkyStrike: UpdateFrostSkyStrike(target); break;
            case AttackState.FrostArcDive: UpdateFrostArcDive(target); break;
        }
        FinishMotion();
    }

    private void FinishMotion()
    {
        ApplyPhysicalTurning();
        if (_pathNeedsRebase)
        {
            _diveStart = NPC.Center + NPC.velocity;
            _diveEntryVelocity = NPC.velocity;
            _pathNeedsRebase = false;
        }
        if (_windupNeedsRebase)
        {
            _windupStart = NPC.Center + NPC.velocity;
            _windupEntryVelocity = NPC.velocity;
            Vector2 toward = (_chargeAnchor - _windupStart).SafeNormalize(-Vector2.UnitY);
            _stagingPoint = _windupStart - toward * 58f;
            _windupNormal = new Vector2(-toward.Y, toward.X);
            _windupNeedsRebase = false;
        }
        RecordBodyPath();
        UpdateChargeEffects();
    }

    private void UpdateBurrowing(Player target)
    {
        if (_stateTimer == 1) _surfaceY = FindSurfaceY(target.Center);
        var cruise = FrostWormAttackProfile.FromHealth(NPC.life, NPC.lifeMax);
        if (IsAuthority && _soloArcDivePending)
        {
            if (!IsWormSoloPhaseActive())
            {
                _soloArcDivePending = false;
            }
            else
            {
                float surfaceY = FindSurfaceY(target.Center);
                Vector2 diveTarget = new(NPC.Center.X, surfaceY + TrailCoverage + 200f);
                SteerTowards(diveTarget, MathF.Max(cruise.CruiseSpeed, 38f), 0.22f);
                if (IsWormCompletelyUnderground(target))
                {
                    _soloArcDivePending = false;
                    BeginFrostArcDive();
                }
                return;
            }
        }
        float time = (_comboSequence * 97f + _stateTimer) * 0.045f;
        Vector2 flank = new(MathF.Sin(time) * 470f, 300f + MathF.Sin(time * 1.7f) * 130f);
        flank.Y = Math.Max(flank.Y, _surfaceY + 170f - target.Center.Y);
        SteerTowards(target.Center + flank + LimitedPlayerLead(target, 10f), cruise.CruiseSpeed, 0.13f);
        bool submerged = NPC.Center.Y >= _surfaceY + 80f;
        if (_stateTimer >= cruise.BurrowTicks && (submerged || _stateTimer >= cruise.BurrowTicks + 120)
            && IsAuthority && !_encounterRetreated && !_soloArcDivePending)
        {
            _profile = cruise;
            _passIndex = 0;
            _attackSide = (NPC.Center.X >= target.Center.X) ? 1 : -1;
            _comboSequence++;
            _surfaceY = FindSurfaceY(target.Center);
            _chargeAnchor = target.Center + LimitedPlayerLead(target, 10f);
            _stagingPoint = GetFlankPoint(_chargeAnchor);
            Vector2 leapEnd = new(target.Center.X - _attackSide * 640f, _surfaceY + 220f);
            BeginPath(leapEnd, new Vector2(-_attackSide * 15f, 12f));
            _pathWave = new Vector2(_attackSide * 150f, 0f);
            _pathArch = new Vector2(0f, -560f);
            SetState(AttackState.BreachLeap);
        }
    }

    private Vector2 GetFlankPoint(Vector2 anchor)
    {
        // Alternate low-to-high, high-to-low and lateral entries on successive passes.
        float height = ((_comboSequence + _passIndex) % 3) switch { 0 => -280f, 1 => 300f, _ => 70f };
        return anchor + new Vector2(_attackSide * _profile.FlankDistance, height);
    }

    private void UpdateSpikePositioning(Player target)
    {
        _chargeAnchor = target.Center + LimitedPlayerLead(target, 10f);
        _stagingPoint = GetFlankPoint(_chargeAnchor);
        SteerTowards(_stagingPoint, _profile.RepositionSpeed, 0.16f);
        if ((Vector2.DistanceSquared(NPC.Center, _stagingPoint) < 80f * 80f || _stateTimer >= 100)
            && IsAuthority && !_encounterRetreated && !IsGoddessSlashThreat())
            BeginSpikeWindup(target);
    }

    private void BeginSpikeWindup(Player target)
    {
        _windupStart = NPC.Center + NPC.velocity;
        _windupEntryVelocity = NPC.velocity;
        _chargeAnchor = target.Center + LimitedPlayerLead(target, 10f);
        Vector2 toward = (_chargeAnchor - _windupStart).SafeNormalize(-Vector2.UnitY);
        _stagingPoint = _windupStart - toward * 58f;
        _windupNormal = new Vector2(-toward.Y, toward.X);
        _chargeDirection = toward;
        _aimLocked = false;
        _lockedAimTicks = 0;
        _steering.Reset();
        _windupNeedsRebase = true;
        SetState(AttackState.SpikeWindup);
    }

    private void UpdateSpikeWindup(Player target)
    {
        int trackingTicks = _profile.WindupTicks - _profile.LockTicks;
        var pullback = new PhysicsPath2D(_windupStart, _stagingPoint, _windupEntryVelocity, Vector2.Zero, trackingTicks);
        float previousTime = Math.Min(_stateTimer - 1, trackingTicks);
        float nextTime = Math.Min(_stateTimer, trackingTicks);
        Vector2 expected = WindupPoint(pullback, previousTime, trackingTicks);
        Vector2 next = WindupPoint(pullback, nextTime, trackingTicks);
        NPC.velocity = next - expected + PhysicsMotion2D.ClampMagnitude(expected - NPC.Center, 3f);
        if (_stateTimer >= trackingTicks) NPC.velocity = Vector2.Zero;
        if (!_aimLocked)
        {
            _chargeAnchor = target.Center + LimitedPlayerLead(target, 14f);
            _chargeDirection = (_chargeAnchor - _stagingPoint).SafeNormalize(-Vector2.UnitY);
            _chargeLength = _profile.CompletePassLength(Math.Clamp(Vector2.Distance(_stagingPoint, _chargeAnchor) + 420f, 720f, 1800f));
            float angleError = MathF.Abs(PhysicsMotion2D.WrapAngle(_chargeDirection.ToRotation() - _turn.Heading));
            if (_stateTimer >= trackingTicks && _incomingVelocity.LengthSquared() < 0.0001f
                && angleError < 0.03f && MathF.Abs(_turn.AngularVelocity) < 0.01f && IsAuthority)
            {
                _aimLocked = true;
                _chargeDirection = _turn.Heading.ToRotationVector2();
                _chargeOrigin = NPC.Center;
                _turn.Reset(_turn.Heading);
                NPC.netUpdate = true;
            }
        }
        else _lockedAimTicks++;
        if (_stateTimer >= _profile.WindupTicks && _lockedAimTicks >= _profile.LockTicks && IsAuthority)
        {
            // Rebase onto the actual body after settling; the locked direction never tracks the player again.
            _chargeOrigin = NPC.Center;
            NPC.velocity = Vector2.Zero;
            _steering.Reset();
            _chargeTravel = 0f;
            SetState(AttackState.SpikeCharging);
        }
    }

    private Vector2 WindupPoint(in PhysicsPath2D path, float time, float trackingTicks)
    {
        float progress = MathHelper.Clamp(time / trackingTicks, 0f, 1f);
        float envelope = MathF.Sin(MathHelper.Pi * progress);
        return path.GetPosition(time) + _windupNormal * (MathF.Sin(progress * MathHelper.TwoPi) * envelope * 26f * _attackSide);
    }

    private void UpdateSpikeCharging(Player target)
    {
        float speed = _profile.ChargeDistance(_stateTimer) - _profile.ChargeDistance(_stateTimer - 1);
        NPC.velocity = _chargeDirection * speed;
        _headContact = speed > 0f;
        if (_chargeTravel + speed >= _chargeLength && IsAuthority)
        {
            _passIndex++;
            if (_passIndex < _profile.Passes) BeginCrossingTurn(target);
            else BeginSpikeDive(target);
        }
    }

    private void BeginCrossingTurn(Player target)
    {
        _attackSide *= -1;
        _chargeAnchor = target.Center + LimitedPlayerLead(target, 12f);
        _stagingPoint = GetFlankPoint(_chargeAnchor);
        BeginPath(_stagingPoint, (_chargeAnchor - _stagingPoint).SafeNormalize(-Vector2.UnitY) * 9f);
        _pathWave = new Vector2(0f, _attackSide * 115f);
        SetState(AttackState.CrossingTurn);
    }

    private void UpdateCrossingTurn(Player target)
    {
        if (_stateTimer >= _profile.TurnTicks)
        {
            if (IsAuthority && !_encounterRetreated && !IsGoddessSlashThreat())
                BeginSpikeWindup(target);
            else
                NPC.velocity = Vector2.Zero;
            return;
        }
        FollowPath(_profile.TurnTicks);
    }

    private void BeginSpikeDive(Player target)
    {
        _surfaceY = FindSurfaceY(target.Center);
        Vector2 end = new(target.Center.X - _attackSide * 380f, _surfaceY + 420f);
        BeginPath(end, new Vector2(-_attackSide * 12f, 10f));
        _pathWave = new Vector2(_attackSide * 160f, 0f);
        _pathArch = new Vector2(0f, -90f);
        SetState(AttackState.SpikeDiving);
    }

    private void BeginPath(Vector2 end, Vector2 exitVelocity)
    {
        _diveStart = NPC.Center + NPC.velocity;
        _diveEntryVelocity = NPC.velocity;
        _diveEnd = end;
        _diveExitVelocity = exitVelocity;
        _pathWave = Vector2.Zero;
        _pathArch = Vector2.Zero;
        _steering.Reset();
        _pathNeedsRebase = true;
    }

    private void FollowPath(int duration)
    {
        var path = new PhysicsPath2D(_diveStart, _diveEnd, _diveEntryVelocity, _diveExitVelocity, duration);
        Vector2 expected = path.GetSerpentinePosition(_stateTimer - 1f, _pathWave, _pathArch);
        Vector2 next = path.GetSerpentinePosition(_stateTimer, _pathWave, _pathArch);
        NPC.velocity = next - expected + PhysicsMotion2D.ClampMagnitude((expected - NPC.Center) * 0.18f, 9f);
    }

    private void UpdateSpikeDiving()
    {
        FollowPath(_profile.RecoveryTicks);
        if (_stateTimer >= _profile.RecoveryTicks && IsAuthority)
        {
            _steering.Reset();
            if (!TryBeginSoloUltimate())
            {
                TryQueueSoloArcDive();
                SetState(AttackState.Burrowing);
            }
        }
    }

    private void SteerTowards(Vector2 destination, float maximumSpeed, float response)
    {
        Vector2 offset = destination - NPC.Center;
        Vector2 desired = offset.SafeNormalize(Vector2.Zero) * Math.Min(maximumSpeed, offset.Length() * 0.10f);
        NPC.velocity = _steering.UpdateVelocity(NPC.velocity, desired, response, 2.6f, 0.22f);
    }

    private static Vector2 LimitedPlayerLead(Player target, float ticks)
        => PhysicsMotion2D.ClampMagnitude(target.velocity * ticks, 180f);

    private bool TryGetTarget(out Player target)
    {
        if ((!NPC.HasValidTarget || Main.player[NPC.target].dead) && IsAuthority)
        {
            int previous = NPC.target;
            NPC.TargetClosest(false);
            if (previous != NPC.target) NPC.netUpdate = true;
        }
        target = NPC.HasValidTarget ? Main.player[NPC.target] : null;
        float maximumRange = _state == AttackState.FrostSkyStrike || _state == AttackState.FrostArcDive
            || _encounterRetreated ? 12000f : 6000f;
        return target != null && target.active && !target.dead
            && Vector2.DistanceSquared(target.Center, NPC.Center) < maximumRange * maximumRange;
    }

    private void SetState(AttackState state)
    {
        _state = state;
        _stateTimer = 0;
        NPC.netUpdate = true;
    }

    private void UpdateDying()
    {
        NPC.dontTakeDamage = true;
        NPC.velocity = _steering.UpdateVelocity(NPC.velocity, Vector2.UnitY * 6f, 0.05f, 0.7f, 0.12f);
        if (_stateTimer >= DeathDuration && IsAuthority) { NPC.life = 0; NPC.checkDead(); }
    }

    public override bool CanHitPlayer(Player target, ref int cooldownSlot)
    {
        cooldownSlot = ImmunityCooldownID.Bosses;
        return _headContact && !IsDying && !_escaping && !_encounterRetreated;
    }

    public override bool ModifyCollisionData(Rectangle victimHitbox, ref int immunityCooldownSlot,
        ref MultipliableFloat damageMultiplier, ref Rectangle npcHitbox)
    {
        immunityCooldownSlot = ImmunityCooldownID.Bosses;
        npcHitbox = _headContact && !IsDying && !_escaping && !_encounterRetreated
            && PhysicsSweep2D.IntersectsAabb(_contactStart, NPC.Center, NPC.Size, victimHitbox)
            ? victimHitbox : Rectangle.Empty;
        return false;
    }

    public override bool CheckDead()
    {
        if (IsDying) return _stateTimer >= DeathDuration;
        SetState(AttackState.Dying);
        NPC.life = 1;
        NPC.dontTakeDamage = true;
        _headContact = false;
        return false;
    }
}
