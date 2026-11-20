using System;
using Microsoft.Xna.Framework;

namespace Luxcinder.Core.Physics;

/// <summary>Analytically integrates a damped spring toward a stationary or linearly moving target.</summary>
public sealed class DampedSpring2D
{
    public Vector2 Position { get; private set; }
    public Vector2 Velocity { get; private set; }
    public float Frequency { get; }
    public float DampingRatio { get; }

    public DampedSpring2D(float frequency, float dampingRatio, Vector2 position, Vector2 velocity = default)
    {
        if (!float.IsFinite(frequency) || frequency <= 0f)
            throw new ArgumentOutOfRangeException(nameof(frequency));
        if (!float.IsFinite(dampingRatio) || dampingRatio < 0f || dampingRatio > 100f)
            throw new ArgumentOutOfRangeException(nameof(dampingRatio));
        if (!PhysicsMotion2D.IsFinite(position) || !PhysicsMotion2D.IsFinite(velocity))
            throw new ArgumentOutOfRangeException(nameof(position));

        Frequency = frequency;
        DampingRatio = dampingRatio;
        Position = position;
        Velocity = velocity;
    }

    public void Reset(Vector2 position, Vector2 velocity = default)
    {
        if (!PhysicsMotion2D.IsFinite(position) || !PhysicsMotion2D.IsFinite(velocity))
            throw new ArgumentOutOfRangeException(nameof(position));
        Position = position;
        Velocity = velocity;
    }

    public Vector2 Update(Vector2 target, float deltaTime)
        => Update(target, Vector2.Zero, deltaTime);

    /// <summary>Adds an instantaneous velocity change without moving the spring position.</summary>
    public void AddVelocityImpulse(Vector2 impulse)
    {
        if (!PhysicsMotion2D.IsFinite(impulse) || !PhysicsMotion2D.IsFinite(Velocity + impulse))
            throw new ArgumentOutOfRangeException(nameof(impulse));
        Velocity += impulse;
    }

    public Vector2 Update(Vector2 target, Vector2 targetVelocity, float deltaTime)
    {
        if (!PhysicsMotion2D.IsFinite(target)
            || !PhysicsMotion2D.IsFinite(targetVelocity)
            || !float.IsFinite(deltaTime)
            || deltaTime <= 0f)
            return Position;

        Vector2 relativePosition = Position - target;
        Vector2 relativeVelocity = Velocity - targetVelocity;
        Integrate(ref relativePosition.X, ref relativeVelocity.X, deltaTime);
        Integrate(ref relativePosition.Y, ref relativeVelocity.Y, deltaTime);

        Vector2 nextPosition = new(
            (float)((double)target.X + (double)targetVelocity.X * deltaTime + relativePosition.X),
            (float)((double)target.Y + (double)targetVelocity.Y * deltaTime + relativePosition.Y));
        Vector2 nextVelocity = targetVelocity + relativeVelocity;
        if (!PhysicsMotion2D.IsFinite(nextPosition) || !PhysicsMotion2D.IsFinite(nextVelocity))
        {
            Position = target;
            Velocity = targetVelocity;
            return Position;
        }

        Position = nextPosition;
        Velocity = nextVelocity;
        return Position;
    }

    private void Integrate(ref float position, ref float velocity, float deltaTime)
    {
        double omega = Math.Tau * Frequency;
        double damping = DampingRatio;
        double time = deltaTime;
        double x = position;
        double v = velocity;
        double newPosition;
        double newVelocity;

        if (Math.Abs(damping - 1d) <= 1e-5d)
        {
            double exponential = Math.Exp(-omega * time);
            double coefficient = v + omega * x;
            newPosition = exponential * (x + coefficient * time);
            newVelocity = exponential * (coefficient - omega * (x + coefficient * time));
        }
        else if (damping < 1d)
        {
            double dampedFrequency = omega * Math.Sqrt(1d - damping * damping);
            double coefficient = (v + damping * omega * x) / dampedFrequency;
            double cosine = Math.Cos(dampedFrequency * time);
            double sine = Math.Sin(dampedFrequency * time);
            double exponential = Math.Exp(-damping * omega * time);
            double wave = x * cosine + coefficient * sine;
            newPosition = exponential * wave;
            newVelocity = exponential * (
                -damping * omega * wave
                - x * dampedFrequency * sine
                + coefficient * dampedFrequency * cosine);
        }
        else
        {
            double root = Math.Sqrt(damping * damping - 1d);
            double firstRate = -omega * (damping - root);
            double secondRate = -omega * (damping + root);
            double firstCoefficient = (v - secondRate * x) / (firstRate - secondRate);
            double secondCoefficient = x - firstCoefficient;
            double firstExponential = Math.Exp(firstRate * time);
            double secondExponential = Math.Exp(secondRate * time);
            newPosition = firstCoefficient * firstExponential + secondCoefficient * secondExponential;
            newVelocity = firstCoefficient * firstRate * firstExponential
                + secondCoefficient * secondRate * secondExponential;
        }

        position = (float)newPosition;
        velocity = (float)newVelocity;
    }
}
