#nullable enable
using System.Collections.Generic;
using Luxcinder.Content.Items.Mission.One;
using Luxcinder.Functions.Features.Missions.API;
using Luxcinder.Functions.Features.Missions.Core;
using Luxcinder.Functions.Features.Missions.Runtime;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.TownNPCs.Rania;

internal static class RaniaHelpBooksTurnIn
{
    public static bool AllBooksTurnedIn =>
        LuxcinderWorld.raniaHelpBookEncyclopediaTurnedIn &&
        LuxcinderWorld.raniaHelpBookScienceTechTurnedIn &&
        LuxcinderWorld.raniaHelpBookSurvivalGuideTurnedIn;

    public static bool TryAutoTurnInAndMaybeComplete(Player player, out string? consumptionSummary)
    {
        consumptionSummary = null;

        if (player == null || !player.active)
            return false;

        if (!MissionAPI.IsAccepted(RaniaMissions.Help) || MissionAPI.IsCompleted(RaniaMissions.Help))
            return false;

        List<string>? consumed = null;
        bool changed = false;

        changed |= TryTurnInOne(
            player,
            ref LuxcinderWorld.raniaHelpBookEncyclopediaTurnedIn,
            ModContent.ItemType<AuthorlessLogbook>(),
            ref consumed);

        changed |= TryTurnInOne(
            player,
            ref LuxcinderWorld.raniaHelpBookScienceTechTurnedIn,
            ModContent.ItemType<ReversedPrayer>(),
            ref consumed);

        changed |= TryTurnInOne(
            player,
            ref LuxcinderWorld.raniaHelpBookSurvivalGuideTurnedIn,
            ModContent.ItemType<UnfinishedFairyTale>(),
            ref consumed);

        if (consumed != null && consumed.Count > 0)
            consumptionSummary = string.Join(", ", consumed);

        if (changed)
        {
            if (Main.netMode == NetmodeID.Server)
            {
                NetMessage.SendData(MessageID.WorldData);
            }
        }

        if (AllBooksTurnedIn)
            TryCompleteHelpMission(player.whoAmI);

        return changed;
    }

    private static bool TryTurnInOne(Player player, ref bool alreadyTurnedIn, int itemType, ref List<string>? consumed)
    {
        if (alreadyTurnedIn)
            return false;

        int removed = ConsumeItemFromInventory(player, itemType, 1);
        if (removed <= 0)
            return false;

        alreadyTurnedIn = true;

        consumed ??= new List<string>();
        consumed.Add(GetItemNameSafe(itemType));
        return true;
    }

    private static void TryCompleteHelpMission(int completingWhoAmI)
    {
        if (MissionAPI.IsCompleted(RaniaMissions.Help))
            return;

        if (Main.netMode == NetmodeID.Server)
        {
            ModContent.GetInstance<MissionWorldSystem>().TryComplete(RaniaMissions.Help, completingWhoAmI);
            return;
        }

        if (Main.netMode == NetmodeID.SinglePlayer)
            MissionAPI.Complete(RaniaMissions.Help);
    }

    private static int ConsumeItemFromInventory(Player player, int itemType, int amount)
    {
        if (player == null || amount <= 0)
            return 0;

        int remaining = amount;
        for (int i = 0; i < player.inventory.Length && remaining > 0; i++)
        {
            Item item = player.inventory[i];
            if (item == null || item.IsAir || item.type != itemType)
                continue;

            int take = remaining <= item.stack ? remaining : item.stack;
            item.stack -= take;
            remaining -= take;
            if (item.stack <= 0)
                item.TurnToAir();

            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.SyncEquipment, -1, -1, null, player.whoAmI, i);
        }

        return amount - remaining;
    }

    private static string GetItemNameSafe(int itemType)
    {
        try
        {
            Item item = new Item();
            item.SetDefaults(itemType);
            return item.Name ?? $"Item:{itemType}";
        }
        catch
        {
            return $"Item:{itemType}";
        }
    }
}
