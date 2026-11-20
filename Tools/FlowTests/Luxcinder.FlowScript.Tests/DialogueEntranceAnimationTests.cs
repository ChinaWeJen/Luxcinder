using Luxcinder.Content.MainDialogueSystem.UI;
using Xunit;

namespace Luxcinder.FlowTests;

public sealed class DialogueEntranceAnimationTests
{
    [Fact]
    public void FrameAndPortraitOvershootThenSettleInSequence()
    {
        DialogueEntranceFrame halfway = DialogueEntranceAnimation.Sample(DialogueEntranceAnimation.FrameDuration * 0.5f);
        Assert.Equal(0.5f, halfway.FrameAlpha, 4);
        Assert.InRange(halfway.FrameOffsetX, 5f, 14f);
        Assert.Equal(0f, halfway.AvatarAlpha);
        DialogueEntranceFrame frameEnd = DialogueEntranceAnimation.Sample(DialogueEntranceAnimation.AvatarStartTime);
        Assert.Equal(1f, frameEnd.FrameAlpha);
        Assert.Equal(0f, frameEnd.FrameOffsetX);
        Assert.Equal(0f, frameEnd.AvatarAlpha);
        DialogueEntranceFrame portraitHalf = DialogueEntranceAnimation.Sample(DialogueEntranceAnimation.AvatarStartTime +
            DialogueEntranceAnimation.AvatarDuration * 0.5f);
        Assert.Equal(0.5f, portraitHalf.AvatarAlpha, 4);
        Assert.InRange(portraitHalf.AvatarOffsetX, 2f, 7f);
        DialogueEntranceFrame avatarEnd = DialogueEntranceAnimation.Sample(DialogueEntranceAnimation.PanelStartTime);

        Assert.Equal(1f, avatarEnd.AvatarProgress);
        Assert.Equal(0f, avatarEnd.AvatarOffsetX);
        Assert.Equal(0f, avatarEnd.PanelProgress);
        Assert.True(avatarEnd.PanelRotation > 0f);
        Assert.True(DialogueEntranceAnimation.Sample(0f).FrameOffsetX < -50f);
        Assert.True(frameEnd.AvatarOffsetX < -25f);
    }

    [Fact]
    public void NameplateStartsAtEightyFivePercentOfPanelTimeline()
    {
        float start = DialogueEntranceAnimation.NameplateStartTime;
        DialogueEntranceFrame before = DialogueEntranceAnimation.Sample(start - 0.001f);
        DialogueEntranceFrame atStart = DialogueEntranceAnimation.Sample(start);

        Assert.Equal(0.85f, before.PanelProgress, 2);
        Assert.Equal(0f, before.NameplateProgress);
        Assert.Equal(0f, atStart.NameplateProgress);
        Assert.True(atStart.PanelRotation < 0f);
    }

    [Fact]
    public void EntranceSettlesBothRotationsAndQuantizesBreathingToPixels()
    {
        float completeAt = DialogueEntranceAnimation.Duration;
        DialogueEntranceFrame complete = DialogueEntranceAnimation.Sample(completeAt);
        NameplateBreathFrame peak = DialogueEntranceAnimation.SampleNameplateBreath(DialogueEntranceAnimation.NameplateBreathPeriod * 0.25f);
        NameplateBreathFrame trough = DialogueEntranceAnimation.SampleNameplateBreath(DialogueEntranceAnimation.NameplateBreathPeriod * 0.75f);

        Assert.True(complete.IsComplete);
        Assert.Equal(0f, complete.PanelRotation, 5);
        Assert.Equal(0f, complete.NameplateRotation, 5);
        Assert.Equal(0f, complete.NameplateOffsetX, 4);
        Assert.Equal(0f, complete.NameplateOffsetY, 4);
        Assert.Equal(1, peak.WidthDeltaPixels);
        Assert.Equal(-1, trough.WidthDeltaPixels);
        Assert.Equal(2, peak.HeightDeltaPixels);
        Assert.Equal(-2, trough.HeightDeltaPixels);
        Assert.Equal(-1, peak.VerticalOffsetPixels);
        Assert.Equal(0, trough.VerticalOffsetPixels);
    }

    [Fact]
    public void NameplateMovesMostlyUpWithOnlyASmallRotation()
    {
        float start = DialogueEntranceAnimation.NameplateStartTime;
        var first = DialogueEntranceAnimation.Sample(start);
        var mid = DialogueEntranceAnimation.Sample(start + DialogueEntranceAnimation.NameplateDuration * 0.5f);
        Assert.True(first.NameplateOffsetY > 50f);
        Assert.True(mid.NameplateOffsetY < -15f);
        Assert.True(MathF.Abs(mid.NameplateOffsetX) < 3f);
        Assert.InRange(first.NameplateRotation, 0f, 7f * MathF.PI / 180f);
        Assert.InRange(MathF.Abs(mid.NameplateRotation), 0f, 1f * MathF.PI / 180f);
    }
}
