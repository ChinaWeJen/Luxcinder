using Luxcinder.Functions.Features.Dialogue.UI.Typewriter;
using Xunit;

namespace Luxcinder.FlowTests;

public sealed class TypewriterSessionTests
{
    [Fact]
    public void Update_AdvancesByElapsedTime()
    {
        var session = new DialogueTypewriterSession();
        session.Reset("abcd");

        DialogueTypewriterAdvance advance = session.Update(0.25f, 8f, DialogueTypewriterSettings.Default);

        Assert.Equal(2, session.DisplayedTextElements);
        Assert.Equal(new DialogueTypewriterAdvance(0, 2, true), advance);
        Assert.True(session.IsTyping);
    }

    [Fact]
    public void Update_PausesAfterComma()
    {
        var settings = new DialogueTypewriterSettings(
            enablePunctuationPauses: true,
            commaPauseSeconds: 0.2f);
        var session = new DialogueTypewriterSession();
        session.Reset("a,b");

        DialogueTypewriterAdvance first = session.Update(1f, 100f, settings);
        DialogueTypewriterAdvance paused = session.Update(0.1f, 100f, settings);

        Assert.Equal(new DialogueTypewriterAdvance(0, 2, true), first);
        Assert.Equal(default, paused);
        Assert.Equal(2, session.DisplayedTextElements);
    }

    [Fact]
    public void Skip_CompletesImmediately()
    {
        var session = new DialogueTypewriterSession();
        session.Reset("dialogue");

        session.Skip();

        Assert.True(session.IsComplete);
        Assert.False(session.IsTyping);
        Assert.Equal(session.TotalTextElements, session.DisplayedTextElements);
        Assert.Equal(session.Text, session.VisibleText);
    }

    [Fact]
    public void Reset_RestartsIdenticalText()
    {
        var session = new DialogueTypewriterSession();
        session.Reset("same");
        session.Skip();

        session.Reset("same");

        Assert.Equal(0, session.DisplayedTextElements);
        Assert.True(session.IsTyping);
    }

    [Theory]
    [InlineData("e\u0301x", 2)]
    [InlineData("😀x", 2)]
    [InlineData("👩‍🚀x", 2)]
    public void Update_RevealsWholeTextElement(string text, int expectedTextElements)
    {
        var session = new DialogueTypewriterSession();
        session.Reset(text);

        DialogueTypewriterAdvance advance = session.Update(1f, 1f, DialogueTypewriterSettings.Default);

        Assert.Equal(expectedTextElements, session.TotalTextElements);
        Assert.Equal(1, session.DisplayedTextElements);
        Assert.Equal(text[..^1], session.VisibleText);
        Assert.Equal(new DialogueTypewriterAdvance(0, text.Length - 1, true), advance);
    }

    [Fact]
    public void Lookahead_ReturnsNextWholeTextElementBoundary()
    {
        var session = new DialogueTypewriterSession();
        session.Reset("😀冉");

        Assert.Equal("😀", session.GetVisibleTextWithLookahead(1));
        Assert.Equal("😀冉", session.GetVisibleTextWithLookahead(2));
    }

    [Fact]
    public void Lookahead_ReusesCachedTextUntilProgressChanges()
    {
        var session = new DialogueTypewriterSession();
        session.Reset("冉妮娅");

        string first = session.GetVisibleTextWithLookahead(2);
        string second = session.GetVisibleTextWithLookahead(2);

        Assert.Same(first, second);

        session.Update(1f, 1f, DialogueTypewriterSettings.Default);
        Assert.Equal("冉妮娅", session.GetVisibleTextWithLookahead(2));
    }

    [Fact]
    public void ColorTag_RevealsContentWhileKeepingTagValid()
    {
        var session = new DialogueTypewriterSession();
        session.Reset("前[c/FF80A0:冉妮娅]后");

        session.Update(2f, 1f, DialogueTypewriterSettings.Default);
        Assert.Equal("前[c/FF80A0:冉]", session.VisibleText);

        session.Update(1f, 1f, DialogueTypewriterSettings.Default);
        Assert.Equal("前[c/FF80A0:冉妮]", session.VisibleText);
    }

    [Fact]
    public void ColorTag_AdvancePointsOnlyToVisibleContent()
    {
        const string text = "[c/FFFFFF: 冉]";
        var session = new DialogueTypewriterSession();
        session.Reset(text);

        DialogueTypewriterAdvance advance = session.Update(1f, 1f, DialogueTypewriterSettings.Default);

        Assert.Equal("[c/FFFFFF: ]", session.VisibleText);
        Assert.Equal(" ", text.Substring(advance.StartTextIndex, advance.AddedTextLength));
        Assert.False(advance.ContainsNonWhitespace);
    }

    [Fact]
    public void NonTextTag_RevealsAtomically()
    {
        var session = new DialogueTypewriterSession();
        session.Reset("看[i:1]这里");

        session.Update(2f, 1f, DialogueTypewriterSettings.Default);

        Assert.Equal("看[i:1]", session.VisibleText);
        Assert.Equal(4, session.TotalTextElements);
    }

    [Fact]
    public void MalformedTag_IsRevealedAsPlainText()
    {
        var session = new DialogueTypewriterSession();
        session.Reset("[c/FF0000:未闭合");

        session.Update(1f, 1f, DialogueTypewriterSettings.Default);

        Assert.Equal("[", session.VisibleText);
    }
}
