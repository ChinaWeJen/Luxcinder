using Luxcinder.Content.MainDialogueSystem.UI;
using Xunit;

namespace Luxcinder.FlowTests;

public sealed class DialogueGlyphEntranceAnimationTests
{
    [Fact]
    public void ReleasedLetters_StartOnBothSidesAndSettleWithoutChangingDirection()
    {
        var animation = new DialogueGlyphEntranceAnimation();
        animation.Reset(64, 1024);
        animation.Update(1f / 60f, 64);
        var initial = Enumerable.Range(0, 64).Select(animation.Sample).ToArray();
        Assert.Contains(initial, frame => frame.VerticalOffsetInLineHeights < 0f);
        Assert.Contains(initial, frame => frame.VerticalOffsetInLineHeights > 0f);
        Assert.All(initial, frame => Assert.Equal(0f, frame.Alpha));
        Assert.False(animation.IsComplete);

        animation.Update(0.08f, 64);
        for (int index = 0; index < initial.Length; index++)
        {
            var frame = animation.Sample(index);
            Assert.Equal(Math.Sign(initial[index].VerticalOffsetInLineHeights), Math.Sign(frame.VerticalOffsetInLineHeights));
            Assert.True(Math.Abs(frame.VerticalOffsetInLineHeights) < Math.Abs(initial[index].VerticalOffsetInLineHeights));
            Assert.InRange(frame.Alpha, 0.01f, 0.99f);
        }
        animation.Update(DialogueGlyphEntranceAnimation.Duration, 64);
        Assert.True(animation.IsComplete);
        Assert.All(Enumerable.Range(0, 64), index => Assert.Equal(new DialogueGlyphEntranceFrame(0f, 1f), animation.Sample(index)));
    }

    [Fact]
    public void Completion_WaitsForTheLastLetterToLand()
    {
        var animation = new DialogueGlyphEntranceAnimation();
        animation.Reset(2, 7);
        animation.Update(0.1f, 1);
        animation.Update(0.4f, 1);
        Assert.Equal(new DialogueGlyphEntranceFrame(0f, 1f), animation.Sample(0));
        Assert.Equal(default, animation.Sample(1));
        animation.Update(0.1f, 2);
        Assert.False(animation.IsComplete);
        animation.Update(0.25f, 2);
        Assert.True(animation.IsComplete);
    }

    [Fact]
    public void Skip_LandsEveryLetterImmediatelyAndResetRestartsTheSameText()
    {
        var animation = new DialogueGlyphEntranceAnimation();
        animation.Reset(4, 1);
        animation.Complete();
        Assert.True(animation.IsComplete);
        Assert.All(Enumerable.Range(0, 4), index => Assert.Equal(new DialogueGlyphEntranceFrame(0f, 1f), animation.Sample(index)));
        animation.Reset(4, 1);
        Assert.False(animation.IsComplete);
        Assert.Equal(default, animation.Sample(0));
        animation.Update(0.01f, 1);
        Assert.Equal(0f, animation.Sample(0).Alpha);
    }

    [Fact]
    public void PausedPresentation_AndInvalidElapsed_DoNotReleaseOrMoveText()
    {
        var animation = new DialogueGlyphEntranceAnimation();
        animation.Reset(1, 1);
        foreach (float elapsed in new[] { 0f, -1f, float.NaN, float.PositiveInfinity })
            animation.Update(elapsed, 1);
        Assert.Equal(default, animation.Sample(0));
        animation.Update(0.01f, 1);
        var frame = animation.Sample(0);
        Assert.Equal(frame, animation.Sample(0));
        Assert.False(animation.IsComplete);
    }

    [Fact]
    public void SettledMotion_DoesNotDependOnFrameRate()
    {
        var slow = new DialogueGlyphEntranceAnimation();
        var fast = new DialogueGlyphEntranceAnimation();
        slow.Reset(1, 123);
        fast.Reset(1, 123);
        slow.Update(0.01f, 1);
        fast.Update(0.01f, 1);
        slow.Update(0.12f, 1);
        for (int frame = 0; frame < 12; frame++) fast.Update(0.01f, 1);
        Assert.Equal(slow.Sample(0).Alpha, fast.Sample(0).Alpha, 5);
        Assert.Equal(slow.Sample(0).VerticalOffsetInLineHeights, fast.Sample(0).VerticalOffsetInLineHeights, 5);
    }
}
