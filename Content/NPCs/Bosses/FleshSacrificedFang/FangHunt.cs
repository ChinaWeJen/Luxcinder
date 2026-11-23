using System;
using System.IO;
using Luxcinder.Core.Physics;
using Microsoft.Xna.Framework;

namespace Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang;

internal enum FangHuntStage : byte { Sprint, Brake, Pause }

/// <summary>Server-selected, inward-biased bursts separated by a planted braking beat.</summary>
internal sealed class FangHunt
{
    internal const float EnterGap = 800f, ExitGap = 440f;
    internal const float Speed = 14f, Acceleration = 0.65f, Braking = 1.4f;
    internal const float TurnRate = 0.024f, TurnAcceleration = 0.0012f, MaximumCadence = 8f;
    internal const float BrakeTurnAcceleration = 0.004f;
    internal FangHuntStage Stage { get; private set; }
    internal int Timer { get; private set; }
    internal int Duration { get; private set; }
    internal bool Finished { get; private set; }
    internal float Cadence => Stage == FangHuntStage.Brake ? 4f : Stage == FangHuntStage.Sprint ? 2f : 1f;
    private uint randomState;
    private float offset, endOffset;
    private float brakeHeading;
    private int side;

    internal FangHunt() => Reset(1);

    internal void Reset(uint seed)
    {
        randomState = seed == 0 ? 1u : seed;
        Stage = FangHuntStage.Pause;
        Timer = Duration = 0;
        offset = endOffset = 0f;
        brakeHeading = 0f;
        side = 0;
        Finished = false;
    }

    internal void Begin()
    {
        Finished = false;
        NextBurst();
    }

    // A private, serialized generator keeps clients and late joiners independent of global random calls.
    private float Next()
    {
        randomState ^= randomState << 13;
        randomState ^= randomState >> 17;
        randomState ^= randomState << 5;
        return (randomState >> 8) / 16777216f;
    }

    private void NextBurst()
    {
        side = side == 0 ? (Next() < 0.5f ? -1 : 1) : -side;
        // All desired headings stay inside the forward cone toward the current player.
        offset = side * (0.20f + Next() * 0.20f);
        endOffset = -side * (0.06f + Next() * 0.10f);
        Stage = FangHuntStage.Sprint;
        Timer = 0;
        Duration = 64 + (int)(Next() * 33f);
    }

    internal bool Update(FangBodyPose body, Vector2 velocity, Vector2 target, bool feetSettled, float turn, Vector2 targetVelocity = default)
    {
        Timer++;
        float distance = Vector2.Distance(body.Center, target);
        bool close = distance <= FangEncounter.HeadReach(body.Scale) + BrakeGap(body, target, targetVelocity);
        switch (Stage)
        {
            case FangHuntStage.Sprint when close || Timer >= Duration && OutwardSpeed(body, target, targetVelocity) < 2f:
                brakeHeading = FangRig.Angle(target - body.Center) - MathHelper.PiOver2;
                Stage = FangHuntStage.Brake;
                Timer = 0;
                return true;
            case FangHuntStage.Sprint when Timer >= Duration:
                // A fleeing player must not gain another full braking/planting pause every burst.
                // Renew the curved route at speed until a useful attack handoff is reachable.
                NextBurst();
                return true;
            case FangHuntStage.Brake when velocity.LengthSquared() < 0.01f && MathF.Abs(turn) < 0.00001f && feetSettled:
                Stage = FangHuntStage.Pause;
                Timer = 0;
                Duration = 8 + (int)(Next() * 8f);
                return true;
            case FangHuntStage.Pause when Timer >= Duration:
                // Use legal attack range after braking; a fleeing target need not remain at the brake threshold.
                if (distance <= FangEncounter.HeadReach(body.Scale) + FangEncounter.PounceGap * body.Scale) Finished = true;
                else NextBurst();
                return true;
        }
        return false;
    }

    internal void PredictTimer() => Timer = Math.Min(Timer + 1, 60000);

    internal float Facing(FangBodyPose body, Vector2 target, Vector2 targetVelocity = default)
    {
        if (Stage == FangHuntStage.Brake)
            return MathF.Abs(PhysicsMotion2D.WrapAngle(brakeHeading - body.Rotation)) < 0.015f ? body.Rotation : brakeHeading;
        if (Stage != FangHuntStage.Sprint) return body.Rotation;
        Vector2 toward = target - body.Center;
        if (toward.LengthSquared() < 1f) return body.Rotation;
        float t = Math.Clamp(Timer / (float)Math.Max(1, Duration), 0f, 1f);
        t = t * t * (3f - 2f * t);
        // Spend the planted feet's reach on forward travel when a player is fleeing quickly.
        float curveWeight = Math.Clamp(1f - OutwardSpeed(body, target, targetVelocity) / 6.5f, 0.10f, 1f);
        return FangRig.Angle(toward) - MathHelper.PiOver2 + (offset + (endOffset - offset) * t) * curveWeight;
    }

    private static float OutwardSpeed(FangBodyPose body, Vector2 target, Vector2 velocity)
    {
        Vector2 offset = target - body.Center;
        return offset.LengthSquared() > 1f ? Math.Max(0f, Vector2.Dot(velocity, Vector2.Normalize(offset))) : 0f;
    }

    private static float BrakeGap(FangBodyPose body, Vector2 target, Vector2 velocity)
        => Math.Max(280f * body.Scale, ExitGap * body.Scale - OutwardSpeed(body, target, velocity) * 24f);

    internal Vector2 DesiredVelocity(FangBodyPose body, Vector2 target, Vector2 targetVelocity = default)
    {
        if (Stage != FangHuntStage.Sprint) return Vector2.Zero;
        // The dedicated brake stage handles stopping. Easing during the sprint can fall below
        // a fleeing player's speed after planted-foot constraints and prevent reaching that stage.
        return FangRig.Direction(Facing(body, target, targetVelocity) + MathHelper.PiOver2) * Speed;
    }

    internal void Write(BinaryWriter writer)
    {
        writer.Write((byte)Stage); writer.Write(Timer); writer.Write(Duration);
        writer.Write(randomState); writer.Write(offset); writer.Write(endOffset); writer.Write(brakeHeading);
        writer.Write((sbyte)side); writer.Write(Finished);
    }

    internal void Read(BinaryReader reader)
    {
        Stage = (FangHuntStage)reader.ReadByte(); Timer = reader.ReadInt32(); Duration = reader.ReadInt32();
        randomState = reader.ReadUInt32(); offset = reader.ReadSingle(); endOffset = reader.ReadSingle(); brakeHeading = reader.ReadSingle();
        side = reader.ReadSByte(); Finished = reader.ReadBoolean();
        if (!Enum.IsDefined(Stage) || Timer < 0 || Duration < 0 || randomState == 0 || side < -1 || side > 1
            || !float.IsFinite(offset) || !float.IsFinite(endOffset) || !float.IsFinite(brakeHeading))
            throw new InvalidDataException("Invalid Fang hunt snapshot.");
    }
}
