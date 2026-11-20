using System;
using Microsoft.Xna.Framework;

namespace Luxcinder.Core.Physics;

/// <summary>Projects a preferred point onto a fixed-length link with a bounded bend relative to its parent.</summary>
public static class PhysicsChainLink2D
{
    public static Vector2 Solve(Vector2 parent, float parentHeading, Vector2 preferred,
        float length, float maximumBend, out float heading)
    {
        if (!PhysicsMotion2D.IsFinite(parent) || !PhysicsMotion2D.IsFinite(preferred)
            || !float.IsFinite(parentHeading) || !float.IsFinite(length) || length <= 0f
            || !float.IsFinite(maximumBend) || maximumBend < 0f || maximumBend > MathF.PI)
            throw new ArgumentOutOfRangeException(nameof(length));
        Vector2 delta = parent - preferred;
        float desired = delta.LengthSquared() > 1e-6f ? MathF.Atan2(delta.Y, delta.X) : parentHeading;
        heading = PhysicsMotion2D.WrapAngle(parentHeading + Math.Clamp(
            PhysicsMotion2D.WrapAngle(desired - parentHeading), -maximumBend, maximumBend));
        return parent - new Vector2(MathF.Cos(heading), MathF.Sin(heading)) * length;
    }
}
