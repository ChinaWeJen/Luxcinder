using Luxcinder.Core.BehaviorTree;
using Microsoft.Xna.Framework;
using Xunit;

namespace Luxcinder.Physics.Tests;

public sealed class SecondOrderDynamicsTests
{
    [Fact]
    public void FirstValidUpdateInitializesWithoutAJump()
    {
        var dynamics = new SecondOrderDynamics(2f, 0.7f, 1f);
        Vector2 target = new(120f, -40f);

        Assert.Equal(Vector2.Zero, dynamics.Update(0f, target));
        Assert.Equal(target, dynamics.Update(1f / 60f, target));
        Assert.Equal(target, dynamics.Update(1f / 60f, target));
    }

    [Fact]
    public void InvalidTimeAndTargetsDoNotCorruptState()
    {
        var dynamics = new SecondOrderDynamics(2f, 0.7f, 1f);
        dynamics.Init(new Vector2(20f, 30f));
        Vector2 initial = dynamics.Update(0f, new Vector2(100f, 100f));

        Assert.Equal(new Vector2(20f, 30f), initial);
        Assert.Equal(initial, dynamics.Update(1f / 60f, new Vector2(float.NaN, 0f)));
    }

    [Fact]
    public void InvalidParametersAreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new SecondOrderDynamics(0f, 1f, 1f));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SecondOrderDynamics(1f, -1f, 1f));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SecondOrderDynamics(1f, 1f, float.NaN));
    }

    [Fact]
    public void RejectedRetuneLeavesPreviousParametersUsable()
    {
        var dynamics = new SecondOrderDynamics(1f, 0.7f, 1f);
        Assert.Throws<ArgumentOutOfRangeException>(() => dynamics.SetConstants(1e-30f, 0.7f, 1f));

        Vector2 position = dynamics.Update(1f / 60f, new Vector2(10f, 20f));
        Assert.True(float.IsFinite(position.X));
        Assert.True(float.IsFinite(position.Y));
    }

    [Fact]
    public void LongUpdateRemainsFiniteAndBounded()
    {
        var dynamics = new SecondOrderDynamics(2f, 0.7f, 1f);
        dynamics.Init(Vector2.Zero);

        Vector2 position = dynamics.Update(30f, new Vector2(100f, -100f));

        Assert.True(float.IsFinite(position.X));
        Assert.True(float.IsFinite(position.Y));
        Assert.InRange(position.Length(), 0f, 1000f);
    }
}
