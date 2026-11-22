using System;
using Microsoft.Xna.Framework;

namespace Luxcinder.Core.Physics;

/// <summary>Returns the allowed portion of a proposed displacement for an AABB.</summary>
public delegate Vector2 PhysicsCollisionQuery2D(Vector2 topLeft, Vector2 displacement, int width, int height);

/// <summary>Resolved body state and any time left after reaching the spatial substep limit.</summary>
public readonly struct PhysicsCollisionResult2D
{
    public Vector2 Position { get; }
    public Vector2 Velocity { get; }
    public bool HitX { get; }
    public bool HitY { get; }
    public int Substeps { get; }
    public float RemainingTicks { get; }

    public bool Completed => RemainingTicks <= 0f;

    internal PhysicsCollisionResult2D(Vector2 position, Vector2 velocity, bool hitX, bool hitY, int substeps, float remainingTicks)
    {
        Position = position;
        Velocity = velocity;
        HitX = hitX;
        HitY = hitY;
        Substeps = substeps;
        RemainingTicks = remainingTicks;
    }
}

public static class PhysicsCollision2D
{
    private const float MinimumStep = 1e-6f;
    private const float ContactTolerance = 1e-5f;

    /// <summary>
    /// Sweeps an axis-aligned body from its center through a collision query in bounded spatial steps.
    /// The query receives the top-left corner and returns the allowed displacement for one step.
    /// If the substep limit is reached, RemainingTicks reports the time that was not simulated.
    /// </summary>
    public static PhysicsCollisionResult2D MoveAabb(
        Vector2 position,
        Vector2 velocity,
        Vector2 size,
        float deltaTicks,
        float restitution,
        float surfaceFriction,
        PhysicsCollisionQuery2D collisionQuery,
        float maximumStepDistance = 8f,
        int maximumSubsteps = 64)
    {
        ArgumentNullException.ThrowIfNull(collisionQuery);
        if (!PhysicsMotion2D.IsFinite(position) || !PhysicsMotion2D.IsFinite(velocity))
            return new PhysicsCollisionResult2D(position, velocity, false, false, 0, 0f);
        if (!PhysicsMotion2D.IsFinite(size) || size.X <= 0f || size.Y <= 0f)
            throw new ArgumentOutOfRangeException(nameof(size));
        if (!float.IsFinite(restitution) || restitution < 0f || restitution > 1f)
            throw new ArgumentOutOfRangeException(nameof(restitution));
        if (!float.IsFinite(surfaceFriction) || surfaceFriction < 0f || surfaceFriction > 1f)
            throw new ArgumentOutOfRangeException(nameof(surfaceFriction));
        if (!float.IsFinite(maximumStepDistance) || maximumStepDistance <= 0f)
            throw new ArgumentOutOfRangeException(nameof(maximumStepDistance));
        if (maximumSubsteps <= 0)
            throw new ArgumentOutOfRangeException(nameof(maximumSubsteps));
        if (!float.IsFinite(deltaTicks) || deltaTicks <= MinimumStep)
            return new PhysicsCollisionResult2D(position, velocity, false, false, 0, 0f);
        if (size.X > int.MaxValue || size.Y > int.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(size));
        if (maximumSubsteps > 4096)
            throw new ArgumentOutOfRangeException(nameof(maximumSubsteps));

        bool hitX = false;
        bool hitY = false;
        int substeps = 0;
        float remainingTicks = deltaTicks;
        int width = Math.Max(1, (int)MathF.Ceiling(size.X));
        int height = Math.Max(1, (int)MathF.Ceiling(size.Y));

        while (remainingTicks > MinimumStep && substeps < maximumSubsteps)
        {
            float maximumAxisSpeed = Math.Max(MathF.Abs(velocity.X), MathF.Abs(velocity.Y));
            if (maximumAxisSpeed <= MinimumStep)
            {
                remainingTicks = 0f;
                break;
            }

            float stepTicks = Math.Min(remainingTicks, maximumStepDistance / maximumAxisSpeed);
            if (!float.IsFinite(stepTicks) || stepTicks <= 0f)
                break;

            Vector2 requestedDisplacement = velocity * stepTicks;
            Vector2 allowedDisplacement = collisionQuery(
                position - size * 0.5f,
                requestedDisplacement,
                width,
                height);
            if (!PhysicsMotion2D.IsFinite(allowedDisplacement))
                break;

            allowedDisplacement = ClampAllowedDisplacement(allowedDisplacement, requestedDisplacement);
            Vector2 incomingVelocity = velocity;
            bool stepHitX = MathF.Abs(allowedDisplacement.X - requestedDisplacement.X) > ContactTolerance;
            bool stepHitY = MathF.Abs(allowedDisplacement.Y - requestedDisplacement.Y) > ContactTolerance;
            hitX |= stepHitX;
            hitY |= stepHitY;
            velocity = PhysicsMotion2D.ResolveAxisAlignedBounce(
                incomingVelocity,
                stepHitX,
                stepHitY,
                restitution,
                surfaceFriction);

            Vector2 nextPosition = position + allowedDisplacement;
            if (!PhysicsMotion2D.IsFinite(nextPosition) || !PhysicsMotion2D.IsFinite(velocity))
                return new PhysicsCollisionResult2D(position, incomingVelocity, hitX, hitY, substeps, remainingTicks);
            position = nextPosition;

            remainingTicks -= stepTicks;
            if (remainingTicks <= MinimumStep)
                remainingTicks = 0f;
            substeps++;
        }

        return new PhysicsCollisionResult2D(position, velocity, hitX, hitY, substeps, remainingTicks);
    }

    private static Vector2 ClampAllowedDisplacement(Vector2 allowed, Vector2 requested)
        => new(ClampAllowedAxis(allowed.X, requested.X), ClampAllowedAxis(allowed.Y, requested.Y));

    private static float ClampAllowedAxis(float allowed, float requested)
    {
        if (requested == 0f || MathF.Sign(allowed) != MathF.Sign(requested))
            return 0f;
        return MathF.Abs(allowed) > MathF.Abs(requested) ? requested : allowed;
    }
}
