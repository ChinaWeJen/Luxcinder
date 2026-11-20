using System.Reflection;
using Luxcinder.Content.NPCs.Bosses.LightEclipseEye;
using Luxcinder.Content.Projectiles.Bosses.LightEclipseEyeProjectiles;
using Luxcinder.Core.Physics;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Xunit;

[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace Luxcinder.BossFlight.Tests;

public sealed class LightEclipseEyeRuntimeTests
{
    [Fact]
    public void AllThreePhasesExecuteBossAndProjectileAiWithoutInvalidSlotsOrNonFiniteMotion()
    {
        LightEclipseEye boss = CreateEncounter();
        var visited = new HashSet<string>();
        for (int tick = 0; tick < 4600; tick++)
        {
            if (tick == 1000) boss.NPC.life = 25000;
            if (tick == 2400) boss.NPC.life = 10000;
            Tick(boss);
            visited.Add(ReadField<object>(boss, "attack").ToString());
            Assert.True(PhysicsMotion2D.IsFinite(boss.NPC.Center));
            Assert.True(PhysicsMotion2D.IsFinite(boss.NPC.velocity));
            Assert.True(float.IsFinite(boss.NPC.rotation));
        }
        Assert.Contains("CoronaVolley", visited);
        Assert.Contains("RepositionTrail", visited);
        Assert.Contains("GrandLaser", visited);
        Assert.Contains("EclipseCrown", visited);
        Assert.Contains("RiftDash", visited);
        Assert.Contains("TotalEclipseLaser", visited);
    }

    [Fact]
    public void RepositionTravelUsesVelocityAndNeverRewindsTheBodyDuringAi()
    {
        LightEclipseEye boss = CreateEncounter();
        bool checkedTravel = false;
        for (int tick = 0; tick < 850; tick++)
        {
            bool traveling = ReadField<object>(boss, "attack").ToString() == "RepositionTrail"
                && ReadField<int>(boss, "attackTimer") is >= 30 and <= 75;
            Vector2 before = boss.NPC.Center;
            boss.AI();
            if (traveling)
            {
                checkedTravel = true;
                Assert.Equal(before, boss.NPC.Center);
                Assert.InRange(boss.NPC.velocity.Length(), 0f, 50f);
            }
            boss.NPC.position += boss.NPC.velocity;
        }
        Assert.True(checkedTravel);
    }

    [Fact]
    public void MidDashSnapshotReplaysMatchingMovementOnAJoiningClient()
    {
        LightEclipseEye server = CreateEncounter();
        server.AI();
        server.NPC.life = 10000;
        for (int tick = 0; tick < 1500; tick++)
        {
            if (ReadField<object>(server, "attack").ToString() == "RiftDash"
                && ReadField<int>(server, "attackTimer") == 33)
                break;
            Tick(server);
        }
        Assert.Equal("RiftDash", ReadField<object>(server, "attack").ToString());
        Assert.Equal(33, ReadField<int>(server, "attackTimer"));
        LightEclipseEye client = new();
        client.SetDefaults();
        client.NPC.type = server.NPC.type;
        client.NPC.target = server.NPC.target;
        client.NPC.life = server.NPC.life;
        client.NPC.position = server.NPC.position;
        client.NPC.velocity = server.NPC.velocity;
        client.NPC.rotation = server.NPC.rotation;
        CopyExtraAi(server, client);

        for (int tick = 0; tick < 12; tick++)
        {
            Main.netMode = NetmodeID.Server;
            server.AI();
            server.NPC.position += server.NPC.velocity;
            Main.netMode = NetmodeID.MultiplayerClient;
            client.AI();
            client.NPC.position += client.NPC.velocity;
            Assert.Equal(server.NPC.velocity, client.NPC.velocity);
            Assert.Equal(server.NPC.Center, client.NPC.Center);
        }
    }

    [Fact]
    public void ProjectileSnapshotsPreserveCrownDirectionAndLaserAge()
    {
        CreateEncounter();
        var crown = new EclipseCrownNode();
        var receivedCrown = new EclipseCrownNode();
        crown.SetOrbitDirection(-1f);
        crown.Projectile.ai[1] = receivedCrown.Projectile.ai[1] = 1f;
        crown.Projectile.localAI[0] = 90f;
        CopyExtraAi(crown, receivedCrown);
        crown.AI();
        receivedCrown.AI();
        Assert.Equal(crown.Projectile.rotation, receivedCrown.Projectile.rotation);
        Assert.Equal(crown.Projectile.Center, receivedCrown.Projectile.Center);

        var laser = new EclipseLaserBeam();
        var receivedLaser = new EclipseLaserBeam();
        laser.Projectile.localAI[0] = 130f;
        CopyExtraAi(laser, receivedLaser);
        Assert.Equal(130f, receivedLaser.Projectile.localAI[0]);
        Assert.True(receivedLaser.CanHitPlayer(Main.player[0]));
    }

    private static LightEclipseEye CreateEncounter()
    {
        Main.netMode = NetmodeID.SinglePlayer;
        Main.rand = new Random(1);
        Main.player = Enumerable.Range(0, Main.maxPlayers)
            .Select(i => new Player { active = i == 0, position = new Vector2(2000f, 1200f), width = 20, height = 42 }).ToArray();
        Main.npc = Enumerable.Range(0, Main.maxNPCs).Select(_ => new NPC { active = false }).ToArray();
        Main.projectile = Enumerable.Range(0, Main.maxProjectiles).Select(_ => new Projectile { active = false }).ToArray();
        var boss = new LightEclipseEye();
        boss.SetDefaults();
        boss.NPC.type = ModContent.NPCType<LightEclipseEye>();
        boss.NPC.life = boss.NPC.lifeMax;
        boss.NPC.target = 0;
        Main.npc[0] = boss.NPC;
        return boss;
    }

    private static void Tick(LightEclipseEye boss)
    {
        boss.AI();
        boss.NPC.position += boss.NPC.velocity;
        foreach (Projectile projectile in Main.projectile.ToArray())
        {
            if (!projectile.active || projectile.ModProjectile == null) continue;
            projectile.ModProjectile.AI();
            if (projectile.ModProjectile.ShouldUpdatePosition()) projectile.position += projectile.velocity;
            if (--projectile.timeLeft <= 0) projectile.Kill();
        }
    }

    private static T ReadField<T>(object instance, string name)
        => (T)instance.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(instance)!;

    private static void CopyExtraAi(ModNPC source, ModNPC target)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        source.SendExtraAI(writer);
        stream.Position = 0;
        target.ReceiveExtraAI(new BinaryReader(stream));
        Assert.Equal(stream.Length, stream.Position);
    }

    private static void CopyExtraAi(ModProjectile source, ModProjectile target)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        source.SendExtraAI(writer);
        stream.Position = 0;
        target.ReceiveExtraAI(new BinaryReader(stream));
        Assert.Equal(stream.Length, stream.Position);
    }
}
