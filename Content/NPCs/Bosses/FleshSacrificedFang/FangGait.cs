using System;
using System.IO;
using Luxcinder.Core.Physics;
using Microsoft.Xna.Framework;

namespace Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang;

/// <summary>Alternating four-foot waves with staggered liftoff and world-space air/wall contacts.</summary>
internal sealed class FangGait
{
    internal const int StepTicks = 22;
    internal const int StaggerTicks = 3;
    private readonly LegState[] legs = new LegState[FangRig.LegCount];
    private int nextGroup;
    internal bool Initialized { get; private set; }
    internal Vector2 Foot(int index) => legs[index].Foot;
    internal float TipAngle(int index) => legs[index].TipAngle;
    internal bool IsStepping(int index) => legs[index].Stepping;
    internal bool IsQueued(int index) => legs[index].Queued;
    internal bool Settled
    {
        get
        {
            for (int i = 0; i < legs.Length; i++)
                if (legs[i].Stepping || legs[i].Queued) return false;
            return true;
        }
    }
    internal float Lift(int index) => legs[index].Stepping ? LiftEnvelope(legs[index].Progress, legs[index].Rate) : 0f;
    internal float LateralLoad
    {
        get
        {
            float load = 0f;
            for (int i = 0; i < legs.Length; i++)
                load += Lift(i) * legs[i].Emphasis * (FangRig.Leg(i).Right ? 1f : -1f);
            return load / FangRig.MinimumSupport;
        }
    }

    internal void Clear() => Initialized = false;

    internal void OffsetWorld(Vector2 delta)
    {
        if (!Initialized) return;
        for (int i = 0; i < legs.Length; i++)
        { legs[i].Foot += delta; legs[i].From += delta; legs[i].To += delta; }
    }

    /// <summary>Resume from an attack's actual contact without snapping to the bind pose.</summary>
    internal void Adopt(int index, Vector2 foot, float angle)
    {
        legs[index] = new LegState { Foot = foot, From = foot, To = foot,
            TipAngle = angle, FromAngle = angle, ToAngle = angle };
        Initialized = true;
    }

    internal void Reset(FangBodyPose pose)
    {
        for (int i = 0; i < legs.Length; i++)
        {
            Vector2 foot = pose.Transform(FangRig.Leg(i).Foot);
            float angle = BindTipAngle(pose, i);
            legs[i] = new LegState { Foot = foot, From = foot, To = foot,
                TipAngle = angle, FromAngle = angle, ToAngle = angle };
        }
        nextGroup = 0;
        Initialized = true;
    }

    internal void FollowFearDescent(FangBodyPose body, Vector2 velocity)
    {
        // Shorten the support waves as the descent reaches sprint speed.
        float cadence = velocity.Y >= 7.5f ? 11f : velocity.Y > 0f ? 7.5f : 4f;
        Update(body, velocity, 0f, cadence: cadence, maximumCadence: 11f);
    }

    internal void Update(FangBodyPose body, Vector2 velocity, float turn, Vector2? movementIntent = null,
        float cadence = 1f, float maximumCadence = 4f, bool leadTurn = false)
    {
        if (!Initialized)
            Reset(body);
        // Reach-limited body velocity can briefly stop; stride planning must still anticipate acceleration.
        if (movementIntent.HasValue)
            velocity = Vector2.Lerp(velocity, movementIntent.Value, 0.5f);
        // Adapt the stride to actual PNG pixels traveled, rather than assuming an oversized rendered body.
        cadence = Math.Clamp(Math.Max(cadence, velocity.Length() / body.Scale), 1f, maximumCadence);
        bool waveActive = false;
        for (int i = 0; i < legs.Length; i++)
        {
            ref LegState state = ref legs[i];
            if (state.Queued)
            {
                if (state.Delay > 0)
                    state.Delay--;
                if (state.Delay == 0)
                    StartStep(i, body, velocity, turn, cadence);
                waveActive = true;
                continue;
            }
            if (!state.Stepping)
                continue;
            state.Progress = Math.Min(1f, state.Progress + state.Rate / StepTicks);
            if (state.Progress < 0.68f && IsMoving(velocity, turn))
            {
                // Correct the landing during the lifted phase; subtract elapsed time to keep a fixed arrival horizon.
                FangContact landing = Target(i, body, velocity, turn, true, state.Progress * StepTicks / state.Rate, state.Rate);
                state.To = PhysicsMotion2D.MoveTowards(state.To, landing.Foot, body.Scale * 2f);
                state.ToAngle += Math.Clamp(PhysicsMotion2D.WrapAngle(landing.Angle - state.ToAngle), -0.025f, 0.025f);
            }
            // Retract first, reach decisively, then settle onto a stationary contact.
            float travel = Math.Clamp((state.Progress - 0.18f) / 0.64f, 0f, 1f);
            float t = travel * travel * (3f - 2f * travel);
            float lift = LiftEnvelope(state.Progress, state.Rate) * state.Emphasis;
            FangLegDefinition definition = FangRig.Leg(i);
            Vector2 baseline = Vector2.Lerp(state.From, state.To, t);
            Vector2 outward = baseline - body.Center;
            if (outward.LengthSquared() > 0.001f)
                outward.Normalize();
            Vector2 side = FangRig.Direction(body.Rotation) * (definition.Right ? 1f : -1f);
            float retract = definition.Pair switch { 0 => 42f, 1 => 34f, 2 => 30f, _ => 36f };
            float spread = definition.Pair switch { 0 => 22f, 1 => 12f, 2 => 10f, _ => 18f };
            state.Foot = baseline + (-outward * retract + side * spread) * (lift * body.Scale);
            state.TipAngle = state.FromAngle + PhysicsMotion2D.WrapAngle(state.ToAngle - state.FromAngle) * t;
            float curl = definition.Pair switch { 0 => 0.34f, 1 => 0.24f, 2 => 0.22f, _ => 0.30f };
            state.TipAngle -= definition.BendSign * lift * curl;
            if (state.Progress >= 1f)
            {
                FangLegPose planted = FangRig.Solve(body, i, state.To, state.ToAngle);
                state.Foot = state.To = planted.Foot;
                state.TipAngle = state.ToAngle = FangRig.Angle(planted.Foot - planted.Ankle);
                state.Stepping = false;
            }
            else
                waveActive = true;
        }
        if (waveActive)
            return;

        bool moving = IsMoving(velocity, turn);
        float preferredScore = GroupError(nextGroup, body, velocity, turn, moving, cadence);
        float otherScore = GroupError(1 - nextGroup, body, velocity, turn, moving, cadence);
        int group = otherScore > Math.Max(1f, preferredScore * 1.25f) ? 1 - nextGroup : nextGroup;
        if ((group == nextGroup ? preferredScore : otherScore) <= 1f)
            return;

        // Each group contains two feet on each side. Pending feet remain planted until their own liftoff.
        bool reverse = Vector2.Dot(velocity, FangRig.Direction(body.Rotation + MathHelper.PiOver2)) < -0.1f;
        Vector2 localMotion = FangRig.Rotate(velocity, -body.Rotation);
        bool lateral = MathF.Abs(localMotion.X) > MathF.Abs(localMotion.Y) * 1.2f;
        bool pivot = leadTurn && velocity.Length() < MathF.Abs(turn) * body.Scale * 110f;
        for (int i = 0; i < legs.Length; i++)
        {
            FangLegDefinition leg = FangRig.Leg(i);
            if (leg.Group != group)
                continue;
            int rank = reverse ? leg.Pair : FangRig.PairCount - 1 - leg.Pair;
            if (lateral) rank = (leg.Right == (localMotion.X > 0f) ? 0 : 2) + (leg.Pair >= 2 ? 1 : 0);
            if (pivot) rank = (leg.Right == (turn < 0f) ? 0 : 2) + (leg.Pair is 1 or 2 ? 0 : 1);
            // At sprint cadence, adjacent opposite-side legs lift in pairs rather than waiting a full tick per leg.
            int minimumDelay = cadence > 4f ? 0 : rank;
            legs[i].Delay = (byte)Math.Max(minimumDelay, MathF.Round(rank * StaggerTicks / cadence));
            legs[i].Queued = true;
            if (legs[i].Delay == 0)
                StartStep(i, body, velocity, turn, cadence);
        }
        nextGroup = 1 - group;
    }

    private void StartStep(int index, FangBodyPose body, Vector2 velocity, float turn, float cadence)
    {
        ref LegState state = ref legs[index];
        FangContact target = Target(index, body, velocity, turn, IsMoving(velocity, turn), 0f, cadence);
        state.From = state.Foot;
        state.To = target.Foot;
        state.FromAngle = state.TipAngle;
        state.ToAngle = target.Angle;
        state.Progress = 0f;
        state.Rate = cadence;
        FangLegDefinition leg = FangRig.Leg(index);
        float activity = velocity.Length() / body.Scale + MathF.Abs(turn) * leg.Foot.Length();
        state.Emphasis = 0.25f + 0.75f * Math.Clamp(activity, 0f, 1f);
        state.Queued = false;
        state.Stepping = true;
    }

    private float GroupError(int group, FangBodyPose body, Vector2 velocity, float turn, bool moving, float cadence)
    {
        float threshold = body.Scale * (moving ? 10f : 0.1f);
        float score = 0f;
        FangBodyPose forecast = FangLocomotion.Predict(body, velocity, turn, StepTicks / cadence + WaveStagger(cadence));
        for (int i = 0; i < legs.Length; i++)
        {
            if (FangRig.Leg(i).Group != group)
                continue;
            FangContact target = Target(i, body, velocity, turn, moving, 0f, cadence);
            float error = Vector2.Distance(legs[i].Foot, target.Foot) / threshold;
            float angularError = MathF.Abs(PhysicsMotion2D.WrapAngle(legs[i].TipAngle - target.Angle)) / (moving ? 0.045f : 0.001f);
            if (moving && !FangRig.CanReach(forecast, i, legs[i].Foot, legs[i].TipAngle))
                error += 2f;
            score = Math.Max(score, Math.Max(error, angularError));
        }
        return score;
    }

    private static bool IsMoving(Vector2 velocity, float turn) => velocity.LengthSquared() > 0.001f || MathF.Abs(turn) > 0.00001f;
    private static float BindTipAngle(FangBodyPose body, int index)
        => PhysicsMotion2D.WrapAngle(body.Rotation + FangRig.Leg(index).TipAngle);

    private static FangContact Target(int index, FangBodyPose body, Vector2 velocity, float turn, bool moving, float elapsed = 0f, float cadence = 1f)
    {
        FangLegDefinition leg = FangRig.Leg(index);
        if (!moving)
            return new(body.Transform(leg.Foot), BindTipAngle(body, index));
        Vector2 direction = Vector2.Normalize(leg.Ankle - leg.Hip);
        float radius = Math.Min((leg.Ankle - leg.Hip).Length(), FangRig.AnkleReach(FangRig.MinimumKneeFlex) * 0.86f);
        // Plant ahead of the next support interval, including the stagger and the opposing wave.
        float stagger = WaveStagger(cadence);
        float predictionTicks = Math.Max(0f, StepTicks / cadence + 1.5f * stagger - elapsed);
        FangBodyPose predicted = FangLocomotion.Predict(body, velocity, turn, predictionTicks);
        Vector2 ankle = predicted.Transform(leg.Hip + direction * radius);
        float angle = BindTipAngle(predicted, index);
        Vector2 target = ankle + FangRig.Direction(angle) * (leg.TipLength * body.Scale);
        FangLegPose solved = FangRig.Solve(predicted, index, target, angle);
        return new(solved.Foot, FangRig.Angle(solved.Foot - solved.Ankle));
    }

    private static float WaveStagger(float cadence)
    {
        float delay = StaggerTicks * (FangRig.PairCount - 1) / cadence;
        return cadence > 4f ? MathF.Round(delay) : Math.Max(FangRig.PairCount - 1, delay);
    }

    private static float LiftEnvelope(float progress, float rate)
    {
        // Fast swings need an earlier descent so the last discrete animation frame is already near contact.
        float duration = 1f - Math.Clamp((rate - 4f) / 4f, 0f, 1f) * 0.2f;
        float sine = MathF.Sin(Math.Min(1f, progress / duration) * MathF.PI);
        return sine * sine;
    }

    /// <summary>Limits motion before planted or queued contacts violate reach, hip swing or ankle flexion.</summary>
    internal float LimitMotion(FangBodyPose body, Vector2 velocity, float turn)
    {
        if (SupportsPose(new(body.Center + velocity, body.Rotation + turn, body.Scale)))
            return 1f;
        float low = 0f, high = 1f;
        for (int iteration = 0; iteration < 12; iteration++)
        {
            float middle = (low + high) * 0.5f;
            FangBodyPose candidate = new(body.Center + velocity * middle, body.Rotation + turn * middle, body.Scale);
            if (SupportsPose(candidate))
                low = middle;
            else
                high = middle;
        }
        return low;
    }

    internal float LimitHeadingMotion(FangBodyPose body, float speed, float turn)
    {
        FangMotionPlan plan = new(speed, turn, Vector2.Zero);
        if (SupportsPose(new(body.Center + plan.Velocity(body.Rotation), body.Rotation + turn, body.Scale)))
            return 1f;
        float low = 0f, high = 1f;
        for (int iteration = 0; iteration < 12; iteration++)
        {
            float middle = (low + high) * 0.5f;
            if (SupportsPose(new(body.Center + plan.Velocity(body.Rotation, middle), body.Rotation + turn * middle, body.Scale)))
                low = middle;
            else
                high = middle;
        }
        return low;
    }

    internal float LimitPlanMotion(FangBodyPose body, FangMotionPlan plan)
    {
        if (SupportsPose(new(body.Center + plan.Velocity(body.Rotation), body.Rotation + plan.Turn, body.Scale))) return 1f;
        float low = 0f, high = 1f;
        for (int i = 0; i < 12; i++)
        {
            float t = (low + high) * 0.5f;
            if (SupportsPose(new(body.Center + plan.Velocity(body.Rotation, t), body.Rotation + plan.Turn * t, body.Scale))) low = t;
            else high = t;
        }
        return low;
    }

    private bool SupportsPose(FangBodyPose body)
    {
        int supporting = 0;
        for (int i = 0; i < legs.Length; i++)
        {
            if (legs[i].Stepping)
                continue;
            supporting++;
            // Leave a subpixel reserve for Terraria's position -> center -> dynamic-bounds rounding.
            if (!FangRig.CanReach(body, i, legs[i].Foot, legs[i].TipAngle, 0.05f))
                return false;
        }
        return supporting >= FangRig.MinimumSupport;
    }

    internal void Write(BinaryWriter writer)
    {
        writer.Write(Initialized);
        if (!Initialized)
            return;
        writer.Write((byte)nextGroup);
        foreach (LegState state in legs)
        {
            WriteVector(writer, state.Foot);
            WriteVector(writer, state.From);
            WriteVector(writer, state.To);
            writer.Write(state.TipAngle);
            writer.Write(state.FromAngle);
            writer.Write(state.ToAngle);
            writer.Write(state.Progress);
            writer.Write(state.Emphasis);
            writer.Write(state.Rate);
            writer.Write(state.Stepping);
            writer.Write(state.Queued);
            writer.Write(state.Delay);
        }
    }

    internal void Read(BinaryReader reader)
    {
        Initialized = reader.ReadBoolean();
        if (!Initialized)
            return;
        nextGroup = reader.ReadByte();
        for (int i = 0; i < legs.Length; i++)
            legs[i] = new LegState
            {
                Foot = ReadVector(reader), From = ReadVector(reader), To = ReadVector(reader),
                TipAngle = reader.ReadSingle(), FromAngle = reader.ReadSingle(), ToAngle = reader.ReadSingle(),
                Progress = reader.ReadSingle(), Emphasis = reader.ReadSingle(), Rate = reader.ReadSingle(),
                Stepping = reader.ReadBoolean(), Queued = reader.ReadBoolean(), Delay = reader.ReadByte(),
            };
    }

    private static void WriteVector(BinaryWriter writer, Vector2 value) { writer.Write(value.X); writer.Write(value.Y); }
    private static Vector2 ReadVector(BinaryReader reader) => new(reader.ReadSingle(), reader.ReadSingle());

    private struct LegState
    {
        internal Vector2 Foot, From, To;
        internal float TipAngle, FromAngle, ToAngle;
        internal float Progress, Emphasis, Rate;
        internal bool Stepping, Queued;
        internal byte Delay;
    }

    private readonly struct FangContact
    {
        internal readonly Vector2 Foot;
        internal readonly float Angle;
        internal FangContact(Vector2 foot, float angle) => (Foot, Angle) = (foot, angle);
    }
}
