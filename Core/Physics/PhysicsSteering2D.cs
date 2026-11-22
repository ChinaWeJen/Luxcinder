using System;
using Microsoft.Xna.Framework;

namespace Luxcinder.Core.Physics;

/// <summary>Retains acceleration across targets so flight changes direction without instantaneous force changes.</summary>
public sealed class PhysicsSteering2D
{
    public Vector2 Acceleration { get; private set; }

    public void Reset(Vector2 acceleration = default)
    {
        if (!PhysicsMotion2D.IsFinite(acceleration))
            throw new ArgumentOutOfRangeException(nameof(acceleration));
        Acceleration = acceleration;
    }

    /// <summary>All rates use pixels and simulation ticks. Maximum jerk limits acceleration change per tick.</summary>
    public Vector2 UpdateVelocity(Vector2 velocity, Vector2 desiredVelocity,
        float response, float maximumAcceleration, float maximumJerk, float deltaTicks = 1f)
    {
        if (!PhysicsMotion2D.IsFinite(velocity) || !PhysicsMotion2D.IsFinite(desiredVelocity)
            || !float.IsFinite(deltaTicks) || deltaTicks <= 0f)
            return velocity;
        if (!float.IsFinite(response) || response <= 0f || response > 1f)
            throw new ArgumentOutOfRangeException(nameof(response));
        if (!float.IsFinite(maximumAcceleration) || maximumAcceleration <= 0f)
            throw new ArgumentOutOfRangeException(nameof(maximumAcceleration));
        if (!float.IsFinite(maximumJerk) || maximumJerk <= 0f)
            throw new ArgumentOutOfRangeException(nameof(maximumJerk));
        if (deltaTicks > 64f)
            throw new ArgumentOutOfRangeException(nameof(deltaTicks), "Split updates longer than 64 simulation ticks.");

        int steps = Math.Max(1, (int)MathF.Ceiling(deltaTicks));
        float step = deltaTicks / steps;
        for (int i = 0; i < steps; i++)
        {
            Vector2 desiredAcceleration = PhysicsMotion2D.ClampMagnitude(
                (desiredVelocity - velocity) * response, maximumAcceleration);
            Vector2 nextAcceleration = PhysicsMotion2D.MoveTowards(Acceleration, desiredAcceleration, maximumJerk * step);
            Vector2 nextVelocity = velocity + nextAcceleration * step;
            if (!PhysicsMotion2D.IsFinite(nextVelocity))
                break;
            Acceleration = nextAcceleration;
            velocity = nextVelocity;
        }
        return velocity;
    }
}
