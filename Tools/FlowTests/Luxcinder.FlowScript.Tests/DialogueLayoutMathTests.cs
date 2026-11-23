using Luxcinder.Content.MainDialogueSystem.UI;
using Xunit;

namespace Luxcinder.FlowTests;

public sealed class DialogueLayoutMathTests
{
    [Theory]
    [InlineData(150f, 120f, true)]
    [InlineData(85f, 120f, true)]
    [InlineData(215f, 120f, true)]
    [InlineData(150f, 85f, true)]
    [InlineData(150f, 155f, true)]
    [InlineData(84f, 120f, false)]
    [InlineData(90f, 90f, true)]
    [InlineData(88f, 88f, false)]
    public void PortraitMargin_ExtendsAllSidesWithRoundedCorners(float x, float y, bool expected)
    {
        var portrait = new DialogueCompositionRect(100f, 100f, 100f, 40f);
        Assert.Equal(expected, DialogueLayoutMath.IsWithinMargin(portrait, x, y, 15f));
    }

    [Fact]
    public void ContentWidth_NeverFallsBelowVisibleTextRequirement()
    {
        float width = DialogueLayoutMath.CalculateContentWidth(132.4f, 22f, 80f, 520f);

        Assert.Equal(176f, width);
        Assert.True(width >= 132.4f + 44f - 0.5f);
    }

    [Fact]
    public void ContentWidth_StopsAtConfiguredMaximum()
    {
        float width = DialogueLayoutMath.CalculateContentWidth(900f, 22f, 80f, 520f);

        Assert.Equal(520f, width);
    }

    [Theory]
    [InlineData(20f, 160f)]
    [InlineData(180f, 262f)]
    [InlineData(900f, 420f)]
    public void OptionWidth_UsesContentWithinConfiguredBounds(float textWidth, float expected)
    {
        float width = DialogueLayoutMath.CalculateOptionWidth(1920f, textWidth, 50f, 12f, 160f, 420f);

        Assert.Equal(expected, width);
    }

    [Fact]
    public void PanelTop_ReservesSpaceForDetachedOptions()
    {
        float top = DialogueLayoutMath.ClampPanelTop(600f, 720f, 58f, 12f, 138f);

        Assert.Equal(502f, top);
        Assert.True(top + 58f + 12f + 138f <= 710f);
    }

    [Fact]
    public void FixedPanelWidth_UsesTextAndStyleBounds()
    {
        float width = DialogueLayoutMath.CalculateFixedPanelWidth(
            1000f, 0.4f, 100f, 500f, 0.5f, 12f, 10f, true, 220f);

        Assert.Equal(264f, width);
    }
}
