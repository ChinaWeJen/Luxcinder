using System;
using System.IO;
using Luxcinder.Core.Physics;
using Microsoft.Xna.Framework;

namespace Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang;

/// <summary>Persistent target-led gaze and a heavy damped abdomen on the planted-leg thorax.</summary>
internal sealed class FangBodyArticulation
{
    internal const float HeadLimit = 0.60f;
    internal const float AbdomenLimit = 0.26f;
    private const float AbdomenFrequency = 0.014f;
    private readonly DampedSpring2D head = new(0.050f, 0.88f, Vector2.Zero);
    // Lower response frequency represents the heavy abdomen's larger rotational inertia.
    private readonly DampedSpring2D abdomen = new(AbdomenFrequency, 0.65f, Vector2.Zero);
    private Vector2 previousVelocity;
    private float previousRotation;
    private bool initialized;
    private float gazeHeading;
    private int lostGazeTicks;
    private bool hasGaze;
    internal float HeadAngle => head.Position.X;
    internal float AbdomenAngle => abdomen.Position.X;

    internal void Reset(float rotation, Vector2 velocity)
    {
        head.Reset(Vector2.Zero);
        abdomen.Reset(Vector2.Zero);
        previousRotation = rotation;
        previousVelocity = velocity;
        gazeHeading = rotation;
        lostGazeTicks = 0;
        hasGaze = false;
        initialized = true;
    }

    internal void Update(FangBodyPose root, Vector2 velocity, Vector2? lookAt, float lateralLoad)
    {
        if (!initialized)
            Reset(root.Rotation, velocity);
        float turn = PhysicsMotion2D.WrapAngle(root.Rotation - previousRotation);
        Vector2 acceleration = velocity - previousVelocity;
        previousRotation = root.Rotation;
        previousVelocity = velocity;
        // Preserve the previous world heading when the thorax moves, then let the hinge spring pull it along.
        head.Reset(head.Position - new Vector2(turn, 0f), head.Velocity);
        abdomen.Reset(abdomen.Position - new Vector2(turn, 0f), abdomen.Velocity);
        float gaze = 0f;
        Vector2 hinge = root.Transform(FangSkin.BodyPart(2).Attachment);
        if (lookAt.HasValue && PhysicsMotion2D.IsFinite(lookAt.Value))
        {
            lostGazeTicks = 0;
            // At the hinge the bearing is undefined; retain the last valid world heading.
            if (Vector2.DistanceSquared(hinge, lookAt.Value) > 16f)
            {
                gazeHeading = FangRig.Angle(lookAt.Value - hinge) - MathHelper.PiOver2;
                hasGaze = true;
            }
        }
        else lostGazeTicks = Math.Min(lostGazeTicks + 1, 60000);
        if (hasGaze && lostGazeTicks <= 18)
        {
            float relative = PhysicsMotion2D.WrapAngle(gazeHeading - root.Rotation);
            // Avoid flipping sides when a player crosses the ambiguous directly-behind bearing.
            if (MathF.Abs(relative) > MathF.PI - 0.20f && MathF.Abs(head.Position.X) > 0.05f)
                relative = MathF.CopySign(MathF.Abs(relative), head.Position.X);
            gaze = Math.Clamp(relative, -HeadLimit, HeadLimit);
        }
        head.Update(new Vector2(gaze, 0f), 1f);
        float lateralAcceleration = Vector2.Dot(acceleration, FangRig.Direction(root.Rotation));
        FangBodyBinding tail = FangSkin.BodyPart(0);
        float massLever = MathF.Abs(tail.Origin.Y - tail.Size.Y * 0.5f);
        // Approximate the artwork as a lamina: shift its center-of-mass inertia to the hinge.
        float inertiaPerMass = massLever * massLever + (tail.Size.X * tail.Size.X + tail.Size.Y * tail.Size.Y) / 12f;
        float omega = MathHelper.TwoPi * AbdomenFrequency;
        float accelerationTilt = -lateralAcceleration / root.Scale * massLever / (inertiaPerMass * omega * omega);
        float tailTarget = Math.Clamp(-turn * 16f + accelerationTilt + lateralLoad * 0.06f, -0.15f, 0.15f);
        abdomen.Update(new Vector2(tailTarget, 0f), 1f);
        Bound(head, HeadLimit);
        Bound(abdomen, AbdomenLimit);
    }

    private static void Bound(DampedSpring2D spring, float limit)
    {
        float angle = Math.Clamp(spring.Position.X, -limit, limit);
        float speed = Math.Clamp(spring.Velocity.X, -0.07f, 0.07f);
        if (angle != spring.Position.X && MathF.Sign(speed) == MathF.Sign(angle))
            speed = 0f;
        spring.Reset(new Vector2(angle, 0f), new Vector2(speed, 0f));
    }

    internal FangBodyPartPose Part(FangBodyPose root, int index)
    {
        FangBodyBinding binding = FangSkin.BodyPart(index);
        float relative = index == 0 ? AbdomenAngle : index == 2 ? HeadAngle : 0f;
        return new(root.Transform(binding.Attachment), root.Rotation + relative, root.Scale, binding);
    }

    internal Vector2 BoundsSize(FangBodyPose root)
    {
        Vector2 extents = Vector2.Zero;
        for (int i = 0; i < FangSkin.BodyPartCount; i++)
        {
            FangBodyPartPose part = Part(root, i);
            Vector2 half = part.CenterPose.BoundsFor(part.Binding.Size) * 0.5f;
            Vector2 offset = part.CenterPose.Center - root.Center;
            extents = Vector2.Max(extents, new Vector2(MathF.Abs(offset.X), MathF.Abs(offset.Y)) + half);
        }
        return extents * 2f;
    }

    internal bool Intersects(FangBodyPose root, Rectangle other)
    {
        for (int i = 0; i < FangSkin.BodyPartCount; i++)
        {
            FangBodyPartPose part = Part(root, i);
            if (part.CenterPose.IntersectsRectangle(other, part.Binding.Size))
                return true;
        }
        return false;
    }

    internal void Write(BinaryWriter writer)
    {
        writer.Write(initialized);
        WriteVector(writer, head.Position); WriteVector(writer, head.Velocity);
        WriteVector(writer, abdomen.Position); WriteVector(writer, abdomen.Velocity);
        WriteVector(writer, previousVelocity); writer.Write(previousRotation);
        writer.Write(gazeHeading); writer.Write(lostGazeTicks); writer.Write(hasGaze);
    }

    internal void Read(BinaryReader reader)
    {
        initialized = reader.ReadBoolean();
        head.Reset(ReadVector(reader), ReadVector(reader));
        abdomen.Reset(ReadVector(reader), ReadVector(reader));
        previousVelocity = ReadVector(reader);
        previousRotation = reader.ReadSingle();
        gazeHeading = reader.ReadSingle(); lostGazeTicks = reader.ReadInt32(); hasGaze = reader.ReadBoolean();
        if (!float.IsFinite(gazeHeading) || lostGazeTicks < 0 || lostGazeTicks > 60000)
            throw new InvalidDataException("Invalid Fang gaze snapshot.");
        Bound(head, HeadLimit); Bound(abdomen, AbdomenLimit);
    }

    private static void WriteVector(BinaryWriter writer, Vector2 value) { writer.Write(value.X); writer.Write(value.Y); }
    private static Vector2 ReadVector(BinaryReader reader) => new(reader.ReadSingle(), reader.ReadSingle());
}

internal readonly struct FangBodyPartPose
{
    internal readonly Vector2 Position;
    internal readonly float Rotation, Scale;
    internal readonly FangBodyBinding Binding;
    internal FangBodyPartPose(Vector2 position, float rotation, float scale, FangBodyBinding binding)
        => (Position, Rotation, Scale, Binding) = (position, rotation, scale, binding);
    internal FangBodyPose CenterPose => new(Position + FangRig.Rotate((Binding.Size * 0.5f - Binding.Origin) * Scale, Rotation), Rotation, Scale);
}
