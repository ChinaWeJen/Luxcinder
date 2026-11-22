using Luxcinder.Content.MainDialogueSystem.UI;
using Xunit;

namespace Luxcinder.FlowTests;

public sealed class DialogueIdleAnimationTests
{
    [Fact]
    public void IdleStartsAtRestAndStaysWithinAsymmetricAvatarBounds()
    {
        Assert.Equal(default, DialogueIdleAnimation.Sample(0f));
        int minX=0, maxX=0, minY=0, maxY=0;
        var previous = DialogueIdleAnimation.Sample(0f);
        for (int tick=1; tick<14400; tick++)
        {
            var sample = DialogueIdleAnimation.Sample(tick/60f);
            Assert.InRange(sample.Avatar.X, -5, 1);
            Assert.InRange(sample.Avatar.Y, -2, 6);
            Assert.InRange(sample.Panel.X, -4, 3);
            Assert.InRange(sample.Panel.Y, -3, 5);
            Assert.InRange(Math.Abs(sample.Nameplate.X - sample.Panel.X), 0, 1);
            Assert.InRange(Math.Abs(sample.Nameplate.Y - sample.Panel.Y), 0, 1);
            Assert.InRange(MathF.Abs(sample.PanelRotation), 0f, DialogueIdleAnimation.MaximumPanelRotation);
            Assert.InRange(MathF.Abs(sample.NameplateRotation), 0f, DialogueIdleAnimation.MaximumNameplateRotation);
            Assert.InRange(Math.Abs(sample.Avatar.X-previous.Avatar.X),0,1);
            Assert.InRange(Math.Abs(sample.Avatar.Y-previous.Avatar.Y),0,1);
            Assert.InRange(MathF.Abs(sample.PanelRotation - previous.PanelRotation), 0f, 0.015f * MathF.PI / 180f);
            Assert.InRange(MathF.Abs(sample.NameplateRotation - previous.NameplateRotation), 0f, 0.025f * MathF.PI / 180f);
            minX=Math.Min(minX,sample.Avatar.X); maxX=Math.Max(maxX,sample.Avatar.X);
            minY=Math.Min(minY,sample.Avatar.Y); maxY=Math.Max(maxY,sample.Avatar.Y);
            previous=sample;
        }
        Assert.Equal((-5,1,-2,6),(minX,maxX,minY,maxY));
    }

    [Fact]
    public void OptionsFollowTheCommonExitBeforeAddingTheirOwnFloat()
    {
        bool differentPhases=false;
        for (int tick=0;tick<600;tick++)
        {
            float time=tick/60f;
            Assert.Equal(DialogueIdleAnimation.Sample(time).Panel, DialogueIdleAnimation.SampleOption(time,2,0f));
            var first=DialogueIdleAnimation.SampleOption(time,0,time);
            var second=DialogueIdleAnimation.SampleOption(time,1,time);
            differentPhases |= first != second;
            Assert.InRange(first.X,-5,4);
            Assert.InRange(first.Y,-5,7);
        }
        Assert.True(differentPhases);
    }

    [Theory]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    [InlineData(-1f)]
    public void InvalidElapsedTimesKeepTheRestPose(float elapsed)
        => Assert.Equal(default,DialogueIdleAnimation.Sample(elapsed));
}
