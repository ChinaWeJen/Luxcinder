using System.Reflection;
using Luxcinder.Content.NPCs.Bosses.GoddessDimLight.LinkedEntities;
using Luxcinder.Content.Projectiles.Bosses;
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
        Assert.InRange(Vector2.Distance(head.NPC.Center, tail.Center), 3210f, 3235f);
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
        for (int tick = 0; tick < 4000; tick++)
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
    [InlineData("FrostOrbit", 250)]
    [InlineData("FrostSkyStrike", 50)]
    [InlineData("FrostSkyStrike", 70)]
    public void JoiningSnapshotsReplayMotionAndTravelingBodyDanger(string state, int timer)
    {
        var server = Create(0.2f);
        if (state is "FrostOrbit" or "FrostSkyStrike")
            server.EnableLegacySkillsForTesting();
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
            for (int segment = 0; segment <= FrostBitingGiantWormHead.BodySegmentCountValue + 1; segment++)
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
        for (int tick = 0; tick < 5200; tick++)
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
        var head = CreateLegacy(0.2f);
        float previousRate = 0f;
        bool checkedMotor = false;
        var visited = new HashSet<string>();
        var segmentAngles = new Dictionary<int, float>();
        for (int tick = 0; tick < 4800; tick++)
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
        Assert.Contains("FrostOrbit", visited);
        Assert.Contains("FrostSkyStrike", visited);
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

    [Fact]
    public void OpeningFrostOrbitEncirclesAtShrinkingRadiiAndFiresPortalVolleys()
    {
        var head = CreateLegacy(1f);
        Vector2 center = Main.player[0].Center;
        var spawnTicks = new Dictionary<int, int>();
        var spawnOrigins = new Dictionary<int, Vector2>();
        var segmentIds = new Dictionary<int, int>();
        var launchTicks = new Dictionary<int, int>();
        var launchVelocities = new Dictionary<int, Vector2>();
        var launchOrigins = new Dictionary<int, Vector2>();
        var portalSpawns = new List<(int Tick, Vector2 Center, float Mode, float Side, int Width)>();
        var knownPortals = new HashSet<int>();
        var radii = new Dictionary<int, float>();
        var speeds = new Dictionary<int, float>();
        int ticks = 0;
        bool entered = false;
        while (ticks < 1200)
        {
            var centersBeforeTick = Main.npc.Where(n => n != null && n.active)
                .ToDictionary(n => n.whoAmI, n => n.Center);
            Tick(head);
            ticks++;
            string state = State(head);
            if (state == "FrostOrbit")
            {
                entered = true;
                int timer = Field<int>(head, "_stateTimer");
                radii[timer] = Vector2.Distance(head.NPC.Center, center);
                if (timer == 150 || timer == 330 || timer == 540)
                    speeds[timer] = head.NPC.velocity.Length();
            }
            foreach (Projectile portal in Main.projectile.Where(p => p != null && p.active
                && p.ModProjectile is Luxcinder.Content.Projectiles.Mission.IceRiftPortalFx))
            {
                if (!knownPortals.Add(portal.identity))
                    continue;
                portalSpawns.Add((ticks, portal.Center, portal.ai[0], portal.ai[1], portal.width));
            }
            foreach (Projectile projectile in Main.projectile.Where(p => p != null && p.active && p.ModProjectile is FrostWormIceSpike))
            {
                int id = projectile.identity;
                if (!spawnTicks.ContainsKey(id))
                {
                    spawnTicks[id] = ticks;
                    spawnOrigins[id] = projectile.Center;
                    int matchedSegment = -1;
                    foreach (var entry in centersBeforeTick)
                    {
                        NPC candidate = Main.npc[entry.Key];
                        if (candidate == null || !candidate.active || candidate.realLife != head.NPC.whoAmI)
                            continue;
                        if (candidate.type != ModContent.NPCType<FrostBitingGiantWormBody>()
                            && candidate.type != ModContent.NPCType<FrostBitingGiantWormTail>())
                            continue;
                        Vector2 candidateOutward = (entry.Value - center).SafeNormalize(Vector2.UnitY);
                        Vector2 candidatePortal = entry.Value
                            + candidateOutward * FrostBitingGiantWormHead.FrostOrbitPortalOffset;
                        if (Vector2.Distance(projectile.Center, candidatePortal) < 0.01f)
                            matchedSegment = entry.Key;
                    }
                    Assert.InRange(matchedSegment, 0, Main.maxNPCs - 1);
                    segmentIds[id] = matchedSegment;
                    NPC segment = Main.npc[matchedSegment];
                    Assert.True(segment.active);
                    Assert.Equal(head.NPC.whoAmI, segment.realLife);
                    Vector2 segmentBefore = centersBeforeTick[matchedSegment];
                    Vector2 outward = (segmentBefore - center).SafeNormalize(Vector2.UnitY);
                    Vector2 expectedPortal = segmentBefore
                        + outward * FrostBitingGiantWormHead.FrostOrbitPortalOffset;
                    Assert.True(Vector2.Distance(projectile.Center, expectedPortal) < 0.01f);
                    Assert.True(Vector2.Distance(projectile.Center, center)
                        > Vector2.Distance(segmentBefore, center) + FrostBitingGiantWormHead.FrostOrbitPortalOffset - 0.01f);
                    Vector2 expectedAim = (center - projectile.Center).SafeNormalize(Vector2.UnitX);
                    Assert.True(Vector2.Dot(expectedAim, projectile.ai[1].ToRotationVector2()) > 0.999f);
                    Assert.Equal(Vector2.Distance(projectile.Center, center), projectile.ai[2], 2);
                    Assert.Equal(Vector2.Zero, projectile.velocity);
                    Assert.False(projectile.ModProjectile.CanDamage() ?? true);
                }
                if (!launchTicks.ContainsKey(id) && projectile.velocity.LengthSquared() > 0.01f)
                {
                    launchTicks[id] = ticks;
                    launchVelocities[id] = projectile.velocity;
                    launchOrigins[id] = projectile.Center - projectile.velocity;
                    Assert.True(projectile.ModProjectile.CanDamage() ?? false);
                    Assert.True(Vector2.Distance(launchOrigins[id], spawnOrigins[id]) < 0.01f);
                }
                else if (!launchTicks.ContainsKey(id))
                {
                    Assert.Equal(Vector2.Zero, projectile.velocity);
                    Assert.True(Vector2.Distance(projectile.Center, spawnOrigins[id]) < 0.01f);
                    Assert.False(projectile.ModProjectile.CanDamage() ?? true);
                }
            }
            if (entered && state != "FrostOrbit")
                break;
        }

        Assert.True(entered);
        Assert.Equal(FrostBitingGiantWormHead.FrostOrbitDurationTicks, ticks);
        Assert.Equal("FrostSkyStrike", State(head));
        Assert.InRange(radii[90], 615f, 665f);
        Assert.InRange(radii[270], 535f, 585f);
        Assert.InRange(radii[540], 455f, 505f);
        Assert.InRange(speeds[150], 29.5f, 30.5f);
        Assert.InRange(speeds[330], 31.5f, 32.5f);
        Assert.InRange(speeds[540], 33.5f, 34.5f);
        Assert.True(FrostBitingGiantWormHead.GetFrostOrbitSpeed(180)
            > FrostBitingGiantWormHead.GetFrostOrbitSpeed(0));
        Assert.True(FrostBitingGiantWormHead.GetFrostOrbitSpeed(360)
            > FrostBitingGiantWormHead.GetFrostOrbitSpeed(180));
        Assert.Equal(30, FrostWormIceSpike.WarningTicks);
        Assert.Equal(48f, FrostWormIceSpike.Speed);
        Assert.Equal(spawnTicks.Count, launchTicks.Count);
        Assert.Equal(spawnTicks.Count * 2, portalSpawns.Count);

        var volleys = spawnTicks.GroupBy(pair => pair.Value).OrderBy(g => g.Key).ToList();
        Assert.Equal(new[] { 120, 300, 480 }, volleys.Select(g => g.Key).ToArray());
        foreach (var volley in volleys)
        {
            Assert.InRange(volley.Count(), FrostWormVolleyPattern.MinSpikeCount, FrostWormVolleyPattern.MaxSpikeCount);
            var firingSegments = new HashSet<int>();
            foreach (var entry in volley)
            {
                int id = entry.Key;
                Assert.True(firingSegments.Add(segmentIds[id]), "The same body segment fired twice in one volley.");
                Assert.Equal(FrostWormIceSpike.WarningTicks, launchTicks[id] - spawnTicks[id]);
                Vector2 toPlayer = (center - launchOrigins[id]).SafeNormalize(Vector2.UnitX);
                Vector2 velocity = launchVelocities[id];
                Assert.InRange(velocity.Length(), FrostWormIceSpike.Speed - 0.01f, FrostWormIceSpike.Speed + 0.01f);
                Assert.True(Vector2.Dot(toPlayer, velocity.SafeNormalize(Vector2.UnitX)) > 0.999f);
                var portals = portalSpawns.Where(portal => portal.Tick == spawnTicks[id]
                    && Vector2.Distance(portal.Center, spawnOrigins[id]) < 0.01f).ToList();
                Assert.Equal(2, portals.Count);
                Assert.Equal(new[] { 0f, 1f }, portals.Select(portal => portal.Side).OrderBy(side => side).ToArray());
                Assert.All(portals, portal =>
                {
                    Assert.Equal(0f, portal.Mode);
                    Assert.Equal((int)FrostBitingGiantWormHead.FrostOrbitPortalDiameter, portal.Width);
                });
            }
            float[] angles = volley.Select(entry => (spawnOrigins[entry.Key] - center).ToRotation()).ToArray();
            Array.Sort(angles);
            int largeGaps = 0;
            for (int i = 0; i < angles.Length; i++)
            {
                float next = i + 1 < angles.Length ? angles[i + 1] : angles[0] + MathHelper.TwoPi;
                float gapDegrees = MathHelper.WrapAngle(next - angles[i]) * (180f / MathF.PI);
                Assert.InRange(gapDegrees, 0f, FrostWormVolleyPattern.MaxDodgeAngleDegrees + 0.01f);
                if (gapDegrees >= FrostWormVolleyPattern.BigDodgeAngleDegrees - 0.01f)
                    largeGaps++;
            }
            Assert.InRange(largeGaps, 0, 1);
        }
    }

    [Fact]
    public void IceSpikesLockAimAtSpawnAndDoNotTrackMovingPlayer()
    {
        var head = CreateLegacy(1f);
        Vector2 targetAtSpawn = Main.player[0].Center;
        int guard = 0;
        while (guard++ < 220 && !Main.projectile.Any(p => p != null && p.active && p.ModProjectile is FrostWormIceSpike))
            Tick(head);
        var initialSpikes = Main.projectile
            .Where(p => p != null && p.active && p.ModProjectile is FrostWormIceSpike).ToList();
        Assert.NotEmpty(initialSpikes);
        var lockedAngles = new Dictionary<int, float>();
        var lockedLengths = new Dictionary<int, float>();
        var lockedOrigins = new Dictionary<int, Vector2>();
        foreach (Projectile spike in initialSpikes)
        {
            int id = spike.identity;
            lockedAngles[id] = spike.ai[1];
            lockedLengths[id] = spike.ai[2];
            lockedOrigins[id] = spike.Center;
            Vector2 expectedAim = (targetAtSpawn - spike.Center).SafeNormalize(Vector2.UnitX);
            Assert.True(Vector2.Dot(expectedAim, spike.ai[1].ToRotationVector2()) > 0.999f);
            Assert.Equal(Vector2.Zero, spike.velocity);
        }

        // Move the player far away during the 0.5s warning; the locked rays must not follow.
        Vector2 movedTarget = targetAtSpawn + new Vector2(900f, 0f);
        Main.player[0].Center = movedTarget;
        Main.player[0].velocity = Vector2.Zero;
        Assert.Contains(lockedOrigins.Values, origin =>
            MathF.Abs(MathHelper.WrapAngle(lockedAngles[initialSpikes.First(s => s.Center == origin).identity]
                - (movedTarget - origin).ToRotation())) > 0.1f);

        var launched = new HashSet<int>();
        for (int tick = 0; tick < 45 && launched.Count < lockedAngles.Count; tick++)
        {
            Tick(head);
            foreach (Projectile spike in Main.projectile
                .Where(p => p != null && p.active && p.ModProjectile is FrostWormIceSpike))
            {
                int id = spike.identity;
                if (!lockedAngles.ContainsKey(id))
                    continue;
                Assert.Equal(lockedAngles[id], spike.ai[1]);
                Assert.Equal(lockedLengths[id], spike.ai[2]);
                if (spike.velocity.LengthSquared() > 0.01f)
                {
                    launched.Add(id);
                    Vector2 lockedDirection = lockedAngles[id].ToRotationVector2();
                    Assert.True(Vector2.Dot(lockedDirection, spike.velocity.SafeNormalize(Vector2.UnitX)) > 0.9999f);
                }
                else
                {
                    Assert.Equal(lockedOrigins[id], spike.Center);
                }
            }
        }
        Assert.Equal(lockedAngles.Count, launched.Count);
    }

    [Fact]
    public void FrostOrbitStaysCenteredOnSnapshotAfterPlayerMoves()
    {
        var head = CreateLegacy(1f);
        Until(head, () => State(head) == "FrostOrbit");
        Player player = Main.player[0];
        Vector2 snapshot = Field<Vector2>(head, "_frostOrbitCenter");
        Vector2 playerStart = player.Center;
        Assert.Equal(playerStart, snapshot);
        for (int i = 0; i < 150; i++)
        {
            Vector2 previous = player.Center;
            player.Center += new Vector2(10f, -2f);
            player.velocity = player.Center - previous;
            Tick(head);
            Assert.Equal(snapshot, Field<Vector2>(head, "_frostOrbitCenter"));
        }
        Assert.True(Vector2.Distance(player.Center, playerStart) > 1000f);
        Assert.InRange(Vector2.Distance(head.NPC.Center, snapshot), 615f, 665f);
        Assert.True(Vector2.Distance(head.NPC.Center, player.Center) > 700f,
            "The orbit kept following the moving player instead of circling the snapshot.");
    }

    [Fact]
    public void FrostSkyStrikeUsesIceRiftPortalsHorizontalChargeAndLightningZones()
    {
        var head = CreateLegacy(1f);
        Until(head, () => State(head) == "FrostSkyStrike");
        Vector2 playerCenter = Main.player[0].Center;
        Vector2 outPortal = FrostBitingGiantWormHead.ComputeFrostSkyPortalOut(playerCenter, Main.screenPosition);
        Vector2 inPortal = playerCenter + new Vector2(
            FrostBitingGiantWormHead.FrostSkyPortalInOffsetX,
            0f);
        float corridor = FrostBitingGiantWormHead.MeasureFrostSkyCorridorLength(inPortal, inPortal.Y);
        Assert.Equal(FrostBitingGiantWormHead.FrostSkyCorridorMaxTiles * FrostBitingGiantWormHead.FrostSkyCorridorTileSize, corridor);
        int chargeTicks = FrostBitingGiantWormHead.GetFrostSkyChargeTicks(corridor);
        float chargeTravel = FrostBitingGiantWormHead.GetFrostSkyChargeTravel(corridor);
        int flyStart = 0, entryEnd = 0, chargeStart = 0, chargeWarningStart = 0, chargeEnd = 0;
        int round2Tick = 0, round2LastTick = 0, round3Warning = 0, round4Warning = 0, duration = 0;
        int round1Columns = FrostBitingGiantWormHead.GetFrostSkyZoneColumnCount(chargeTravel);
        int round2Columns = FrostBitingGiantWormHead.GetFrostSkyOppositeZoneColumnCount(chargeTravel);
        int round3Columns = FrostBitingGiantWormHead.GetFrostSkySweepColumnCount(chargeTravel);
        int round4Columns = FrostBitingGiantWormHead.GetFrostSkyOppositeSweepColumnCount(chargeTravel);
        Vector2 endPortal = inPortal + new Vector2(-chargeTravel, 0f);
        var portalSpawns = new List<(int Timer, Vector2 Center, float Mode, float Side, int Width)>();
        var knownPortals = new HashSet<int>();
        var zoneSpawnTimer = new Dictionary<int, int>();
        var zoneActiveStart = new Dictionary<int, int>();
        var zoneActiveEnd = new Dictionary<int, int>();
        var zoneCenters = new Dictionary<int, Vector2>();
        var zoneSizes = new Dictionary<int, float>();
        var zoneDamages = new Dictionary<int, int>();
        float flyEndDistance = float.MaxValue;
        float hiddenEndDistance = float.MaxValue;
        float emergenceX = float.MaxValue;
        float chargeX = float.MaxValue;
        float chargeEndX = float.MaxValue;
        bool sawEntryFading = false, sawEntryVisible = false, sawEntryHidden = false;
        bool sawChargeVisible = false, sawChargeHidden = false;
        Vector2 lastFlyVelocity = Vector2.Zero;
        int skyTicks = 0;
        while (skyTicks < 3000)
        {
            Tick(head);
            skyTicks++;
            if (State(head) != "FrostSkyStrike")
                break;
            int timer = Field<int>(head, "_stateTimer");
            int detectedFlyStart = Field<int>(head, "_skyFlyStartTick");
            if (flyStart <= 0 && detectedFlyStart > 0)
            {
                flyStart = detectedFlyStart;
                entryEnd = flyStart + FrostBitingGiantWormHead.FrostSkyFlyTicks - 1
                    + FrostBitingGiantWormHead.FrostSkyEntryTicks;
                chargeStart = entryEnd + FrostBitingGiantWormHead.FrostSkyHiddenTicks + 1;
                chargeWarningStart = chargeStart - FrostBitingGiantWormHead.FrostSkyChargeWarningTicks;
                chargeEnd = chargeStart + chargeTicks - 1;
                round2Tick = FrostBitingGiantWormHead.GetFrostSkySecondRoundTick(chargeStart, round1Columns);
                round2LastTick = FrostBitingGiantWormHead.GetFrostSkyRound2LastSpawnTick(round2Tick, round2Columns);
                round3Warning = FrostBitingGiantWormHead.GetFrostSkyRound3WarningStartTick(round2LastTick);
                round4Warning = FrostBitingGiantWormHead.GetFrostSkyRound4WarningStartTick(round3Warning);
                duration = FrostBitingGiantWormHead.GetFrostSkyStrikeDurationTick(round4Warning);
                Assert.True(chargeTicks > 40);
                Assert.True(duration > 472);
                Assert.True(flyStart > 1, "The default orbit finish should miss the top-left portal first.");
            }
            int flyEnd = flyStart > 0
                ? flyStart + FrostBitingGiantWormHead.FrostSkyFlyTicks - 1
                : int.MaxValue;
            if (timer == flyEnd)
                flyEndDistance = Vector2.Distance(head.NPC.Center, outPortal);
            if (flyStart <= 0)
            {
                Assert.Equal(0, head.NPC.alpha);
                Assert.False(Field<bool>(head, "_headContact"));
                Assert.InRange(Vector2.Distance(head.NPC.Center, playerCenter), 380f, 580f);
            }
            else if (timer <= flyEnd)
            {
                Assert.Equal(0, head.NPC.alpha);
                if (timer == flyStart)
                {
                    Assert.True(Main.projectile.Any(p => p != null && p.active
                        && p.ModProjectile is Luxcinder.Content.Projectiles.Mission.IceRiftPortalFx
                        && Vector2.Distance(p.Center, outPortal) < 0.01f),
                        "The departure portal must stay open through the extra orbit lap.");
                }
            }
            else if (timer <= entryEnd)
            {
                Assert.Equal(255, head.NPC.alpha);
                Vector2 entryDirection = Field<Vector2>(head, "_skyEntryDirection");
                Assert.True(Vector2.Dot(entryDirection,
                    head.NPC.velocity.SafeNormalize(Vector2.UnitY)) > 0.9999f);
                Assert.InRange(head.NPC.velocity.Length(), FrostBitingGiantWormHead.FrostSkyEntrySpeed - 0.01f,
                    FrostBitingGiantWormHead.FrostSkyEntrySpeed + 0.01f);
                if (timer == flyEnd + 1)
                {
                    Assert.True(lastFlyVelocity.LengthSquared() > 0.01f);
                    Assert.True(Vector2.Dot(lastFlyVelocity.SafeNormalize(Vector2.UnitY), entryDirection) > 0.99f,
                        "Portal entry snapped to a new direction instead of continuing the incoming flight.");
                }
                if (timer == entryEnd)
                    Assert.All(BodySegments(head), segment => Assert.InRange(segment.Opacity, 0f, 0.02f));
                sawEntryFading |= BodySegments(head).Any(segment => segment.Opacity > 0.05f && segment.Opacity < 0.95f);
                sawEntryVisible |= BodySegments(head).Any(segment => segment.Opacity > 0.9f);
                sawEntryHidden |= BodySegments(head).Any(segment => segment.Opacity <= 0.01f);
            }
            if (flyStart > 0 && timer <= flyStart + FrostBitingGiantWormHead.FrostSkyFlyTicks - 1)
                lastFlyVelocity = head.NPC.velocity;
            foreach (Projectile portal in Main.projectile.Where(p => p != null && p.active
                && p.ModProjectile is Luxcinder.Content.Projectiles.Mission.IceRiftPortalFx))
            {
                if (!knownPortals.Add(portal.identity))
                    continue;
                portalSpawns.Add((timer, portal.Center, portal.ai[0], portal.ai[1], portal.width));
            }
            if (flyStart > 0 && timer > entryEnd && timer < chargeStart)
            {
                Assert.Equal(255, head.NPC.alpha);
                Assert.InRange(head.NPC.velocity.Length(), 0f, 100f);
                Assert.All(BodySegments(head), segment => Assert.InRange(segment.Opacity, 0f, 0.02f));
                if (timer == chargeStart - 1)
                    hiddenEndDistance = Vector2.Distance(head.NPC.Center, inPortal);
            }
            else if (flyStart > 0 && timer >= chargeStart && timer <= chargeEnd)
            {
                if (timer == chargeStart)
                {
                    Assert.InRange(Field<float>(head, "_skyCorridorLength"), corridor - 0.01f, corridor + 0.01f);
                }
                int enterStart = chargeEnd - FrostBitingGiantWormHead.FrostSkyPortalEnterTicks + 1;
                if (timer < enterStart)
                    Assert.Equal(0, head.NPC.alpha);
                else
                    Assert.True(head.NPC.alpha > 0);
                if (timer == chargeEnd)
                {
                    Assert.Equal(255, head.NPC.alpha);
                    chargeEndX = head.NPC.Center.X;
                    Assert.All(BodySegments(head), segment => Assert.InRange(segment.Opacity, 0f, 0.02f));
                }
                Assert.True(Field<bool>(head, "_headContact"));
                Assert.InRange(head.NPC.velocity.X, -47f, -1f);
                Assert.InRange(MathF.Abs(head.NPC.velocity.Y), 0f, 0.01f);
                if (timer == chargeStart)
                    emergenceX = head.NPC.Center.X;
                Assert.True(head.NPC.Center.X < chargeX);
                chargeX = head.NPC.Center.X;
                if (timer >= chargeStart + 12)
                {
                    sawChargeVisible |= BodySegments(head).Any(segment => segment.Opacity > 0.9f);
                    sawChargeHidden |= BodySegments(head).Any(segment => segment.Opacity <= 0.01f);
                }
            }
            else if (flyStart > 0 && timer > chargeEnd)
            {
                Assert.False(Field<bool>(head, "_headContact"));
                Assert.Equal(255, head.NPC.alpha);
                Assert.InRange(head.NPC.velocity.Length(), 0f, 100f);
                Assert.All(BodySegments(head), segment => Assert.InRange(segment.Opacity, 0f, 0.02f));
            }

            var live = new HashSet<int>();
            foreach (Projectile projectile in Main.projectile.Where(p => p != null && p.active && p.ModProjectile is FrostSkyLightning))
            {
                int id = projectile.identity;
                live.Add(id);
                if (!zoneSpawnTimer.ContainsKey(id))
                {
                    zoneSpawnTimer[id] = timer;
                    zoneCenters[id] = projectile.Center;
                    zoneSizes[id] = projectile.ai[1];
                    zoneDamages[id] = projectile.damage;
                    Assert.Equal(Vector2.Zero, projectile.velocity);
                }
                bool striking = projectile.ModProjectile.CanDamage() == true;
                if (striking && !zoneActiveStart.ContainsKey(id))
                {
                    zoneActiveStart[id] = timer;
                    Assert.Equal(zoneCenters[id], projectile.Center);
                }
                if (!zoneActiveStart.ContainsKey(id))
                    Assert.False(striking);
                else
                    Assert.True(striking);
            }
            foreach (int id in zoneActiveStart.Keys.Where(id => !zoneActiveEnd.ContainsKey(id) && !live.Contains(id)).ToArray())
                zoneActiveEnd[id] = timer;
        }

        Assert.Equal("Burrowing", State(head));
        Assert.Equal(0, head.NPC.alpha);
        Assert.Equal(duration, skyTicks);
        Assert.True(flyEndDistance < 120f, $"The worm was still {flyEndDistance:F0} px from the departure portal.");
        Assert.True(hiddenEndDistance < 1f, $"Hidden travel stopped {hiddenEndDistance:F2} px from the arrival portal.");
        Assert.InRange(emergenceX, inPortal.X - 20f, inPortal.X);
        Assert.True(MathF.Abs(chargeEndX - endPortal.X) < 1f,
            $"Charge ended at x={chargeEndX:F1}, exit portal is at x={endPortal.X:F1}, drift={chargeEndX - endPortal.X:F2}.");
        Assert.True(sawEntryVisible && sawEntryFading && sawEntryHidden,
            $"Entry portal opacity missing: visible={sawEntryVisible}, fading={sawEntryFading}, hidden={sawEntryHidden}.");
        Assert.True(sawChargeVisible && sawChargeHidden,
            $"Exit/charge portal opacity missing: visible={sawChargeVisible}, hidden={sawChargeHidden}.");
        Assert.All(BodySegments(head), segment => Assert.InRange(segment.Opacity, 0.9f, 1f));
        Assert.Equal(6, portalSpawns.Count);
        var departurePortals = portalSpawns.Where(p => p.Timer == 1).ToList();
        var arrivalPortals = portalSpawns
            .Where(p => p.Timer == chargeWarningStart
                && Vector2.Distance(p.Center, inPortal) < 0.01f).ToList();
        var endPortals = portalSpawns
            .Where(p => p.Timer == chargeStart
                && Vector2.Distance(p.Center, endPortal) < 0.01f).ToList();
        Assert.Equal(2, departurePortals.Count);
        Assert.Equal(2, arrivalPortals.Count);
        Assert.Equal(2, endPortals.Count);
        foreach (var portal in departurePortals)
        {
            Assert.True(Vector2.Distance(portal.Center, outPortal) < 0.01f);
            Assert.Equal(0f, portal.Mode);
            Assert.Equal((int)FrostBitingGiantWormHead.FrostSkyPortalDiameter, portal.Width);
        }
        foreach (var portal in arrivalPortals.Concat(endPortals))
        {
            Assert.Equal(0f, portal.Mode);
            Assert.Equal((int)FrostBitingGiantWormHead.FrostSkyPortalDiameter, portal.Width);
        }
        Assert.Equal(new[] { 0f, 1f }, departurePortals.Select(p => p.Side).OrderBy(s => s).ToArray());
        Assert.Equal(new[] { 0f, 1f }, arrivalPortals.Select(p => p.Side).OrderBy(s => s).ToArray());
        Assert.Equal(new[] { 0f, 1f }, endPortals.Select(p => p.Side).OrderBy(s => s).ToArray());

        Assert.Equal(round1Columns + round2Columns + round3Columns + round4Columns, zoneSpawnTimer.Count);
        var roundOne = zoneSpawnTimer.Where(pair => zoneSizes[pair.Key] == FrostBitingGiantWormHead.FrostSkyZoneCellSize
            && pair.Value < round2Tick).ToList();
        var roundTwo = zoneSpawnTimer.Where(pair => zoneSizes[pair.Key] == FrostBitingGiantWormHead.FrostSkyZoneCellSize
            && pair.Value >= round2Tick).ToList();
        bool MatchesSweepColumn(float x, float phase)
        {
            float offset = inPortal.X - FrostBitingGiantWormHead.FrostSkySweepCellSize * 0.5f - phase - x;
            float k = offset / FrostBitingGiantWormHead.FrostSkySweepPitch;
            return MathF.Abs(k - MathF.Round(k)) < 0.01f;
        }
        var roundThree = zoneSpawnTimer.Where(pair => zoneSizes[pair.Key] == FrostBitingGiantWormHead.FrostSkySweepCellSize
            && MatchesSweepColumn(zoneCenters[pair.Key].X, 0f)).ToList();
        var roundFour = zoneSpawnTimer.Where(pair => zoneSizes[pair.Key] == FrostBitingGiantWormHead.FrostSkySweepCellSize
            && MatchesSweepColumn(zoneCenters[pair.Key].X, FrostBitingGiantWormHead.FrostSkySweepPitch * 0.5f)).ToList();
        Assert.Equal(round1Columns, roundOne.Count);
        Assert.Equal(round2Columns, roundTwo.Count);
        Assert.Equal(round3Columns, roundThree.Count);
        Assert.Equal(round4Columns, roundFour.Count);
        Assert.Equal(5, FrostBitingGiantWormHead.FrostSkyZoneSequenceIntervalTicks);
        Assert.Equal(30, FrostBitingGiantWormHead.FrostSkyRound12WarningTicks);
        Assert.Equal(FrostBitingGiantWormHead.FrostSkyZoneSequenceIntervalTicks,
            FrostBitingGiantWormHead.FrostSkyRound2DelayAfterRound1);
        Assert.Equal(15, FrostBitingGiantWormHead.FrostSkyRound2ToRound3GapTicks);
        Assert.Equal(18, FrostBitingGiantWormHead.FrostSkyRound4DelayAfterRound3);
        var firstRoundZones = roundOne.OrderBy(pair => pair.Value).Select(pair => pair.Key).ToList();
        for (int column = 0; column < firstRoundZones.Count; column++)
        {
            int id = firstRoundZones[column];
            Assert.Equal(chargeStart + column * FrostBitingGiantWormHead.FrostSkyZoneSequenceIntervalTicks,
                zoneSpawnTimer[id]);
            Vector2 expectedCenter = new Vector2(
                inPortal.X - FrostBitingGiantWormHead.FrostSkyZoneCellSize * 0.5f
                    - column * FrostBitingGiantWormHead.FrostSkyZonePitch,
                inPortal.Y);
            Assert.True(Vector2.Distance(zoneCenters[id], expectedCenter) < 0.01f);
            Assert.False(roundTwo.Any(entry => Vector2.Distance(zoneCenters[entry.Key], expectedCenter) < 0.01f));
            if (column > 0)
            {
                Assert.True(zoneCenters[id].X < zoneCenters[firstRoundZones[column - 1]].X,
                    "Round 1 [!] warnings must appear from right to left.");
            }
        }
        Assert.Equal(zoneSpawnTimer[firstRoundZones[^1]] + FrostBitingGiantWormHead.FrostSkyRound2DelayAfterRound1,
            roundTwo.Min(entry => entry.Value));
        Assert.Equal(zoneSpawnTimer[firstRoundZones[^1]] + FrostBitingGiantWormHead.FrostSkyRound12WarningTicks
                + FrostBitingGiantWormHead.FrostSkyZoneSequenceIntervalTicks,
            roundTwo.Min(entry => entry.Value) + FrostBitingGiantWormHead.FrostSkyRound12WarningTicks);
        var secondRoundZones = roundTwo.OrderBy(entry => zoneCenters[entry.Key].X).Select(entry => entry.Key).ToList();
        for (int order = 0; order < secondRoundZones.Count; order++)
        {
            int id = secondRoundZones[order];
            int column = round2Columns - 1 - order;
            Vector2 expectedCenter = new Vector2(
                inPortal.X - FrostBitingGiantWormHead.FrostSkyZoneCellSize * 0.5f
                    - FrostBitingGiantWormHead.FrostSkyZonePitch * 0.5f
                    - column * FrostBitingGiantWormHead.FrostSkyZonePitch,
                inPortal.Y);
            Assert.True(Vector2.Distance(zoneCenters[id], expectedCenter) < 0.01f);
            Assert.Equal(round2Tick + order * FrostBitingGiantWormHead.FrostSkyZoneSequenceIntervalTicks,
                zoneSpawnTimer[id]);
            if (order > 0)
            {
                Assert.True(zoneCenters[id].X > zoneCenters[secondRoundZones[order - 1]].X,
                    "Round 2 [!] warnings must appear from left to right.");
            }
        }
        void AssertSweepRound(List<KeyValuePair<int, int>> rawEntries, int warningStartTick, int columns, bool opposite)
        {
            var expectedColumns = Enumerable.Range(0, columns).ToList();
            if (opposite)
                expectedColumns.Reverse();
            int firstStrike = int.MaxValue;
            int lastActiveEnd = 0;
            float previousCenterX = opposite ? float.MinValue : float.MaxValue;
            for (int order = 0; order < expectedColumns.Count; order++)
            {
                int column = expectedColumns[order];
                float size = FrostBitingGiantWormHead.FrostSkySweepCellSize;
                float pitch = FrostBitingGiantWormHead.FrostSkySweepPitch;
                float x = inPortal.X - size * 0.5f - (opposite ? pitch * 0.5f : 0f) - column * pitch;
                Vector2 center = new(x, inPortal.Y);
                int id = rawEntries.First(entry => Vector2.Distance(zoneCenters[entry.Key], center) < 0.01f).Key;
                Assert.Equal(warningStartTick + FrostBitingGiantWormHead.GetFrostSkySweepStrikeOffset(order, columns),
                    zoneSpawnTimer[id]);
                Assert.Equal(inPortal.Y, zoneCenters[id].Y, 2);
                if (opposite)
                {
                    Assert.True(center.X > previousCenterX || order == 0, "Round 4 must sweep left to right.");
                    previousCenterX = center.X;
                }
                else
                {
                    Assert.True(center.X < previousCenterX || order == 0, "Round 3 must sweep right to left.");
                    previousCenterX = center.X;
                }
                firstStrike = Math.Min(firstStrike, zoneActiveStart[id]);
                lastActiveEnd = Math.Max(lastActiveEnd, zoneActiveEnd[id]);
            }
            Assert.True(lastActiveEnd - firstStrike <= 30,
                $"Sweep took {lastActiveEnd - firstStrike} ticks, expected within 0.5 seconds.");
            Assert.Equal(FrostBitingGiantWormHead.FrostSkySweepTotalTicks, lastActiveEnd - firstStrike);
        }
        AssertSweepRound(roundThree, round3Warning, round3Columns, opposite: false);
        AssertSweepRound(roundFour, round4Warning, round4Columns, opposite: true);
        Assert.Equal(roundThree.Min(entry => entry.Value) + FrostBitingGiantWormHead.FrostSkyRound4DelayAfterRound3,
            roundFour.Min(entry => entry.Value));
        Assert.Equal(FrostBitingGiantWormHead.FrostSkyRound2ToRound3GapTicks,
            roundThree.Min(entry => entry.Value) + FrostBitingGiantWormHead.FrostSkyZoneWarningTicks
            - (roundTwo.Max(entry => entry.Value) + FrostBitingGiantWormHead.FrostSkyRound12WarningTicks
                + FrostSkyLightning.ActiveTicks));
        Assert.False(roundFour.Any(four => roundThree.Any(three =>
            Vector2.Distance(zoneCenters[four.Key], zoneCenters[three.Key]) < 0.01f)));
        foreach (int id in zoneSpawnTimer.Keys)
        {
            bool sweep = zoneSizes[id] == FrostBitingGiantWormHead.FrostSkySweepCellSize;
            Assert.True(sweep || zoneSizes[id] == FrostBitingGiantWormHead.FrostSkyZoneCellSize);
            Assert.Equal(FrostBitingGiantWormHead.FrostSkyZoneDamage, zoneDamages[id]);
            int expectedWarning = sweep
                ? FrostBitingGiantWormHead.FrostSkyZoneWarningTicks
                : FrostBitingGiantWormHead.FrostSkyRound12WarningTicks;
            Assert.Equal(expectedWarning, zoneActiveStart[id] - zoneSpawnTimer[id]);
            int expectedActive = sweep
                ? FrostBitingGiantWormHead.FrostSkySweepActiveTicks
                : FrostBitingGiantWormHead.FrostSkyZoneActiveTicks;
            Assert.Equal(expectedActive, zoneActiveEnd[id] - zoneActiveStart[id]);
            Assert.True(zoneActiveEnd[id] < duration);
        }
    }

    [Fact]
    public void FrostSkyStrikeRunsAnotherOrbitPassWhenPortalIsMissed()
    {
        var head = CreateLegacy(1f);
        Until(head, () => State(head) == "FrostSkyStrike");
        Vector2 playerCenter = Main.player[0].Center;
        Vector2 outPortal = FrostBitingGiantWormHead.ComputeFrostSkyPortalOut(playerCenter, Main.screenPosition);
        while (Field<int>(head, "_stateTimer") < 1)
            Tick(head);
        Assert.Equal(1, Field<int>(head, "_stateTimer"));
        Assert.Equal(0, Field<int>(head, "_skyFlyStartTick"));
        var turn = Field<PhysicsTurn2D>(head, "_turn");
        Assert.False(FrostBitingGiantWormHead.IsFrostSkyPortalApproachAligned(
            head.NPC.Center, turn.Heading, outPortal));
        float previousVelocityRotation = head.NPC.velocity.ToRotation();
        int guard = 0;
        while (Field<int>(head, "_skyFlyStartTick") <= 0 && guard++ < 200)
        {
            Vector2 centerBefore = head.NPC.Center;
            float headingBefore = Field<PhysicsTurn2D>(head, "_turn").Heading;
            Tick(head);
            float currentRotation = head.NPC.velocity.ToRotation();
            float turnStep = MathF.Abs(PhysicsMotion2D.WrapAngle(currentRotation - previousVelocityRotation));
            Assert.InRange(turnStep, 0f, 0.38f);
            previousVelocityRotation = currentRotation;
            if (Field<int>(head, "_skyFlyStartTick") > 0)
            {
                Assert.True(FrostBitingGiantWormHead.IsFrostSkyPortalApproachAligned(
                    centerBefore, headingBefore, outPortal));
            }
            else
            {
                Assert.InRange(Vector2.Distance(head.NPC.Center, playerCenter), 380f, 580f);
            }
        }
        int flyStart = Field<int>(head, "_skyFlyStartTick");
        Assert.True(flyStart > 1);
        Assert.True(flyStart <= FrostBitingGiantWormHead.FrostSkyMaxApproachWaitTicks);
        Assert.True(Main.projectile.Count(p => p != null && p.active
            && p.ModProjectile is Luxcinder.Content.Projectiles.Mission.IceRiftPortalFx
            && Vector2.Distance(p.Center, outPortal) < 0.01f) >= 2);
    }

    [Fact]
    public void FrostSkyDeparturePortalClosesGraduallyAfterWormEnters()
    {
        var head = CreateLegacy(1f);
        Until(head, () => State(head) == "FrostSkyStrike");
        Vector2 outPortal = FrostBitingGiantWormHead.ComputeFrostSkyPortalOut(Main.player[0].Center, Main.screenPosition);
        bool EnteredHiddenPhase()
        {
            int flyStart = Field<int>(head, "_skyFlyStartTick");
            return State(head) == "FrostSkyStrike" && flyStart > 0
                && Field<int>(head, "_stateTimer") > flyStart + FrostBitingGiantWormHead.FrostSkyFlyTicks
                    - 1 + FrostBitingGiantWormHead.FrostSkyEntryTicks;
        }
        int guard = 0;
        while (!EnteredHiddenPhase() && guard++ < 500) Tick(head);
        Assert.True(EnteredHiddenPhase());
        List<Projectile> departurePortals() => Main.projectile.Where(p => p != null && p.active
            && p.ModProjectile is Luxcinder.Content.Projectiles.Mission.IceRiftPortalFx
            && Vector2.Distance(p.Center, outPortal) < 0.01f).ToList();
        var portals = Main.projectile.Where(p => p != null
            && p.ModProjectile is Luxcinder.Content.Projectiles.Mission.IceRiftPortalFx
            && Vector2.Distance(p.Center, outPortal) < 0.01f).ToList();
        Assert.True(portals.Count >= 2);
        Assert.All(portals, p => Assert.Equal(2f, p.ai[0]));
        Assert.True(portals.All(p => p.active));
        for (int i = 0; i < 20; i++) Tick(head);
        Assert.True(departurePortals().Count >= 2, "Portal vanished immediately instead of shrinking out.");
        for (int i = 0; i < 25; i++) Tick(head);
        Assert.Empty(departurePortals());
    }

    [Fact]
    public void FrostSkyChargeWarningPredictsTargetWithHalfSecondLead()
    {
        Assert.Equal(30, FrostBitingGiantWormHead.FrostSkyChargeWarningTicks);
        Assert.Equal(FrostWormIceSpike.WarningTicks, FrostBitingGiantWormHead.FrostSkyChargeWarningTicks);
        Vector2 center = new(100f, 200f);
        Assert.Equal(center, FrostBitingGiantWormHead.PredictFrostSkyChargeTarget(center, Vector2.Zero));
        Assert.Equal(center + new Vector2(36f, 54f),
            FrostBitingGiantWormHead.PredictFrostSkyChargeTarget(center, new Vector2(1f, 2f)));
        Assert.Equal(36f, FrostBitingGiantWormHead.FrostSkyChargePredictLeadX);
        Assert.Equal(27f, FrostBitingGiantWormHead.FrostSkyChargePredictLeadY);
        Assert.Equal(0.8f, FrostBitingGiantWormHead.FrostSkyChargeAimFraction);
        // DoGChargeGate smoothing: Lerp 0.1 then MoveTowards 5px.
        Assert.Equal(center + new Vector2(15f, 0f),
            FrostBitingGiantWormHead.SmoothFrostSkyChargeTarget(center, center + new Vector2(100f, 0f)));
        Assert.Equal(center + new Vector2(2f, 0f),
            FrostBitingGiantWormHead.SmoothFrostSkyChargeTarget(center, center + new Vector2(2f, 0f)));
    }

    [Fact]
    public void FrostSkyChargeWarningLineTracksPlayerPredictionDuringTelegraph()
    {
        var head = CreateLegacy(1f);
        Until(head, () => State(head) == "FrostSkyStrike");
        int guard = 0;
        int warningStartTimer = -1;
        while (guard++ < 500)
        {
            Tick(head);
            if (State(head) != "FrostSkyStrike")
                break;
            int flyStart = Field<int>(head, "_skyFlyStartTick");
            if (flyStart <= 0)
                continue;
            int chargeStart = flyStart + FrostBitingGiantWormHead.FrostSkyFlyTicks
                + FrostBitingGiantWormHead.FrostSkyEntryTicks + FrostBitingGiantWormHead.FrostSkyHiddenTicks;
            warningStartTimer = chargeStart - FrostBitingGiantWormHead.FrostSkyChargeWarningTicks;
            if (Field<int>(head, "_stateTimer") == warningStartTimer)
                break;
        }
        Assert.Equal("FrostSkyStrike", State(head));
        Assert.Equal(warningStartTimer, Field<int>(head, "_stateTimer"));
        Player player = Main.player[0];
        Vector2 fixedPortal = Field<Vector2>(head, "_skyChargeStart");
        Vector2 beforeAim = Field<Vector2>(head, "_skyChargeAimTarget");
        Assert.Contains(Main.projectile, p => p != null && p.active
            && p.ModProjectile is Luxcinder.Content.Projectiles.Mission.IceRiftPortalFx
            && Vector2.Distance(p.Center, fixedPortal) < 0.01f);
        player.velocity = new Vector2(0f, -8f);
        player.Center += player.velocity;
        Tick(head);
        Assert.Equal(fixedPortal, Field<Vector2>(head, "_skyChargeStart"));
        Assert.Contains(Main.projectile, p => p != null && p.active
            && p.ModProjectile is Luxcinder.Content.Projectiles.Mission.IceRiftPortalFx
            && Vector2.Distance(p.Center, fixedPortal) < 0.01f);
        Vector2 after = Field<Vector2>(head, "_skyChargeAimTarget");
        Assert.True(after.Y < beforeAim.Y - 20f, "Warning line target did not move while the player moved.");
        Vector2 ideal = FrostBitingGiantWormHead.PredictFrostSkyChargeTarget(player.Center, player.velocity);
        Assert.Equal(FrostBitingGiantWormHead.SmoothFrostSkyChargeTarget(beforeAim, ideal), after);
        Assert.True(after.Y > ideal.Y, "Warning line snapped to raw ideal instead of smoothing.");
        int aimTicks = (int)MathF.Floor(FrostBitingGiantWormHead.FrostSkyChargeWarningTicks
            * FrostBitingGiantWormHead.FrostSkyChargeAimFraction);
        while (Field<int>(head, "_stateTimer") < warningStartTimer + aimTicks)
        {
            player.Center += player.velocity;
            Tick(head);
        }
        Vector2 frozen = Field<Vector2>(head, "_skyChargeAimTarget");
        for (int i = 0; i < 5; i++)
        {
            player.Center += player.velocity;
            Tick(head);
            Assert.Equal(fixedPortal, Field<Vector2>(head, "_skyChargeStart"));
            Assert.Equal(frozen, Field<Vector2>(head, "_skyChargeAimTarget"));
        }
    }

    [Fact]
    public void FrostSkyChargeEmergesFromFixedPortalTowardLockedDestination()
    {
        var head = CreateLegacy(1f);
        Until(head, () => State(head) == "FrostSkyStrike");
        int warningStartTimer = -1;
        for (int guard = 0; guard < 500; guard++)
        {
            Tick(head);
            if (State(head) != "FrostSkyStrike")
                break;
            int flyStart = Field<int>(head, "_skyFlyStartTick");
            if (flyStart <= 0)
                continue;
            int chargeStartTick = flyStart + FrostBitingGiantWormHead.FrostSkyFlyTicks
                + FrostBitingGiantWormHead.FrostSkyEntryTicks + FrostBitingGiantWormHead.FrostSkyHiddenTicks;
            warningStartTimer = chargeStartTick - FrostBitingGiantWormHead.FrostSkyChargeWarningTicks;
            if (Field<int>(head, "_stateTimer") == warningStartTimer)
                break;
        }
        Assert.Equal("FrostSkyStrike", State(head));
        Assert.Equal(warningStartTimer, Field<int>(head, "_stateTimer"));
        Vector2 fixedPortal = Field<Vector2>(head, "_skyChargeStart");
        Player player = Main.player[0];
        player.velocity = new Vector2(0f, -6f);
        int chargeStart = warningStartTimer + FrostBitingGiantWormHead.FrostSkyChargeWarningTicks;
        while (Field<int>(head, "_stateTimer") < chargeStart)
        {
            player.Center += player.velocity;
            Tick(head);
        }
        Assert.Equal(chargeStart, Field<int>(head, "_stateTimer"));
        Assert.Equal(fixedPortal, Field<Vector2>(head, "_skyChargeStart"));
        Vector2 aim = Field<Vector2>(head, "_skyChargeAimTarget");
        Vector2 expectedDirection = (aim - fixedPortal).SafeNormalize(-Vector2.UnitX);
        Vector2 direction = Field<Vector2>(head, "_chargeDirection");
        Assert.True(Vector2.Distance(direction, expectedDirection) < 0.0001f);
        Assert.True(direction.Y < -0.1f, "The DoG-style emergence should aim at the predicted destination instead of sweeping horizontally.");
        Assert.True(Vector2.Dot(head.NPC.velocity.SafeNormalize(Vector2.UnitX), direction) > 0.999f);
        float corridor = Field<float>(head, "_skyCorridorLength");
        Vector2 endPortal = fixedPortal
            + direction * FrostBitingGiantWormHead.GetFrostSkyChargeTravel(corridor);
        Assert.Contains(Main.projectile, p => p != null && p.active
            && p.ModProjectile is Luxcinder.Content.Projectiles.Mission.IceRiftPortalFx
            && Vector2.Distance(p.Center, endPortal) < 0.01f);
        for (int tick = 0; tick < 25 && State(head) == "FrostSkyStrike"; tick++)
            Tick(head);
        Assert.Equal("FrostSkyStrike", State(head));
        foreach (NPC segment in BodySegments(head))
        {
            Vector2 offset = segment.Center - fixedPortal;
            Vector2 perpendicular = offset - direction * Vector2.Dot(offset, direction);
            Assert.True(perpendicular.Length() < 2f,
                $"Body segment drifted {perpendicular.Length():F2}px off the straight emergence line.");
        }
        var zones = Main.projectile.Where(p => p != null && p.active && p.ModProjectile is FrostSkyLightning).ToList();
        Assert.True(zones.Count >= 3);
        Assert.All(zones, zone => Assert.Equal(fixedPortal.Y, zone.Center.Y, 2));
    }

    [Fact]
    public void FrostSkyLightningDamagesTheFullVerticalBoltColumn()
    {
        var lightning = new FrostSkyLightning();
        lightning.SetDefaults();
        lightning.Projectile.Center = new Vector2(1000f, 1000f);
        lightning.Projectile.ai[0] = 0f;
        lightning.Projectile.ai[1] = 160f;
        lightning.Projectile.ai[2] = 14f;
        lightning.Projectile.localAI[1] = 5f;
        Collision.SolidQuery = (_, _, _) => false;
        try
        {
            Assert.True(lightning.Colliding(default, new Rectangle(990, 200, 20, 42)) == true);
            Assert.True(lightning.Colliding(default, new Rectangle(990, 1800, 20, 42)) == true);
            Assert.False(lightning.Colliding(default, new Rectangle(1100, 900, 20, 42)) == true);
        }
        finally
        {
            Collision.SolidQuery = (_, _, _) => false;
        }
        Collision.SolidQuery = (position, width, height) => position.Y + height > 1400f;
        try
        {
            Assert.False(lightning.Colliding(default, new Rectangle(990, 1500, 20, 42)) == true);
            Assert.True(lightning.Colliding(default, new Rectangle(990, 1300, 20, 42)) == true);
        }
        finally
        {
            Collision.SolidQuery = (_, _, _) => false;
        }
    }

    [Fact]
    public void FrostSkyPillarWidthFollowsAlertIconAndStopsAtSolidBlocks()
    {
        Assert.Equal(64f, FrostSkyLightning.GetAlertIconSize(160f));
        Assert.Equal(32f, FrostSkyLightning.GetAlertIconSize(80f));
        Assert.Equal(26f, FrostSkyLightning.GetAlertIconSize(40f));
        Assert.Equal(64f, FrostSkyLightning.GetAlertIconSize(240f));
        Assert.Equal(384f, FrostSkyLightning.GetFrostSkyPillarWidth(160f));
        Assert.Equal(192f, FrostSkyLightning.GetFrostSkyPillarWidth(80f));
        const float startY = 1000f;
        const float solidTop = startY + 120f;
        Collision.SolidQuery = (position, width, height) =>
            position.Y < solidTop + 32f && position.Y + height > solidTop;
        try
        {
            float hit = FrostSkyLightning.MeasureFrostSkyPillarGroundY(500f, startY, 160f);
            Assert.InRange(hit, solidTop, solidTop + 1f);
        }
        finally
        {
            Collision.SolidQuery = (_, _, _) => false;
        }
        Assert.Equal(startY + FrostSkyLightning.FrostSkyPillarMaxDrop,
            FrostSkyLightning.MeasureFrostSkyPillarGroundY(500f, startY, 160f));
    }

    [Fact]
    public void FrostSkyCorridorStopsAtSolidBlocks()
    {
        var head = CreateLegacy(1f);
        Vector2 playerCenter = Main.player[0].Center;
        float portalX = playerCenter.X + FrostBitingGiantWormHead.FrostSkyPortalInOffsetX;
        float blockX = portalX - 120f * FrostBitingGiantWormHead.FrostSkyCorridorTileSize;
        Collision.SolidQuery = (position, width, height) =>
            position.X < blockX + FrostBitingGiantWormHead.FrostSkyCorridorTileSize
            && position.X + width > blockX;
        try
        {
            Until(head, () => State(head) == "FrostSkyStrike");
            int guard = 0;
            while (guard++ < 600 && !(State(head) == "FrostSkyStrike"
                && Field<int>(head, "_skyFlyStartTick") > 0
                && Field<int>(head, "_stateTimer") >= Field<int>(head, "_skyFlyStartTick")
                    + FrostBitingGiantWormHead.FrostSkyFlyTicks
                    + FrostBitingGiantWormHead.FrostSkyEntryTicks
                    + FrostBitingGiantWormHead.FrostSkyHiddenTicks))
                Tick(head);
            Assert.Equal("FrostSkyStrike", State(head));
            float corridor = Field<float>(head, "_skyCorridorLength");
            Assert.InRange(corridor, 118f * 16f, 120f * 16f);
            Assert.True(corridor < FrostBitingGiantWormHead.FrostSkyCorridorMaxTiles
                * FrostBitingGiantWormHead.FrostSkyCorridorTileSize);
            int flyStart = Field<int>(head, "_skyFlyStartTick");
            int chargeStart = flyStart + FrostBitingGiantWormHead.FrostSkyFlyTicks
                + FrostBitingGiantWormHead.FrostSkyEntryTicks + FrostBitingGiantWormHead.FrostSkyHiddenTicks;
            float chargeTravel = FrostBitingGiantWormHead.GetFrostSkyChargeTravel(corridor);
            int round1Columns = FrostBitingGiantWormHead.GetFrostSkyZoneColumnCount(chargeTravel);
            int round2Columns = FrostBitingGiantWormHead.GetFrostSkyOppositeZoneColumnCount(chargeTravel);
            int round2 = FrostBitingGiantWormHead.GetFrostSkySecondRoundTick(chargeStart, round1Columns);
            int round2Last = FrostBitingGiantWormHead.GetFrostSkyRound2LastSpawnTick(round2, round2Columns);
            int round3 = FrostBitingGiantWormHead.GetFrostSkyRound3WarningStartTick(round2Last);
            int round4 = FrostBitingGiantWormHead.GetFrostSkyRound4WarningStartTick(round3);
            int duration = FrostBitingGiantWormHead.GetFrostSkyStrikeDurationTick(round4);
            for (int tick = 0; tick < duration + 100 && State(head) == "FrostSkyStrike"; tick++)
                Tick(head);
            Assert.Equal("Burrowing", State(head));
        }
        finally
        {
            Collision.SolidQuery = (_, _, _) => false;
        }
    }
    [Fact]
    public void WarningLineFlashesTwiceDuringTheHalfSecondTelegraph()
    {
        var intensities = Enumerable.Range(0, FrostWormIceSpike.WarningTicks)
            .Select(FrostWormIceSpike.WarningFlashIntensity).ToArray();
        int flashes = 0;
        for (int i = 0; i < intensities.Length; i++)
        {
            int previous = (i + intensities.Length - 1) % intensities.Length;
            int next = (i + 1) % intensities.Length;
            if (i > 0 && i < intensities.Length - 1
                && intensities[i] > 0.5f && intensities[i] >= intensities[previous] && intensities[i] >= intensities[next])
                flashes++;
        }
        Assert.Equal(2, flashes);
    }

    [Fact]
    public void AlertFramesAlternateBetweenTheTwoAnimationFrames()
    {
        Assert.Equal(2, FrostSkyLightning.AlertFrameCount);
        for (int tick = 0; tick < FrostSkyLightning.WarningTicks; tick++)
        {
            int expected = (tick / FrostSkyLightning.AlertFrameDurationTicks) % FrostSkyLightning.AlertFrameCount;
            Assert.Equal(expected, FrostSkyLightning.GetAlertFrameIndex(tick));
            Assert.NotEqual(FrostSkyLightning.GetAlertFrameIndex(tick),
                FrostSkyLightning.GetAlertFrameIndex(tick + FrostSkyLightning.AlertFrameDurationTicks));
        }
    }

    [Fact]
    public void WhitePillarVanishesBeforeTheIceBlueArcAfterimage()
    {
        foreach (int activeTicks in new[] { FrostSkyLightning.ActiveTicks, 12 })
        {
            Assert.Equal(1f, FrostSkyLightning.GetWhitePillarFade(1, activeTicks));
            Assert.Equal(0f, FrostSkyLightning.GetWhitePillarFade(FrostSkyLightning.WhitePillarTicks + 1, activeTicks));
            Assert.Equal(1f, FrostSkyLightning.GetArcAfterimageFade(FrostSkyLightning.WhitePillarTicks + 1, activeTicks));
            float lastArc = FrostSkyLightning.GetArcAfterimageFade(activeTicks, activeTicks);
            Assert.InRange(lastArc, 0.01f, 0.99f);
        }
        Color tint = FrostSkyLightning.ArcAfterimageTint;
        Assert.True(tint.B >= 240 && tint.G >= 180 && tint.R <= 160 && tint.B > tint.G && tint.G > tint.R);
        Assert.InRange(FrostSkyLightning.WhitePillarWidthScale, 0.10f, 0.25f);
        Assert.Equal(4, FrostSkyLightning.ArcFrameCount);
        Assert.Equal(2, FrostSkyLightning.ArcFrameTicks);
        for (int tick = 1; tick <= 16; tick++)
        {
            Assert.Equal(((tick - 1) / FrostSkyLightning.ArcFrameTicks) % FrostSkyLightning.ArcFrameCount,
                FrostSkyLightning.GetArcFrameIndex(tick));
        }
        Assert.NotEqual(FrostSkyLightning.GetArcFrameIndex(1), FrostSkyLightning.GetArcFrameIndex(3));
        Assert.Equal(0f, FrostSkyLightning.GetWhitePillarFade(1, 0));
        Assert.Equal(0f, FrostSkyLightning.GetArcAfterimageFade(1, 0));
    }

    [Fact]
    public void VolleyPatternKeepsBodyEmissionGapsInsideDodgeRules()
    {
        AssertSelectionGaps(640f, 288f);
        AssertSelectionGaps(480f, 380f);
    }

    private static void AssertSelectionGaps(float radius, float spanDegrees)
    {
        var random = new Random(12345);
        Func<int, int, int> nextInt = (min, max) => random.Next(min, max);
        Func<float, float, float> nextFloat = (min, max) => min + (max - min) * (float)random.NextDouble();
        var center = new Vector2(1000f, 1000f);
        const int segmentCount = 67;
        var positions = new List<Vector2>(segmentCount);
        for (int i = 0; i < segmentCount; i++)
        {
            float angle = MathHelper.ToRadians(spanDegrees * i / (segmentCount - 1));
            positions.Add(center + angle.ToRotationVector2() * radius);
        }
        const int samples = 1000;
        int largeGapVolleys = 0;
        for (int sample = 0; sample < samples; sample++)
        {
            int[] picks = FrostWormVolleyPattern.SelectBodySegments(positions, center, nextInt, nextFloat);
            Assert.InRange(picks.Length, FrostWormVolleyPattern.MinSpikeCount, FrostWormVolleyPattern.MaxSpikeCount);
            for (int i = 0; i < picks.Length; i++)
            {
                Assert.InRange(picks[i], 0, segmentCount - 1);
                if (i > 0)
                    Assert.True(picks[i] > picks[i - 1]);
            }
            var angles = picks.Select(index => (positions[index] - center).ToRotation()).ToArray();
            Array.Sort(angles);
            int large = 0;
            for (int i = 0; i < angles.Length; i++)
            {
                float next = i + 1 < angles.Length ? angles[i + 1] : angles[0] + MathHelper.TwoPi;
                float gapDegrees = MathHelper.WrapAngle(next - angles[i]) * (180f / MathF.PI);
                Assert.InRange(gapDegrees, 0f, FrostWormVolleyPattern.MaxDodgeAngleDegrees + 0.01f);
                if (gapDegrees >= FrostWormVolleyPattern.BigDodgeAngleDegrees - 0.01f)
                    large++;
            }
            Assert.InRange(large, 0, 1);
            if (large == 1)
                largeGapVolleys++;
        }
        Assert.InRange(largeGapVolleys / (double)samples, 0.17, 0.23);
    }

    private static List<NPC> BodySegments(FrostBitingGiantWormHead head)
        => Main.npc.Where(n => n != null && n.active && n != head.NPC && n.realLife == head.NPC.whoAmI
            && n.ModNPC is FrostBitingGiantWormBody).ToList();

    private static FrostBitingGiantWormHead CreateLegacy(float health)
    {
        FrostBitingGiantWormHead head = Create(health);
        head.EnableLegacySkillsForTesting();
        return head;
    }

    private static FrostBitingGiantWormHead Create(float health)
    {
        Main.netMode = NetmodeID.SinglePlayer;
        Collision.SolidQuery = (_, _, _) => false;
        Main.rand = new Random(42);
        Main.player = Enumerable.Range(0, Main.maxPlayers).Select(i => new Player
            { active = i == 0, position = new Vector2(2000f, 1200f), width = 20, height = 42 }).ToArray();
        Main.screenPosition = Main.player[0].Center - new Vector2(960f, 540f);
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
        foreach (Projectile projectile in Main.projectile.Where(p => p != null && p.active && p.ModProjectile != null).ToArray())
        {
            projectile.ModProjectile.AI(); projectile.position += projectile.velocity;
        }
    }

    private static void Until(FrostBitingGiantWormHead head, Func<bool> condition)
    {
        for (int i = 0; i < 4000 && !condition(); i++) Tick(head);
        Assert.True(condition(), $"Condition not reached in {State(head)} at {Field<int>(head, "_stateTimer")} ticks.");
    }

    private static string State(FrostBitingGiantWormHead head) => Field<object>(head, "_state").ToString();
    private static T Field<T>(object instance, string name)
        => (T)instance.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(instance)!;
}
