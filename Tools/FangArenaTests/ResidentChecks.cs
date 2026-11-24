using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader.IO;
using Luxcinder.Common.Systems;
using Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang;

internal static class ResidentChecks
{
    internal static void Run(FangArenaSystem system, TagCompound metadata, Action<bool, string> check)
    {
        void Reset()
        {
            system.LoadWorldData(metadata); Main.netMode = NetmodeID.Server; Main.GameUpdateCount = 60;
            foreach (NPC npc in Main.npc) npc.active = false;
            foreach (Player player in Main.player) { player.active = player.dead = false; player.Center = Vector2.Zero; }
            Collision.Blocked = false; global::Luxcinder.LuxcinderWorld.downedFleshSacrificedFang = false; NetMessage.Count = 0;
        }
        Reset(); system.PostUpdateNPCs();
        check(FangArenaSystem.Resident == null, "Empty arena must not allocate an NPC");
        Main.player[0].active = true; Main.player[0].Center = FangArenaSystem.EntryAnchor.ToVector2() * 16f + new Vector2(8f);
        Main.netMode = NetmodeID.MultiplayerClient; system.PostUpdateNPCs();
        check(FangArenaSystem.Resident == null, "Client must not create residents");
        Main.netMode = NetmodeID.Server; Collision.Blocked = true; system.PostUpdateNPCs();
        check(FangArenaSystem.Resident == null, "Blocked nest must preserve player construction");
        Collision.Blocked = false; system.PostUpdateNPCs(); NPC resident = FangArenaSystem.Resident;
        check(resident?.ModNPC is FleshSacrificedFang fang && fang.IsNestDormant, "Entering arena creates the resting actor");
        check(resident.Center == FangArenaSystem.BossAnchor.ToVector2() * 16f + new Vector2(8f), "Resident must use saved boss anchor");
        Main.player[0].Center = FangArenaSystem.KnotWorld + new Vector2(-64f, 0f);
        check(FangArenaSystem.CanPull(Main.player[0], resident), "Knot can be reached from the neighboring side tread");
        Main.player[0].Center = FangArenaSystem.KnotWorld + new Vector2(97f, 0f);
        check(!FangArenaSystem.CanPull(Main.player[0], resident), "Knot rejects out-of-range interaction");
        Main.player[0].Center = FangArenaSystem.KnotWorld;
        Main.player[0].dead = true;
        check(!FangArenaSystem.CanPull(Main.player[0], resident) && !FangArenaSystem.HasNestWitness, "Dead players cannot pull or preserve awakening");
        Main.player[0].dead = false; Collision.Blocked = true;
        check(!FangArenaSystem.CanPull(Main.player[0], resident), "Blocked knot does not clear construction or accept interaction");
        Collision.Blocked = false;
        Main.npc[1].active = true; Main.npc[1].ModNPC = new FleshSacrificedFang();
        check(!FangArenaSystem.CanPull(Main.player[0], resident), "Another spider encounter prevents knot activation");
        Main.npc[1].active = false;
        for (int t = 0; t < 5; t++) system.PostUpdateNPCs();
        check(Main.npc.Count(n => n.active) == 1 && NetMessage.Count == 1, "Repeated observations must neither duplicate nor resynchronize the spawn");
        Main.player[0].active = false; system.PostUpdateNPCs();
        check(FangArenaSystem.Resident == null, "Unobserved resting actor must release its NPC slot");
        Main.player[0].active = true; system.PostUpdateNPCs(); resident = FangArenaSystem.Resident;
        ((FleshSacrificedFang)resident.ModNPC).SetMode(FangMode.Fight);
        check(!FangArenaSystem.CanPull(Main.player[0], resident), "Fighting spiders cannot receive another activation");
        Main.player[0].active = false; system.PostUpdateNPCs();
        check(resident.active, "Resident manager must not remove an ongoing fight");
        resident.active = false; Main.player[0].active = true; global::Luxcinder.LuxcinderWorld.downedFleshSacrificedFang = true;
        Main.player[0].Center = FangArenaSystem.EntryAnchor.ToVector2() * 16f + new Vector2(8f);
        system.PostUpdateNPCs(); check(FangArenaSystem.Resident == null, "Victory keeps the nest empty away from the knot");
        Main.player[0].Center = FangArenaSystem.KnotWorld;
        system.PostUpdateNPCs(); resident = FangArenaSystem.Resident;
        check(FangArenaSystem.CanPull(Main.player[0], resident), "Returning to the knot enables a new harmless resident after victory");
        global::Luxcinder.LuxcinderWorld.downedFleshSacrificedFang = false;
        foreach (NPC npc in Main.npc) npc.active = true;
        check(FangArenaSystem.EnsureResident(Main.player[0]) == Main.npc[0], "Existing boss must be reused before allocating a second one");
        foreach (NPC npc in Main.npc) npc.type = 2;
        check(FangArenaSystem.EnsureResident(Main.player[0]) == null, "No free slot must fail without replacing another actor");
        Reset(); system.ClearWorld(); Main.player[0].active = true; system.PostUpdateNPCs();
        check(FangArenaSystem.Resident == null, "A world without arena metadata must never receive an arena boss");
        Reset();
        Console.WriteLine("PASS resident authority, saved placement, obstruction, no duplication, slot exhaustion, departure, defeat and old-world isolation");
    }
}
