using System;
using Microsoft.Xna.Framework;

namespace Luxcinder.Core.Physics;

public static class PhysicsMotion2D
{
    private const float Epsilon = 1e-6f;

    public static Vector2 ClampMagnitude(Vector2 value, float maximum)
    {
        if (!IsFinite(value) || !float.IsFinite(maximum) || maximum <= 0f)
            return Vector2.Zero;

        double length = Math.Sqrt((double)value.X * value.X + (double)value.Y * value.Y);
        if (length <= maximum || length == 0d)
            return value;

        return value * (float)(maximum / length);
    }

    public static Vector2 MoveTowards(Vector2 current, Vector2 target, float maximumDelta)
    {
        if (!IsFinite(current) || !IsFinite(target) || !float.IsFinite(maximumDelta) || maximumDelta <= 0f)
            return current;

        double deltaX = (double)target.X - current.X;
        double deltaY = (double)target.Y - current.Y;
        double distance = Math.Sqrt(deltaX * deltaX + deltaY * deltaY);
        if (distance <= maximumDelta || distance == 0d)
            return target;

        double ratio = maximumDelta / distance;
        return new Vector2(
            (float)(current.X + deltaX * ratio),
            (float)(current.Y + deltaY * ratio));
    }

    public static Vector2 ApproachVelocity(Vector2 current, Vector2 desired, float maximumAcceleration, float deltaTime)
    {
        if (!float.IsFinite(maximumAcceleration) || maximumAcceleration <= 0f
            || !float.IsFinite(deltaTime) || deltaTime <= 0f)
            return current;

        double maximumDelta = (double)maximumAcceleration * deltaTime;
        return maximumDelta >= float.MaxValue
            ? desired
            : MoveTowards(current, desired, (float)maximumDelta);
    }

    public static Vector2 IntegrateVelocity(
        Vector2 velocity,
        Vector2 acceleration,
        float dragRate,
        float deltaTime,
        float maximumSpeed = float.PositiveInfinity)
    {
        Vector2 originalVelocity = velocity;
        if (!IsFinite(velocity) || !IsFinite(acceleration)
            || !float.IsFinite(deltaTime) || deltaTime <= 0f)
            return velocity;

        double nextX = ((double)velocity.X + acceleration.X * (double)deltaTime);
        double nextY = ((double)velocity.Y + acceleration.Y * (double)deltaTime);
        if (float.IsFinite(dragRate) && dragRate > 0f)
        {
            double dragMultiplier = Math.Exp(-(double)dragRate * deltaTime);
            nextX *= dragMultiplier;
            nextY *= dragMultiplier;
        }

        double speed = Math.Sqrt(nextX * nextX + nextY * nextY);
        if (float.IsFinite(maximumSpeed) && maximumSpeed > 0f && speed > maximumSpeed)
        {
            double scale = maximumSpeed / speed;
            nextX *= scale;
            nextY *= scale;
        }

        if (!double.IsFinite(nextX) || !double.IsFinite(nextY)
            || Math.Abs(nextX) > float.MaxValue || Math.Abs(nextY) > float.MaxValue)
            return originalVelocity;

        return new Vector2((float)nextX, (float)nextY);
    }

    public static Vector2 ApplyExponentialDrag(Vector2 velocity, float dragRate, float deltaTime)
    {
        if (!IsFinite(velocity) || !float.IsFinite(dragRate) || dragRate <= 0f
            || !float.IsFinite(deltaTime) || deltaTime <= 0f)
            return velocity;

        return velocity * MathF.Exp(-dragRate * deltaTime);
    }

    public static Vector2 ApplyLinearDamping(Vector2 velocity, float damping)
    {
        if (!IsFinite(velocity) || !float.IsFinite(damping))
            return velocity;
        return velocity * (1f - MathHelper.Clamp(damping, 0f, 1f));
    }

    public static Vector2 RemoveLateralVelocity(Vector2 velocity, Vector2 forward, float grip)
    {
        if (!IsFinite(velocity) || !IsFinite(forward) || !float.IsFinite(grip) || grip <= 0f
            || forward.LengthSquared() <= Epsilon)
            return velocity;

        Vector2 unitForward = Vector2.Normalize(forward);
        Vector2 lateral = velocity - unitForward * Vector2.Dot(velocity, unitForward);
        return velocity - lateral * MathHelper.Clamp(grip, 0f, 1f);
    }

    public static Vector2 Reflect(Vector2 velocity, Vector2 outwardNormal, float restitution, float friction = 0f)
    {
        if (!IsFinite(velocity) || !TryNormalize(outwardNormal, out Vector2 normal))
            return velocity;

        float normalSpeed = Vector2.Dot(velocity, normal);
        if (normalSpeed >= 0f)
            return velocity;

        restitution = float.IsFinite(restitution) ? MathHelper.Clamp(restitution, 0f, 1f) : 0f;
        friction = float.IsFinite(friction) ? MathHelper.Clamp(friction, 0f, 1f) : 0f;
        Vector2 tangentVelocity = velocity - normal * normalSpeed;
        return tangentVelocity * (1f - friction) - normal * (normalSpeed * restitution);
    }

    public static bool ResolveAxisAlignedCollision(
        ref Vector2 velocity,
        Vector2 allowedVelocity,
        Vector2 incomingVelocity,
        float restitution,
        float friction)
    {
        bool hitX = MathF.Abs(allowedVelocity.X - incomingVelocity.X) > Epsilon;
        bool hitY = MathF.Abs(allowedVelocity.Y - incomingVelocity.Y) > Epsilon;
        if (!hitX && !hitY)
        {
            velocity = allowedVelocity;
            return false;
        }

        velocity = ResolveAxisAlignedBounce(incomingVelocity, hitX, hitY, restitution, friction);
        return true;
    }

    public static Vector2 ResolveAxisAlignedBounce(
        Vector2 incomingVelocity,
        bool hitX,
        bool hitY,
        float restitution,
        float friction)
    {
        if (!IsFinite(incomingVelocity) || (!hitX && !hitY))
            return incomingVelocity;

        restitution = float.IsFinite(restitution) ? MathHelper.Clamp(restitution, 0f, 1f) : 0f;
        friction = float.IsFinite(friction) ? MathHelper.Clamp(friction, 0f, 1f) : 0f;
        Vector2 velocity = incomingVelocity;
        if (hitX)
            velocity.X = -incomingVelocity.X * restitution;
        if (hitY)
            velocity.Y = -incomingVelocity.Y * restitution;
        if (hitX && !hitY)
            velocity.Y = incomingVelocity.Y * (1f - friction);
        else if (hitY && !hitX)
            velocity.X = incomingVelocity.X * (1f - friction);
        return velocity;
    }

    public static float WrapAngle(float angle)
    {
        if (!float.IsFinite(angle))
            return 0f;
        return MathHelper.WrapAngle(angle);
    }

    public static float ApproachAngle(float current, float target, float response)
    {
        if (!float.IsFinite(current) || !float.IsFinite(target) || !float.IsFinite(response))
            return current;

        float difference = MathHelper.WrapAngle(target - current);
        return current + difference * MathHelper.Clamp(response, 0f, 1f);
    }

    public static bool IsFinite(Vector2 value)
        => float.IsFinite(value.X) && float.IsFinite(value.Y);

    private static bool TryNormalize(Vector2 value, out Vector2 normalized)
    {
        normalized = Vector2.Zero;
        if (!IsFinite(value))
            return false;

        double length = Math.Sqrt((double)value.X * value.X + (double)value.Y * value.Y);
        if (length <= Epsilon)
            return false;

        normalized = new Vector2((float)(value.X / length), (float)(value.Y / length));
        return true;
    }
}
