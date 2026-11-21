using Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

internal static partial class RuntimeChecks
{
    private static void RunNestResident()
    {
        Array.Clear(Main.player);
        Main.player[0] = new Player { Center = new(5700f, 5550f) };
        var boss = Spawn(new(6000f)); boss.NPC.ai[1] = (float)FangMode.Nest; boss.OnSpawn(null);
        var encounter = Field<FangEncounter>(boss, "encounter");
        var gait = Field<FangGait>(boss, "gait"); Vector2 center = boss.NPC.Center;
        var feet = Enumerable.Range(0, 8).Select(gait.Foot).ToArray();
        for (int t = 0; t < 600; t++)
        {
            Main.GlobalTimeWrappedHourly = t / 60f;
            Main.player[0].Center = boss.NPC.Center + new Vector2(70f * MathF.Sin(t * .01f), 650f);
            Tick(boss, NetmodeID.Server);
            Check(boss.NPC.Center == center && boss.NPC.velocity == Vector2.Zero, "nest resident never drifts or pursues an entrant");
            Check(!boss.NPC.boss && boss.NPC.damage == 0 && boss.NPC.dontTakeDamage && !boss.NPC.chaseable && boss.Music == -1,
                "resting spider suppresses fight flags, aggro and music");
            Check(encounter.AttackId == 0 && encounter.Timer == 0 && !boss.CheckActive(), "rest never starts attacks or runs the normal despawn rule");
            for (int i = 0; i < 8; i++) Check(gait.Foot(i) == feet[i], "resting contacts remain planted");
        }
        int slot = 0;
        Check(!boss.CanHitPlayer(Main.player[0], ref slot), "entering or touching the resting rig is harmless");
        var client = Spawn(new(9000f)); Snapshot(boss, client); Tick(client, NetmodeID.MultiplayerClient);
        Check(!client.NPC.boss && client.NPC.damage == 0 && client.NPC.dontTakeDamage && !client.CheckActive(), "resident snapshot immediately restores harmless client state");
        Main.player[0].Center = boss.NPC.Center + new Vector2(-832f, -688f);
        for (int t = 0; t < 90; t++) Tick(boss, NetmodeID.Server);
        Main.netMode = NetmodeID.SinglePlayer; boss.Load();
        var batch = new Microsoft.Xna.Framework.Graphics.SpriteBatch(); boss.PreDraw(batch, Vector2.Zero, Color.White);
        Check(batch.Commands.Count == 27, "resident draws the complete existing rig without attack effects");
        Check(batch.Commands.All(command => command.Color.A == 255), "resting dimming preserves opaque body and limbs");
        CaptureDrawing(boss, "Nest", 0, batch); boss.Unload();
        Luxcinder.LuxcinderWorld.downedFleshSacrificedFang = false; boss.OnKill();
        Check(!Luxcinder.LuxcinderWorld.downedFleshSacrificedFang, "removing a resting resident grants no victory flag");
        boss.SetMode(FangMode.Fight);
        Check(boss.NPC.boss && boss.NPC.damage == 40 && !boss.NPC.dontTakeDamage && boss.NPC.chaseable && boss.Music == MusicID.Boss1,
            "explicit wake restores the complete fighting defaults");
        Check(encounter.Phase == FangEncounterPhase.Arrival && encounter.AttackId == 0, "wake begins with the existing harmless arrival beat");
        Console.WriteLine("PASS nest residency: planted rig, harmless encounter flags, no pursuit/music, snapshot, deliberate wake and no preview victory");
    }
}
