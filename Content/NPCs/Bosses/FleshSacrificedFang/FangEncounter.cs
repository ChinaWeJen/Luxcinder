using System;
using System.IO;
using Luxcinder.Core.Physics;
using Microsoft.Xna.Framework;

namespace Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang;

internal enum FangEncounterPhase : byte { Arrival, Observe, Approach, Hunt, Prepare, Windup, Launch, Airborne, Dash, Slide, Recovery }

/// <summary>Create attack distance proactively, plant a readable tell and finish the committed strike.</summary>
internal sealed class FangEncounter
{
    internal const int ArrivalTicks = 90, ObserveTicks = 45, RepeatObserveTicks = 24, RecoveryTicks = 54, PrepareTicks = 48;
    internal const float ChaseSpeed = 3.2f, ApproachSpeed = 6.5f, ApproachTurnRate = 0.018f, ApproachTurnAcceleration = 0.0012f;
    internal const float NearGap = 220f, PounceGap = 600f, PreferredGap = 380f;
    internal FangEncounterPhase Phase { get; private set; }
    internal int Timer { get; private set; }
    internal uint AttackId { get; private set; }
    internal FangAttack Attack { get; } = new();
    internal FangHunt Hunt { get; } = new();
    internal float AttackHeading => Attack.Heading;
    internal bool Committed => FangAttack.Controls(Phase);
    internal bool Invulnerable => Phase == FangEncounterPhase.Airborne;
    internal bool Retreating { get; private set; }
    internal bool PreferClose { get; private set; }
    internal bool LandingLocked => Phase != FangEncounterPhase.Windup || Timer >= Attack.WindupTicks - FangAttack.AimLockTicks;
    internal bool StrikePose => Phase is FangEncounterPhase.Launch or FangEncounterPhase.Airborne or FangEncounterPhase.Dash
        || Phase == FangEncounterPhase.Slide && CanDamage;
    internal bool CanDamage => Phase == FangEncounterPhase.Hunt && Hunt.Stage != FangHuntStage.Pause
        || Phase == FangEncounterPhase.Dash || Phase == FangEncounterPhase.Launch && Attack.Kind == FangAttackKind.Dash && Timer >= 2
        || Phase == FangEncounterPhase.Slide && Timer < (Attack.Kind == FangAttackKind.Pounce ? 8 : 3);
    internal float Warning => Phase == FangEncounterPhase.Windup ? Math.Clamp(Timer / (float)Attack.WindupTicks, 0f, 1f) : 0f;
    internal float Cadence => Phase == FangEncounterPhase.Hunt ? Hunt.Cadence
        : Phase is FangEncounterPhase.Prepare or FangEncounterPhase.Recovery ? 3f : 1f;
    private uint randomState;
    private float prepareHeading, bestError;
    private int stalledTicks;
    private Vector2 previousTarget;
    private bool tracking;
    private FangAttackKind selected;

    internal void Reset(uint huntSeed = 1)
    {
        Phase = FangEncounterPhase.Arrival; Timer = 0; AttackId = 0;
        randomState = huntSeed == 0 ? 1u : huntSeed;
        tracking = false; PreferClose = Retreating = false;
        prepareHeading = 0f; bestError = float.MaxValue; stalledTicks = 0;
        Hunt.Reset(huntSeed);
    }

    private float Next()
    {
        randomState ^= randomState << 13; randomState ^= randomState >> 17; randomState ^= randomState << 5;
        return (randomState >> 8) / 16777216f;
    }

    internal void TargetChanged() { tracking = false; }

    internal bool Update(FangBodyPose body, Vector2 velocity, Vector2? target, bool feetSettled, float turn = 0f,
        FangGait gait = null, Vector2 targetVelocity = default)
    {
        FangEncounterPhase before = Phase;
        Timer++;
        if (!target.HasValue && Phase is FangEncounterPhase.Windup or FangEncounterPhase.Prepare or FangEncounterPhase.Hunt)
            Enter(FangEncounterPhase.Recovery);
        if (Committed)
        {
            TrackAim(target, targetVelocity, body.Scale);
            bool locked = Phase == FangEncounterPhase.Windup && Timer == Attack.WindupTicks - FangAttack.AimLockTicks;
            AdvanceAttack();
            return before != Phase || locked;
        }
        if (!target.HasValue) return before != Phase;
        Vector2 offset = target.Value - body.Center;
        float distance = offset.Length(), gap = distance - HeadReach(body.Scale);
        bool far = gap >= FangHunt.EnterGap * body.Scale;
        float angleError = offset.LengthSquared() > 1f
            ? MathF.Abs(PhysicsMotion2D.WrapAngle(FangRig.Angle(Aim(body, target.Value, targetVelocity) - body.Center) - MathHelper.PiOver2 - body.Rotation)) : MathF.PI;
        float closing = tracking && distance > 1f ? -Vector2.Dot(target.Value - previousTarget, offset / distance) : 0f;
        previousTarget = target.Value; tracking = true;
        switch (Phase)
        {
            case FangEncounterPhase.Arrival when Timer >= ArrivalTicks:
                if (far) BeginHunt(); else Enter(FangEncounterPhase.Observe);
                break;
            case FangEncounterPhase.Observe:
                if (far) BeginHunt();
                else if (Timer >= (AttackId == 0 ? ObserveTicks : RepeatObserveTicks)
                    || gap <= NearGap * body.Scale && Timer >= 18 && closing > 0.02f)
                    Enter(FangEncounterPhase.Approach);
                break;
            case FangEncounterPhase.Approach:
                if (far) { BeginHunt(); break; }
                if (distance < 180f * body.Scale) Retreating = true;
                if (Retreating && distance >= 260f * body.Scale) { Retreating = false; bestError = float.MaxValue; }
                float goal = PreferClose && Timer < 60 ? 150f : PreferredGap;
                float error = Retreating ? Math.Max(0f, 260f * body.Scale - distance) : Math.Max(0f, gap - goal * body.Scale);
                if (error < bestError - body.Scale) { bestError = error; stalledTicks = 0; }
                else if (angleError < 0.25f && !Retreating) stalledTicks++;
                if (stalledTicks >= 90 && gap > NearGap * body.Scale) { BeginHunt(); break; }
                bool near = gap <= NearGap * body.Scale;
                bool pounceReady = gap <= (PreferClose && Timer < 60 ? NearGap : 450f) * body.Scale
                    || Timer >= 90 && gap <= PounceGap * body.Scale;
                if (!Retreating && distance >= 180f * body.Scale && angleError < 0.08f && (near || pounceReady))
                {
                    selected = near ? FangAttackKind.Dash : FangAttackKind.Pounce;
                    // Freeze the body aim before settling feet. A moving target cannot keep cancelling the stop.
                    prepareHeading = body.Rotation;
                    Enter(FangEncounterPhase.Prepare);
                }
                break;
            case FangEncounterPhase.Hunt:
                bool changed = Hunt.Update(body, velocity, target.Value, feetSettled, turn, targetVelocity);
                if (Hunt.Finished)
                {
                    if (angleError < 0.08f && feetSettled && gap <= PounceGap * body.Scale && distance >= 180f * body.Scale)
                    {
                        selected = gap <= NearGap * body.Scale ? FangAttackKind.Dash : FangAttackKind.Pounce;
                        BeginAttack(body, gait, target.Value, targetVelocity);
                    }
                    else
                    {
                        Enter(FangEncounterPhase.Approach);
                        Timer = 90; PreferClose = false;
                    }
                }
                return changed || before != Phase;
            case FangEncounterPhase.Prepare:
                if (gap > PounceGap * body.Scale + 120f || distance < 160f * body.Scale || Timer >= PrepareTicks)
                    Enter(FangEncounterPhase.Approach);
                else if (feetSettled && velocity.LengthSquared() < 0.01f && MathF.Abs(turn) < 0.0001f)
                {
                    if (gap <= NearGap * body.Scale) selected = FangAttackKind.Dash;
                    BeginAttack(body, gait, target.Value, targetVelocity);
                }
                break;
            case FangEncounterPhase.Recovery when Timer >= RecoveryTicks && velocity.LengthSquared() < 0.01f:
                if (far) BeginHunt(); else Enter(FangEncounterPhase.Observe);
                break;
        }
        return before != Phase;
    }

    private static Vector2 Aim(FangBodyPose body, Vector2 target, Vector2 velocity)
    {
        Vector2 lead = velocity * 8f;
        float length = lead.Length();
        if (length > 64f * body.Scale) lead *= 64f * body.Scale / length;
        return target + lead;
    }

    private void BeginAttack(FangBodyPose body, FangGait gait, Vector2 target, Vector2 velocity)
    {
        Attack.Begin(body, gait, selected, Aim(body, target, velocity));
        AttackId++; if (AttackId == 0) AttackId++;
        Enter(FangEncounterPhase.Windup);
    }

    private void TrackAim(Vector2? target, Vector2 velocity, float scale)
    {
        if (Phase == FangEncounterPhase.Windup && !LandingLocked && target.HasValue)
            Attack.TrackLanding(target.Value, velocity, Timer, scale);
    }

    internal void PredictTimer(Vector2? target = null, Vector2 velocity = default, float scale = 1f)
    {
        Timer = Math.Min(Timer + 1, 60000);
        if (Phase == FangEncounterPhase.Hunt) Hunt.PredictTimer();
        TrackAim(target, velocity, scale);
        AdvanceAttack();
    }

    private void AdvanceAttack()
    {
        switch (Phase)
        {
            case FangEncounterPhase.Windup when Timer >= Attack.WindupTicks: Enter(FangEncounterPhase.Launch); break;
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
        if (Phase != FangEncounterPhase.Approach) return Vector2.Zero;
        Vector2 offset = target.Value - body.Center;
        float distance = offset.Length();
        Vector2 direction = distance > 1f ? offset / distance : FangRig.Direction(body.Rotation + MathHelper.PiOver2);
        if (Retreating) return -FangRig.Direction(body.Rotation + MathHelper.PiOver2) * 4.5f;
        float goal = (PreferClose && Timer < 60 ? 150f : PreferredGap) * body.Scale;
        float remaining = distance - HeadReach(body.Scale) - goal;
        return direction * Math.Clamp(remaining * 0.04f, 0f, ApproachSpeed);
    }

    internal float? Facing(FangBodyPose body, Vector2? target, Vector2 targetVelocity = default)
    {
        if (Committed) return Attack.Heading;
        if (Phase == FangEncounterPhase.Approach && Retreating) return body.Rotation;
        if (Phase == FangEncounterPhase.Prepare) return prepareHeading;
        if (Phase == FangEncounterPhase.Hunt && target.HasValue) return Hunt.Facing(body, target.Value, targetVelocity);
        if (Phase is FangEncounterPhase.Observe or FangEncounterPhase.Approach or FangEncounterPhase.Recovery && target.HasValue
            && Vector2.DistanceSquared(body.Center, target.Value) > 1f)
        {
            float heading = FangRig.Angle(Aim(body, target.Value, targetVelocity) - body.Center) - MathHelper.PiOver2;
            return MathF.Abs(PhysicsMotion2D.WrapAngle(heading - body.Rotation)) < 0.015f ? body.Rotation : heading;
        }
        return null;
    }

    internal static float HeadReach(float scale)
    {
        FangBodyBinding head = FangSkin.BodyPart(2);
        return (head.Attachment.Y + head.Size.Y - head.Origin.Y) * scale;
    }

    private void BeginHunt() { Enter(FangEncounterPhase.Hunt); Hunt.Begin(); }
    private void Enter(FangEncounterPhase phase)
    {
        Phase = phase; Timer = 0;
        if (phase == FangEncounterPhase.Observe) { tracking = false; PreferClose = Next() < 0.4f; }
        if (phase == FangEncounterPhase.Approach) { bestError = float.MaxValue; stalledTicks = 0; }
        if (phase != FangEncounterPhase.Approach) Retreating = false;
    }

    internal void Write(BinaryWriter writer)
    {
        writer.Write((byte)Phase); writer.Write(Timer); writer.Write(AttackId); writer.Write(randomState); writer.Write(PreferClose); writer.Write(Retreating);
        writer.Write(prepareHeading); writer.Write(bestError); writer.Write(stalledTicks);
        writer.Write(previousTarget.X); writer.Write(previousTarget.Y); writer.Write(tracking); writer.Write((byte)selected);
        Attack.Write(writer); Hunt.Write(writer);
    }

    internal void Read(BinaryReader reader)
    {
        Phase = (FangEncounterPhase)reader.ReadByte(); Timer = reader.ReadInt32(); AttackId = reader.ReadUInt32(); randomState = reader.ReadUInt32(); PreferClose = reader.ReadBoolean(); Retreating = reader.ReadBoolean();
        prepareHeading = reader.ReadSingle(); bestError = reader.ReadSingle(); stalledTicks = reader.ReadInt32();
        previousTarget = new(reader.ReadSingle(), reader.ReadSingle()); tracking = reader.ReadBoolean(); selected = (FangAttackKind)reader.ReadByte();
        Attack.Read(reader); Hunt.Read(reader);
        if (!Enum.IsDefined(Phase) || Timer < 0 || randomState == 0 || !PhysicsMotion2D.IsFinite(previousTarget)
            || !Enum.IsDefined(selected) || !float.IsFinite(prepareHeading)
            || !float.IsFinite(bestError) || stalledTicks < 0 || Committed && (Attack.FlightTicks < 24 || AttackId == 0))
            throw new InvalidDataException("Invalid Fang encounter snapshot.");
    }
}
