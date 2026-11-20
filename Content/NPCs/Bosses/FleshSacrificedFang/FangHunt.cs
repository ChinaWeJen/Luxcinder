using System;
using System.IO;
using Microsoft.Xna.Framework;

namespace Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang;

internal enum FangHuntStage : byte { Sprint, Brake, Pause }

/// <summary>Server-selected, inward-biased bursts separated by a planted braking beat.</summary>
internal sealed class FangHunt
{
    internal const float EnterGap = 1000f, ExitGap = 520f;
    internal const float Speed = 12f, Acceleration = 0.65f, Braking = 1.4f;
    internal const float TurnRate = 0.024f, TurnAcceleration = 0.0012f, MaximumCadence = 8f;
    internal const float BrakeTurnAcceleration = 0.004f;
    internal FangHuntStage Stage { get; private set; }
    internal int Timer { get; private set; }
    internal int Duration { get; private set; }
    internal bool Finished { get; private set; }
    internal float Cadence => Stage == FangHuntStage.Brake ? 4f : Stage == FangHuntStage.Sprint ? 2f : 1f;
    private uint randomState;
    private float offset, endOffset;
    private int side;

    internal FangHunt() => Reset(1);

    internal void Reset(uint seed)
    {
        randomState = seed == 0 ? 1u : seed;
        Stage = FangHuntStage.Pause;
        Timer = Duration = 0;
        offset = endOffset = 0f;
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
        offset = side * (0.32f + Next() * 0.48f);
        endOffset = -side * (0.08f + Next() * 0.22f);
        Stage = FangHuntStage.Sprint;
        Timer = 0;
        Duration = 64 + (int)(Next() * 33f);
    }

    internal bool Update(FangBodyPose body, Vector2 velocity, Vector2 target, bool feetSettled, float turn)
    {
        Timer++;
        float distance = Vector2.Distance(body.Center, target);
        bool close = distance <= FangEncounter.HeadReach(body.Scale) + ExitGap;
        switch (Stage)
        {
            case FangHuntStage.Sprint when close || Timer >= Duration:
                Stage = FangHuntStage.Brake;
                Timer = 0;
                return true;
            case FangHuntStage.Brake when velocity.LengthSquared() < 0.01f && MathF.Abs(turn) < 0.00001f && feetSettled:
                Stage = FangHuntStage.Pause;
                Timer = 0;
                Duration = 8 + (int)(Next() * 8f);
                return true;
            case FangHuntStage.Pause when Timer >= Duration:
                if (close) Finished = true;
                else NextBurst();
                return true;
        }
        return false;
    }

    internal void PredictTimer() => Timer = Math.Min(Timer + 1, 60000);

    internal float Facing(FangBodyPose body, Vector2 target)
    {
        if (Stage != FangHuntStage.Sprint) return body.Rotation;
        Vector2 toward = target - body.Center;
        if (toward.LengthSquared() < 1f) return body.Rotation;
        float t = Math.Clamp(Timer / (float)Math.Max(1, Duration), 0f, 1f);
        t = t * t * (3f - 2f * t);
        return FangRig.Angle(toward) - MathHelper.PiOver2 + offset + (endOffset - offset) * t;
    }

    internal Vector2 DesiredVelocity(FangBodyPose body, Vector2 target)
    {
        if (Stage != FangHuntStage.Sprint) return Vector2.Zero;
        float remaining = Vector2.Distance(body.Center, target) - FangEncounter.HeadReach(body.Scale) - ExitGap;
        float speed = Math.Clamp(remaining * 0.025f, Speed * 0.5f, Speed);
        return FangRig.Direction(Facing(body, target) + MathHelper.PiOver2) * speed;
    }

    internal void Write(BinaryWriter writer)
    {
        writer.Write((byte)Stage); writer.Write(Timer); writer.Write(Duration);
        writer.Write(randomState); writer.Write(offset); writer.Write(endOffset);
        writer.Write((sbyte)side); writer.Write(Finished);
    }

    internal void Read(BinaryReader reader)
    {
        Stage = (FangHuntStage)reader.ReadByte(); Timer = reader.ReadInt32(); Duration = reader.ReadInt32();
        randomState = reader.ReadUInt32(); offset = reader.ReadSingle(); endOffset = reader.ReadSingle();
        side = reader.ReadSByte(); Finished = reader.ReadBoolean();
        if (!Enum.IsDefined(Stage) || Timer < 0 || Duration < 0 || randomState == 0 || side < -1 || side > 1
            || !float.IsFinite(offset) || !float.IsFinite(endOffset))
            throw new InvalidDataException("Invalid Fang hunt snapshot.");
    }
}
