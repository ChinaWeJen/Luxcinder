using Luxcinder.Content.Items.Vehicles;
using Luxcinder.Functions.Features.LockedItems;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Vanilla;

public sealed class GuideDialogueGlobalNPC : GlobalNPC
{
    private const string LonelyCourageKey = "Mods.Luxcinder.VanillaGuide.Chat.LonelyCourage";
    private const string ChatRoot = "Mods.Luxcinder.VanillaGuide.Chat.";

    public override void GetChat(NPC npc, ref string chat)
    {
        if (npc.type != NPCID.Guide)
            return;

        if (CanOfferLegacyBoat(npc))
        {
            Player player = Main.LocalPlayer;
            if (!OlympusBoatItem.IsCarried(player) &&
                !player.GetModPlayer<LuxLockedItemPlayer>().TryReceiveLockedItem(new Item(ModContent.ItemType<OlympusBoatItem>())))
            {
                chat = Language.GetTextValue(ChatRoot + "LegacyBoatInventoryFull");
                return;
            }

            player.GetModPlayer<GuideBoatPlayer>().ReceivedBoatHelp = true;
            chat = Language.GetTextValue(ChatRoot + "LegacyBoatDirections");
        }
        else if (Main.rand.NextBool(8))
            chat = Language.GetTextValue(LonelyCourageKey);
    }

    public override void PostDraw(NPC npc, SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (CanOfferLegacyBoat(npc))
        {
            Vector2 position = npc.Top - screenPos + new Vector2(0f, npc.gfxOffY - 14f);
            Utils.DrawBorderString(spriteBatch, "!", position, Color.Yellow, 1f, 0.5f, 0.5f);
        }
    }

    private static bool CanOfferLegacyBoat(NPC npc) =>
        npc.type == NPCID.Guide && !Main.dedServ && GuideBoatWorld.CanOfferBoat &&
        Main.LocalPlayer.active && !Main.LocalPlayer.GetModPlayer<GuideBoatPlayer>().ReceivedBoatHelp;
}
