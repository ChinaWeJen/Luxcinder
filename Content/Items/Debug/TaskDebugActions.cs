using Luxcinder.Functions.Features.Blueprints;
using Luxcinder.Functions.Features.GloomMessenger;
using Terraria;

namespace Luxcinder.Content.Items.Debug;

internal static class TaskDebugActions
{
    public static void AddGloomMessenger(Player player) =>
        player?.GetModPlayer<GloomMessengerPlayer>().DebugAddGloomMessenger();

    public static void RemoveGloomMessenger(Player player) =>
        player?.GetModPlayer<GloomMessengerPlayer>().DebugRemoveGloomMessenger();

    public static void ResetRaniaWorldFlags()
    {
        LuxcinderWorld.raniaHelpBookEncyclopediaTurnedIn = false;
        LuxcinderWorld.raniaHelpBookScienceTechTurnedIn = false;
        LuxcinderWorld.raniaHelpBookSurvivalGuideTurnedIn = false;
        LuxcinderWorld.raniaPhase1FollowupSeen = false;
        LuxcinderWorld.raniyaGuideHandbookIssued = false;

        LuxcinderWorld.deepLightTowerPlaced = false;
        LuxcinderWorld.dimLightSanctuaryPlaced = false;
        LuxcinderWorld.dimLightSanctuaryHasAnchor = false;
        LuxcinderWorld.dimLightSanctuaryAnchorTileX = 0;
        LuxcinderWorld.dimLightSanctuaryAnchorTileY = 0;

        LuxcinderWorld.downedNightmaresNucleus = false;
        LuxcinderWorld.downedFleshSacrificedFang = false;
        LuxcinderWorld.downedNightmareCore = false;

        BlueprintWorldSystem.DebugClearUnlocked();
    }
}
