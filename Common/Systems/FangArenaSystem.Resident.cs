using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang;

namespace Luxcinder.Common.Systems;

public sealed partial class FangArenaSystem
{
    private const float RematchKnotRange = 15f * 16f;

    internal static NPC Resident
    {
        get
        {
            int type = ModContent.NPCType<FleshSacrificedFang>();
            for (int i = 0; i < Main.maxNPCs; i++)
                if (Main.npc[i].active && Main.npc[i].type == type) return Main.npc[i];
            return null;
        }
    }

    internal static bool NestClear
    {
        get
        {
            Vector2 center = BossAnchor.ToVector2() * 16f + new Vector2(8f);
            return HasArena && !Collision.SolidCollision(center - new Vector2(320f, 384f), 640, 768);
        }
    }

    internal static NPC EnsureResident(Player observer)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !HasArena || observer?.active != true || observer.dead) return null;
        NPC existing = Resident;
        if (existing != null) return existing;
        if (!NestClear) return null;
        Vector2 center = BossAnchor.ToVector2() * 16f + new Vector2(8f);
        int index = NPC.NewNPC(new EntitySource_Misc("FangNestResident"), (int)center.X, (int)center.Y,
            ModContent.NPCType<FleshSacrificedFang>(), ai1: (float)FangMode.Nest, Target: observer.whoAmI);
        if ((uint)index >= Main.maxNPCs) return null;
        NPC resident = Main.npc[index]; resident.Center = center;
        // Initialize contacts after NewNPC's bottom-aligned spawn coordinates are corrected to the nest root.
        ((FleshSacrificedFang)resident.ModNPC).SetMode(FangMode.Nest);
        if (Main.netMode == NetmodeID.Server) NetMessage.SendData(MessageID.SyncNPC, number: index);
        return resident;
    }

    public override void PostUpdateNPCs()
    {
        if (!HasArena || Main.netMode == NetmodeID.MultiplayerClient || Main.GameUpdateCount % 60 != 0) return;
        Player observer = null;
        for (int i = 0; i < Main.maxPlayers; i++)
            if (Main.player[i].active && !Main.player[i].dead && Contains(Main.player[i], 48)
                && (!LuxcinderWorld.downedFleshSacrificedFang
                    || Vector2.DistanceSquared(Main.player[i].Center, KnotWorld) <= RematchKnotRange * RematchKnotRange))
            { observer = Main.player[i]; break; }
        NPC resident = Resident;
        if (resident != null)
        {
            if (observer == null && resident.ModNPC is FleshSacrificedFang fang && fang.IsNestPassive)
            {
                resident.active = false; resident.netUpdate = true;
                if (Main.netMode == NetmodeID.Server) NetMessage.SendData(MessageID.SyncNPC, number: resident.whoAmI);
            }
            return;
        }
        if (observer != null) EnsureResident(observer);
    }
}
