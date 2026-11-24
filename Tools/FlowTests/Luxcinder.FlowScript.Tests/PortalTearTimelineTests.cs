using System.Linq;
using Luxcinder.Content.Tiles.Building.AncientDeepLightPortal;
using Xunit;

namespace Luxcinder.FlowTests;

public sealed class PortalTearTimelineTests
{
    [Fact]
    public void PermanentPortalRemainsFormedAfterArrivalAndAfterReload()
    {
        Assert.Equal(0f, PortalTearTimeline.Formation(PortalTearTimeline.PunctureStart));
        Assert.Equal(0f, PortalTearTimeline.SteadyStrength(PortalTearTimeline.FillEnd));
        float previous = 0f;
        for (int tick = PortalTearTimeline.FillEnd; tick <= 1800; tick++)
        {
            float steady = PortalTearTimeline.SteadyStrength(tick);
            Assert.InRange(steady, previous, 1f);
            Assert.Equal(1f, PortalTearTimeline.Formation(tick));
            previous = steady;
        }
        Assert.Equal(1f, previous);
        Assert.Equal(1f, PortalTearTimeline.Formation(-1f));
        Assert.Equal(1f, PortalTearTimeline.SteadyStrength(-1f));
    }

    [Fact]
    public void CrossDisappearsIntoDiffuseBanksBeforeMaskFinishesOpening()
    {
        Assert.Equal(0f, PortalTearTimeline.EdgeSoftness(PortalTearTimeline.TearBurst));
        Assert.Equal(1f, PortalTearTimeline.AxisStrength(PortalTearTimeline.TearBurst));
        float previous = 0f;
        for (int tick = PortalTearTimeline.TearBurst; tick <= PortalTearTimeline.FillEnd; tick++)
        {
            float softness = PortalTearTimeline.EdgeSoftness(tick);
            Assert.InRange(softness, previous, 1f);
            if (PortalTearTimeline.AxisStrength(tick) <= 0f) Assert.Equal(1f, softness);
            previous = softness;
        }
        Assert.Equal(0f, PortalTearTimeline.AxisStrength(PortalTearTimeline.CrossFadeEnd));
        Assert.True(PortalTearTimeline.Reveal(PortalTearTimeline.CrossFadeEnd) < 0.75f);
    }

    [Fact]
    public void LiquidSeedsGrowWithoutRetractingExposedRegions()
    {
        Assert.Equal(PortalLiquidAperture.LobeCount, PortalLiquidAperture.Lobes.Length);
        foreach (var lobe in PortalLiquidAperture.Lobes)
        {
            float previous = lobe.Radius(0, 224f);
            Assert.True(previous < -5f);
            for (int tick = 1; tick <= PortalTearTimeline.FillEnd; tick++)
            {
                float radius = lobe.Radius(tick, 224f);
                Assert.True(radius >= previous);
                previous = radius;
            }
        }
    }

    [Fact]
    public void LiquidBurstsAreStaggeredAndOccupyAllFourQuadrants()
    {
        var lobes = PortalLiquidAperture.Lobes.ToArray();
        Assert.True(lobes.Min(x => x.Start) < PortalTearTimeline.TearBurst);
        Assert.True(lobes.Max(x => x.Start) - lobes.Min(x => x.Start) > 240);
        Assert.Equal(lobes.Length, lobes.Select(x => x.Start).Distinct().Count());
        Assert.True(lobes.Max(x => x.Size) / lobes.Min(x => x.Size) > 1.7f);
        foreach (int x in new[] { -1, 1 }) foreach (int y in new[] { -1, 1 })
            Assert.Contains(lobes, lobe => lobe.X * x > 0.1f && lobe.Y * y > 0.1f);
        Assert.True(PortalTearTimeline.CrossFadeEnd - PortalTearTimeline.TearBurst <= 60);
    }

    [Theory]
    [InlineData(198, 282)]
    [InlineData(199, 283)]
    [InlineData(99, 141)]
    public void LiquidAlreadyCoversEntireApertureBeforeClipIsRemoved(int width, int height)
    {
        float planeWidth = width / 0.88294759f;
        // A conservative check: the smooth union only adds coverage; allow
        // another six pixels for the shader's stationary domain distortion.
        for (int y = 0; y <= height; y += 2) for (int x = 0; x <= width; x += 2)
        {
            float qx = (x - width * 0.5f) / 0.88294759f, qy = y - height * 0.5f;
            float distance = float.MaxValue;
            foreach (var lobe in PortalLiquidAperture.Lobes)
            {
                float dx = qx - lobe.X * planeWidth, dy = qy - lobe.Y * height;
                distance = System.Math.Min(distance, System.MathF.Sqrt(dx * dx + dy * dy)
                    - lobe.Radius(PortalTearTimeline.FillEnd - 1, planeWidth));
            }
            Assert.True(distance < -7.5f, $"Unfilled point ({x},{y}): {distance}");
        }
    }

    [Fact]
    public void RevealNeverRecedesAndFinishesBeforeEjection()
    {
        float previous = 0f;
        for (int tick = -1; tick <= PortalTearTimeline.Ejection; tick++)
        {
            float reveal = PortalTearTimeline.Reveal(tick);
            Assert.InRange(reveal, previous, 1f);
            previous = reveal;
        }
        Assert.Equal(0f, PortalTearTimeline.Reveal(PortalTearTimeline.PunctureStart));
        Assert.Equal(1f, PortalTearTimeline.Reveal(PortalTearTimeline.FillEnd));
        Assert.True(PortalTearTimeline.FillEnd < PortalTearTimeline.Ejection);
    }

    [Fact]
    public void CharacterAppearsAfterTheTearFlashWhileTheApertureIsStillExpanding()
    {
        Assert.True(PortalTearTimeline.CharacterPreview > PortalTearTimeline.CrossFadeEnd);
        Assert.True(PortalTearTimeline.CharacterVisible > PortalTearTimeline.CharacterPreview);
        Assert.True(PortalTearTimeline.CharacterVisible < PortalTearTimeline.FillEnd);
        Assert.Equal(0f, PortalTearTimeline.Shake(PortalTearTimeline.CharacterPreview));
    }

    [Fact]
    public void CameraImpulsesAreBoundedAndSettleBetweenMajorBeats()
    {
        Assert.Equal(0f, PortalTearTimeline.Shake(PortalTearTimeline.PunctureStart - 1));
        Assert.Equal(3f, PortalTearTimeline.Shake(PortalTearTimeline.PunctureStart));
        Assert.Equal(9f, PortalTearTimeline.Shake(PortalTearTimeline.TearBurst));
        Assert.Equal(0f, PortalTearTimeline.Shake(PortalTearTimeline.SpreadStart));
        Assert.Equal(15f, PortalTearTimeline.Shake(PortalTearTimeline.Ejection));
        Assert.Equal(0f, PortalTearTimeline.Shake(PortalTearTimeline.Ejection + 60));
    }
}
