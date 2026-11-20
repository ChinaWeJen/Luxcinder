using Luxcinder.Configs;
using Luxcinder.Content.MainDialogueSystem.UI;
using Xunit;

namespace Luxcinder.FlowTests;

public sealed class DialogueAnimationTimingTests
{
    [Theory]
    [InlineData(DialogueAnimationPreset.Soft, 1f)]
    [InlineData(DialogueAnimationPreset.Standard, 1.2f)]
    [InlineData(DialogueAnimationPreset.Efficient, 1.45f)]
    public void PresetsAdvanceTheMotionClockAtTheRequestedRate(DialogueAnimationPreset preset, float speed)
    {
        var timing = DialogueAnimationTiming.For(preset);
        float elapsed = 0f;
        for (int tick = 0; tick < 60; tick++)
            elapsed += timing.ScaleDelta(1f / 60f);
        Assert.Equal(speed, elapsed, 4);
        Assert.Equal(0f, timing.ScaleDelta(-1f));
        Assert.Equal(0f, timing.ScaleDelta(float.NaN));
    }

    [Fact]
    public void EfficientOverlapsEntrancesAndSettlesBeforeStandard()
    {
        var standard = DialogueAnimationTiming.For(DialogueAnimationPreset.Standard);
        var efficient = DialogueAnimationTiming.For(DialogueAnimationPreset.Efficient);
        var sequentialFrame = DialogueEntranceAnimation.Sample(0.20f);
        var overlappingFrame = DialogueEntranceAnimation.Sample(0.20f, efficient.OverlapEntrance);
        Assert.Equal(0f, sequentialFrame.AvatarAlpha);
        Assert.True(overlappingFrame.AvatarAlpha > 0f);

        var overlappingPanel = DialogueEntranceAnimation.Sample(0.45f, efficient.OverlapEntrance);
        Assert.InRange(overlappingPanel.AvatarProgress, 0.1f, 0.99f);
        Assert.True(overlappingPanel.PanelAlpha > 0f);
        var overlappingName = DialogueEntranceAnimation.Sample(0.70f, efficient.OverlapEntrance);
        Assert.True(overlappingName.NameplateAlpha > 0f);

        float duration = DialogueEntranceAnimation.GetDuration(efficient.OverlapEntrance);
        var settled = DialogueEntranceAnimation.Sample(duration, efficient.OverlapEntrance);
        Assert.True(settled.IsComplete);
        Assert.Equal(1f, settled.AvatarAlpha);
        Assert.Equal(1f, settled.FrameAlpha);
        Assert.Equal(0f, settled.FrameOffsetX, 4);
        Assert.Equal(0f, settled.AvatarOffsetX, 4);
        Assert.Equal(0f, settled.PanelRotation, 4);
        Assert.Equal(0f, settled.NameplateRotation, 4);
        Assert.True(duration / efficient.SpeedMultiplier <
            DialogueEntranceAnimation.Duration / standard.SpeedMultiplier);
    }
}
