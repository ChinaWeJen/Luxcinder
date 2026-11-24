using Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang;
using Luxcinder.Common.Systems;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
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
        int head = 17;
        boss.BossHeadSlot(ref head);
        Check(head == -1, "resting spider hides the vanilla boss bar and map icon");
        var client = Spawn(new(9000f)); Snapshot(boss, client); Tick(client, NetmodeID.MultiplayerClient);
        Check(!client.NPC.boss && client.NPC.damage == 0 && client.NPC.dontTakeDamage && !client.CheckActive(), "resident snapshot immediately restores harmless client state");
        Main.player[0].Center = boss.NPC.Center + new Vector2(-832f, -688f);
        for (int t = 0; t < 90; t++) Tick(boss, NetmodeID.Server);
        Main.netMode = NetmodeID.SinglePlayer; boss.Load();
        var batch = new Microsoft.Xna.Framework.Graphics.SpriteBatch(); boss.PreDraw(batch, Vector2.Zero, Color.White);
        Check(batch.Commands.Count == 27, "resident draws the complete existing rig without attack effects");
        Check(batch.Commands.All(command => command.Color.A == 255), "resting dimming preserves opaque body and limbs");
        CaptureDrawing(boss, "Nest", 0, batch);
        CheckNestLighting(boss);
        boss.Unload();
        Luxcinder.LuxcinderWorld.downedFleshSacrificedFang = false; boss.OnKill();
        Check(!Luxcinder.LuxcinderWorld.downedFleshSacrificedFang, "removing a resting resident grants no victory flag");
        boss.SetMode(FangMode.Fight);
        head = 17;
        boss.BossHeadSlot(ref head);
        Check(head == 17, "combat restores the registered boss head and progress bar");
        Check(boss.NPC.boss && boss.NPC.damage == FleshSacrificedFang.ClassicDamage && !boss.NPC.dontTakeDamage && boss.NPC.chaseable && boss.Music == MusicID.Boss1,
            "explicit wake restores the complete fighting defaults");
        Check(encounter.Phase == FangEncounterPhase.Arrival && encounter.AttackId == 0, "wake begins with the existing harmless arrival beat");
        var clientScaled = Spawn(center);
        try
        {
            Main.expertMode = true;
            Main.masterMode = true;
            boss.SetMode(FangMode.Nest);
            boss.ApplyDifficultyAndPlayerScaling(2, 1f, 1f);
            clientScaled.ApplyDifficultyAndPlayerScaling(2, 1f, 1f);
            Check(boss.NPC.damage == 0 && boss.NPC.lifeMax == 14700, "master party scaling leaves the resident harmless");
            boss.SetMode(FangMode.Fight);
            Snapshot(boss, clientScaled);
            Check(boss.NPC.damage == 48 && clientScaled.NPC.damage == 48 && boss.NPC.defense == 16,
                "awakening and network snapshots retain scaled damage");
        }
        finally { Main.expertMode = Main.masterMode = false; }
        Console.WriteLine("PASS nest residency: planted rig, harmless encounter flags, no pursuit/music, snapshot, deliberate wake and no preview victory");
    }

    private static void CheckNestLighting(FleshSacrificedFang boss)
    {
        Vector2 oldCenter = boss.NPC.Center;
        Color ambient = new(12, 8, 7);
        try
        {
            FangArenaSystem.HasArena = true;
            Lighting.Ambient = ambient;
            var resting = Draw();
            Check(resting.Commands.Min(c => c.Color.R) >= 65, "dark nest lighting exposes the resting silhouette");
            boss.SetMode(FangMode.Fight);
            var fighting = Draw();
            byte chest = ChestRed(fighting);
            Check(chest >= 140 && chest > ChestRed(resting), "the torso emerges from the resting shadow");
            Check(fighting.Commands.Min(c => c.Color.R) >= 100, "the dimmer toes remain visible in combat");

            Rectangle arena = FangArenaSystem.ArenaBounds;
            boss.NPC.Center = new Vector2((arena.Right + 6) * 16f, oldCenter.Y);
            byte blended = ChestRed(Draw());
            Check(blended < chest && blended > ambient.R, "light fades as the rig leaves the nest");
            boss.NPC.Center = new Vector2((arena.Right + 14) * 16f, oldCenter.Y);
            Check(ChestRed(Draw()) == ambient.R, "fights outside the nest use ordinary lighting");
        }
        finally
        {
            boss.NPC.Center = oldCenter;
            boss.SetMode(FangMode.Nest);
            Lighting.Ambient = Color.White;
            FangArenaSystem.HasArena = false;
        }

        SpriteBatch Draw()
        {
            var batch = new SpriteBatch();
            boss.PreDraw(batch, Vector2.Zero, ambient);
            return batch;
        }

        static byte ChestRed(SpriteBatch batch) => batch.Commands.Single(c => c.Texture.Path.EndsWith("SpiderThorax")).Color.R;
    }
}
