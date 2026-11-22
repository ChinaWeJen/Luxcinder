using System;
using System.IO;
using Microsoft.Xna.Framework;

namespace Luxcinder.Core.Physics;

/// <summary>Visual-only angular inertia, acceleration lag and area-preserving stretch, in simulation ticks.</summary>
public sealed class PhysicsPose2D
{
    // X is the unwrapped facing angle; Y is longitudinal stretch relative to unit scale.
    private readonly DampedSpring2D _attitude;
    private readonly DampedSpring2D _offset;
    private Vector2 _previousVelocity;
    private bool _initialized;
    public float MaximumOffset { get; }
    public float MaximumStretch { get; }
    public float Rotation => _attitude.Position.X;
    public Vector2 Offset => _offset.Position;
    public Vector2 Scale
    {
        get
        {
            float longitudinal = 1f + _attitude.Position.Y;
            return new Vector2(longitudinal, 1f / longitudinal);
        }
    }

    public PhysicsPose2D(float angularFrequency = 0.045f, float dampingRatio = 0.8f,
        float maximumOffset = 6f, float maximumStretch = 0.12f)
    {
        if (!float.IsFinite(maximumOffset) || maximumOffset < 0f)
            throw new ArgumentOutOfRangeException(nameof(maximumOffset));
        if (!float.IsFinite(maximumStretch) || maximumStretch < 0f || maximumStretch > 0.4f)
            throw new ArgumentOutOfRangeException(nameof(maximumStretch));
        _attitude = new DampedSpring2D(angularFrequency, dampingRatio, Vector2.Zero);
        _offset = new DampedSpring2D(angularFrequency, dampingRatio, Vector2.Zero);
        MaximumOffset = maximumOffset;
        MaximumStretch = maximumStretch;
    }

    public void Reset(float rotation, Vector2 velocity)
    {
        if (!float.IsFinite(rotation) || !PhysicsMotion2D.IsFinite(velocity))
            throw new ArgumentOutOfRangeException(nameof(rotation));
        _attitude.Reset(new Vector2(PhysicsMotion2D.WrapAngle(rotation), 0f));
        _offset.Reset(Vector2.Zero);
        _previousVelocity = velocity;
        _initialized = true;
    }

    public void AddImpulse(Vector2 velocityImpulse, float angularImpulse = 0f, float stretchImpulse = 0f)
    {
        if (!PhysicsMotion2D.IsFinite(velocityImpulse) || !float.IsFinite(angularImpulse) || !float.IsFinite(stretchImpulse))
            throw new ArgumentOutOfRangeException(nameof(velocityImpulse));
        _offset.AddVelocityImpulse(PhysicsMotion2D.ClampMagnitude(velocityImpulse, MaximumOffset * 0.5f));
        _attitude.AddVelocityImpulse(new Vector2(
            Math.Clamp(angularImpulse, -0.08f, 0.08f),
            Math.Clamp(stretchImpulse, -0.04f, 0.04f)));
    }

    /// <summary>Use when the pose drives weapon geometry that must replay on joining clients.</summary>
    public void WriteSnapshot(BinaryWriter writer)
    {
        writer.Write(_initialized);
        WriteVector(writer, _attitude.Position);
        WriteVector(writer, _attitude.Velocity);
        WriteVector(writer, _offset.Position);
        WriteVector(writer, _offset.Velocity);
        WriteVector(writer, _previousVelocity);
    }

    public void ReadSnapshot(BinaryReader reader)
    {
        bool initialized = reader.ReadBoolean();
        Vector2 attitude = ReadVector(reader);
        Vector2 angularVelocity = ReadVector(reader);
        Vector2 offset = ReadVector(reader);
        Vector2 offsetVelocity = ReadVector(reader);
        Vector2 previousVelocity = ReadVector(reader);
        if (MathF.Abs(attitude.Y) > MaximumStretch + 0.00001f
            || offset.Length() > MaximumOffset + 0.00001f)
            throw new InvalidDataException("Pose snapshot exceeds configured bounds.");
        _attitude.Reset(attitude, angularVelocity);
        _offset.Reset(offset, offsetVelocity);
        _previousVelocity = previousVelocity;
        _initialized = initialized;
    }

    private static void WriteVector(BinaryWriter writer, Vector2 value)
    {
        writer.Write(value.X);
        writer.Write(value.Y);
    }

    private static Vector2 ReadVector(BinaryReader reader)
    {
        Vector2 value = new(reader.ReadSingle(), reader.ReadSingle());
        if (!PhysicsMotion2D.IsFinite(value))
            throw new InvalidDataException("Pose snapshot contains a non-finite state.");
        return value;
    }

    /// <summary>lockRotation aligns exactly with a gameplay beam or telegraph; translation and stretch remain visual only.</summary>
    public void Update(float targetRotation, Vector2 velocity, float targetStretch = 0f,
        float bankWeight = 1f, bool lockRotation = false, float deltaTicks = 1f)
    {
        if (!float.IsFinite(targetRotation) || !PhysicsMotion2D.IsFinite(velocity)
            || !float.IsFinite(targetStretch) || !float.IsFinite(bankWeight)
            || !float.IsFinite(deltaTicks) || deltaTicks <= 0f)
            return;
        if (!_initialized)
            Reset(targetRotation, velocity);

        Vector2 acceleration = PhysicsMotion2D.ClampMagnitude((velocity - _previousVelocity) / deltaTicks, 12f);
        _previousVelocity = velocity;
        Vector2 forward = new(MathF.Cos(targetRotation), MathF.Sin(targetRotation));
        Vector2 normal = new(-forward.Y, forward.X);
        float bank = Math.Clamp(-Vector2.Dot(acceleration, normal) * 0.035f, -0.16f, 0.16f)
            * Math.Clamp(bankWeight, 0f, 1f);
        float stretch = Math.Clamp(targetStretch + Vector2.Dot(acceleration, forward) * 0.012f,
            -MaximumStretch, MaximumStretch);
        float unwrappedTarget = Rotation + PhysicsMotion2D.WrapAngle(targetRotation - Rotation) + bank;
        _attitude.Update(new Vector2(unwrappedTarget, stretch), deltaTicks);
        _offset.Update(PhysicsMotion2D.ClampMagnitude(-acceleration, MaximumOffset), deltaTicks);

        float boundedStretch = Math.Clamp(_attitude.Position.Y, -MaximumStretch, MaximumStretch);
        _attitude.Reset(new Vector2(lockRotation ? PhysicsMotion2D.WrapAngle(targetRotation) : PhysicsMotion2D.WrapAngle(Rotation), boundedStretch),
            new Vector2(lockRotation ? 0f : _attitude.Velocity.X,
                boundedStretch == _attitude.Position.Y ? _attitude.Velocity.Y : 0f));
        if (Offset.LengthSquared() > MaximumOffset * MaximumOffset)
            _offset.Reset(PhysicsMotion2D.ClampMagnitude(Offset, MaximumOffset));
    }
}
