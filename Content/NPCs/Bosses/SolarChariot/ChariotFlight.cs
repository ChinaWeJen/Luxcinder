using System;
using System.IO;
using Luxcinder.Content.NPCs.Core.BossPhysics;
using Luxcinder.Core.Physics;
using Microsoft.Xna.Framework;
using Terraria;

namespace Luxcinder.Content.NPCs.Bosses.SolarChariot;

/// <summary>Tick-based strafe flight. The front-facing airframe never turns toward its velocity.</summary>
internal sealed class ChariotFlight
{
    private readonly PhysicsSteering2D _steering = new();
    private readonly DampedSpring2D _bank = new(0.025f, 0.85f, Vector2.Zero);
    public Vector2 Acceleration => _steering.Acceleration;
    public float Bank => _bank.Position.X;

    public void Arrive(NPC npc, Vector2 destination, Vector2 targetVelocity, in BossFlightProfile profile)
    {
        Vector2 offset = destination + targetVelocity * profile.TargetLeadTicks - npc.Center;
        float distance = offset.Length();
        // Stopping-distance speed avoids both late braking and a hard clamp when profiles change.
        float speed = Math.Min(profile.MaxSpeed, MathF.Sqrt(2f * profile.Braking * distance));
        speed = Math.Min(speed, profile.MaxSpeed * distance / profile.ArrivalRadius);
        Vector2 desired = offset.SafeNormalize(Vector2.Zero) * speed;
        float limit = Vector2.Dot(npc.velocity, desired) < 0f ? profile.TurningAcceleration
            : npc.velocity.Length() > speed ? profile.Braking : profile.Acceleration;
        Drive(npc, desired, Math.Max(0.1f, limit));
    }

    public void Drive(NPC npc, Vector2 desiredVelocity, float acceleration)
    {
        npc.velocity = _steering.UpdateVelocity(npc.velocity, desiredVelocity, 0.12f,
            acceleration, 0.085f);
    }

    public void UpdateAttitude(NPC npc)
    {
        float target = Math.Clamp(-Acceleration.X * 0.10f - npc.velocity.X * 0.002f, -0.14f, 0.14f);
        _bank.Update(new Vector2(target, 0f), 1f);
        float bounded = Math.Clamp(Bank, -0.16f, 0.16f);
        if (bounded != Bank) _bank.Reset(new Vector2(bounded, 0f), Vector2.Zero);
        npc.rotation = bounded;
        npc.direction = npc.spriteDirection = 1;
    }

    public void WriteSnapshot(BinaryWriter writer)
    {
        WriteVector(writer, Acceleration);
        WriteVector(writer, _bank.Position);
        WriteVector(writer, _bank.Velocity);
    }

    public void ReadSnapshot(BinaryReader reader)
    {
        _steering.Reset(ReadVector(reader));
        Vector2 position = ReadVector(reader);
        Vector2 velocity = ReadVector(reader);
        _bank.Reset(new Vector2(Math.Clamp(position.X, -0.16f, 0.16f), 0f), velocity);
    }

    private static void WriteVector(BinaryWriter writer, Vector2 value)
    {
        writer.Write(value.X);
        writer.Write(value.Y);
    }

    private static Vector2 ReadVector(BinaryReader reader)
    {
        Vector2 value = new(reader.ReadSingle(), reader.ReadSingle());
        return PhysicsMotion2D.IsFinite(value) ? value : Vector2.Zero;
    }
}
