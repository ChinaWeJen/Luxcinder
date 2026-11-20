using System.Numerics;
using Luxcinder.Content.MainDialogueSystem.UI;
using Xunit;

namespace Luxcinder.FlowTests;

public sealed class DialogueElasticDragTests
{
    [Fact]
    public void Pull_ProgressivelyResistsAndReachesAHardLimit()
    {
        var drag = new DialogueElasticDrag();
        drag.Begin(100f);
        float previous = 0f, previousGain = float.PositiveInfinity;
        for (int distance = 40; distance <= 400; distance += 40)
        {
            drag.Pull(distance, 0f);
            float gain = drag.Offset.X - previous;
            Assert.InRange(gain, 0f, previousGain);
            previousGain = gain;
            previous = drag.Offset.X;
        }
        Assert.Equal(100f, drag.Offset.X);
        drag.Pull(4000f, 0f);
        Assert.Equal(100f, drag.Offset.X);
        Assert.Equal(0f, drag.Offset.Y);
    }

    [Theory]
    [InlineData(1000f, 1000f)]
    [InlineData(-1000f, 1000f)]
    [InlineData(-1000f, -1000f)]
    [InlineData(1000f, -1000f)]
    public void DiagonalPull_KeepsOneCircularLimit(float x, float y)
    {
        var drag = new DialogueElasticDrag();
        drag.Begin(100f);
        drag.Pull(x, y);
        Assert.InRange(drag.Offset.Length(), 99.99f, 100.01f);
        Assert.Equal(MathF.Sign(x), MathF.Sign(drag.Offset.X));
        Assert.Equal(MathF.Sign(y), MathF.Sign(drag.Offset.Y));
    }

    [Fact]
    public void Release_ReturnsSoftlyWithOnlyASmallRebound()
    {
        var drag = new DialogueElasticDrag();
        drag.Begin(100f);
        drag.Pull(400f, 0f);
        drag.Update(1f);
        Assert.Equal(100f, drag.Offset.X);
        drag.Release();
        drag.Update(1f / 60f);
        Assert.InRange(drag.Offset.X, 95f, 100f);
        bool rebounded = false;
        for (int i = 0; i < 120; i++)
        {
            drag.Update(1f / 60f);
            Assert.InRange(drag.Offset.X, -4f, 100f);
            rebounded |= drag.Offset.X < 0f;
        }
        Assert.True(rebounded);
        Assert.Equal(Vector2.Zero, drag.Offset);
    }

    [Fact]
    public void Return_IsIndependentOfFrameRate()
    {
        var slow = new DialogueElasticDrag();
        var fast = new DialogueElasticDrag();
        foreach (var drag in new[] { slow, fast })
        {
            drag.Begin(100f);
            drag.Pull(280f, -160f);
            drag.Release();
        }
        for (int i = 0; i < 15; i++) slow.Update(1f / 30f);
        for (int i = 0; i < 72; i++) fast.Update(1f / 144f);
        Assert.InRange(Vector2.Distance(slow.Offset, fast.Offset), 0f, 0.001f);
    }

    [Fact]
    public void RegrabDuringReturn_DoesNotSnapAndResetClearsTheOffset()
    {
        var drag = new DialogueElasticDrag();
        drag.Begin(100f);
        drag.Pull(300f, 120f);
        drag.Release();
        drag.Update(0.08f);
        Vector2 before = drag.Offset;
        drag.Begin(100f);
        drag.Pull(0f, 0f);
        Assert.InRange(Vector2.Distance(before, drag.Offset), 0f, 0.001f);
        drag.Reset();
        Assert.False(drag.IsHeld);
        Assert.Equal(Vector2.Zero, drag.Offset);
        drag.Update(1f);
        Assert.Equal(Vector2.Zero, drag.Offset);
    }
}
