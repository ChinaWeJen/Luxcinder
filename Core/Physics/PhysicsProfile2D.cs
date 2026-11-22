using System;
using Microsoft.Xna.Framework;

namespace Luxcinder.Core.Physics;

public readonly struct PhysicsProfile2D
{
    public Vector2 Acceleration { get; }
    public float DragRate { get; }
    public float MaxSpeed { get; }
    public float Restitution { get; }
    public float SurfaceFriction { get; }
    public bool AlignRotationToVelocity { get; }
    public float RotationOffset { get; }

    public PhysicsProfile2D(
        Vector2 acceleration,
        float dragRate = 0f,
        float maxSpeed = 0f,
        float restitution = 0f,
        float surfaceFriction = 0f,
        bool alignRotationToVelocity = false,
        float rotationOffset = 0f)
    {
        if (!PhysicsMotion2D.IsFinite(acceleration))
            throw new ArgumentOutOfRangeException(nameof(acceleration));
        if (!float.IsFinite(dragRate) || dragRate < 0f)
            throw new ArgumentOutOfRangeException(nameof(dragRate));
        if (!float.IsFinite(maxSpeed) || maxSpeed < 0f)
            throw new ArgumentOutOfRangeException(nameof(maxSpeed));
        if (!float.IsFinite(restitution) || restitution < 0f || restitution > 1f)
            throw new ArgumentOutOfRangeException(nameof(restitution));
        if (!float.IsFinite(surfaceFriction) || surfaceFriction < 0f || surfaceFriction > 1f)
            throw new ArgumentOutOfRangeException(nameof(surfaceFriction));
        if (!float.IsFinite(rotationOffset))
            throw new ArgumentOutOfRangeException(nameof(rotationOffset));

        Acceleration = acceleration;
        DragRate = dragRate;
        MaxSpeed = maxSpeed;
        Restitution = restitution;
        SurfaceFriction = surfaceFriction;
        AlignRotationToVelocity = alignRotationToVelocity;
        RotationOffset = rotationOffset;
    }
}
