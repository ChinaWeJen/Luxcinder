using System;
using Microsoft.Xna.Framework;

namespace Luxcinder.Core.Physics;

public static class PhysicsTrajectory2D
{
    private const float Epsilon = 1e-6f;

    public static bool TryGetInterceptTime(
        Vector2 origin,
        Vector2 targetPosition,
        Vector2 targetVelocity,
        float projectileSpeed,
        out float interceptTime)
    {
        interceptTime = 0f;
        if (!PhysicsMotion2D.IsFinite(origin)
            || !PhysicsMotion2D.IsFinite(targetPosition)
            || !PhysicsMotion2D.IsFinite(targetVelocity)
            || !float.IsFinite(projectileSpeed)
            || projectileSpeed <= 0f)
            return false;

        Vector2 displacement = targetPosition - origin;
        double velocityX = targetVelocity.X;
        double velocityY = targetVelocity.Y;
        double displacementX = displacement.X;
        double displacementY = displacement.Y;
        double speed = projectileSpeed;
        double a = velocityX * velocityX + velocityY * velocityY - speed * speed;
        double b = 2d * (displacementX * velocityX + displacementY * velocityY);
        double c = displacementX * displacementX + displacementY * displacementY;

        if (c <= Epsilon)
        {
            interceptTime = 0f;
            return true;
        }

        double firstRoot;
        double secondRoot;
        if (Math.Abs(a) <= Epsilon)
        {
            if (Math.Abs(b) <= Epsilon)
                return false;
            firstRoot = secondRoot = -c / b;
        }
        else
        {
            double discriminant = b * b - 4d * a * c;
            if (discriminant < 0d)
                return false;

            double root = Math.Sqrt(discriminant);
            double q = -0.5d * (b + Math.CopySign(root, b));
            if (Math.Abs(q) <= Epsilon)
            {
                firstRoot = secondRoot = -b / (2d * a);
            }
            else
            {
                firstRoot = q / a;
                secondRoot = c / q;
            }
        }

        double validRoot = double.PositiveInfinity;
        if (firstRoot >= 0d)
            validRoot = firstRoot;
        if (secondRoot >= 0d && secondRoot < validRoot)
            validRoot = secondRoot;
        if (!double.IsFinite(validRoot) || validRoot > float.MaxValue)
            return false;

        interceptTime = (float)validRoot;
        return true;
    }

    public static Vector2 GetInterceptDirection(
        Vector2 origin,
        Vector2 targetPosition,
        Vector2 targetVelocity,
        float projectileSpeed,
        float maximumLeadTime,
        Vector2 fallbackDirection)
    {
        Vector2 displacement = targetPosition - origin;
        if (!PhysicsMotion2D.IsFinite(displacement))
            return NormalizeOrFallback(fallbackDirection);

        if (TryGetInterceptTime(origin, targetPosition, targetVelocity, projectileSpeed, out float time))
        {
            float leadLimit = float.IsFinite(maximumLeadTime) ? Math.Max(0f, maximumLeadTime) : 0f;
            time = MathHelper.Clamp(time, 0f, leadLimit);
            Vector2 aim = displacement + targetVelocity * time;
            if (aim.LengthSquared() > Epsilon)
                return Vector2.Normalize(aim);
        }
        else if (float.IsFinite(projectileSpeed) && projectileSpeed > Epsilon)
        {
            float distance = displacement.Length();
            float fallbackTime = distance / projectileSpeed;
            float leadLimit = float.IsFinite(maximumLeadTime) ? Math.Max(0f, maximumLeadTime) : 0f;
            fallbackTime = MathHelper.Clamp(fallbackTime, 0f, leadLimit);
            Vector2 aim = displacement + targetVelocity * fallbackTime;
            if (aim.LengthSquared() > Epsilon)
                return Vector2.Normalize(aim);
        }

        return NormalizeOrFallback(displacement, fallbackDirection);
    }

    public static bool TryGetBallisticVelocity(
        Vector2 origin,
        Vector2 target,
        Vector2 acceleration,
        float travelTime,
        out Vector2 initialVelocity)
    {
        initialVelocity = Vector2.Zero;
        if (!PhysicsMotion2D.IsFinite(origin)
            || !PhysicsMotion2D.IsFinite(target)
            || !PhysicsMotion2D.IsFinite(acceleration)
            || !float.IsFinite(travelTime)
            || travelTime <= 0f)
            return false;

        double halfTimeSquared = 0.5d * travelTime * travelTime;
        double velocityX = ((double)target.X - origin.X - acceleration.X * halfTimeSquared) / travelTime;
        double velocityY = ((double)target.Y - origin.Y - acceleration.Y * halfTimeSquared) / travelTime;
        if (!double.IsFinite(velocityX) || !double.IsFinite(velocityY)
            || Math.Abs(velocityX) > float.MaxValue || Math.Abs(velocityY) > float.MaxValue)
            return false;

        initialVelocity = new Vector2((float)velocityX, (float)velocityY);
        return true;
    }

    private static Vector2 NormalizeOrFallback(Vector2 value, Vector2 fallback = default)
    {
        if (TryNormalize(value, out Vector2 normalized))
            return normalized;
        if (TryNormalize(fallback, out normalized))
            return normalized;
        return Vector2.UnitX;
    }

    private static bool TryNormalize(Vector2 value, out Vector2 normalized)
    {
        normalized = Vector2.Zero;
        if (!PhysicsMotion2D.IsFinite(value))
            return false;

        double length = Math.Sqrt((double)value.X * value.X + (double)value.Y * value.Y);
        if (length <= Epsilon)
            return false;

        normalized = new Vector2((float)(value.X / length), (float)(value.Y / length));
        return true;
    }
}
