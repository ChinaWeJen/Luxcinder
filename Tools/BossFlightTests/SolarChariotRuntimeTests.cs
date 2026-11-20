using System.Reflection;
using Luxcinder.Content.NPCs.Bosses.SolarChariot;
using Luxcinder.Content.NPCs.Bosses.SolarChariot.LinkedEntities;
using Luxcinder.Content.Projectiles.Bosses.SolarChariot;
using Luxcinder.Core.Physics;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Xunit;

namespace Luxcinder.BossFlight.Tests;

public sealed class SolarChariotRuntimeTests
{
    [Fact]
    public void ThreePhaseEncounterKeepsMotionFiniteAndNeverIntegratesPositionInsideAi()
    {
        SolarChariot boss = CreateEncounter();
        var states = new HashSet<int>();
        for (int tick = 0; tick < 2600; tick++)
        {
            if (tick == 850) boss.NPC.life = (int)(boss.NPC.lifeMax * 0.45f);
            if (tick == 1700) boss.NPC.life = (int)(boss.NPC.lifeMax * 0.20f);
            Vector2 position = boss.NPC.Center;
            Vector2 velocity = boss.NPC.velocity;
            boss.AI();
            Assert.Equal(position, boss.NPC.Center);
            Assert.True(PhysicsMotion2D.IsFinite(boss.NPC.velocity));
            Assert.InRange(Vector2.Distance(velocity, boss.NPC.velocity), 0f, 1.4001f);
            Assert.InRange(boss.NPC.rotation, -0.16001f, 0.16001f);
            Assert.Equal(1, boss.NPC.spriteDirection);
            states.Add((int)boss.NPC.ai[0]);
            boss.NPC.position += boss.NPC.velocity;
            TickChildren();
        }
        Assert.Equal(Enumerable.Range(0, 7), states.OrderBy(i => i));
        Assert.Equal(3, Field<int>(boss, "_phase"));
    }

    [Fact]
    public void EscortsStartInFormationAtTheirActualSlotsAndTheirShotsBelongToTheBoss()
    {
        SolarChariot boss = CreateEncounter();
        AdvanceTo(boss, 1, 1);
        boss.NPC.life = (int)(boss.NPC.lifeMax * 0.45f);
        float spawnBank = boss.NPC.rotation;
        boss.AI();
        NPC[] escorts = Main.npc.Where(n => n.active && n.ModNPC is RadiantSunFrigateBase).ToArray();
        Assert.Equal(3, escorts.Length);
        foreach (NPC escort in escorts)
        {
            Assert.Equal(0f, escort.ai[2]);
            Vector2 expected = boss.NPC.Center + RadiantSunFrigateBase.GetFormationOffset((int)escort.ai[1])
                .RotatedBy(spawnBank * 0.35f);
            Assert.InRange(Vector2.Distance(expected, escort.Center), 0f, 0.1f);
        }
        bool fired = false;
        for (int tick = 0; tick < 350; tick++)
        {
            TickChildren();
            foreach (Projectile projectile in Main.projectile.Where(p => p.active))
            {
                fired = true;
                Assert.Equal(boss.NPC.whoAmI + 1, projectile.ai[0]);
            }
        }
        Assert.True(fired);
    }

    [Fact]
    public void FirstPhaseChangesSidesAfterTwoAttacksWithoutWaitingForAnUnreachableHoverTimer()
    {
        SolarChariot boss = CreateEncounter();
        float initial = Field<float>(boss, "_hoverSide");
        for (int tick = 0; tick < 1000 && Field<float>(boss, "_hoverSide") == initial; tick++) Tick(boss);
        Assert.Equal(-initial, Field<float>(boss, "_hoverSide"));
        Assert.Equal(1, Field<int>(boss, "_phase"));
    }

    [Fact]
    public void ChargeCommitsItsDirectionBeforeLaunchAndRecoversWithoutAOneTickSpeedClamp()
    {
        SolarChariot boss = CreateEncounter();
        boss.NPC.life = (int)(boss.NPC.lifeMax * 0.45f);
        AdvanceTo(boss, 4, 31);
        Assert.True(Field<bool>(boss, "_ramLocked"));
        Vector2 direction = new(Field<float>(boss, "_ramDirectionX"), Field<float>(boss, "_ramDirectionY"));
        Vector2 endpoint = Field<Vector2>(boss, "_ramAimPoint");
        Main.player[0].position += new Vector2(-1200f, 500f);
        int cooldown = 0;
        Assert.False(boss.CanHitPlayer(Main.player[0], ref cooldown));
        AdvanceTo(boss, 5, 26);
        Assert.Equal(direction.X, Field<float>(boss, "_ramDirectionX"));
        Assert.Equal(direction.Y, Field<float>(boss, "_ramDirectionY"));
        Assert.Equal(endpoint, Field<Vector2>(boss, "_ramAimPoint"));
        Assert.True(boss.CanHitPlayer(Main.player[0], ref cooldown));
        AdvanceTo(boss, 6, 0);
        float speed = boss.NPC.velocity.Length();
        Assert.True(speed > 20f);
        Tick(boss);
        Assert.True(boss.NPC.velocity.Length() >= speed - 1.21f);
        Assert.False(boss.CanHitPlayer(Main.player[0], ref cooldown));
    }

    [Theory]
    [InlineData(0, 40)]
    [InlineData(4, 35)]
    [InlineData(5, 20)]
    [InlineData(6, 10)]
    public void JoiningClientRestoresForceBankAndCommittedLane(int state, int timer)
    {
        SolarChariot server = CreateEncounter();
        server.NPC.life = (int)(server.NPC.lifeMax * 0.45f);
        AdvanceTo(server, state, timer);
        SolarChariot client = new();
        client.SetDefaults();
        Main.netMode = NetmodeID.MultiplayerClient;
        client.OnSpawn(null);
        client.NPC.type = server.NPC.type;
        client.NPC.target = server.NPC.target;
        client.NPC.life = server.NPC.life;
        client.NPC.position = server.NPC.position;
        client.NPC.velocity = server.NPC.velocity;
        client.NPC.rotation = server.NPC.rotation;
        Array.Copy(server.NPC.ai, client.NPC.ai, 4);
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        server.SendExtraAI(writer);
        stream.Position = 0;
        client.ReceiveExtraAI(new BinaryReader(stream));
        Assert.Equal(stream.Length, stream.Position);
        for (int tick = 0; tick < 8; tick++)
        {
            Main.netMode = NetmodeID.Server;
            server.AI();
            server.NPC.position += server.NPC.velocity;
            Main.netMode = NetmodeID.MultiplayerClient;
            client.AI();
            client.NPC.position += client.NPC.velocity;
            Assert.Equal(server.NPC.velocity, client.NPC.velocity);
            Assert.Equal(server.NPC.Center, client.NPC.Center);
            Assert.Equal(server.NPC.rotation, client.NPC.rotation);
            Assert.Equal(server.NPC.ai, client.NPC.ai);
            Assert.Equal(server.NPC.alpha, client.NPC.alpha);
            Assert.Equal(server.NPC.dontTakeDamage, client.NPC.dontTakeDamage);
        }
    }

    [Fact]
    public void WeaponHitsReachMainWingsButDoNotHitEmptySpaceOrDecorativeTips()
    {
        SolarChariot boss = CreateEncounter();
        boss.NPC.Center = new Vector2(1000f, 1000f);
        var arrow = new Projectile { width = 8, height = 8, Center = new Vector2(1350f, 1030f) };
        Assert.Null(boss.CanBeHitByProjectile(arrow));
        arrow.Center = new Vector2(1470f, 960f);
        Assert.Equal(false, boss.CanBeHitByProjectile(arrow));
        arrow.Center = new Vector2(1000f, 830f);
        Assert.Equal(false, boss.CanBeHitByProjectile(arrow));
        Assert.Equal(true, boss.CanCollideWithPlayerMeleeAttack(Main.player[0], new Item(), new Rectangle(1348, 1028, 8, 8)));
        Assert.Equal(false, boss.CanCollideWithPlayerMeleeAttack(Main.player[0], new Item(), new Rectangle(1468, 958, 8, 8)));

        // A beam can collide well outside its own small projectile sprite rectangle.
        var beam = new BeamProbe();
        beam.Projectile.Center = Vector2.Zero;
        Assert.Null(boss.CanBeHitByProjectile(beam.Projectile));
    }

    [Fact]
    public void EscortsHoldFireThroughoutChargeWindupAndCharge()
    {
        SolarChariot boss = CreateEncounter();
        boss.NPC.life = (int)(boss.NPC.lifeMax * 0.45f);
        AdvanceTo(boss, 4, 1);
        foreach (NPC escort in Main.npc.Where(n => n.active && n.ModNPC is RadiantSunFrigateBase))
        {
            escort.ai[2] = 1f;
            escort.ai[3] = 100f;
        }
        foreach (Projectile projectile in Main.projectile) projectile.active = false;
        for (int i = 0; i < 65; i++)
        {
            Tick(boss);
            Assert.DoesNotContain(Main.projectile, p => p.active);
        }
    }

    [Fact]
    public void SolarPulseRestoresItsWeaveAgeForLateJoiningClients()
    {
        CreateEncounter();
        var server = new PB();
        server.SetDefaults();
        server.Projectile.velocity = new Vector2(10f, 2f);
        for (int tick = 0; tick < 70; tick++) server.AI();
        var client = new PB();
        client.SetDefaults();
        Array.Copy(server.Projectile.ai, client.Projectile.ai, 3);
        client.Projectile.velocity = server.Projectile.velocity;
        for (int tick = 0; tick < 30; tick++)
        {
            server.AI();
            client.AI();
            Assert.Equal(server.Projectile.velocity, client.Projectile.velocity);
        }
    }

    private sealed class BeamProbe : ModProjectile
    {
        public override bool? Colliding(Rectangle hitbox, Rectangle target)
            => target.Intersects(new Rectangle(1300, 1025, 150, 10));
    }

    [Fact]
    public void LosingAllPlayersCleansEscortsAndOwnedShotsWithoutDeletingUnrelatedShots()
    {
        SolarChariot boss = CreateEncounter();
        boss.NPC.life = (int)(boss.NPC.lifeMax * 0.45f);
        AdvanceTo(boss, 1, 1);
        Assert.Contains(Main.npc, n => n.active && n.ModNPC is RadiantSunFrigateBase);
        int owned = Projectile.NewProjectile(boss.NPC.GetSource_FromAI(), boss.NPC.Center, Vector2.One,
            ModContent.ProjectileType<PA>(), 10, 0f, 0, boss.NPC.whoAmI + 1);
        int unrelated = Projectile.NewProjectile(boss.NPC.GetSource_FromAI(), boss.NPC.Center, Vector2.One,
            ModContent.ProjectileType<PA>(), 10, 0f, 0);
        Main.player[0].dead = true;
        boss.AI();
        Assert.False(Main.projectile[owned].active);
        Assert.True(Main.projectile[unrelated].active);
        Assert.DoesNotContain(Main.npc, n => n.active && n.ModNPC is RadiantSunFrigateBase);
        Assert.True(boss.NPC.timeLeft <= 30);
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(0.16f)]
    [InlineData(-0.16f)]
    public void HullIncludesMainWingsButExcludesDecorativeTipsAndSweepsOnlyTheTraveledInterval(float rotation)
    {
        Vector2 center = new(1000f, 1000f);
        Rectangle Around(Vector2 local)
        {
            Vector2 p = center + local.RotatedBy(rotation);
            return new Rectangle((int)p.X - 2, (int)p.Y - 2, 4, 4);
        }
        Assert.True(ChariotHull.Intersects(center, center, rotation, Around(new Vector2(350f, 30f))));
        Assert.False(ChariotHull.Intersects(center, center, rotation, Around(new Vector2(470f, -40f))));
        Assert.False(ChariotHull.Intersects(center, center, rotation, Around(new Vector2(0f, -170f))));
        var target = Around(new Vector2(0f, 20f));
        Assert.False(ChariotHull.Intersects(center - new Vector2(0f, 300f), center - new Vector2(0f, 300f), rotation, target));
        Assert.True(ChariotHull.Intersects(center - new Vector2(0f, 300f), center + new Vector2(0f, 300f), rotation, target));
        Assert.False(ChariotHull.Intersects(center - new Vector2(0f, 500f), center - new Vector2(0f, 300f), rotation, target));
    }

    private static SolarChariot CreateEncounter()
    {
        Main.netMode = NetmodeID.Server;
        Main.masterMode = Main.expertMode = false;
        Main.rand = new Random(3);
        Main.player = Enumerable.Range(0, Main.maxPlayers).Select(i => new Player
            { active = i == 0, position = new Vector2(3000f, 1800f), width = 20, height = 42 }).ToArray();
        Main.npc = Enumerable.Range(0, Main.maxNPCs).Select(_ => new NPC { active = false }).ToArray();
        Main.projectile = Enumerable.Range(0, Main.maxProjectiles).Select(_ => new Projectile { active = false }).ToArray();
        var boss = new SolarChariot();
        boss.SetDefaults();
        boss.NPC.type = ModContent.NPCType<SolarChariot>();
        boss.NPC.life = boss.NPC.lifeMax;
        boss.NPC.target = 0;
        Main.npc[0] = boss.NPC;
        boss.OnSpawn(null);
        return boss;
    }

    private static void Tick(SolarChariot boss)
    {
        boss.AI();
        boss.NPC.position += boss.NPC.velocity;
        TickChildren();
    }

    private static void TickChildren()
    {
        foreach (NPC npc in Main.npc.ToArray())
        {
            if (!npc.active || npc.ModNPC is not RadiantSunFrigateBase) continue;
            npc.ModNPC.AI();
            npc.position += npc.velocity;
        }
        foreach (Projectile projectile in Main.projectile.ToArray())
        {
            if (!projectile.active || projectile.ModProjectile == null) continue;
            projectile.ModProjectile.AI();
            projectile.position += projectile.velocity;
            if (--projectile.timeLeft <= 0) projectile.Kill();
        }
    }

    private static void AdvanceTo(SolarChariot boss, int state, int timer)
    {
        for (int i = 0; i < 2500; i++)
        {
            if ((int)boss.NPC.ai[0] == state && boss.NPC.ai[1] == timer) return;
            Tick(boss);
        }
        Assert.Fail($"Did not reach state {state}, timer {timer}.");
    }

    private static T Field<T>(object instance, string name)
        => (T)instance.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(instance)!;
}
