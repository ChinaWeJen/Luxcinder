using System.Text.Json;
using Luxcinder.Content.MainDialogueSystem.UI;
using Xunit;

namespace Luxcinder.FlowTests;

public sealed class DialogueHorizontalSlideTests
{
    private static DialogueReferenceComposition Load() => JsonSerializer.Deserialize<DialogueReferenceComposition>(
        File.ReadAllText(Path.Combine(RepositoryTestPaths.Root,
            "Content/DialogueSystem/RaniaDialogue/Assets/UI/Composition.json")))!;

    [Theory]
    [InlineData(1280f, 720f)]
    [InlineData(1920f, 1080f)]
    [InlineData(2560f, 1440f)]
    public void LeftMissionPopup_LeavesAGapAndPreservesSpeakerSize(float width, float height)
    {
        var reference = Load();
        var transform = reference.FitToScreen(width, height, 2);
        var bounds = transform.Map(reference.GetVisibleBounds(2));
        float resolution = width / 1920f;
        var popup = new DialogueCompositionRect(100f * resolution, 700f * resolution,
            420f * resolution, 128f * resolution);
        float target = DialogueHorizontalSlide.GetTargetOffset(bounds, popup, width);
        Assert.True(target > 0f);
        Assert.True(bounds.X + target >= popup.Right + 23f * resolution);
        Assert.True(bounds.Right + target < width * 0.98f);
        var moved = transform with { X = transform.X + target };
        Assert.Equal(transform.Map(reference.Portrait).Width, moved.Map(reference.Portrait).Width);
        Assert.Equal(transform.Map(reference.Panel).Height, moved.Map(reference.Panel).Height);
        // A long paragraph can stretch only into the space remaining after yielding to the popup.
        var expanded = reference.WithPanelExtension(reference.GetMaximumPanelExtension(moved, width, 2));
        Assert.True(moved.Map(expanded.GetVisibleBounds(2)).Right <= width * 0.98f + 1f);
    }

    [Fact]
    public void PopupClosedOrMovedRight_ReturnsToTheOriginalAnchor()
    {
        var dialogue = new DialogueCompositionRect(312f, 691f, 1267f, 266f);
        Assert.Equal(0f, DialogueHorizontalSlide.GetTargetOffset(dialogue, default, 1920f));
        Assert.Equal(0f, DialogueHorizontalSlide.GetTargetOffset(dialogue,
            new DialogueCompositionRect(1400f, 700f, 420f, 128f), 1920f));
        var slide = new DialogueHorizontalSlide();
        for (int i = 0; i < 120; i++) slide.Update(232f, 1f / 60f);
        Assert.Equal(232f, slide.Offset);
        float previous = slide.Offset;
        for (int i = 0; i < 120; i++)
        {
            slide.Update(0f, 1f / 60f);
            Assert.InRange(slide.Offset, 0f, previous);
            previous = slide.Offset;
        }
        Assert.Equal(0f, slide.Offset);
    }

    [Fact]
    public void Motion_IsIndependentOfFrameRateAndCanReverseMidSlide()
    {
        var slow = new DialogueHorizontalSlide();
        var fast = new DialogueHorizontalSlide();
        for (int i = 0; i < 15; i++) slow.Update(232f, 1f / 30f);
        for (int i = 0; i < 72; i++) fast.Update(232f, 1f / 144f);
        Assert.InRange(MathF.Abs(slow.Offset - fast.Offset), 0f, 0.001f);
        Assert.InRange(slow.Offset, 220f, 232f);
        float before = slow.Offset;
        slow.Update(0f, 1f / 60f);
        Assert.InRange(MathF.Abs(slow.Offset - before), 0f, 6f);
        for (int i = 0; i < 120; i++) slow.Update(0f, 1f / 60f);
        Assert.Equal(0f, slow.Offset);
        slow.Update(232f, 0.2f);
        slow.Reset();
        Assert.Equal(0f, slow.Offset);
    }
}
