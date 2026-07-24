#nullable enable
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Vanilla;

public sealed class GuideDialogueGlobalNPC : GlobalNPC
{
    private const string LonelyCourageKey = "Mods.Luxcinder.VanillaGuide.Chat.LonelyCourage";

    public override void GetChat(NPC npc, ref string chat)
    {
        if (npc.type == NPCID.Guide && Main.rand.NextBool(8))
            chat = Language.GetTextValue(LonelyCourageKey);
    }
}
