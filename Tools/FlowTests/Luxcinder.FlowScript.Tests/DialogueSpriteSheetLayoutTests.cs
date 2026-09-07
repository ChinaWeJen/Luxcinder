using Luxcinder.Functions.Features.Dialogue.UI.Avatars;
using Xunit;

namespace Luxcinder.FlowTests;

public sealed class DialogueSpriteSheetLayoutTests
{
    [Fact]
    public void RaniaSheet_UsesOnlyConfiguredFortyFrames()
    {
        int count = DialogueSpriteSheetLayout.CalculateFrameCount(798, 1548, 114, 258, 7, 40);

        Assert.Equal(40, count);
    }

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(6, 6, 0)]
    [InlineData(7, 0, 1)]
    [InlineData(39, 4, 5)]
    [InlineData(40, 0, 0)]
    public void RaniaSheet_AdvancesRowMajorAndLoops(int frame, int expectedColumn, int expectedRow)
    {
        (int column, int row) = DialogueSpriteSheetLayout.GetCell(frame, 7, 40);

        Assert.Equal(expectedColumn, column);
        Assert.Equal(expectedRow, row);
    }
}
