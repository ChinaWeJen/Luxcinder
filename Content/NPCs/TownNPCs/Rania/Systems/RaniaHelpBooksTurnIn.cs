#nullable enable
using System.Collections.Generic;
using Luxcinder.Content.Achievements;
using Luxcinder.Content.Items.Mission.One;
using Luxcinder.Content.Tiles.Building.StoryRuins;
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

    internal static bool IsTurnedIn(RuinsSiteId id) => id switch
    {
        RuinsSiteId.AncientRomanGate => LuxcinderWorld.raniaHelpBookEncyclopediaTurnedIn,
        RuinsSiteId.FateEntrustedStatue => LuxcinderWorld.raniaHelpBookScienceTechTurnedIn,
        RuinsSiteId.SpeechlessSeaRuins => LuxcinderWorld.raniaHelpBookSurvivalGuideTurnedIn,
        _ => true,
    };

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
            RuinsSiteId.AncientRomanGate,
            ref LuxcinderWorld.raniaHelpBookEncyclopediaTurnedIn,
            ModContent.ItemType<EndlessFairytale>(),
            ref consumed);

        changed |= TryTurnInOne(
            player,
            RuinsSiteId.FateEntrustedStatue,
            ref LuxcinderWorld.raniaHelpBookScienceTechTurnedIn,
            ModContent.ItemType<ReversedPrayer>(),
            ref consumed);

        changed |= TryTurnInOne(
            player,
            RuinsSiteId.SpeechlessSeaRuins,
            ref LuxcinderWorld.raniaHelpBookSurvivalGuideTurnedIn,
            ModContent.ItemType<StrandedLogbook>(),
            ref consumed);

        if (consumed != null && consumed.Count > 0)
            consumptionSummary = string.Join(", ", consumed);

        if (changed)
        {
            player.GetModPlayer<LuxAchievementProgress>().DeliveredRaniaBook = true;
            if (Main.netMode == NetmodeID.Server)
            {
                NetMessage.SendData(MessageID.WorldData);
            }
        }

        if (AllBooksTurnedIn)
            TryCompleteHelpMission(player.whoAmI);

        return changed;
    }

    private static bool TryTurnInOne(Player player, RuinsSiteId id, ref bool alreadyTurnedIn,
        int itemType, ref List<string>? consumed)
    {
        if (alreadyTurnedIn)
            return false;

        int slot = System.Array.FindIndex(player.inventory, item => RuinsBookRecoverySystem.IsCurrent(id, item, itemType));
        if (slot < 0 || global::Luxcinder.Functions.Networking.LuxNet.ConsumeInventorySlot(player, slot, 1) <= 0)
            return false;

        alreadyTurnedIn = true;
        RuinsRestorationWorldSystem.MarkRewardClaimed(itemType);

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
