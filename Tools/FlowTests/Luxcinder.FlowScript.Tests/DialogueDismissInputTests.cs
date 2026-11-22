using Luxcinder.Content.MainDialogueSystem.UI;
using Xunit;

namespace Luxcinder.FlowTests;

public sealed class DialogueDismissInputTests
{
    [Fact]
    public void OpeningGesture_WaitsForReleaseBeforeOutsidePressCanDismiss()
    {
        var input = new DialogueDismissInput();
        Assert.False(input.Update(true, true, false));
        Assert.False(input.Update(true, true, false));
        Assert.False(input.Update(false, true, false));
        Assert.True(input.Update(true, true, false));
        Assert.False(input.Update(true, true, false));
    }

    [Fact]
    public void DragFromInside_CanEndOutsideWithoutDismissing()
    {
        var input = new DialogueDismissInput();
        Assert.False(input.Update(false, true, true));
        Assert.False(input.Update(true, true, true));
        Assert.False(input.Update(true, true, false));
        Assert.False(input.Update(false, true, false));
        Assert.True(input.Update(true, true, false));
    }

    [Fact]
    public void FocusReturn_DoesNotTreatHeldMouseAsAnOutsideClick()
    {
        var input = new DialogueDismissInput();
        Assert.False(input.Update(false, true, false));
        Assert.False(input.Update(false, false, false));
        Assert.False(input.Update(true, true, false));
        Assert.False(input.Update(false, true, false));
        Assert.True(input.Update(true, true, false));
    }

    [Fact]
    public void Reopening_ResetsTheOpeningGestureGuard()
    {
        var input = new DialogueDismissInput();
        input.Update(false, true, false);
        Assert.True(input.Update(true, true, false));
        input.Reset();
        Assert.False(input.Update(true, true, false));
        Assert.False(input.Update(false, true, true));
        Assert.False(input.Update(true, true, true));
    }
}
