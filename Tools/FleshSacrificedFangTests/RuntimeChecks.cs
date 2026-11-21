using System.Reflection;
using Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

internal static partial class RuntimeChecks
{
    private static int checks;
    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); checks++; }
    private static T Field<T>(FleshSacrificedFang boss, string name)
        => (T)typeof(FleshSacrificedFang).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(boss)!;
    private static FangBodyPose Body(FleshSacrificedFang boss) => new(boss.NPC.Center, boss.NPC.rotation, FangRig.WorldScale * boss.NPC.scale);
    private static FleshSacrificedFang Spawn(Vector2 position)
    {
        var boss = new FleshSacrificedFang(); boss.SetDefaults(); boss.NPC.whoAmI = 7;
        Main.npc[7] = boss.NPC; boss.NPC.ModNPC = boss;
        boss.NPC.Center = position; boss.NPC.life = boss.NPC.lifeMax;
        return boss;
    }
    private static void Tick(FleshSacrificedFang boss, int mode)
    {
        Main.GameUpdateCount++;
        Main.netMode = mode; boss.NPC.netUpdate = false; boss.AI(); boss.NPC.position += boss.NPC.velocity;
    }
    private static void Snapshot(FleshSacrificedFang server, FleshSacrificedFang client)
    {
        client.NPC.position = server.NPC.position; client.NPC.velocity = server.NPC.velocity;
        client.NPC.target = server.NPC.target; server.NPC.ai.CopyTo(client.NPC.ai, 0);
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, true)) server.SendExtraAI(writer);
        stream.Position = 0; using var reader = new BinaryReader(stream); client.ReceiveExtraAI(reader);
    }
    internal static void Run(Action<string, FangBodyPose, FangGait, FangBodyArticulation, FangEncounter, Vector2?> sample)
    {
        RunNestResident();
        RunNestAwakening();
        RunTacticalSkills();
        RunMotivation();
        RunAmbush(sample);
        RunHunt(sample);
        Array.Clear(Main.player);
        Main.player[0] = new Player { Center = new(3000f, 3300f) };
        var boss = Spawn(new(3000f, 2600f));
        Main.player[0].dead = true;
        Tick(boss, NetmodeID.Server);
        int slot = 0;
        Check(!boss.CanHitPlayer(Main.player[0], ref slot) && boss.NPC.timeLeft <= 120, "loss of target permits despawn");
        boss.SetMode(FangMode.Crawl); Main.player[0].dead = false; Tick(boss, NetmodeID.Server);
        Check(!boss.CanHitPlayer(Main.player[0], ref slot) && !boss.NPC.dontTakeDamage, "crawl preview is harmless and vulnerable");
        Luxcinder.LuxcinderWorld.downedFleshSacrificedFang = false; boss.OnKill();
        Check(!Luxcinder.LuxcinderWorld.downedFleshSacrificedFang, "preview does not record defeat");
        boss.SetMode(FangMode.Fight); Main.netMode = NetmodeID.Server; boss.OnKill();
        Check(Luxcinder.LuxcinderWorld.downedFleshSacrificedFang, "combat defeat records progression");
        var fresh = Spawn(Vector2.Zero);
        Check(!ReferenceEquals(Field<FangGait>(fresh, "gait"), Field<FangGait>(boss, "gait")), "summons own independent feet");
        Console.WriteLine($"PASS actual NPC AI, snapshots, attack hurt hooks, previews and progression ({checks} runtime checks)");
    }
}
