using System.Reflection;
using Luxcinder.Content.NPCs.Bosses.GoddessDimLight.LinkedEntities;
using Luxcinder.Core.Physics;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Xunit;

namespace Luxcinder.BossFlight.Tests;

public sealed class FrostWormCombatTests
{
    [Fact]
    public void NativeArtLayoutProducesAFullLengthChainWithConsistentBodySpacing()
    {
        var head = Create(1f);
        Tick(head);
        Assert.Equal(64, head.NPC.width);
        Assert.Equal(90, head.NPC.height);
        Assert.Equal(0.75f, head.NPC.scale);
        Assert.True(head.NPC.behindTiles);
        NPC tail = Main.npc.Single(n => n.active && n.ModNPC is FrostBitingGiantWormTail);
        Assert.InRange(Vector2.Distance(head.NPC.Center, tail.Center), 1190f, 1210f);
        foreach (NPC segment in Main.npc.Where(n => n.active && n.ModNPC is FrostBitingGiantWormBody && n.ModNPC is not FrostBitingGiantWormTail))
        {
            Assert.Equal(56, segment.width);
            Assert.Equal(52, segment.height);
            Assert.Equal(0.75f, segment.scale);
        }
    }

    [Theory]
    [InlineData(1f, 2, 36f)]
    [InlineData(0.5f, 3, 41f)]
    [InlineData(0.2f, 4, 46f)]
    public void HealthTiersProduceTheExpectedMultiPassCombo(float health, int passes, float speed)
    {
        var head = Create(health);
        string previous = State(head);
        int launches = 0, lockedTicks = 0;
        float peak = 0f;
        bool completed = false;
        for (int tick = 0; tick < 1500; tick++)
        {
            string stateBefore = State(head);
            if (stateBefore == "SpikeWindup" && Field<bool>(head, "_aimLocked")) lockedTicks++;
            Tick(head);
            string current = State(head);
            if (current == "SpikeCharging" && previous != current)
            {
                launches++;
                Assert.True(lockedTicks >= 12, $"Warning was only {lockedTicks} ticks long.");
                lockedTicks = 0;
            }
            if (stateBefore == "SpikeCharging") peak = Math.Max(peak, head.NPC.velocity.Length());
            if (stateBefore == "SpikeCharging" && current != stateBefore)
                Assert.InRange(head.NPC.velocity.Length(), speed - 0.02f, speed + 0.02f);
            Assert.True(PhysicsMotion2D.IsFinite(head.NPC.Center));
            if (current == "SpikeDiving") { completed = true; break; }
            previous = current;
        }
        Assert.True(completed);
        Assert.Equal(passes, launches);
        Assert.InRange(peak, speed - 0.01f, speed + 0.01f);
    }

    [Fact]
    public void LockedWarningAndChargeRemainStraightWhenPlayerDodgesBehind()
    {
        var head = Create(0.2f);
        Until(head, () => State(head) == "SpikeWindup" && Field<bool>(head, "_aimLocked"));
        Vector2 direction = Field<Vector2>(head, "_chargeDirection");
        Vector2 lineOrigin = Field<Vector2>(head, "_chargeOrigin");
        float length = Field<float>(head, "_chargeLength");
        Main.player[0].Center += new Vector2(900f, -500f);
        Main.player[0].velocity = new Vector2(-18f, 8f);
        for (int i = 0; i < 12; i++)
        {
            Tick(head);
            Assert.Equal(direction, Field<Vector2>(head, "_chargeDirection"));
            Assert.Equal(length, Field<float>(head, "_chargeLength"));
        }
        Assert.Equal("SpikeCharging", State(head));
        Assert.True(Vector2.Distance(lineOrigin, Field<Vector2>(head, "_chargeOrigin")) < 0.01f);
        for (int i = 0; i < 8; i++)
        {
            Tick(head);
            float cross = head.NPC.velocity.X * direction.Y - head.NPC.velocity.Y * direction.X;
            Assert.InRange(MathF.Abs(cross), 0f, 0.001f);
        }
    }

    [Fact]
    public void HealthChangesDoNotShortenAnAlreadyTelegraphedCombo()
    {
        var head = Create(1f);
        Until(head, () => State(head) == "SpikeWindup");
        int originalDuration = Field<FrostWormAttackProfile>(head, "_profile").WindupTicks;
        head.NPC.life = (int)(head.NPC.lifeMax * 0.1f);
        for (int i = 0; i < 12; i++) Tick(head);
        FrostWormAttackProfile profile = Field<FrostWormAttackProfile>(head, "_profile");
        Assert.Equal(originalDuration, profile.WindupTicks);
        Assert.Equal(2, profile.Passes);
        Assert.Equal(36f, profile.ChargeSpeed);
    }

    [Fact]
    public void BodyContactReachesTheTailAfterTheHeadEntersAHarmlessTurn()
    {
        var head = Create(1f);
        Until(head, () => State(head) == "CrossingTurn");
        Tick(head);
        int slot = -1;
        Assert.False(head.CanHitPlayer(Main.player[0], ref slot));
        NPC tail = Main.npc.First(n => n.active && n.ModNPC is FrostBitingGiantWormTail);
        Assert.Contains(Main.npc.Where(n => n.active && n != head.NPC), n => n.ModNPC.CanHitPlayer(Main.player[0], ref slot));
        bool tailLit = false;
        bool tailCleared = false;
        for (int i = 0; i < 360 && !tailCleared; i++)
        {
            Tick(head);
            bool dangerous = tail.ModNPC.CanHitPlayer(Main.player[0], ref slot);
            tailLit |= dangerous;
            tailCleared |= tailLit && !dangerous;
        }
        Assert.True(tailLit);
        Assert.True(tailCleared);
        Assert.Equal(ImmunityCooldownID.Bosses, slot);
    }

    [Fact]
    public void SweptHeadContactUsesTheTravelSegmentAndIsDisabledDuringWarning()
    {
        var head = Create(1f);
        Until(head, () => State(head) == "SpikeCharging" && Field<int>(head, "_stateTimer") == 8);
        Vector2 from = head.NPC.Center;
        Tick(head);
        Vector2 middle = (from + head.NPC.Center) * 0.5f;
        var target = new Rectangle((int)middle.X - 1, (int)middle.Y - 1, 2, 2);
        Rectangle hitbox = Rectangle.Empty;
        int slot = -1;
        var multiplier = new MultipliableFloat();
        Assert.False(head.ModifyCollisionData(target, ref slot, ref multiplier, ref hitbox));
        Assert.Equal(target, hitbox);
        Until(head, () => State(head) == "SpikeWindup");
        Tick(head);
        target = new Rectangle((int)head.NPC.Center.X, (int)head.NPC.Center.Y, 2, 2);
        head.ModifyCollisionData(target, ref slot, ref multiplier, ref hitbox);
        Assert.Equal(Rectangle.Empty, hitbox);
    }

    [Theory]
    [InlineData("SpikeWindup", 12)]
    [InlineData("SpikeCharging", 10)]
    [InlineData("CrossingTurn", 15)]
    [InlineData("SpikeDiving", 20)]
    [InlineData("BreachLeap", 35)]
    public void JoiningSnapshotsReplayMotionAndTravelingBodyDanger(string state, int timer)
    {
        var server = Create(0.2f);
        Until(server, () => State(server) == state && Field<int>(server, "_stateTimer") == timer);
        var client = new FrostBitingGiantWormHead();
        client.SetDefaults();
        client.NPC.type = server.NPC.type; client.NPC.life = server.NPC.life;
        client.NPC.position = server.NPC.position; client.NPC.velocity = server.NPC.velocity;
        client.NPC.target = server.NPC.target; client.NPC.rotation = server.NPC.rotation;
        using var data = new MemoryStream();
        server.SendExtraAI(new BinaryWriter(data));
        Assert.True(data.Length < 4900, $"Worm snapshot is unexpectedly large: {data.Length} bytes.");
        data.Position = 0;
        client.ReceiveExtraAI(new BinaryReader(data));
        Assert.Equal(data.Length, data.Position);
        for (int i = 0; i < 5; i++)
        {
            Main.netMode = NetmodeID.Server;
            server.AI(); server.NPC.position += server.NPC.velocity;
            Main.netMode = NetmodeID.MultiplayerClient;
            client.AI(); client.NPC.position += client.NPC.velocity;
            Assert.Equal(server.NPC.Center, client.NPC.Center);
            for (int segment = 0; segment <= 25; segment++)
            {
                float distance = segment * FrostBitingGiantWormHead.BodySpacing;
                Assert.Equal(server.GetSegmentPosition(distance, out _, out bool a),
                    client.GetSegmentPosition(distance, out _, out bool b));
                Assert.Equal(a, b);
            }
        }
    }

    [Fact]
    public void MovingPlayerCombatKeepsSegmentsConnectedAndProvidesRecoveryWindows()
    {
        var head = Create(0.2f);
        int recoveries = 0;
        for (int tick = 0; tick < 3000; tick++)
        {
            Vector2 previous = Main.player[0].Center;
            Main.player[0].Center = new Vector2(2400f + MathF.Sin(tick * 0.015f) * 400f, 1300f + MathF.Sin(tick * 0.022f) * 140f);
            Main.player[0].velocity = Main.player[0].Center - previous;
            Tick(head);
            if (State(head) == "SpikeDiving") recoveries++;
            Assert.InRange(head.NPC.velocity.Length(), 0f, 100f);
            foreach (NPC segment in Main.npc.Where(n => n.active && n != head.NPC))
            {
                NPC parent = Main.npc[(int)segment.ai[1]];
                float spacing = (parent.height + segment.height) * FrostBitingGiantWormHead.ChainSpacingFactor;
                Assert.InRange(Vector2.Distance(segment.Center, parent.Center), 0f, spacing + 0.01f);
            }
        }
        Assert.True(recoveries >= 50);
    }

    [Fact]
    public void DeathImmediatelyDisablesAllContactAndEndsAfterTheDeathAnimation()
    {
        var head = Create(0.2f);
        Until(head, () => State(head) == "SpikeCharging" && Field<int>(head, "_stateTimer") == 10);
        Assert.False(head.CheckDead());
        Tick(head);
        int slot = -1;
        foreach (NPC npc in Main.npc.Where(n => n.active))
            Assert.False(npc.ModNPC.CanHitPlayer(Main.player[0], ref slot));
        for (int i = 0; i < 180; i++) Tick(head);
        Assert.False(head.NPC.active);
        Assert.Empty(Main.npc.Where(n => n.active));
    }

    [Fact]
    public void EveryManeuverPreservesAngularInertiaAndRigidBoundedJoints()
    {
        var head = Create(0.2f);
        float previousRate = 0f;
        bool checkedMotor = false;
        var visited = new HashSet<string>();
        var segmentAngles = new Dictionary<int, float>();
        for (int tick = 0; tick < 2600; tick++)
        {
            Vector2 center = head.NPC.Center;
            Tick(head);
            visited.Add(State(head));
            var turn = Field<PhysicsTurn2D>(head, "_turn");
            Assert.InRange(MathF.Abs(turn.AngularVelocity), 0f, 0.14001f);
            if (checkedMotor) Assert.InRange(MathF.Abs(turn.AngularVelocity - previousRate), 0f, 0.01201f);
            previousRate = turn.AngularVelocity;
            checkedMotor = true;
            Assert.True(Vector2.Distance(center + head.NPC.velocity, head.NPC.Center) < 0.001f);
            foreach (NPC segment in Main.npc.Where(n => n.active && n != head.NPC))
            {
                NPC parent = Main.npc[(int)segment.ai[1]];
                float length = (parent.height + segment.height) * FrostBitingGiantWormHead.ChainSpacingFactor;
                Assert.InRange(MathF.Abs(Vector2.Distance(segment.Center, parent.Center) - length), 0f, 0.002f);
                Assert.InRange(MathF.Abs(PhysicsMotion2D.WrapAngle(segment.rotation - parent.rotation)), 0f, 0.32001f);
                if (segmentAngles.TryGetValue(segment.whoAmI, out float previousAngle))
                    Assert.InRange(MathF.Abs(PhysicsMotion2D.WrapAngle(segment.rotation - previousAngle)), 0f, 0.26f);
                segmentAngles[segment.whoAmI] = segment.rotation;
            }
        }
        Assert.Contains("BreachLeap", visited);
        Assert.Contains("CrossingTurn", visited);
        Assert.Contains("SpikeDiving", visited);
    }

    [Fact]
    public void BreachActuallyLeavesTheGroundAndDiveReturnsBelowTheProbedSurface()
    {
        var head = Create(1f);
        const float ground = 1480f;
        Collision.SolidQuery = (p, w, h) => p.Y + h >= ground;
        try
        {
            Until(head, () => State(head) == "BreachLeap");
            Assert.True(head.NPC.Center.Y >= ground + 40f, $"Breach was started above the soil: {head.NPC.Center.Y}.");
            float minimumY = head.NPC.Center.Y;
            var xOffsets = new List<float>();
            float positiveTurn = 0f, negativeTurn = 0f;
            while (State(head) == "BreachLeap")
            {
                Tick(head);
                minimumY = Math.Min(minimumY, head.NPC.Center.Y);
                xOffsets.Add(head.NPC.Center.X);
                float rate = Field<PhysicsTurn2D>(head, "_turn").AngularVelocity;
                positiveTurn = Math.Max(positiveTurn, rate);
                negativeTurn = Math.Min(negativeTurn, rate);
            }
            Assert.True(minimumY < ground - 180f, $"Breach never rose above ground: {minimumY}.");
            Assert.True(xOffsets.Max() - xOffsets.Min() > 450f,
                $"Leap horizontal span={xOffsets.Max() - xOffsets.Min()}, start={Field<Vector2>(head, "_diveStart")}, end={Field<Vector2>(head, "_diveEnd")}, actual={head.NPC.Center}, minY={minimumY}.");
            Assert.True(positiveTurn > 0.01f && negativeTurn < -0.01f,
                $"Leap lacks opposing turns: {positiveTurn}, {negativeTurn}.");
            Until(head, () => State(head) == "SpikeDiving");
            while (State(head) == "SpikeDiving") Tick(head);
            Assert.True(head.NPC.Center.Y > ground + 120f, $"Dive did not reach soil depth: {head.NPC.Center.Y}.");
        }
        finally { Collision.SolidQuery = (_, _, _) => false; }
    }

    [Fact]
    public void TailWaveIsSmallAtTheNeckAndIncludesDelayedTurningRecoil()
    {
        var head = Create(1f);
        float largestTail = 0f, largestNeck = 0f, positive = 0f, negative = 0f;
        for (int i = 0; i < 800; i++)
        {
            Tick(head);
            Vector2 tail = head.GetBodyWave(FrostBitingGiantWormHead.TrailCoverage - 280f, Vector2.UnitX);
            Vector2 neck = head.GetBodyWave(FrostBitingGiantWormHead.FirstBodySpacing, Vector2.UnitX);
            largestTail = Math.Max(largestTail, tail.Length());
            largestNeck = Math.Max(largestNeck, neck.Length());
            positive = Math.Max(positive, tail.Y);
            negative = Math.Min(negative, tail.Y);
        }
        Assert.InRange(largestTail, 10f, 42.001f);
        Assert.True(largestNeck < 0.2f);
        Assert.True(positive > 4f && negative < -4f);
    }

    [Fact]
    public void BodyJointSnapshotRestoresAngularVelocityAndCollisionPose()
    {
        var head = Create(0.2f);
        Until(head, () => State(head) == "CrossingTurn" && Field<int>(head, "_stateTimer") == 18);
        NPC source = Main.npc.First(n => n.active && n.ModNPC is FrostBitingGiantWormTail);
        var received = new FrostBitingGiantWormTail();
        received.SetDefaults();
        received.NPC.type = source.type; received.NPC.position = source.position;
        Array.Copy(source.ai, received.NPC.ai, 4);
        using var data = new MemoryStream();
        source.ModNPC.SendExtraAI(new BinaryWriter(data));
        data.Position = 0;
        received.ReceiveExtraAI(new BinaryReader(data));
        for (int i = 0; i < 12; i++)
        {
            source.ModNPC.AI(); received.AI();
            Assert.Equal(source.Center, received.NPC.Center);
            Assert.Equal(source.rotation, received.NPC.rotation);
        }
    }

    private static FrostBitingGiantWormHead Create(float health)
    {
        Main.netMode = NetmodeID.SinglePlayer;
        Collision.SolidQuery = (_, _, _) => false;
        Main.rand = new Random(42);
        Main.player = Enumerable.Range(0, Main.maxPlayers).Select(i => new Player
            { active = i == 0, position = new Vector2(2000f, 1200f), width = 20, height = 42 }).ToArray();
        Main.npc = Enumerable.Range(0, Main.maxNPCs).Select(_ => new NPC { active = false }).ToArray();
        Main.projectile = Enumerable.Range(0, Main.maxProjectiles).Select(_ => new Projectile { active = false }).ToArray();
        var head = new FrostBitingGiantWormHead();
        head.NPC.type = ModContent.NPCType<FrostBitingGiantWormHead>();
        head.SetDefaults(); head.NPC.life = (int)(head.NPC.lifeMax * health);
        head.NPC.Center = Main.player[0].Center + new Vector2(400f, 350f);
        Main.npc[0] = head.NPC;
        return head;
    }

    private static void Tick(FrostBitingGiantWormHead head)
    {
        if (head.NPC.active) { head.AI(); head.NPC.position += head.NPC.velocity; }
        foreach (NPC segment in Main.npc.Where(n => n.active && n != head.NPC).ToArray())
        {
            segment.ModNPC.AI(); segment.position += segment.velocity;
        }
    }

    private static void Until(FrostBitingGiantWormHead head, Func<bool> condition)
    {
        for (int i = 0; i < 2200 && !condition(); i++) Tick(head);
        Assert.True(condition(), $"Condition not reached in {State(head)} at {Field<int>(head, "_stateTimer")} ticks.");
    }

    private static string State(FrostBitingGiantWormHead head) => Field<object>(head, "_state").ToString();
    private static T Field<T>(object instance, string name)
        => (T)instance.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(instance)!;
}
