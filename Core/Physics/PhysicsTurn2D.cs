using System;

namespace Luxcinder.Core.Physics;

/// <summary>Angular motor with retained angular velocity and bounded angular acceleration, in simulation ticks.</summary>
public sealed class PhysicsTurn2D
{
    /// <summary>Proportional error damping used by the angular motor's tracking law.</summary>
    public const float ErrorDamping = 0.28f;

    public float Heading { get; private set; }
    public float AngularVelocity { get; private set; }

    public void Reset(float heading, float angularVelocity = 0f)
    {
        if (!float.IsFinite(heading) || !float.IsFinite(angularVelocity))
            throw new ArgumentOutOfRangeException(nameof(heading));
        Heading = PhysicsMotion2D.WrapAngle(heading);
        AngularVelocity = angularVelocity;
    }

    public float Update(float target, float maximumAngularSpeed, float maximumAngularAcceleration)
    {
        if (!float.IsFinite(target)) return Heading;
        if (!float.IsFinite(maximumAngularSpeed) || maximumAngularSpeed <= 0f)
            throw new ArgumentOutOfRangeException(nameof(maximumAngularSpeed));
        if (!float.IsFinite(maximumAngularAcceleration) || maximumAngularAcceleration <= 0f)
            throw new ArgumentOutOfRangeException(nameof(maximumAngularAcceleration));
        float error = PhysicsMotion2D.WrapAngle(target - Heading);
        // Brake before the target; damping prevents repeated overshoot near zero error.
        float brakingSpeed = MathF.Sqrt(2f * maximumAngularAcceleration * MathF.Abs(error));
        float desired = MathF.CopySign(Math.Min(maximumAngularSpeed, Math.Min(brakingSpeed, MathF.Abs(error) * ErrorDamping)), error);
        AngularVelocity += Math.Clamp(desired - AngularVelocity, -maximumAngularAcceleration, maximumAngularAcceleration);
        Heading = PhysicsMotion2D.WrapAngle(Heading + AngularVelocity);
        return Heading;
    }
}
