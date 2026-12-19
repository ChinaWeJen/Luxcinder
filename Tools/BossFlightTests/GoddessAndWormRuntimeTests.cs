using System.Reflection;
using Luxcinder.Content.NPCs.Bosses.GoddessDimLight;
using Luxcinder.Content.NPCs.Bosses.GoddessDimLight.LinkedEntities;
using Luxcinder.Content.Projectiles.Bosses;
using Luxcinder.Core.Physics;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Xunit;

namespace Luxcinder.BossFlight.Tests;

public sealed class GoddessAndWormRuntimeTests
{
    [Fact]
    public void HumanoidRetainsUprightProportionsAndBladeEffectsFollowTheActualWeapon()
    {
        GoddessDimLight boss = Create<GoddessDimLight>();
        var visited = new HashSet<int>();
        bool checkedBlade = false;
        for (int tick = 0; tick < 1300; tick++)
        {
            Vector2 before = boss.NPC.Center;
            boss.AI();
            Assert.Equal(before, boss.NPC.Center);
            boss.NPC.position += boss.NPC.velocity;
            visited.Add((int)boss.NPC.ai[0]);
            Assert.InRange(MathF.Abs(boss.NPC.rotation), 0f, 0.65f);
            Assert.InRange(boss.NPC.velocity.Length(), 0f, 50f);
            Assert.True(PhysicsMotion2D.IsFinite(boss.NPC.Center));
            boss.GetBladeSegment(out Vector2 hand, out Vector2 tip);
            Assert.InRange(Vector2.Distance(hand, tip), 133f, 134f);
            foreach (Projectile projectile in Main.projectile.Where(p => p.active).ToArray())
            {
                projectile.ModProjectile.AI();
                if (!projectile.active) continue;
                checkedBlade = true;
                Assert.Equal(tip, projectile.Center);
                if (boss.IsFrostMoonSlashWindup || boss.IsFrostMoonSlashRecover)
                    Assert.False(projectile.ModProjectile.CanDamage());
                if (--projectile.timeLeft <= 0) projectile.Kill();
            }
        }
        Assert.True(checkedBlade);
        Assert.Equal(new[] { 0, 1, 2, 3, 4 }, visited.OrderBy(x => x));
    }

    [Fact]
    public void GoddessOriginalSpriteBladeSegmentFollowsRigidTransform()
    {
        GoddessDimLight boss = Create<GoddessDimLight>();
        boss.GetBladeSegment(out Vector2 restHand, out Vector2 restTip);
        Assert.InRange(Vector2.Distance(restHand, restTip), 133f, 134f);
        for (int tick = 0; tick < 500 && !boss.IsFrostMoonSlashWindup; tick++)
            TickWorld();
        Assert.True(boss.IsFrostMoonSlashWindup);
        for (int tick = 0; tick < 30; tick++)
            TickWorld();
        boss.GetBladeSegment(out Vector2 windupHand, out Vector2 windupTip);
        Assert.InRange(Vector2.Distance(windupHand, windupTip), 133f, 134f);
        Assert.True(Vector2.Distance(restTip, windupTip) > 1f);

        for (int tick = 0; tick < 100 && !boss.IsFrostMoonSlashDash; tick++)
            TickWorld();
        Assert.True(boss.IsFrostMoonSlashDash);
        for (int tick = 0; tick < 12; tick++)
            TickWorld();
        boss.GetBladeSegment(out Vector2 dashHand, out Vector2 dashTip);
        Assert.InRange(Vector2.Distance(dashHand, dashTip), 133f, 134f);
        Assert.True(Vector2.Distance(windupTip, dashTip) > 1f);
    }

    [Fact]
    public void CommittedSlashDoesNotFlipWhenThePlayerCrossesBehindTheBoss()
    {
        GoddessDimLight boss = Create<GoddessDimLight>();
        for (int tick = 0; tick < 500 && !boss.IsFrostMoonSlashWindup; tick++) TickWorld();
        Assert.True(boss.IsFrostMoonSlashWindup);
        boss.AI();
        int facing = boss.NPC.spriteDirection;
        float angle = boss.NPC.ai[3];
        for (int tick = 0; tick < 30; tick++)
        {
            Main.player[0].Center = boss.NPC.Center + new Vector2(tick % 2 == 0 ? -800f : 800f, 100f);
            TickWorld();
            Assert.Equal(facing, boss.NPC.spriteDirection);
            Assert.Equal(angle, boss.NPC.ai[3]);
        }
    }

    [Fact]
    public void JoiningDuringTheSlashRestoresMotionPoseAndWeaponGeometry()
    {
        GoddessDimLight server = Create<GoddessDimLight>();
        for (int tick = 0; tick < 600 && !(server.IsFrostMoonSlashDash && server.CurrentStateTimer == 7f); tick++) TickWorld();
        Assert.True(server.IsFrostMoonSlashDash);
        var client = new GoddessDimLight();
        client.SetDefaults();
        CopyNpcState(server.NPC, client.NPC);
        CopyExtraAi(server, client);
        for (int tick = 0; tick < 6; tick++)
        {
            Main.netMode = NetmodeID.Server;
            server.AI(); server.NPC.position += server.NPC.velocity;
            Main.netMode = NetmodeID.MultiplayerClient;
            client.AI(); client.NPC.position += client.NPC.velocity;
            Assert.Equal(server.NPC.Center, client.NPC.Center);
            Assert.Equal(server.NPC.rotation, client.NPC.rotation);
            server.GetBladeSegment(out Vector2 serverHand, out Vector2 serverTip);
            client.GetBladeSegment(out Vector2 clientHand, out Vector2 clientTip);
            Assert.Equal(serverHand, clientHand);
            Assert.Equal(serverTip, clientTip);
        }
    }

    [Fact]
    public void WormMovesThroughItsStatesWithoutHeadTeleportsOrDetachedSegments()
    {
        FrostBitingGiantWormHead head = Create<FrostBitingGiantWormHead>();
        var visited = new HashSet<string>();
        for (int tick = 0; tick < 4800; tick++)
        {
            Vector2 before = head.NPC.Center;
            head.AI();
            Assert.Equal(before, head.NPC.Center);
            head.NPC.position += head.NPC.velocity;
            visited.Add(ReadField<object>(head, "_state").ToString());
            if (ReadField<object>(head, "_state").ToString() == "SpikeDiving" && ReadField<int>(head, "_stateTimer") == 0)
                Assert.True(Vector2.Distance(head.NPC.Center, ReadField<Vector2>(head, "_diveStart")) < 0.001f);
            foreach (NPC segment in Main.npc.Where(n => n.active && n != head.NPC).ToArray())
            {
                segment.ModNPC.AI();
                NPC parent = Main.npc[(int)segment.ai[1]];
                Assert.True(PhysicsMotion2D.IsFinite(segment.Center));
                float spacing = (parent.height + segment.height) * FrostBitingGiantWormHead.ChainSpacingFactor;
                Assert.InRange(Vector2.Distance(segment.Center, parent.Center), 0f, spacing + 0.01f);
            }
            Assert.Equal(FrostBitingGiantWormHead.BodySegmentCountValue + 2, Main.npc.Count(n => n.active));
        }
        Assert.Contains("Burrowing", visited);
        Assert.Contains("SpikeCharging", visited);
        Assert.Contains("SpikeDiving", visited);
    }

    [Fact]
    public void WormRepairsAMissingSegmentWithoutSpawningADuplicateChain()
    {
        FrostBitingGiantWormHead head = Create<FrostBitingGiantWormHead>();
        TickWorld();
        NPC broken = Main.npc.First(n => n.active && n.realLife == head.NPC.whoAmI && n.ai[2] == 10f);
        broken.active = false;
        for (int tick = 0; tick < 40; tick++) TickWorld();
        Assert.Equal(FrostBitingGiantWormHead.BodySegmentCountValue + 2, Main.npc.Count(n => n.active));
        Assert.Equal(FrostBitingGiantWormHead.BodySegmentCountValue + 1,
            Main.npc.Where(n => n.active && n != head.NPC).Select(n => n.ai[2]).Distinct().Count());
    }

    [Fact]
    public void WormSnapshotRestoresTheCurvedBodyAndReplaysTheDive()
    {
        FrostBitingGiantWormHead server = Create<FrostBitingGiantWormHead>();
        for (int tick = 0; tick < 4800; tick++)
        {
            if (ReadField<object>(server, "_state").ToString() == "SpikeDiving" && ReadField<int>(server, "_stateTimer") == 20) break;
            TickWorld();
        }
        Assert.Equal("SpikeDiving", ReadField<object>(server, "_state").ToString());
        var client = new FrostBitingGiantWormHead();
        client.SetDefaults();
        CopyNpcState(server.NPC, client.NPC);
        CopyExtraAi(server, client);
        for (int tick = 0; tick < 12; tick++)
        {
            Main.netMode = NetmodeID.Server;
            server.AI(); server.NPC.position += server.NPC.velocity;
            Main.netMode = NetmodeID.MultiplayerClient;
            client.AI(); client.NPC.position += client.NPC.velocity;
            Assert.Equal(server.NPC.Center, client.NPC.Center);
            for (int i = 0; i <= FrostBitingGiantWormHead.BodySegmentCountValue + 1; i++)
                Assert.Equal(server.GetSegmentPosition(i * FrostBitingGiantWormHead.BodySpacing, out _),
                    client.GetSegmentPosition(i * FrostBitingGiantWormHead.BodySpacing, out _));
        }
    }

    [Fact]
    public void GoddessSpawnsWormAndEncounterRetreatRulesFollowThreePhases()
    {
        GoddessDimLight boss = Create<GoddessDimLight>();
        TickWorld();
        FrostBitingGiantWormHead worm = Main.npc
            .Select(n => n.ModNPC).OfType<FrostBitingGiantWormHead>().Single();
        Assert.Equal("MixedOpening", ReadField<object>(boss, "encounterPhase").ToString());
        Assert.False(worm.IsRetreated);

        // Goddess reaches 85% first; the healthier worm (100%) withdraws.
        boss.NPC.life = (int)(boss.NPC.lifeMax * 0.85f);
        TickWorld();
        Assert.Equal("Solo", ReadField<object>(boss, "encounterPhase").ToString());
        Assert.Equal("Worm", ReadField<object>(boss, "retreatedCombatant").ToString());
        Assert.True(worm.IsRetreated);
        Assert.False(boss.IsRetreating);

        // The solo Goddess reaches 45%; the worm returns for the final mixed phase.
        boss.NPC.life = (int)(boss.NPC.lifeMax * 0.45f);
        TickWorld();
        Assert.Equal("MixedFinal", ReadField<object>(boss, "encounterPhase").ToString());
        Assert.False(worm.IsRetreated);
        Assert.False(boss.IsRetreating);
    }

    [Fact]
    public void GoddessWithdrawsWhenWormHasLowerHealthAndReturnsAt45()
    {
        GoddessDimLight boss = Create<GoddessDimLight>();
        TickWorld();
        FrostBitingGiantWormHead worm = Main.npc
            .Select(n => n.ModNPC).OfType<FrostBitingGiantWormHead>().Single();

        worm.NPC.life = (int)(worm.NPC.lifeMax * 0.85f);
        TickWorld();
        Assert.Equal("Solo", ReadField<object>(boss, "encounterPhase").ToString());
        Assert.Equal("Goddess", ReadField<object>(boss, "retreatedCombatant").ToString());
        Assert.True(boss.IsRetreating);
        Assert.False(worm.IsRetreated);
        Assert.True(boss.NPC.dontTakeDamage);

        worm.NPC.life = (int)(worm.NPC.lifeMax * 0.45f);
        TickWorld();
        Assert.Equal("MixedFinal", ReadField<object>(boss, "encounterPhase").ToString());
        Assert.False(boss.IsRetreating);
        Assert.False(boss.NPC.dontTakeDamage);
    }

    [Fact]
    public void CoopFightAlternatesGoddessSlashAndWormChargeWindows()
    {
        GoddessDimLight boss = Create<GoddessDimLight>();
        FrostBitingGiantWormHead worm = null;
        bool sawGoddessSlash = false;
        bool sawWormCharge = false;
        for (int tick = 0; tick < 3600; tick++)
        {
            TickWorld();
            worm ??= Main.npc.Select(n => n.ModNPC).OfType<FrostBitingGiantWormHead>().FirstOrDefault();
            if (worm == null)
                continue;
            sawGoddessSlash |= boss.IsSlashAttackThreat;
            sawWormCharge |= worm.IsCoopChargeThreat;
            Assert.False(boss.IsSlashAttackThreat && worm.IsCoopChargeThreat,
                $"Overlap at tick {tick}: Goddess slash and worm charge started together.");
        }
        Assert.True(sawGoddessSlash);
        Assert.True(sawWormCharge);
    }

    [Fact]
    public void WormLegacyOrbitAndSkyStrikeAreDisabledByDefault()
    {
        FrostBitingGiantWormHead head = Create<FrostBitingGiantWormHead>();
        var visited = new HashSet<string>();
        for (int tick = 0; tick < 1400; tick++)
        {
            head.AI();
            head.NPC.position += head.NPC.velocity;
            foreach (NPC segment in Main.npc.Where(n => n.active && n != head.NPC).ToArray())
                segment.ModNPC.AI();
            visited.Add(ReadField<object>(head, "_state").ToString());
        }
        Assert.Contains("SpikeCharging", visited);
        Assert.DoesNotContain("FrostOrbit", visited);
        Assert.DoesNotContain("FrostSkyStrike", visited);
    }

    private static T Create<T>() where T : ModNPC
    {
        Main.netMode = NetmodeID.SinglePlayer;
        Main.rand = new Random(4);
        Main.player = Enumerable.Range(0, Main.maxPlayers).Select(i => new Player
            { active = i == 0, position = new Vector2(2000f, 1200f), width = 20, height = 42 }).ToArray();
        Main.npc = Enumerable.Range(0, Main.maxNPCs).Select(_ => new NPC { active = false }).ToArray();
        Main.projectile = Enumerable.Range(0, Main.maxProjectiles).Select(_ => new Projectile { active = false }).ToArray();
        var mod = (T)Activator.CreateInstance(typeof(T), true);
        mod.NPC.type = ModContent.NPCType<T>();
        mod.SetDefaults();
        mod.NPC.life = mod.NPC.lifeMax;
        mod.NPC.Center = Main.player[0].Center + new Vector2(380f, -250f);
        Main.npc[0] = mod.NPC;
        return mod;
    }

    private static void TickWorld()
    {
        for (int i = 0; i < Main.npc.Length; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active) continue;
            npc.ModNPC.AI();
            npc.position += npc.velocity;
        }
        foreach (Projectile projectile in Main.projectile.Where(p => p.active).ToArray())
        {
            projectile.ModProjectile.AI();
            if (--projectile.timeLeft <= 0) projectile.Kill();
        }
    }

    private static void CopyNpcState(NPC source, NPC target)
    {
        target.type = source.type; target.life = source.life; target.position = source.position;
        target.velocity = source.velocity; target.rotation = source.rotation; target.spriteDirection = source.spriteDirection;
        target.target = source.target; Array.Copy(source.ai, target.ai, 4);
    }

    private static void CopyExtraAi(ModNPC source, ModNPC target)
    {
        using var stream = new MemoryStream();
        source.SendExtraAI(new BinaryWriter(stream));
        stream.Position = 0;
        target.ReceiveExtraAI(new BinaryReader(stream));
        Assert.Equal(stream.Length, stream.Position);
    }

    private static T ReadField<T>(object instance, string name)
        => (T)instance.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(instance)!;
}
