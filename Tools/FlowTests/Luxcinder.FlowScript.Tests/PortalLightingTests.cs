using Luxcinder.Content.Tiles.Building.AncientDeepLightPortal;
using Xunit;

namespace Luxcinder.FlowTests;

public sealed class PortalLightingTests
{
    [Fact]
    public void SunsetAndSunriseRemainContinuousAcrossClockReset()
    {
        Assert.Equal(PortalTearTimeline.NightFactor(true, 54000), PortalTearTimeline.NightFactor(false, 0));
        Assert.Equal(PortalTearTimeline.NightFactor(false, 32400), PortalTearTimeline.NightFactor(true, 0));
        Assert.InRange(Math.Abs(PortalTearTimeline.NightFactor(true, 53999) - PortalTearTimeline.NightFactor(false, 1)), 0, 0.00001f);
        Assert.InRange(Math.Abs(PortalTearTimeline.NightFactor(false, 32399) - PortalTearTimeline.NightFactor(true, 1)), 0, 0.00001f);
        Assert.Equal(0f, PortalTearTimeline.NightFactor(true, 27000));
        Assert.Equal(1f, PortalTearTimeline.NightFactor(false, 16200));
    }

    [Fact]
    public void DayAndNightFadesAreBoundedAndSmooth()
    {
        foreach (bool day in new[] { true, false })
        {
            int duration = day ? 54000 : 32400;
            float previous = PortalTearTimeline.NightFactor(day, 0);
            for (int time = 1; time <= duration; time++)
            {
                float current = PortalTearTimeline.NightFactor(day, time);
                Assert.InRange(current, 0f, 1f);
                Assert.InRange(Math.Abs(current - previous), 0f, 0.00025f);
                previous = current;
            }
        }
    }

    [Fact]
    public void OpeningBurstsEndAndDoNotReplayInPersistentState()
    {
        Assert.Equal((0f, 0f, 0f, 0f), PortalTearTimeline.LightBeats(-1f));
        Assert.Equal((0f, 0f, 0f, 0f), PortalTearTimeline.LightBeats(1200f));
        Assert.Equal(0f, PortalTearTimeline.LightBeats(PortalTearTimeline.SpreadStart - 1).Fusion);
        Assert.InRange(PortalTearTimeline.LightBeats(PortalTearTimeline.SpreadStart + 14).Fusion, 0.95f, 1f);
        Assert.Equal(0f, PortalTearTimeline.LightBeats(PortalTearTimeline.FillEnd - 1).Opened);
        Assert.InRange(PortalTearTimeline.LightBeats(PortalTearTimeline.FillEnd + 18).Opened, 0.95f, 1f);
        Assert.Equal(1f, PortalTearTimeline.LightBeats(PortalTearTimeline.Ejection).Ejection);
    }
}
