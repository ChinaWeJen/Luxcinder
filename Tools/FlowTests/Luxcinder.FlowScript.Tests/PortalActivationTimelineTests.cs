using Luxcinder.Content.Tiles.Building.AncientDeepLightPortal;
using Xunit;

namespace Luxcinder.FlowTests;

public sealed class PortalActivationTimelineTests
{
    [Fact]
    public void ShellLayersOpenWhileDischargeStartsArchitecture()
    {
        Assert.Equal(0f,PortalActivationTimeline.ShellRelease(PortalActivationTimeline.ShellStart,0));
        Assert.True(PortalActivationTimeline.ShellRelease(135,0)>PortalActivationTimeline.ShellRelease(135,1));
        Assert.Equal(0f,PortalActivationTimeline.ShellRelease(135,2));
        for(int layer=0;layer<3;layer++)Assert.Equal(1f,PortalActivationTimeline.ShellRelease(PortalActivationTimeline.ShellEnd,layer));
        Assert.True(PortalActivationTimeline.ShellEnd<PortalActivationTimeline.Emergence);
        Assert.Equal(PortalActivationTimeline.DischargeStart,PortalActivationTimeline.ConductionStart);
        Assert.InRange(PortalActivationTimeline.ConductionStart,PortalActivationTimeline.ShellStart,PortalActivationTimeline.ShellEnd);
        Assert.True(PortalActivationTimeline.Conduction(PortalActivationTimeline.Emergence)>0f);
    }
    [Fact]
    public void ActorAndArchitectureShareOneHandoff()
    {
        Assert.Equal(324,PortalActivationTimeline.Duration);
        Assert.Equal(PortalActivationTimeline.Duration,PortalActivationTimeline.ConductionStart+PortalActivationTimeline.ArchitectureTicks);
        var start=PortalActivationTimeline.Position(0,-80,200);
        Assert.Equal((-80f,200f),start);
        var end=PortalActivationTimeline.Position(PortalActivationTimeline.Duration,-80,200);
        Assert.Equal((PortalActivationTimeline.HoverX,PortalActivationTimeline.HoverY),end);
        int previous=0;
        for(int tick=0;tick<=PortalActivationTimeline.ArchitectureTicks;tick++)
        {
            int frame=PortalActivationTimeline.Frame(tick);
            Assert.InRange(frame,previous,25);previous=frame;
        }
        Assert.Equal(25,previous);
    }
    [Fact]
    public void CrossWaitsOneSecondAfterArchitectureAndStartsAtItsFirstFrame()
    {
        Assert.Equal(60,PortalActivationTimeline.CrossDelayTicks);
        Assert.Equal(PortalActivationTimeline.Duration+60,PortalActivationTimeline.CrossTriggerTick);
        Assert.Equal(0,PortalActivationTimeline.InitialArrivalTick);
        Assert.Equal(0f,PortalActivationTimeline.ArrivalTick(PortalActivationTimeline.CrossTriggerTick));
    }
    [Fact]
    public void OverlapUsesOneContinuousActivationClock()
    {
        for(int tick=PortalActivationTimeline.CrossTriggerTick;tick<1000;tick++)
            Assert.Equal((float)tick,PortalActivationTimeline.ActivationTickFromArrival(PortalActivationTimeline.ArrivalTick(tick)));
        Assert.Equal(-1f,PortalActivationTimeline.ActivationTickFromArrival(-1f));
    }
    [Fact]
    public void DelayedArrivalClockIncludesTheEntirePause()
    {
        int trigger=PortalActivationTimeline.CrossTriggerTick;
        Assert.Equal(PortalActivationTimeline.InitialArrivalTick,PortalActivationTimeline.ArrivalTick(trigger));
        for(int tick=trigger;tick<1000;tick++)
            Assert.Equal((float)(tick-trigger),PortalActivationTimeline.ArrivalTick(tick));
        Assert.Equal(trigger+PortalTearTimeline.PunctureStart,PortalActivationTimeline.ActivationTickFromArrival(PortalTearTimeline.PunctureStart));
    }
    [Fact]
    public void CrossGathersAtAPointThenGrowsFullyBeforeSpaceReveal()
    {
        Assert.Equal(0f,PortalActivationTimeline.CrossJoinProgress(0));
        Assert.Equal(0f,PortalActivationTimeline.CrossGrowthProgress(PortalActivationTimeline.PointHoldTicks));
        Assert.Equal(1f,PortalActivationTimeline.CrossGrowthProgress(PortalActivationTimeline.CrossFullTick));
        Assert.True(PortalActivationTimeline.CrossFullTick<PortalActivationTimeline.CrossIntroEndTick);
        Assert.True(PortalActivationTimeline.CrossIntroEndTick<PortalTearTimeline.PunctureStart);
        float previous=0f;
        for(int tick=0;tick<=PortalActivationTimeline.CrossFullTick;tick++)
        {
            float blend=PortalActivationTimeline.CrossJoinProgress(tick);
            Assert.InRange(blend,previous,1f);previous=blend;
        }
    }
    [Fact]
    public void GemStaysAboveAltarAndDoesNotTransferIntoOpening()
    {
        Assert.Equal(PortalActivationTimeline.AltarX,PortalActivationTimeline.HoverX);
        Assert.InRange(PortalActivationTimeline.AltarY-PortalActivationTimeline.HoverY,30f,36f);
        for(int tick=PortalActivationTimeline.LiftEnd;tick<1200;tick++)
            Assert.Equal((PortalActivationTimeline.HoverX,PortalActivationTimeline.HoverY),
                PortalActivationTimeline.Position(tick,-80,200));
    }
    [Fact]
    public void ChargeFieldBridgesHandoffAndSettlesToPersistentIdle()
    {
        Assert.Equal(0f,PortalActivationTimeline.ElectricalEnvelope(PortalActivationTimeline.DischargeStart));
        Assert.Equal(0f,PortalActivationTimeline.FieldEnvelope(PortalActivationTimeline.ConductionStart));
        Assert.Equal(1f,PortalActivationTimeline.FieldEnvelope(PortalActivationTimeline.Duration));
        Assert.Equal(1f,PortalActivationTimeline.FieldEnvelope(PortalActivationTimeline.Duration+20));
        Assert.Equal(0f,PortalActivationTimeline.FieldEnvelope(PortalActivationTimeline.Duration+144));
        Assert.Equal(PortalActivationTimeline.ElectricalEnvelope(-1),
            PortalActivationTimeline.ElectricalEnvelope(PortalActivationTimeline.Duration+180),5);
        for(int tick=0;tick<900;tick++)
        {
            Assert.InRange(PortalActivationTimeline.ElectricalPulse(tick/60f),.09999f,1.00001f);
            Assert.InRange(PortalActivationTimeline.FieldEnvelope(tick),0f,1f);
        }
    }
}
