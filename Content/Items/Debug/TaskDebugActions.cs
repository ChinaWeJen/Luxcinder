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

    public static void ResetSiayWorldFlags()
    {
        LuxcinderWorld.siayHelpBookEncyclopediaTurnedIn = false;
        LuxcinderWorld.siayHelpBookScienceTechTurnedIn = false;
        LuxcinderWorld.siayHelpBookSurvivalGuideTurnedIn = false;
        LuxcinderWorld.siayPhase1FollowupSeen = false;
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
