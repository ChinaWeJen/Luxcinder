using Luxcinder.Content.MainDialogueSystem.UI;
using Xunit;

namespace Luxcinder.FlowTests;

public sealed class DialogueExitAnimationTests
{
    [Fact]
    public void Exit_RetractsAllChoicesThenPanelsThenPortrait()
    {
        var start = DialogueExitAnimation.Sample(0f, true);
        Assert.Equal(0f, start.OptionsProgress);
        Assert.Equal(0f, start.PanelsProgress);
        Assert.Equal(0f, start.AvatarProgress);
        Assert.Equal(1f, start.AvatarAlpha);

        var choices = DialogueExitAnimation.Sample(DialogueExitAnimation.OptionsDuration * 0.5f, true);
        Assert.Equal(0.5f, choices.OptionsProgress, 5);
        Assert.Equal(0f, choices.PanelsProgress);
        Assert.Equal(0f, choices.AvatarProgress);

        var panels = DialogueExitAnimation.Sample(DialogueExitAnimation.OptionsDuration +
            DialogueExitAnimation.PanelsDuration * 0.5f, true);
        Assert.Equal(1f, panels.OptionsProgress);
        Assert.Equal(0f, panels.OptionsAlpha);
        Assert.Equal(0.5f, panels.PanelsProgress, 5);
        Assert.Equal(0f, panels.AvatarProgress);

        var portrait = DialogueExitAnimation.Sample(DialogueExitAnimation.Duration(true) -
            DialogueExitAnimation.AvatarDuration * 0.5f, true);
        Assert.Equal(1f, portrait.PanelsProgress);
        Assert.InRange(portrait.AvatarAlpha, 0.49f, 0.51f);
        Assert.True(portrait.AvatarOffsetInWidths < 0f);
        Assert.False(portrait.IsComplete);
        var end = DialogueExitAnimation.Sample(DialogueExitAnimation.Duration(true), true);
        Assert.True(end.IsComplete);
        Assert.Equal(0f, end.AvatarAlpha, 5);
    }

    [Fact]
    public void NoVisibleChoices_StartsRetractingPanelsImmediately()
    {
        var frame = DialogueExitAnimation.Sample(DialogueExitAnimation.PanelsDuration * 0.5f, false);
        Assert.Equal(1f, frame.OptionsProgress);
        Assert.Equal(0.5f, frame.PanelsProgress, 5);
        Assert.Equal(0f, frame.AvatarProgress);
    }

    [Fact]
    public void ChoicesShareOneReturnSlotAndKeepTheirSize()
    {
        var hidden = new DialogueCompositionRect(900f, 407f, 384f, 93f);
        var starts = new[] { new DialogueCompositionRect(1541f, 294f, 385f, 93f),
            new DialogueCompositionRect(1431f, 407f, 384f, 93f), new DialogueCompositionRect(1651f, 181f, 385f, 93f) };
        foreach (var start in starts)
        {
            Assert.Equal(start, DialogueExitAnimation.RetractOption(start, hidden, 0f));
            var half = DialogueExitAnimation.RetractOption(start, hidden, 0.5f);
            Assert.True(half.X < start.X);
            var end = DialogueExitAnimation.RetractOption(start, hidden, 1f);
            Assert.Equal(hidden.X, end.X);
            Assert.Equal(hidden.Y, end.Y);
            Assert.Equal(start.Width, end.Width);
            Assert.Equal(start.Height, end.Height);
        }
    }

    [Theory]
    [InlineData(-0.1f)]
    [InlineData(0f)]
    [InlineData(0.15f)]
    public void RotatedPanelsEndFullyBehindTheirFixedOpening(float rotation)
    {
        var bounds = new DialogueCompositionRect(416f, 206f, 1204f, 308f);
        float pivotX = bounds.X, pivotY = bounds.Y + bounds.Height * 0.5f, clipLeft = 392f;
        float travel = DialogueExitAnimation.RetractDistance(bounds, pivotX, pivotY, rotation, clipLeft);
        foreach (float x in new[] { bounds.X, bounds.Right })
            foreach (float y in new[] { bounds.Y, bounds.Bottom })
            {
                float finalX = pivotX + (x - pivotX) * MathF.Cos(rotation) -
                    (y - pivotY) * MathF.Sin(rotation) - travel;
                Assert.True(finalX < clipLeft);
            }
    }

    [Theory]
    [InlineData(-1f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void InvalidElapsed_PreservesCapturedPose(float elapsed)
        => Assert.Equal(DialogueExitAnimation.Sample(0f, true), DialogueExitAnimation.Sample(elapsed, true));
}
