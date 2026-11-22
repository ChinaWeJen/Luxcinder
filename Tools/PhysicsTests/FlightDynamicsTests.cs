using Luxcinder.Core.Physics;
using Microsoft.Xna.Framework;
using Xunit;

namespace Luxcinder.Physics.Tests;

public sealed class FlightDynamicsTests
{
    [Fact]
    public void ReversingTargetsPreservesBoundedAccelerationAndJerk()
    {
        var flight = new PhysicsSteering2D();
        Vector2 velocity = Vector2.Zero;
        for (int tick = 0; tick < 300; tick++)
        {
            Vector2 previousAcceleration = flight.Acceleration;
            Vector2 desired = tick < 100 ? new Vector2(12f, 3f) : new Vector2(-12f, -3f);
            Vector2 next = flight.UpdateVelocity(velocity, desired, 0.1f, 1.8f, 0.14f);
            Assert.True(flight.Acceleration.Length() <= 1.80001f);
            Assert.True(Vector2.Distance(previousAcceleration, flight.Acceleration) <= 0.14001f);
            Assert.True(Vector2.Distance(next - velocity, flight.Acceleration) < 0.00001f);
            velocity = next;
        }
        Assert.True(Vector2.Distance(velocity, new Vector2(-12f, -3f)) < 0.001f);
    }

    [Fact]
    public void RestoredAccelerationReplaysTheSameFlightAfterANetworkSnapshot()
    {
        var server = new PhysicsSteering2D();
        Vector2 velocity = Vector2.Zero;
        Vector2 desired = new(11f, -4f);
        for (int i = 0; i < 7; i++)
            velocity = server.UpdateVelocity(velocity, desired, 0.08f, 1.6f, 0.14f);

        var client = new PhysicsSteering2D();
        client.Reset(server.Acceleration);
        Vector2 clientVelocity = velocity;
        for (int i = 0; i < 50; i++)
        {
            velocity = server.UpdateVelocity(velocity, desired, 0.08f, 1.6f, 0.14f);
            clientVelocity = client.UpdateVelocity(clientVelocity, desired, 0.08f, 1.6f, 0.14f);
            Assert.Equal(velocity, clientVelocity);
            Assert.Equal(server.Acceleration, client.Acceleration);
        }
    }

    [Fact]
    public void SteeringInvalidDeltaDoesNotConsumeAccelerationState()
    {
        var flight = new PhysicsSteering2D();
        flight.Reset(new Vector2(0.3f, 0.2f));
        Vector2 velocity = flight.UpdateVelocity(Vector2.One, -Vector2.One, 0.1f, 1f, 0.1f, float.NaN);
        Assert.Equal(Vector2.One, velocity);
        Assert.Equal(new Vector2(0.3f, 0.2f), flight.Acceleration);
    }

    [Theory]
    [InlineData(23f)]
    [InlineData(45f)]
    public void DashPathPreservesWindupVelocityAndStopsAtTheDestination(float duration)
    {
        Vector2 start = new(150f, -200f);
        Vector2 end = new(-420f, 80f);
        Vector2 entryVelocity = new(0.4f, -0.2f);
        var path = new PhysicsPath2D(start, end, entryVelocity, Vector2.Zero, duration);
        Assert.Equal(start, path.GetPosition(0f));
        Assert.Equal(end, path.GetPosition(duration));
        Assert.Equal(entryVelocity, path.GetVelocity(0f));
        Assert.Equal(Vector2.Zero, path.GetVelocity(duration));

        Vector2 position = start;
        for (int tick = 0; tick < (int)duration; tick++)
        {
            Vector2 expected = path.GetPosition(tick);
            Vector2 next = path.GetPosition(tick + 1f);
            position += next - expected;
        }
        Assert.True(Vector2.Distance(position, end) < 0.001f);
    }

    [Fact]
    public void PathDerivativeMatchesAContinuousFiniteDifference()
    {
        var path = new PhysicsPath2D(Vector2.Zero, new Vector2(700f, -200f), new Vector2(2f, 1f), Vector2.Zero, 45f);
        const float time = 19f;
        const float halfStep = 0.01f;
        Vector2 measured = (path.GetPosition(time + halfStep) - path.GetPosition(time - halfStep)) / (2f * halfStep);
        Assert.True(Vector2.Distance(measured, path.GetVelocity(time)) < 0.01f);
    }

    [Fact]
    public void PoseCrossesAngleBoundaryUsingTheShortTurn()
    {
        var pose = new PhysicsPose2D();
        float initial = MathF.PI - 0.03f;
        float target = -MathF.PI + 0.03f;
        pose.Reset(initial, Vector2.Zero);
        pose.Update(target, Vector2.Zero);
        Assert.True(MathF.Abs(PhysicsMotion2D.WrapAngle(pose.Rotation - initial)) < 0.03f);
        for (int i = 0; i < 100; i++)
            pose.Update(target, Vector2.Zero);
        Assert.True(MathF.Abs(PhysicsMotion2D.WrapAngle(pose.Rotation - target)) < 0.0001f);
    }

    [Fact]
    public void LaserLockRemainsExactDespiteRecoilAndAcceleration()
    {
        var pose = new PhysicsPose2D();
        pose.Reset(-1f, Vector2.Zero);
        pose.AddImpulse(new Vector2(-1f, 0f), 0.04f, -0.03f);
        for (int i = 0; i < 120; i++)
        {
            float beamAngle = 0.5f + i * 0.01f;
            pose.Update(beamAngle, new Vector2(i % 2 == 0 ? 10f : -10f, 0f), lockRotation: true);
            Assert.Equal(beamAngle, pose.Rotation, 5);
        }
    }

    [Fact]
    public void RecoilIsImmediateInVelocityAndDecaysBackToTheRestPose()
    {
        var spring = new DampedSpring2D(0.045f, 0.8f, Vector2.Zero);
        spring.AddVelocityImpulse(new Vector2(1f, -0.02f));
        Assert.Equal(Vector2.Zero, spring.Position);
        Assert.Equal(new Vector2(1f, -0.02f), spring.Velocity);

        var pose = new PhysicsPose2D();
        pose.Reset(0f, Vector2.Zero);
        pose.AddImpulse(new Vector2(-1f, 0f), 0.025f, -0.02f);
        pose.Update(0f, Vector2.Zero);
        Assert.True(pose.Offset.X < 0f);
        Assert.True(pose.Rotation > 0f);
        Assert.True(pose.Scale.X < 1f);
        for (int i = 0; i < 180; i++)
            pose.Update(0f, Vector2.Zero);
        Assert.True(pose.Offset.Length() < 0.0001f);
        Assert.True(MathF.Abs(pose.Rotation) < 0.0001f);
        Assert.True(Vector2.Distance(pose.Scale, Vector2.One) < 0.0001f);
    }

    [Fact]
    public void RepeatedImpulsesKeepPoseBoundedAndPreserveSpriteArea()
    {
        var pose = new PhysicsPose2D(maximumOffset: 5f, maximumStretch: 0.10f);
        pose.Reset(0f, Vector2.Zero);
        for (int i = 0; i < 600; i++)
        {
            pose.AddImpulse(new Vector2(10f, -20f), 2f, -1f);
            pose.Update(i * 0.03f, new Vector2(MathF.Sin(i) * 20f, MathF.Cos(i) * 20f), targetStretch: 0.5f);
            Assert.True(pose.Offset.Length() <= 5.00001f);
            Assert.InRange(pose.Scale.X, 0.9f, 1.1f);
            Assert.InRange(pose.Scale.Y, 1f / 1.1f, 1f / 0.9f);
            Assert.InRange(MathF.Abs(pose.Scale.X * pose.Scale.Y - 1f), 0f, 0.00001f);
            Assert.True(float.IsFinite(pose.Rotation));
        }
    }

    [Fact]
    public void SeparateBodiesDoNotShareSpringOrFlightState()
    {
        var first = new PhysicsPose2D();
        var second = new PhysicsPose2D();
        first.Reset(0f, Vector2.Zero);
        second.Reset(0f, Vector2.Zero);
        first.AddImpulse(new Vector2(-1f, 0f), 0.03f);
        first.Update(1f, Vector2.One);
        second.Update(0f, Vector2.Zero);
        Assert.Equal(Vector2.Zero, second.Offset);
        Assert.Equal(0f, second.Rotation);
        Assert.Equal(Vector2.One, second.Scale);
    }
}
