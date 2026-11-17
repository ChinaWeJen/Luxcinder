using Luxcinder.Content.NPCs.TownNPCs.Rania;
using Terraria;
using Terraria.ModLoader.IO;
using Xunit;

namespace Luxcinder.FlowTests;

public sealed class PurificationTests
{
    private static RaniaShimmerPurificationCondition Create()
    {
        RaniaShimmerPurificationCondition.ClearShimmerTicks();
        Main.GameUpdateCount = 0;
        Main.item = new[] { new Item { active = true, type = 42, stack = 1, shimmerWet = true } };
        return new(42);
    }

    [Fact]
    public void WorldUpdatePurifiesDroppedPendantWithoutInventoryOrPlayerQuery()
    {
        var condition = Create();
        condition.UpdateWorld();
        Main.GameUpdateCount = 180;
        condition.UpdateWorld();
        Assert.True(condition.IsAccomplished(new Player()));
        Assert.Equal(-3.5f, Main.item[0].velocity.Y);
    }

    [Fact]
    public void InspectingConditionCannotAdvancePurification()
    {
        var condition = Create();
        condition.UpdateWorld();
        Main.GameUpdateCount = 1000;
        Assert.False(condition.IsAccomplished(new Player()));
        Assert.Equal(0f, Main.item[0].velocity.Y);
    }

    [Fact]
    public void LeavingLiquidRestartsSoakTimer()
    {
        var condition = Create();
        condition.UpdateWorld();
        Main.GameUpdateCount = 90;
        Main.item[0].shimmerWet = false;
        condition.UpdateWorld();
        Main.GameUpdateCount = 200;
        Main.item[0].shimmerWet = true;
        condition.UpdateWorld();
        Assert.False(condition.IsAccomplished(new Player()));
        Main.GameUpdateCount = 380;
        condition.UpdateWorld();
        Assert.True(condition.IsAccomplished(new Player()));
    }

    [Fact]
    public void PurifiedProgressSurvivesSaveAndLoad()
    {
        var condition = Create();
        condition.UpdateWorld();
        Main.GameUpdateCount = 180;
        condition.UpdateWorld();
        var tag = new TagCompound();
        condition.Save(tag);
        var restored = new RaniaShimmerPurificationCondition(42);
        restored.Load(tag);
        Assert.True(restored.IsAccomplished(new Player()));
    }
}
