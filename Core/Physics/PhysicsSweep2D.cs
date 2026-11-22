using System;
using Microsoft.Xna.Framework;

namespace Luxcinder.Core.Physics;

/// <summary>Continuous AABB contact tests for fast entity motion; does not resolve world collision.</summary>
public static class PhysicsSweep2D
{
    public static bool IntersectsAabb(Vector2 startCenter, Vector2 endCenter, Vector2 size, Rectangle target)
    {
        if (!PhysicsMotion2D.IsFinite(startCenter) || !PhysicsMotion2D.IsFinite(endCenter)
            || !PhysicsMotion2D.IsFinite(size) || size.X <= 0f || size.Y <= 0f
            || target.Width <= 0 || target.Height <= 0)
            return false;

        double first = 0d, last = 1d;
        return Clip(startCenter.X, (double)endCenter.X - startCenter.X,
                target.X - size.X * 0.5d, (double)target.X + target.Width + size.X * 0.5d, ref first, ref last)
            && Clip(startCenter.Y, (double)endCenter.Y - startCenter.Y,
                target.Y - size.Y * 0.5d, (double)target.Y + target.Height + size.Y * 0.5d, ref first, ref last);
    }

    private static bool Clip(double start, double delta, double minimum, double maximum, ref double first, ref double last)
    {
        if (Math.Abs(delta) <= 1e-12d)
            return start >= minimum && start <= maximum;
        double a = (minimum - start) / delta;
        double b = (maximum - start) / delta;
        if (a > b) (a, b) = (b, a);
        first = Math.Max(first, a);
        last = Math.Min(last, b);
        return first <= last;
    }
}
