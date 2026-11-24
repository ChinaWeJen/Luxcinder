using System;
using System.IO;
using Luxcinder.Core.Physics;
using Microsoft.Xna.Framework;

namespace Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang;

internal enum FangEncounterPhase : byte { Arrival, Observe, Approach, Hunt, Prepare, Windup, Launch, Airborne, Dash, Slide, Recovery, GrabClose, GrabHold, KickStrike, Replant }

/// <summary>Observe threats, create angles with lateral movement and commit only to useful attacks.</summary>
internal sealed class FangEncounter
{
    internal const int ArrivalTicks = 90, ObserveTicks = 45, RepeatObserveTicks = 24, RecoveryTicks = 60, PrepareTicks = 72;
    internal const float ChaseSpeed = 3.2f, ApproachSpeed = 6.5f, ApproachTurnRate = 0.018f, ApproachTurnAcceleration = 0.0012f;
    internal const float NearGap = 220f, PounceGap = 600f, PreferredGap = 380f;
    internal FangEncounterPhase Phase { get; private set; }
    internal int Timer { get; private set; }
    internal uint AttackId { get; private set; }
    internal uint SessionId { get; private set; }
    internal int CapturedPlayer { get; private set; } = -1;
    internal FangAttack Attack { get; } = new();
    internal FangHunt Hunt { get; } = new();
    internal FangTactics Tactics { get; } = new();
    internal float AttackHeading => Attack.Heading;
    internal bool Committed => FangAttack.Controls(Phase);
    // Release before the root pushes forward: a grounded victim must never be dragged into tiles.
    internal bool Holding => CapturedPlayer >= 0 && Phase is FangEncounterPhase.GrabClose or FangEncounterPhase.GrabHold;
    internal bool Invulnerable => Phase == FangEncounterPhase.Airborne;
    internal bool Retreating { get; private set; }
    internal bool PreferClose { get; private set; }
    internal bool LandingLocked => Phase != FangEncounterPhase.Windup || Timer >= Attack.WindupTicks - FangAttack.AimLockTicks;
    internal bool StrikePose => Phase is FangEncounterPhase.Launch or FangEncounterPhase.Airborne or FangEncounterPhase.Dash or FangEncounterPhase.GrabClose or FangEncounterPhase.GrabHold
        || Phase == FangEncounterPhase.Slide && CanDamage;
    internal bool CanDamage => Phase == FangEncounterPhase.Hunt && Hunt.Stage != FangHuntStage.Pause
        || Phase is FangEncounterPhase.Dash or FangEncounterPhase.KickStrike
        || Phase == FangEncounterPhase.Launch && Attack.Kind == FangAttackKind.Dash && Timer >= 2
        || Phase == FangEncounterPhase.Slide && Timer < (Attack.Kind == FangAttackKind.Pounce ? FangAttack.PounceDamageTicks : 3);
    internal float DamageMultiplier => Attack.Kind switch { FangAttackKind.Pounce => 2.35f, FangAttackKind.Dash => 1.95f, FangAttackKind.Grab => 1.5f, FangAttackKind.SideKick => 1.05f, _ => 1.15f };
    internal float Warning => Phase == FangEncounterPhase.Windup ? Math.Clamp(Timer / (float)Attack.WindupTicks, 0f, 1f) : 0f;
    internal float Cadence => Phase == FangEncounterPhase.Hunt ? Hunt.Cadence : Phase is FangEncounterPhase.Prepare or FangEncounterPhase.Recovery ? 3f : 1f;
    private uint randomState;
    private float prepareHeading, bestError;
    private int stalledTicks;
    private bool prepareLocked;
    private FangAttackKind selected;

    internal void Reset(uint seed = 1)
    {
        Phase = FangEncounterPhase.Arrival; Timer = 0; AttackId = 0; SessionId = seed == 0 ? 1u : seed;
        randomState = SessionId; PreferClose = Retreating = prepareLocked = false; CapturedPlayer = -1;
        prepareHeading = 0f; bestError = float.MaxValue; stalledTicks = 0;
        Hunt.Reset(seed); Tactics.Reset();
    }
    private float Next()
    {
        randomState ^= randomState << 13; randomState ^= randomState >> 17; randomState ^= randomState << 5;
        return (randomState >> 8) / 16777216f;
    }
    internal void TargetChanged() => Tactics.TargetChanged();
    internal void Capture(int player) { CapturedPlayer = player; Enter(FangEncounterPhase.GrabHold); }
    internal void ClearCapture() => CapturedPlayer = -1;
    internal void AbortCapture(FangBodyPose body)
    {
        CapturedPlayer = -1;
        if (Attack.Kind == FangAttackKind.Grab && Phase is FangEncounterPhase.GrabHold or FangEncounterPhase.Launch) Replant(body, Timer);
    }

    private void Replant(FangBodyPose body, int timer)
    {
        Attack.BeginReplant(body, Phase, timer);
        Enter(FangEncounterPhase.Replant);
    }

    internal bool Update(FangBodyPose body, Vector2 velocity, Vector2? target, bool feetSettled, float turn = 0f,
        FangGait gait = null, Vector2 targetVelocity = default, bool targetAttacking = false, bool grabAllowed = true, bool allowAttacks = true)
    {
        FangEncounterPhase before = Phase; Timer++;
        bool routeChanged = Tactics.Update(body, target, targetVelocity, targetAttacking, Phase is FangEncounterPhase.Observe or FangEncounterPhase.Approach);
        if (!target.HasValue && Phase is FangEncounterPhase.Prepare or FangEncounterPhase.Hunt)
            Enter(FangEncounterPhase.Observe);
        if (!target.HasValue && Phase is FangEncounterPhase.Windup or FangEncounterPhase.GrabHold or FangEncounterPhase.GrabClose)
            Replant(body, Math.Max(0, Timer - 1));
        if (Committed)
        {
            TrackAim(body, target, targetVelocity);
            bool locked = Phase == FangEncounterPhase.Windup && Timer == Attack.WindupTicks - FangAttack.AimLockTicks;
            AdvanceAttack(body); return before != Phase || locked;
        }
        if (!target.HasValue) return before != Phase;
        Vector2 offset = target.Value - body.Center; float distance = offset.Length(), gap = distance - HeadReach(body.Scale);
        bool far = gap >= FangHunt.EnterGap * body.Scale;
        FangAttackKind? opportunity = allowAttacks ? Tactics.Choose(body, target.Value, grabAllowed) : null;
        switch (Phase)
        {
            case FangEncounterPhase.Arrival when Timer >= ArrivalTicks:
                if (far) BeginHunt(); else Enter(FangEncounterPhase.Observe);
                break;
            case FangEncounterPhase.Observe:
                if (far) BeginHunt();
                else if (Timer >= (AttackId == 0 ? ObserveTicks : RepeatObserveTicks) || opportunity is FangAttackKind.Grab or FangAttackKind.Kick or FangAttackKind.SideKick)
                    Enter(FangEncounterPhase.Approach);
                break;
            case FangEncounterPhase.Approach:
                if (far) { BeginHunt(); break; }
                Retreating = distance < (Retreating ? 260f : 175f) * body.Scale && opportunity is not (FangAttackKind.Kick or FangAttackKind.SideKick);
                float error = MathF.Abs(gap - PreferredGap * body.Scale);
                if (error < bestError - body.Scale) { bestError = error; stalledTicks = 0; }
                else if (gap > PounceGap * body.Scale) stalledTicks++;
                if (stalledTicks >= 90) { BeginHunt(); break; }
                if (opportunity.HasValue)
                {
                    selected = opportunity.Value; prepareLocked = false; prepareHeading = body.Rotation;
                    Enter(FangEncounterPhase.Prepare);
                }
                break;
            case FangEncounterPhase.Hunt:
                bool changed = Hunt.Update(body, velocity, target.Value, feetSettled, turn, targetVelocity);
                if (Hunt.Finished)
                {
                    if (opportunity.HasValue && feetSettled) { selected = opportunity.Value; BeginAttack(body, gait, target.Value); }
                    else { Enter(FangEncounterPhase.Approach); PreferClose = false; }
                }
                return changed || before != Phase;
            case FangEncounterPhase.Prepare:
                if (Timer >= PrepareTicks || gap > PounceGap * body.Scale + 180f) { Enter(FangEncounterPhase.Approach); break; }
                if (!prepareLocked)
                {
                    float desiredHeading = selected is FangAttackKind.Grab or FangAttackKind.Kick or FangAttackKind.SideKick ? prepareHeading
                        : FangRig.Angle(Tactics.Aim(body, target.Value, selected) + Tactics.MeasuredVelocity * 14f - body.Center) - MathHelper.PiOver2;
                    if (selected is FangAttackKind.Pounce or FangAttackKind.Dash) prepareHeading = desiredHeading;
                    float errorAngle = PhysicsMotion2D.WrapAngle(desiredHeading - body.Rotation);
                    if (MathF.Abs(errorAngle) < 0.035f && MathF.Abs(turn) < 0.004f && velocity.LengthSquared() < 0.1f)
                    { prepareHeading = body.Rotation; prepareLocked = true; routeChanged = true; }
                }
                bool quickLeg = selected is FangAttackKind.Grab or FangAttackKind.Kick or FangAttackKind.SideKick;
                if (prepareLocked && (feetSettled || quickLeg && Timer >= 6) && velocity.LengthSquared() < 0.01f && MathF.Abs(turn) < 0.0001f)
                    BeginAttack(body, gait, target.Value);
                break;
            case FangEncounterPhase.Recovery when Timer >= (Attack.Kind is FangAttackKind.Kick or FangAttackKind.SideKick ? 20 : RecoveryTicks) && velocity.LengthSquared() < 0.01f:
                if (far) BeginHunt(); else Enter(FangEncounterPhase.Observe);
                break;
        }
        return before != Phase || routeChanged;
    }

    private void BeginAttack(FangBodyPose body, FangGait gait, Vector2 target)
    {
        Vector2 aim = selected is FangAttackKind.Pounce or FangAttackKind.Dash ? Tactics.Aim(body, target, selected) : target;
        Attack.Begin(body, gait, selected, aim); Tactics.Used(selected); CapturedPlayer = -1;
        AttackId++; if (AttackId == 0) AttackId++;
        Enter(FangEncounterPhase.Windup);
    }
    internal void PreviewStrike(FangBodyPose body, FangGait gait, FangAttackKind kind, Vector2 target)
    {
        selected = kind;
        BeginAttack(body, gait, target);
    }
    private void TrackAim(FangBodyPose body, Vector2? target, Vector2 velocity)
    {
        if (Phase != FangEncounterPhase.Windup || !target.HasValue) return;
        if (Attack.IsLegAttack) Attack.TrackLegAim(body, target.Value, velocity, Timer);
        else if (!LandingLocked) Attack.TrackLanding(target.Value, velocity, Timer, body.Scale);
    }
    internal void PredictTimer(Vector2? target = null, Vector2 velocity = default, float scale = 1f, FangBodyPose? body = null)
    {
        Timer = Math.Min(Timer + 1, 60000); if (Phase == FangEncounterPhase.Hunt) Hunt.PredictTimer();
        if (target.HasValue && Phase is FangEncounterPhase.Observe or FangEncounterPhase.Approach) Tactics.AdvanceRoute();
        FangBodyPose root = body ?? new FangBodyPose(Attack.Position(Phase, Math.Max(0, Timer - 1)), Attack.Heading, scale);
        TrackAim(root, target, velocity); AdvanceAttack(root);
    }
    private void AdvanceAttack(FangBodyPose body)
    {
        switch (Phase)
        {
            case FangEncounterPhase.Windup when Timer >= Attack.WindupTicks:
                Enter(Attack.Kind switch { FangAttackKind.Grab => FangEncounterPhase.GrabClose, FangAttackKind.Kick or FangAttackKind.SideKick => FangEncounterPhase.KickStrike, _ => FangEncounterPhase.Launch }); break;
            case FangEncounterPhase.GrabClose when Timer >= FangAttack.GrabCloseTicks:
                if (CapturedPlayer >= 0) Enter(FangEncounterPhase.GrabHold); else Replant(body, Timer - 1); break;
            case FangEncounterPhase.GrabHold when Timer >= FangAttack.GrabHoldTicks: Enter(FangEncounterPhase.Launch); break;
            case FangEncounterPhase.KickStrike when Timer >= FangAttack.KickTicks: Replant(body, Timer - 1); break;
            case FangEncounterPhase.Replant when Timer >= FangAttack.ReplantTicks: Enter(FangEncounterPhase.Recovery); break;
            case FangEncounterPhase.Launch when Timer >= FangAttack.LaunchTicks:
                Enter(Attack.Kind == FangAttackKind.Pounce ? FangEncounterPhase.Airborne : FangEncounterPhase.Dash); break;
            case FangEncounterPhase.Airborne when Timer >= Attack.FlightTicks:
            case FangEncounterPhase.Dash when Timer >= FangAttack.DashTicks: Enter(FangEncounterPhase.Slide); break;
            case FangEncounterPhase.Slide when Timer >= Attack.SlideTicks: Enter(FangEncounterPhase.Recovery); break;
        }
    }
    internal Vector2 DesiredVelocity(FangBodyPose body, Vector2? target, Vector2 targetVelocity = default)
    {
        if (!target.HasValue) return Vector2.Zero;
        if (Phase == FangEncounterPhase.Hunt) return Hunt.DesiredVelocity(body, target.Value, targetVelocity);
        if (Phase is not (FangEncounterPhase.Approach or FangEncounterPhase.Observe)) return Vector2.Zero;
        float goal = PreferClose && Tactics.IdleTicks > 90 ? 90f : PreferredGap;
        if (Retreating) goal = 100f;
        return Tactics.Move(body, target.Value, goal * body.Scale, Phase == FangEncounterPhase.Observe ? 3.5f : ApproachSpeed);
    }
    internal float? Facing(FangBodyPose body, Vector2? target, Vector2 targetVelocity = default)
    {
        if (Committed) return Attack.Heading;
        if (Phase == FangEncounterPhase.Prepare)
            return prepareLocked && MathF.Abs(PhysicsMotion2D.WrapAngle(prepareHeading - body.Rotation)) < 0.015f ? body.Rotation : prepareHeading;
        if (Phase == FangEncounterPhase.Hunt && target.HasValue) return Hunt.Facing(body, target.Value, targetVelocity);
        if (target.HasValue && Vector2.DistanceSquared(body.Center, target.Value) > 1f)
        {
            Vector2 aim = Tactics.Aim(body, target.Value, Vector2.Distance(body.Center, target.Value) < 470f ? FangAttackKind.Dash : FangAttackKind.Pounce);
            float heading = FangRig.Angle(aim - body.Center) - MathHelper.PiOver2;
            return MathF.Abs(PhysicsMotion2D.WrapAngle(heading - body.Rotation)) < 0.015f ? body.Rotation : heading;
        }
        return null;
    }
    internal static float HeadReach(float scale)
    {
        FangBodyBinding head = FangSkin.BodyPart(2); return (head.Attachment.Y + head.Size.Y - head.Origin.Y) * scale;
    }
    private void BeginHunt() { Enter(FangEncounterPhase.Hunt); Hunt.Begin(); }
    private void Enter(FangEncounterPhase phase)
    {
        Phase = phase; Timer = 0;
        if (phase == FangEncounterPhase.Observe) PreferClose = Next() < 0.4f;
        if (phase == FangEncounterPhase.Approach) { bestError = float.MaxValue; stalledTicks = 0; }
        if (phase != FangEncounterPhase.Approach) Retreating = false;
    }
    internal void Write(BinaryWriter w)
    {
        w.Write((byte)Phase); w.Write(Timer); w.Write(AttackId); w.Write(SessionId); w.Write(randomState); w.Write(PreferClose); w.Write(Retreating);
        w.Write(prepareHeading); w.Write(bestError); w.Write(stalledTicks); w.Write(prepareLocked); w.Write((byte)selected); w.Write(CapturedPlayer);
        Attack.Write(w); Hunt.Write(w); Tactics.Write(w);
    }
    internal void Read(BinaryReader r)
    {
        Phase = (FangEncounterPhase)r.ReadByte(); Timer = r.ReadInt32(); AttackId = r.ReadUInt32(); SessionId = r.ReadUInt32(); randomState = r.ReadUInt32(); PreferClose = r.ReadBoolean(); Retreating = r.ReadBoolean();
        prepareHeading = r.ReadSingle(); bestError = r.ReadSingle(); stalledTicks = r.ReadInt32(); prepareLocked = r.ReadBoolean(); selected = (FangAttackKind)r.ReadByte(); CapturedPlayer = r.ReadInt32();
        Attack.Read(r); Hunt.Read(r); Tactics.Read(r);
        if (!Enum.IsDefined(Phase) || Timer < 0 || randomState == 0 || SessionId == 0 || !Enum.IsDefined(selected) || !float.IsFinite(prepareHeading)
            || !float.IsFinite(bestError) || stalledTicks < 0 || CapturedPlayer < -1 || CapturedPlayer >= 255
            || Committed && (Attack.FlightTicks < 20 || AttackId == 0)) throw new InvalidDataException("Invalid Fang encounter snapshot.");
    }
}
