using System.Text.Json;
using Luxcinder.Content.MainDialogueSystem.UI;
using Luxcinder.Content.MainDialogueSystem.Scripting;
using Xunit;

namespace Luxcinder.FlowTests;

public sealed class DialogueReferenceCompositionTests
{
    private static DialogueReferenceComposition Load() => JsonSerializer.Deserialize<DialogueReferenceComposition>(
        File.ReadAllText(Path.Combine(RepositoryTestPaths.Root,
            "Content/DialogueSystem/RaniaDialogue/Assets/UI/Composition.json")))!;

    private static IEnumerable<DialogueCompositionRect> Parts(DialogueReferenceComposition reference)
    {
        yield return reference.Panel;
        yield return reference.Portrait;
        yield return reference.AvatarFrame;
        yield return reference.Nameplate;
        foreach (DialogueCompositionRect option in reference.Options)
            yield return option;
    }

    [Fact]
    public void ReferenceViewport_KeepsEveryAuthoredPosition()
    {
        DialogueReferenceComposition reference = Load();
        DialogueCompositionTransform transform = reference.Fit(1988f, 628f, 2);
        Assert.Equal(1f, transform.Scale);
        Assert.Equal(0f, transform.X);
        Assert.Equal(0f, transform.Y);
        foreach (DialogueCompositionRect rect in Parts(reference))
            Assert.Equal(rect, transform.Map(rect));
    }

    [Theory]
    [InlineData(1920f, 1080f)]
    [InlineData(1280f, 720f)]
    [InlineData(800f, 600f)]
    [InlineData(2560f, 1080f)]
    [InlineData(1230.769f, 692.307f)]
    public void ResizingViewport_PreservesCompositionWithOneScale(float width, float height)
    {
        DialogueReferenceComposition reference = Load();
        DialogueCompositionTransform transform = reference.Fit(width, height, 2);
        foreach (DialogueCompositionRect rect in Parts(reference))
        {
            DialogueCompositionRect result = transform.Map(rect);
            Assert.InRange(result.X, 0f, width);
            Assert.InRange(result.Y, 0f, height);
            Assert.InRange(result.Right, 0f, width + 1f);
            Assert.InRange(result.Bottom, 0f, height + 1f);
            Assert.InRange(MathF.Abs(result.Width - rect.Width * transform.Scale), 0f, 0.51f);
            Assert.InRange(MathF.Abs(result.Height - rect.Height * transform.Scale), 0f, 0.51f);
        }
    }

    [Fact]
    public void Choices_KeepScreenshotStaggerAndClearTheBodyText()
    {
        DialogueReferenceComposition reference = Load();
        DialogueCompositionRect first = reference.GetOption(0), second = reference.GetOption(1);
        Assert.True(second.X < first.X);
        Assert.True(second.Y > first.Bottom);
        Assert.True(reference.BodyText.Right < Math.Min(first.X, second.X));
        Assert.True(reference.BodyText.Y > reference.Nameplate.Bottom);
        Assert.True(reference.BodyText.Bottom < reference.Panel.Bottom);
        Assert.True(reference.Portrait.Y < reference.AvatarFrame.Y);
        Assert.True(reference.Portrait.Width < reference.AvatarFrame.Width);
    }

    [Fact]
    public void AdditionalChoices_RemainInsideViewportAndAvoidTheBody()
    {
        DialogueReferenceComposition reference = Load();
        DialogueCompositionTransform transform = reference.Fit(1280f, 720f, 5);
        for (int i = 0; i < 5; i++)
        {
            DialogueCompositionRect slot = reference.GetOption(i, 5);
            DialogueCompositionRect mapped = transform.Map(slot);
            Assert.True(slot.X > reference.BodyText.Right);
            Assert.InRange(mapped.Bottom, 0f, 720f);
            if (i > 0)
                Assert.True(slot.Y > reference.GetOption(i - 1, 5).Bottom);
        }
    }

    [Theory]
    [InlineData(1920f, 1080f, 2, 1f)]
    [InlineData(1280f, 720f, 3, 1f)]
    [InlineData(800f, 600f, 2, 1f)]
    [InlineData(2560f, 1080f, 5, 1f)]
    [InlineData(3440f, 1440f, 8, 1.5f)]
    [InlineData(1080f, 1920f, 0, 1f)]
    [InlineData(1920f, 1080f, 1, 0.5f)]
    [InlineData(1920f, 1080f, 2, 1.5f)]
    public void ScreenComposition_UsesReferenceSizeWithinScreenMargins(float width, float height,
        int options, float scale)
    {
        DialogueReferenceComposition reference = Load();
        DialogueCompositionTransform transform = reference.FitToScreen(width, height, options, scale);
        DialogueCompositionRect bounds = transform.Map(reference.GetVisibleBounds(Math.Max(reference.Options.Length, options)));
        Assert.InRange(bounds.Width, 1f, width * DialogueReferenceComposition.MaximumScreenWidth);
        Assert.InRange(bounds.Height, 1f, height * 0.4f);
        var authored = transform.Map(reference.GetVisibleBounds(reference.Options.Length));
        float expectedX = width * DialogueReferenceComposition.ScreenCenterX;
        float expectedY = height * DialogueReferenceComposition.ScreenCenterY;
        // Extra choices may move the composition away from an edge, but never past the requested anchor.
        Assert.True(authored.X + authored.Width * 0.5f <= expectedX + 0.8f);
        Assert.True(authored.Y + authored.Height * 0.5f >= expectedY - 0.8f);
        Assert.InRange(bounds.X, 0f, width - bounds.Width);
        Assert.InRange(bounds.Y, 0f, height - bounds.Height);
        foreach (DialogueCompositionRect rect in Parts(reference))
        {
            var mapped = transform.Map(rect);
            Assert.InRange(MathF.Abs(mapped.Width - rect.Width * transform.Scale), 0f, 0.51f);
            Assert.InRange(MathF.Abs(mapped.Height - rect.Height * transform.Scale), 0f, 0.51f);
        }
    }

    [Fact]
    public void ScreenComposition_ClampsDraggedOffsetsToTheScreen()
    {
        DialogueReferenceComposition reference = Load();
        foreach (float offset in new[] { -10000f, 10000f })
        {
            var transform = reference.FitToScreen(1920f, 1080f, 5, 1.5f, offset, offset);
            var bounds = transform.Map(reference.GetVisibleBounds(5));
            Assert.InRange(bounds.X, 0f, 1920f - bounds.Width);
            Assert.InRange(bounds.Y, 0f, 1080f - bounds.Height);
        }
    }

    [Fact]
    public void ScreenComposition_MissingChoicesKeepsTheSpeakerSizeAndPosition()
    {
        DialogueReferenceComposition reference = Load();
        var twoChoices = reference.FitToScreen(1920f, 1080f, 2);
        Assert.Equal(twoChoices, reference.FitToScreen(1920f, 1080f, 1));
        Assert.Equal(twoChoices, reference.FitToScreen(1920f, 1080f, 0));
    }

    [Theory]
    [InlineData("失误", 1f)]
    [InlineData("无法激活", 1f)]
    [InlineData("失误", 1.5f)]
    [InlineData("无法激活", 1.5f)]
    public void ThreeChoiceParagraph_KeepsTheFollowingParagraphSpeakerSizeAndPosition(string paragraphName, float scale)
    {
        string path = Path.Combine(RepositoryTestPaths.Root,
            "Content/DialogueSystem/RaniaDialogue/Dialogues/Phase1_Meet.luxscript2");
        var parser = new DialogueScriptParser(new DialogueScriptLexer(File.ReadAllText(path)).Tokenize());
        var script = parser.ParseScript();
        var paragraph = script.GetParagraph(paragraphName);
        Assert.Equal(3, paragraph.Options.Count);
        var next = script.GetParagraph(paragraph.Options[0].TargetParagraph);
        var reference = Load();
        var current = reference.FitToScreen(1920f, 1080f, paragraph.Options.Count, scale);
        var following = reference.FitToScreen(1920f, 1080f, next.Options.Count, scale);
        Assert.Equal(following, current);
    }

    [Fact]
    public void ScreenComposition_MatchesTheRequested1920By1080Reference()
    {
        var reference = Load();
        var bounds = reference.FitToScreen(1920f, 1080f, 2).Map(reference.GetVisibleBounds(2));
        Assert.InRange(bounds.X, 309f, 317f);
        Assert.InRange(bounds.Y, 687f, 695f);
        Assert.InRange(bounds.Width, 1261f, 1269f);
        Assert.InRange(bounds.Height, 262f, 270f);
    }

    [Theory]
    [InlineData(1920f, 1080f, 2, 1f)]
    [InlineData(1280f, 720f, 0, 1f)]
    [InlineData(800f, 600f, 5, 1f)]
    [InlineData(3440f, 1440f, 8, 1.5f)]
    public void LongDialogue_ExtendsThePanelAndMovesOptionsWithoutResizingThePortrait(float width, float height,
        int optionCount, float scale)
    {
        var reference = Load();
        var transform = reference.FitToScreen(width, height, optionCount, scale);
        float extra = reference.GetMaximumPanelExtension(transform, width, optionCount);
        var expanded = reference.WithPanelExtension(extra);
        Assert.InRange(extra, 0f, reference.Panel.Width * 0.3f);
        Assert.Equal(reference.Portrait, expanded.Portrait);
        Assert.Equal(reference.AvatarFrame, expanded.AvatarFrame);
        Assert.Equal(reference.Nameplate, expanded.Nameplate);
        Assert.Equal(reference.Panel.X, expanded.Panel.X);
        Assert.Equal(reference.Panel.Width + extra, expanded.Panel.Width);
        Assert.Equal(reference.Panel.Height, expanded.Panel.Height);
        Assert.Equal(reference.BodyText.Width + extra, expanded.BodyText.Width);
        Assert.Equal(reference.GetOption(0, 2).X + extra, expanded.GetOption(0, 2).X);
        var bounds = transform.Map(expanded.GetVisibleBounds(Math.Max(2, optionCount)));
        Assert.True(bounds.Right < width * 0.98f + 1f);
        Assert.InRange(bounds.Width, 1f, width * DialogueReferenceComposition.MaximumScreenWidth);
    }

    [Theory]
    [InlineData(0.75f)]
    [InlineData(1.5f)]
    [InlineData(2f)]
    public void ScreenComposition_PhysicalSizeSurvivesCoordinateScaling(float coordinateScale)
    {
        DialogueReferenceComposition reference = Load();
        var normal = reference.FitToScreen(1920f, 1080f, 3).Map(reference.Panel);
        var scaled = reference.FitToScreen(1920f / coordinateScale, 1080f / coordinateScale, 3).Map(reference.Panel);
        Assert.InRange(MathF.Abs(normal.X - scaled.X * coordinateScale), 0f, 2f);
        Assert.InRange(MathF.Abs(normal.Y - scaled.Y * coordinateScale), 0f, 2f);
        Assert.InRange(MathF.Abs(normal.Width - scaled.Width * coordinateScale), 0f, 2f);
        Assert.InRange(MathF.Abs(normal.Height - scaled.Height * coordinateScale), 0f, 2f);
    }
}
