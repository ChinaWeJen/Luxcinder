using Luxcinder.Core.Physics;
using Microsoft.Xna.Framework;
using Xunit;

namespace Luxcinder.Physics.Tests;

public sealed class PhysicsMotion2DTests
{
    [Fact]
    public void AccelerationAndSpeedLimitsAreAppliedInWorldUnits()
    {
        Vector2 velocity = PhysicsMotion2D.ApproachVelocity(Vector2.Zero, new Vector2(100f, 0f), 12f, 0.5f);
        Assert.Equal(new Vector2(6f, 0f), velocity);

        velocity = PhysicsMotion2D.IntegrateVelocity(velocity, new Vector2(100f, 0f), 0f, 1f, 10f);
        Assert.InRange(velocity.Length(), 9.999f, 10.001f);
    }

    [Fact]
    public void IntegrationClampsLargeFiniteVectorsWithoutOverflowingLengthSquared()
    {
        Vector2 velocity = PhysicsMotion2D.IntegrateVelocity(
            new Vector2(1e20f, 0f),
            Vector2.Zero,
            dragRate: 0f,
            deltaTime: 1f,
            maximumSpeed: 5f);

        Assert.Equal(new Vector2(5f, 0f), velocity);
    }

    [Fact]
    public void ExponentialDragIsIndependentOfStepPartition()
    {
        Vector2 oneStep = PhysicsMotion2D.ApplyExponentialDrag(new Vector2(18f, -7f), 0.8f, 1f);
        Vector2 manySteps = new(18f, -7f);
        for (int i = 0; i < 10; i++)
            manySteps = PhysicsMotion2D.ApplyExponentialDrag(manySteps, 0.8f, 0.1f);

        Assert.True(Vector2.Distance(oneStep, manySteps) < 0.0001f);
    }

    [Fact]
    public void BounceOnlyChangesIncomingNormalMotionAndAppliesSurfaceFriction()
    {
        Vector2 reflected = PhysicsMotion2D.Reflect(new Vector2(8f, 6f), -Vector2.UnitY, 0.5f, 0.25f);
        Assert.Equal(new Vector2(6f, -3f), reflected);
        Assert.Equal(new Vector2(8f, -6f), PhysicsMotion2D.Reflect(new Vector2(8f, -6f), -Vector2.UnitY, 0.5f));
    }

    [Fact]
    public void AxisCollisionBouncesBothAxesAtCorners()
    {
        Vector2 velocity = new(12f, 9f);
        bool hit = PhysicsMotion2D.ResolveAxisAlignedCollision(
            ref velocity,
            Vector2.Zero,
            new Vector2(12f, 9f),
            restitution: 0.5f,
            friction: 0.2f);

        Assert.True(hit);
        Assert.Equal(new Vector2(-6f, -4.5f), velocity);
    }

    [Fact]
    public void InterceptSolverFindsAValidPositiveRoot()
    {
        Vector2 origin = Vector2.Zero;
        Vector2 target = new(100f, 0f);
        Vector2 targetVelocity = new(0f, 10f);
        Assert.True(PhysicsTrajectory2D.TryGetInterceptTime(origin, target, targetVelocity, 20f, out float time));

        Vector2 intercept = target + targetVelocity * time;
        Assert.InRange(MathF.Abs(intercept.Length() - 20f * time), 0f, 0.001f);
        Assert.False(PhysicsTrajectory2D.TryGetInterceptTime(origin, target, targetVelocity, 5f, out _));

        Vector2 fallbackLead = PhysicsTrajectory2D.GetInterceptDirection(
            origin, target, new Vector2(0f, 30f), 10f, 4f, Vector2.UnitX);
        Assert.True(fallbackLead.Y > 0.5f);
    }

    [Fact]
    public void BallisticVelocityReachesTargetAtRequestedTime()
    {
        Vector2 origin = new(5f, -20f);
        Vector2 target = new(105f, 30f);
        Vector2 gravity = new(0f, 10f);
        const float time = 5f;

        Assert.True(PhysicsTrajectory2D.TryGetBallisticVelocity(origin, target, gravity, time, out Vector2 initial));
        Vector2 final = origin + initial * time + gravity * (0.5f * time * time);
        Assert.True(Vector2.Distance(final, target) < 0.001f);
    }

    [Theory]
    [InlineData(0.25f)]
    [InlineData(1f)]
    [InlineData(2.5f)]
    public void SpringRemainsStableAcrossDampingRegimes(float damping)
    {
        var spring = new DampedSpring2D(1f, damping, new Vector2(100f, -30f));
        for (int i = 0; i < 600; i++)
        {
            spring.Update(Vector2.Zero, 1f / 60f);
            Assert.True(PhysicsMotion2D.IsFinite(spring.Position));
            Assert.True(PhysicsMotion2D.IsFinite(spring.Velocity));
        }

        Assert.True(spring.Position.Length() < 0.02f);
        Assert.True(spring.Velocity.Length() < 0.02f);
    }

    [Fact]
    public void CriticalSpringDoesNotOvershoot()
    {
        var spring = new DampedSpring2D(1f, 1f, Vector2.Zero);
        float previous = 0f;
        for (int i = 0; i < 100; i++)
        {
            float current = spring.Update(Vector2.UnitX, 0.05f).X;
            Assert.InRange(current, previous, 1f);
            previous = current;
        }
        Assert.Equal(1f, previous, 4);
    }

    [Fact]
    public void AnalyticSpringMatchesAcrossDifferentStepPartitions()
    {
        var oneStep = new DampedSpring2D(1.4f, 0.65f, new Vector2(100f, -30f), new Vector2(5f, 2f));
        var manySteps = new DampedSpring2D(1.4f, 0.65f, new Vector2(100f, -30f), new Vector2(5f, 2f));
        oneStep.Update(new Vector2(20f, 10f), 0.8f);
        for (int i = 0; i < 8; i++)
            manySteps.Update(new Vector2(20f, 10f), 0.1f);

        Assert.True(Vector2.Distance(oneStep.Position, manySteps.Position) < 0.001f);
        Assert.True(Vector2.Distance(oneStep.Velocity, manySteps.Velocity) < 0.001f);
    }

    [Fact]
    public void MovingTargetCarriesItsVelocityIntoSpringState()
    {
        var spring = new DampedSpring2D(4f, 1f, Vector2.Zero);
        Vector2 targetVelocity = new(3f, -2f);
        for (int i = 0; i < 120; i++)
        {
            Vector2 target = targetVelocity * (i / 60f);
            spring.Update(target, targetVelocity, 1f / 60f);
        }

        Assert.True(Vector2.Distance(spring.Velocity, targetVelocity) < 0.01f);
    }

    [Fact]
    public void InvalidTimeStepDoesNotCorruptSpringState()
    {
        var spring = new DampedSpring2D(2f, 1f, new Vector2(3f, 4f), new Vector2(5f, 6f));
        Vector2 position = spring.Update(Vector2.Zero, float.NaN);

        Assert.Equal(new Vector2(3f, 4f), position);
        Assert.Equal(new Vector2(5f, 6f), spring.Velocity);
    }

    [Fact]
    public void SpringOverflowRecoversToFiniteTargetState()
    {
        var spring = new DampedSpring2D(1f, 1f, Vector2.Zero);
        Vector2 targetVelocity = new(float.MaxValue, 0f);

        Vector2 position = spring.Update(Vector2.Zero, targetVelocity, float.MaxValue);

        Assert.Equal(Vector2.Zero, position);
        Assert.Equal(targetVelocity, spring.Velocity);
        Assert.True(PhysicsMotion2D.IsFinite(spring.Position));
        Assert.True(PhysicsMotion2D.IsFinite(spring.Velocity));
    }

    [Fact]
    public void BallisticOverflowLeavesOutputAtZero()
    {
        bool succeeded = PhysicsTrajectory2D.TryGetBallisticVelocity(
            new Vector2(float.MaxValue, 0f),
            new Vector2(-float.MaxValue, 0f),
            Vector2.Zero,
            float.Epsilon,
            out Vector2 velocity);

        Assert.False(succeeded);
        Assert.Equal(Vector2.Zero, velocity);
    }
}
