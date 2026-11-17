using Luxcinder.Content.NPCs.TownNPCs.Rania;
using Xunit;

namespace Luxcinder.FlowTests;

public sealed class RaniaArrivalTimelineTests
{
    [Fact]
    public void FlightContainsSeveralContinuousTurns()
    {
        float previous = RaniaArrivalTimeline.AirborneRotation(0);
        for (int tick = 1; tick <= 90; tick++)
        {
            float current = RaniaArrivalTimeline.AirborneRotation(tick);
            Assert.InRange(previous - current, 0.19f, 0.51f);
            previous = current;
        }
        float turns = MathF.Abs(previous - RaniaArrivalTimeline.AirborneRotation(0)) / MathF.Tau;
        Assert.InRange(turns, 3f, 5f);
    }

    [Fact]
    public void RecoveryStartsLyingAndEndsUprightWithoutOvershoot()
    {
        Assert.Equal(-MathF.PI / 2f, RaniaArrivalTimeline.GroundRotation(RaniaArrivalPhase.Impact, 0));
        float previous = RaniaArrivalTimeline.LyingRotation;
        for (int tick = 0; tick <= RaniaArrivalTimeline.RisingTicks + 30; tick++)
        {
            float rotation = RaniaArrivalTimeline.GroundRotation(RaniaArrivalPhase.Rising, tick);
            Assert.InRange(rotation, previous, 0f);
            previous = rotation;
        }
        Assert.Equal(0f, previous);
    }

    [Fact]
    public void AllEightOptionalPoseSlotsAreReachable()
    {
        var slots = new HashSet<int>();
        for (int tick = 0; tick <= RaniaArrivalTimeline.RisingTicks; tick++)
            slots.Add(RaniaArrivalTimeline.PoseSlot(RaniaArrivalPhase.Rising, tick));
        slots.Add(RaniaArrivalTimeline.PoseSlot(RaniaArrivalPhase.Settling, 0));
        Assert.Equal(Enumerable.Range(0, 8), slots.Order());
        Assert.Equal(-1, RaniaArrivalTimeline.PoseSlot(RaniaArrivalPhase.Airborne, 0));
    }

    [Fact]
    public void RecoveryStaysActiveUntilStandingHoldEnds()
    {
        var phase = RaniaArrivalPhase.Impact;
        int duration = 0;
        while (phase != RaniaArrivalPhase.Finished)
        {
            Assert.True(RaniaArrivalTimeline.IsActive(phase));
            duration += RaniaArrivalTimeline.Duration(phase);
            phase = RaniaArrivalTimeline.Next(phase);
        }
        Assert.Equal(RaniaArrivalTimeline.RecoveryTicks, duration);
        Assert.False(RaniaArrivalTimeline.IsActive(phase));
    }

    [Theory]
    [InlineData(0f, 30f)]
    [InlineData(-1.57079632679f, 16f)]
    public void GroundAlignmentUsesRotatedVisibleBounds(float rotation, float expectedHalfHeight)
        => Assert.InRange(RaniaArrivalTimeline.RotatedHalfHeight(32f, 60f, rotation), expectedHalfHeight - 0.001f, expectedHalfHeight + 0.001f);
}
