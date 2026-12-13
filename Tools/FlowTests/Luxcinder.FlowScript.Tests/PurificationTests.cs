using Luxcinder.Content.NPCs.TownNPCs.Rania;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Xunit;

namespace Luxcinder.FlowTests;

public sealed class PurificationTests
{
    private static Item MakePendant() => new()
    {
        active = true, type = 42, stack = 1, width = 28, height = 32,
        shimmerWet = true, ModItem = new ModItem()
    };

    private static RaniaShimmerPurificationCondition Create(int mode = NetmodeID.SinglePlayer)
    {
        RaniaShimmerPurificationCondition.ClearShimmerTicks();
        Main.netMode = mode;
        Main.GameUpdateCount = 0;
        Main.item = new[] { MakePendant() };
        Main.tile = new Tile[0, 0];
        Collision.InShimmer = true;
        Collision.InWater = false;
        NetMessage.Sent.Clear();
        return new();
    }

    private static void TickFromThrough(RaniaShimmerPurificationCondition condition, ulong first, ulong last)
    {
        for (ulong tick = first; tick <= last; tick++)
        {
            Main.GameUpdateCount = tick;
            condition.UpdateWorld();
        }
    }

    [Fact]
    public void WorldUpdatePurifiesDroppedPendantWithoutInventoryOrPlayerQuery()
    {
        var condition = Create();
        TickFromThrough(condition, 0, 179);
        Assert.False(condition.IsAccomplished(new Player()));
        TickFromThrough(condition, 180, 180);
        Assert.True(condition.IsAccomplished(new Player()));
        Assert.Equal(-3.5f, Main.item[0].velocity.Y);
        Assert.Empty(NetMessage.Sent);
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
    public void MovingIntoWaterRestartsSoakEvenWithStaleShimmerFlag()
    {
        var condition = Create();
        TickFromThrough(condition, 0, 89);
        Collision.InShimmer = false;
        Collision.InWater = true;
        TickFromThrough(condition, 90, 90);
        Assert.True(Main.item[0].shimmerWet);
        Collision.InWater = false;
        Collision.InShimmer = true;
        TickFromThrough(condition, 91, 270);
        Assert.False(condition.IsAccomplished(new Player()));
        TickFromThrough(condition, 271, 271);
        Assert.True(condition.IsAccomplished(new Player()));
    }

    [Fact]
    public void MissingAnUpdateRestartsSoak()
    {
        var condition = Create();
        TickFromThrough(condition, 0, 99);
        TickFromThrough(condition, 101, 280);
        Assert.False(condition.IsAccomplished(new Player()));
        TickFromThrough(condition, 281, 281);
        Assert.True(condition.IsAccomplished(new Player()));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RecycledSlotDoesNotTransferSoak(bool resetItemInPlace)
    {
        var condition = Create();
        TickFromThrough(condition, 0, 175);

        if (resetItemInPlace)
            Main.item[0].ModItem = new ModItem();
        else
        {
            var previous = Main.item[0];
            Main.item[0] = MakePendant();
            Main.item[0].ModItem = previous.ModItem;
        }

        TickFromThrough(condition, 176, 355);
        Assert.False(condition.IsAccomplished(new Player()));
        TickFromThrough(condition, 356, 356);
        Assert.True(condition.IsAccomplished(new Player()));
    }

    [Fact]
    public void PurifiedProgressSurvivesSaveAndLoad()
    {
        var condition = Create();
        TickFromThrough(condition, 0, 180);
        var tag = new TagCompound();
        condition.Save(tag);
        var restored = new RaniaShimmerPurificationCondition();
        restored.Load(tag);
        Assert.True(restored.IsAccomplished(new Player()));
    }

    [Fact]
    public void ReloadIgnoresLegacyRuntimeItemId()
    {
        const int formerPendantType = 9142;
        var condition = Create();
        condition.Load(new TagCompound { ["ItemType"] = formerPendantType });
        Main.item[0].type = formerPendantType;
        TickFromThrough(condition, 0, 180);
        Assert.False(condition.IsAccomplished(new Player()));

        Main.item[0] = MakePendant();
        TickFromThrough(condition, 181, 361);
        Assert.True(condition.IsAccomplished(new Player()));
    }

    [Fact]
    public void ServerSynchronizesEmergedItemAndFeedbackOnlyOnce()
    {
        var condition = Create(NetmodeID.Server);
        Item pendant = Main.item[0];
        Main.tile = new Tile[48, 48];
        Main.tile[20, 20] = new Tile { LiquidAmount = 255, LiquidType = LiquidID.Shimmer };
        pendant.Center = new(320, 328);
        pendant.position.Y = 310;
        pendant.shimmerTime = 0.5f;
        TickFromThrough(condition, 0, 181);

        Assert.True(condition.IsAccomplished(new Player()));
        Assert.Equal(288f, pendant.position.Y);
        Assert.Equal(-2.4f, pendant.velocity.Y);
        Assert.False(pendant.shimmerWet);
        Assert.Equal(0f, pendant.shimmerTime);
        Assert.Equal(30, pendant.noGrabDelay);
        Assert.Equal(new[] {
            (MessageID.SyncItemsWithShimmer, 0, 0f, 0f),
            (MessageID.ShimmerActions, 0, 320f, 328f)
        }, NetMessage.Sent);
    }

    [Fact]
    public void ClientDoesNotPurifyOrMoveDroppedPendant()
    {
        var condition = Create(NetmodeID.MultiplayerClient);
        TickFromThrough(condition, 0, 181);
        Assert.False(condition.IsAccomplished(new Player()));
        Assert.Equal(0f, Main.item[0].velocity.Y);
        Assert.Empty(NetMessage.Sent);
    }
}
