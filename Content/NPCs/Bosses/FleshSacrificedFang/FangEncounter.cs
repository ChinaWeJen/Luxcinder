using System;
using System.IO;
using Luxcinder.Core.Physics;
using Microsoft.Xna.Framework;

namespace Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang;

internal enum FangEncounterPhase : byte { Arrival, Observe, Hunt, Prepare, Windup, Launch, Airborne, Dash, Slide, Recovery }

/// <summary>Observe an approaching player, commit to one ambush, then finish its complete recovery.</summary>
internal sealed class FangEncounter
{
    internal const int ArrivalTicks = 90, ObserveTicks = 90, RecoveryTicks = 54;
    internal const float ChaseSpeed = 3.2f, NearGap = 220f, PounceGap = 600f;
    internal FangEncounterPhase Phase { get; private set; }
    internal int Timer { get; private set; }
    internal uint AttackId { get; private set; }
    internal FangAttack Attack { get; } = new();
    internal FangHunt Hunt { get; } = new();
    internal float AttackHeading => Attack.Heading;
    internal bool Committed => FangAttack.Controls(Phase);
    internal bool Invulnerable => Phase == FangEncounterPhase.Airborne;
    internal bool CanDamage => Phase == FangEncounterPhase.Hunt && Hunt.Stage != FangHuntStage.Pause
        || Phase == FangEncounterPhase.Dash || Phase == FangEncounterPhase.Launch && Attack.Kind == FangAttackKind.Dash && Timer >= 2
        || Phase == FangEncounterPhase.Slide && Timer < (Attack.Kind == FangAttackKind.Pounce ? 8 : 3);
    internal float Warning => Phase == FangEncounterPhase.Windup ? Math.Clamp(Timer / (float)Attack.WindupTicks, 0f, 1f) : 0f;
    internal float Cadence => Phase == FangEncounterPhase.Hunt ? Hunt.Cadence : 1f;
    internal bool LureClose { get; private set; }
    private uint randomState;
    private Vector2 previousTarget;
    private bool tracking;
    private float approach;
    private FangAttackKind selected;

    internal void Reset(uint huntSeed = 1)
    {
        Phase = FangEncounterPhase.Arrival; Timer = 0; AttackId = 0;
        randomState = huntSeed == 0 ? 1u : huntSeed;
        tracking = false; approach = 0f; LureClose = false;
        Hunt.Reset(huntSeed);
    }

    private float Next()
    {
        randomState ^= randomState << 13; randomState ^= randomState >> 17; randomState ^= randomState << 5;
        return (randomState >> 8) / 16777216f;
    }

    internal void TargetChanged() { tracking = false; approach = 0f; }

    internal bool Update(FangBodyPose body, Vector2 velocity, Vector2? target, bool feetSettled, float turn = 0f,
        FangGait gait = null, Vector2 targetVelocity = default)
    {
        FangEncounterPhase before = Phase;
        Timer++;
        if (!target.HasValue && Phase is FangEncounterPhase.Windup or FangEncounterPhase.Prepare or FangEncounterPhase.Hunt)
            Enter(FangEncounterPhase.Recovery);
        if (Committed) { AdvanceAttack(); return before != Phase; }
        Vector2 offset = target.HasValue ? target.Value - body.Center : Vector2.Zero;
        float gap = offset.Length() - HeadReach(body.Scale);
        bool far = target.HasValue && gap >= FangHunt.EnterGap;
        float angleError = target.HasValue && offset.LengthSquared() > 1f
            ? MathF.Abs(PhysicsMotion2D.WrapAngle(FangRig.Angle(Aim(body, target.Value, targetVelocity) - body.Center) - MathHelper.PiOver2 - body.Rotation)) : MathF.PI;
        switch (Phase)
        {
            case FangEncounterPhase.Arrival when Timer >= ArrivalTicks:
                Enter(far ? FangEncounterPhase.Hunt : FangEncounterPhase.Observe);
                if (far) Hunt.Begin();
                break;
            case FangEncounterPhase.Observe:
                if (!target.HasValue) { tracking = false; break; }
                if (far) { Enter(FangEncounterPhase.Hunt); Hunt.Begin(); break; }
                float closing = tracking && offset.LengthSquared() > 1f ? -Vector2.Dot(target.Value - previousTarget, Vector2.Normalize(offset)) : 0f;
                previousTarget = target.Value; tracking = true;
                approach = Math.Clamp(approach + closing - (MathF.Abs(closing) < 0.02f ? 0.1f : 0f), 0f, 32f);
                bool near = gap <= NearGap * body.Scale;
                if (closing > 0.02f && (approach >= 4f || near) && (Timer >= ObserveTicks || near && Timer >= 30)
                    && gap <= PounceGap * body.Scale && (!LureClose || near) && angleError < 0.16f)
                {
                    selected = near ? FangAttackKind.Dash : FangAttackKind.Pounce;
                    Enter(FangEncounterPhase.Prepare);
                }
                break;
            case FangEncounterPhase.Hunt:
                bool changed = Hunt.Update(body, velocity, target.Value, feetSettled, turn);
                if (Hunt.Finished) Enter(FangEncounterPhase.Observe);
                return changed || before != Phase;
            case FangEncounterPhase.Prepare:
                if (gap > PounceGap * body.Scale + 120f || Timer >= 180) Enter(FangEncounterPhase.Recovery);
                else if (feetSettled && velocity.LengthSquared() < 0.01f && MathF.Abs(turn) < 0.00001f && angleError < 0.12f)
                {
                    if (gap <= NearGap * body.Scale) selected = FangAttackKind.Dash;
                    Attack.Begin(body, gait, selected, Aim(body, target.Value, targetVelocity));
                    AttackId++; if (AttackId == 0) AttackId++;
                    Enter(FangEncounterPhase.Windup);
                }
                break;
            case FangEncounterPhase.Recovery when Timer >= RecoveryTicks && feetSettled && velocity.LengthSquared() < 0.01f:
                Enter(far ? FangEncounterPhase.Hunt : FangEncounterPhase.Observe);
                if (far) Hunt.Begin();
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

    internal void PredictTimer()
    {
        Timer = Math.Min(Timer + 1, 60000);
        if (Phase == FangEncounterPhase.Hunt) Hunt.PredictTimer();
        // These durations were already committed by the server; predicting them preserves the tell
        // and ends air immunity on time even when the next NPC snapshot arrives late.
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

    internal Vector2 DesiredVelocity(FangBodyPose body, Vector2? target)
        => Phase == FangEncounterPhase.Hunt && target.HasValue ? Hunt.DesiredVelocity(body, target.Value) : Vector2.Zero;

    internal float? Facing(FangBodyPose body, Vector2? target, Vector2 targetVelocity = default)
    {
        if (Committed) return Attack.Heading;
        if (Phase == FangEncounterPhase.Hunt && Hunt.Stage == FangHuntStage.Sprint && target.HasValue) return Hunt.Facing(body, target.Value);
        if (Phase is FangEncounterPhase.Observe or FangEncounterPhase.Prepare && target.HasValue
            && Vector2.DistanceSquared(body.Center, target.Value) > 1f)
        {
            // Deadband permits the body and all eight feet to finish settling before a windup.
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

    private void Enter(FangEncounterPhase phase)
    {
        Phase = phase; Timer = 0;
        if (phase == FangEncounterPhase.Observe) { tracking = false; approach = 0f; LureClose = Next() < 0.4f; }
    }

    internal void Write(BinaryWriter writer)
    {
        writer.Write((byte)Phase); writer.Write(Timer); writer.Write(AttackId); writer.Write(randomState); writer.Write(LureClose);
        writer.Write(previousTarget.X); writer.Write(previousTarget.Y); writer.Write(tracking); writer.Write(approach); writer.Write((byte)selected);
        Attack.Write(writer); Hunt.Write(writer);
    }

    internal void Read(BinaryReader reader)
    {
        Phase = (FangEncounterPhase)reader.ReadByte(); Timer = reader.ReadInt32(); AttackId = reader.ReadUInt32(); randomState = reader.ReadUInt32(); LureClose = reader.ReadBoolean();
        previousTarget = new(reader.ReadSingle(), reader.ReadSingle()); tracking = reader.ReadBoolean(); approach = reader.ReadSingle(); selected = (FangAttackKind)reader.ReadByte();
        Attack.Read(reader); Hunt.Read(reader);
        if (!Enum.IsDefined(Phase) || Timer < 0 || randomState == 0 || !PhysicsMotion2D.IsFinite(previousTarget)
            || !float.IsFinite(approach) || approach < 0f || !Enum.IsDefined(selected)
            || Committed && (Attack.FlightTicks < 24 || AttackId == 0))
            throw new InvalidDataException("Invalid Fang encounter snapshot.");
    }
}
