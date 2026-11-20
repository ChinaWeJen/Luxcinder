using System;
using Microsoft.Xna.Framework;

namespace Luxcinder.Core.Physics;

/// <summary>A cubic Hermite path with explicit entry and exit velocities, in pixels per tick.</summary>
public readonly struct PhysicsPath2D
{
    private readonly Vector2 _start;
    private readonly Vector2 _end;
    private readonly Vector2 _entryVelocity;
    private readonly Vector2 _exitVelocity;
    public float Duration { get; }

    public PhysicsPath2D(Vector2 start, Vector2 end, Vector2 entryVelocity, Vector2 exitVelocity, float duration)
    {
        if (!PhysicsMotion2D.IsFinite(start) || !PhysicsMotion2D.IsFinite(end)
            || !PhysicsMotion2D.IsFinite(entryVelocity) || !PhysicsMotion2D.IsFinite(exitVelocity))
            throw new ArgumentOutOfRangeException(nameof(start));
        if (!float.IsFinite(duration) || duration <= 0f)
            throw new ArgumentOutOfRangeException(nameof(duration));
        _start = start;
        _end = end;
        _entryVelocity = entryVelocity;
        _exitVelocity = exitVelocity;
        Duration = duration;
    }

    public Vector2 GetPosition(float elapsedTicks)
    {
        double t = GetProgress(elapsedTicks);
        double squared = t * t;
        double cubed = squared * t;
        return Combine(2d * cubed - 3d * squared + 1d, -2d * cubed + 3d * squared,
            (cubed - 2d * squared + t) * Duration, (cubed - squared) * Duration);
    }

    public Vector2 GetVelocity(float elapsedTicks)
    {
        double t = GetProgress(elapsedTicks);
        double squared = t * t;
        return Combine((6d * squared - 6d * t) / Duration, (-6d * squared + 6d * t) / Duration,
            3d * squared - 4d * t + 1d, 3d * squared - 2d * t);
    }

    /// <summary>Adds an S bend and an arch with zero displacement and zero added velocity at both endpoints.</summary>
    public Vector2 GetSerpentinePosition(float elapsedTicks, Vector2 sideWave, Vector2 arch)
    {
        if (!PhysicsMotion2D.IsFinite(sideWave) || !PhysicsMotion2D.IsFinite(arch))
            throw new ArgumentOutOfRangeException(nameof(sideWave));
        double progress = GetProgress(elapsedTicks);
        double sine = Math.Sin(Math.PI * progress);
        float envelope = (float)(sine * sine);
        return GetPosition(elapsedTicks) + arch * envelope
            + sideWave * ((float)Math.Sin(Math.Tau * progress) * envelope);
    }

    private double GetProgress(float elapsedTicks)
    {
        if (Duration <= 0f)
            throw new InvalidOperationException("A path must be constructed with a positive duration.");
        if (!float.IsFinite(elapsedTicks))
            throw new ArgumentOutOfRangeException(nameof(elapsedTicks));
        return Math.Clamp((double)elapsedTicks / Duration, 0d, 1d);
    }

    private Vector2 Combine(double start, double end, double entry, double exit)
    {
        Vector2 result = new(
            (float)(_start.X * start + _end.X * end + _entryVelocity.X * entry + _exitVelocity.X * exit),
            (float)(_start.Y * start + _end.Y * end + _entryVelocity.Y * entry + _exitVelocity.Y * exit));
        if (!PhysicsMotion2D.IsFinite(result))
            throw new InvalidOperationException("Path exceeds the finite world coordinate range.");
        return result;
    }
}
