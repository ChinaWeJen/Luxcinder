using Luxcinder.Core.Physics;
using Microsoft.Xna.Framework;
using Xunit;

namespace Luxcinder.Physics.Tests;

public sealed class TurningAndChainTests
{
    [Fact]
    public void ReversalBuildsAngularMomentumAndBrakesBeforeSettling()
    {
        var turn = new PhysicsTurn2D();
        turn.Reset(0f);
        float previousHeading = 0f, previousRate = 0f;
        for (int i = 0; i < 180; i++)
        {
            turn.Update(MathF.PI - 0.01f, 0.10f, 0.012f);
            Assert.True(MathF.Abs(PhysicsMotion2D.WrapAngle(turn.Heading - previousHeading)) <= 0.10001f);
            Assert.True(MathF.Abs(turn.AngularVelocity - previousRate) <= 0.01201f);
            previousHeading = turn.Heading;
            previousRate = turn.AngularVelocity;
        }
        Assert.True(MathF.Abs(PhysicsMotion2D.WrapAngle(turn.Heading - (MathF.PI - 0.01f))) < 0.0001f);
        Assert.True(MathF.Abs(turn.AngularVelocity) < 0.0001f);
    }

    [Fact]
    public void AngularBoundaryUsesShortTurnAndInvalidTargetRetainsMomentum()
    {
        var turn = new PhysicsTurn2D();
        turn.Reset(MathF.PI - 0.02f);
        turn.Update(-MathF.PI + 0.02f, 0.1f, 0.01f);
        Assert.True(turn.AngularVelocity > 0f);
        float heading = turn.Heading, velocity = turn.AngularVelocity;
        Assert.Equal(heading, turn.Update(float.NaN, 0.1f, 0.01f));
        Assert.Equal(velocity, turn.AngularVelocity);
    }

    [Fact]
    public void RestoringAngularMomentumReplaysExactly()
    {
        var a = new PhysicsTurn2D();
        a.Reset(0f);
        for (int i = 0; i < 8; i++) a.Update(2f, 0.1f, 0.012f);
        var b = new PhysicsTurn2D();
        b.Reset(a.Heading, a.AngularVelocity);
        for (int i = 0; i < 100; i++)
        {
            Assert.Equal(a.Update(-1f, 0.1f, 0.012f), b.Update(-1f, 0.1f, 0.012f));
            Assert.Equal(a.AngularVelocity, b.AngularVelocity);
        }
    }

    [Fact]
    public void ChainConstraintPreservesLengthAndPreventsFoldingBackThroughParent()
    {
        Vector2 parent = new(100f, 200f);
        Vector2 result = PhysicsChainLink2D.Solve(parent, 0f, new Vector2(200f, 0f), 47f, 0.32f, out float heading);
        Assert.InRange(Vector2.Distance(parent, result), 46.999f, 47.001f);
        Assert.InRange(MathF.Abs(heading), 0f, 0.32001f);
        Assert.True(result.X < parent.X);
    }

    [Fact]
    public void SerpentineCurveHasTwoOpposingBendsAndPreservesEndpointTangents()
    {
        var path = new PhysicsPath2D(Vector2.Zero, new Vector2(1000f, 0f), new Vector2(5f, 0f), new Vector2(8f, 0f), 100f);
        Vector2 wave = new(0f, 100f);
        Vector2 arch = new(0f, -200f);
        Assert.Equal(path.GetPosition(0f), path.GetSerpentinePosition(0f, wave, arch));
        Assert.True(Vector2.Distance(path.GetPosition(100f), path.GetSerpentinePosition(100f, wave, arch)) < 0.0001f);
        Assert.True(path.GetSerpentinePosition(25f, wave, Vector2.Zero).Y > 0f);
        Assert.True(path.GetSerpentinePosition(75f, wave, Vector2.Zero).Y < 0f);
        Assert.Equal(-200f, path.GetSerpentinePosition(50f, wave, arch).Y, 3);
        const float dt = 0.001f;
        Vector2 startVelocity = (path.GetSerpentinePosition(dt, wave, arch) - path.GetSerpentinePosition(0f, wave, arch)) / dt;
        Vector2 endVelocity = (path.GetSerpentinePosition(100f, wave, arch) - path.GetSerpentinePosition(100f - dt, wave, arch)) / dt;
        Assert.True(Vector2.Distance(startVelocity, path.GetVelocity(0f)) < 0.01f);
        Assert.True(Vector2.Distance(endVelocity, path.GetVelocity(100f)) < 0.1f);
    }
}
