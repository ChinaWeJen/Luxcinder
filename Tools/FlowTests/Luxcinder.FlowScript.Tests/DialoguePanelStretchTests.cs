using Luxcinder.Content.MainDialogueSystem.UI;
using Luxcinder.Functions.UI.Layout;
using Xunit;

namespace Luxcinder.FlowTests;

public sealed class DialoguePanelStretchTests
{
    [Fact]
    public void ExtraWidthPreservesTheDecorativeEndCapsAndMovesOnlyTheCenter()
    {
        var normal = HorizontalTextureStretch.Create(852, 218, 852, 218, 280);
        var expanded = HorizontalTextureStretch.Create(852, 218, 1108, 218, 280);
        Assert.Equal(normal.Left, expanded.Left);
        Assert.Equal(normal.Right, expanded.Right);
        Assert.Equal(normal.Middle + 256, expanded.Middle);
        for (int offset = 0; offset < 280; offset++)
        {
            Assert.Equal(normal.MapSourceX(offset), expanded.MapSourceX(offset));
            Assert.Equal(normal.MapSourceX(normal.Width - 280 + offset),
                expanded.MapSourceX(expanded.Width - 280 + offset));
        }
        Assert.Equal(280, expanded.MapSourceX(expanded.Left));
        Assert.Equal(572, expanded.MapSourceX(expanded.Width - expanded.Right));
        Assert.Equal(426, expanded.MapSourceX(expanded.Width / 2f));
    }

    [Fact]
    public void EndCapsScaleWithHeightAndHitMappingRemainsContinuousAtTheSeams()
    {
        var slices = HorizontalTextureStretch.Create(852, 218, 700, 109, 280);
        Assert.Equal(140, slices.Left);
        Assert.Equal(140, slices.Right);
        int previous = -1;
        for (int x = 0; x < slices.Width; x++)
        {
            int source = slices.MapSourceX(x);
            Assert.InRange(source, 0, 851);
            Assert.InRange(source - previous, 0, 3);
            previous = source;
        }
    }

    [Fact]
    public void TextSizingExtendsOnlyAsMuchAsNeededAndHonorsTheLimit()
    {
        Assert.Equal(0f, DialogueTextSizing.FindPanelExtension(300f, extra => true));
        Assert.Equal(300f, DialogueTextSizing.FindPanelExtension(300f, extra => false));
        Assert.InRange(DialogueTextSizing.FindPanelExtension(300f, extra => extra >= 105.5f), 105.5f, 107f);
        Assert.Equal(0f, DialogueTextSizing.FindPanelExtension(0f, extra => false));
    }
}
