using Luxcinder.Content.MainDialogueSystem.UI;
using Xunit;

namespace Luxcinder.FlowTests;

public sealed class DialogueOptionEntranceAnimationTests
{
    [Fact]
    public void Choices_StartInSequenceAtTheSameExit()
    {
        const int count = 4;
        for (int i = 0; i < count; i++)
        {
            float start = i * DialogueOptionEntranceAnimation.SpawnInterval;
            var frame = DialogueOptionEntranceAnimation.Sample(start, i, count);
            Assert.True(frame.HasStarted);
            Assert.Equal(-DialogueOptionEntranceAnimation.ExtractDistanceInWidths, frame.HorizontalOffsetInWidths);
            Assert.Equal(0f, frame.StackDepth, 4);
            if (i > 0)
                Assert.False(DialogueOptionEntranceAnimation.Sample(start - 0.001f, i, count).HasStarted);
        }
    }

    [Fact]
    public void NewChoice_PushesEveryPreviousChoiceWhileRemainingAtTheBottom()
    {
        float elapsed = 2f * DialogueOptionEntranceAnimation.SpawnInterval + 0.10f;
        var first = DialogueOptionEntranceAnimation.Sample(elapsed, 0, 3);
        var second = DialogueOptionEntranceAnimation.Sample(elapsed, 1, 3);
        var third = DialogueOptionEntranceAnimation.Sample(elapsed, 2, 3);
        Assert.InRange(second.StackDepth, 0.1f, 1.1f);
        Assert.Equal(1f, first.StackDepth - second.StackDepth, 4);
        Assert.Equal(0f, third.StackDepth);
        Assert.False(third.CanInteract);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(6)]
    public void SettledChoices_RestoreTheAuthoredStackWithoutOffsets(int count)
    {
        float elapsed = DialogueOptionEntranceAnimation.Duration(count);
        for (int i = 0; i < count; i++)
        {
            var frame = DialogueOptionEntranceAnimation.Sample(elapsed, i, count);
            Assert.Equal(0f, frame.HorizontalOffsetInWidths, 4);
            Assert.Equal((float)(count - 1 - i), frame.StackDepth, 4);
            Assert.Equal(1f, frame.Alpha);
            Assert.True(frame.CanInteract);
        }
    }

    [Fact]
    public void SingleChoice_UsesTheLowestReferenceSlot()
    {
        var reference = new DialogueReferenceComposition
        {
            Options = new[]
            {
                new DialogueCompositionRect(1493, 294, 385, 93),
                new DialogueCompositionRect(1383, 407, 384, 93),
            },
        };
        Assert.Equal(reference.Options[1], reference.GetOption(0, 1));
    }
}
