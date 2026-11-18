using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.AquariusMirus;

public sealed partial class AquariusMirus
{
    private bool _tridentSummoned;

    private GloomSeaTrident FindOwnedTrident()
    {
        for (int i = 0; i < Main.maxNPCs; i++)
            if (Main.npc[i].active && Main.npc[i].ai[0] == NPC.whoAmI + 1
                && Main.npc[i].ModNPC is GloomSeaTrident trident && !trident.IsRemnant) return trident;
        return null;
    }

    private void UpdateTridentCompanion()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !IsPhaseTransition
            || !GloomSeaTridentTimeline.ShouldSummon(NPC.life, NPC.lifeMax, _tridentSummoned)) return;
        for (int i = 0; i < Main.maxNPCs; i++)
            if (Main.npc[i].active && Main.npc[i].ModNPC is GloomSeaTrident existing && !existing.IsRemnant
                && Main.npc[i].ai[0] == NPC.whoAmI + 1)
            { _tridentSummoned = true; NPC.netUpdate = true; return; }
        Vector2 origin = HasIntroAnchor ? IntroOrigin : NPC.Bottom;
        int index = NPC.NewNPC(NPC.GetSource_FromAI(), (int)origin.X, (int)origin.Y,
            ModContent.NPCType<GloomSeaTrident>(), ai0: NPC.whoAmI + 1, Target: NPC.target);
        if ((uint)index >= Main.maxNPCs || Main.npc[index].ModNPC is not GloomSeaTrident trident) return;
        trident.Initialize(NPC, origin);
        _tridentSummoned = true;
        NPC.netUpdate = true;
        if (Main.netMode == NetmodeID.Server) NetMessage.SendData(MessageID.SyncNPC, number: index);
    }

    private void ClearOwnedTrident()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient) return;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC trident = Main.npc[i];
            if (trident.active && trident.ModNPC is GloomSeaTrident companion && !companion.IsRemnant && trident.ai[0] == NPC.whoAmI + 1)
                FloatingStonePillar.Despawn(trident);
        }
    }
}
