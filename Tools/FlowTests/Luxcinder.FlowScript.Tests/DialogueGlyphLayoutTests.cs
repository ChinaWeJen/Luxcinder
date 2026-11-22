using Luxcinder.Content.MainDialogueSystem.UI;
using Xunit;

namespace Luxcinder.FlowTests;

public sealed class DialogueGlyphLayoutTests
{
    [Fact]
    public void SoftWraps_DoNotConsumeLetterAnimations()
    {
        var tokens = DialogueGlyphLayout.Map("甲乙丙丁", "甲乙\n丙丁");
        Assert.Equal(new[] { 0, 1, -1, 2, 3 }, tokens.Select(token => token.SourceIndex));
        Assert.Equal("甲乙丙丁", string.Concat(tokens.Where(token => token.SourceIndex >= 0).Select(token => token.Text)));
    }

    [Fact]
    public void WrapsReplacingSpaces_KeepOriginalSourceIndices()
    {
        var tokens = DialogueGlyphLayout.Map("abc def", "abc\ndef");
        Assert.Equal(new[] { 0, 1, 2, -1, 4, 5, 6 }, tokens.Select(token => token.SourceIndex));
    }

    [Fact]
    public void ColorTagsItemsAndGraphemes_AreMappedAsCompleteElements()
    {
        var tokens = DialogueGlyphLayout.Map("甲[c/FF80A0:e\u0301乙][i:1]", "甲[c/FF80A0:e\u0301\n乙][i:1]");
        Assert.Equal(new[] { 0, 1, -1, 2, 3 }, tokens.Select(token => token.SourceIndex));
        Assert.Equal("[c/FF80A0:e\u0301]", tokens[1].Markup);
        Assert.Equal("[c/FF80A0:乙]", tokens[3].Markup);
        Assert.Equal("[i:1]", tokens[4].Markup);
    }

    [Fact]
    public void Rewrapping_PreservesEveryLetterIndex()
    {
        var narrow = DialogueGlyphLayout.Map("天地玄黄宇宙洪荒", "天地\n玄黄\n宇宙\n洪荒");
        var wide = DialogueGlyphLayout.Map("天地玄黄宇宙洪荒", "天地玄黄\n宇宙洪荒");
        Assert.Equal(Enumerable.Range(0, 8), narrow.Where(token => token.SourceIndex >= 0).Select(token => token.SourceIndex));
        Assert.Equal(Enumerable.Range(0, 8), wide.Where(token => token.SourceIndex >= 0).Select(token => token.SourceIndex));
    }
}
