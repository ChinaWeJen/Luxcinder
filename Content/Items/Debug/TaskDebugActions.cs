using Luxcinder.Functions.BlueprintSystem;

namespace Luxcinder.Content.Items.Debug;

internal static class TaskDebugActions
{
    public static void ResetSiayWorldFlags()
    {
        LuxcinderWorld.siayHelpBookEncyclopediaTurnedIn = false;
        LuxcinderWorld.siayHelpBookScienceTechTurnedIn = false;
        LuxcinderWorld.siayHelpBookSurvivalGuideTurnedIn = false;
        LuxcinderWorld.siayPhase1FollowupSeen = false;
        LuxcinderWorld.sylviaGuideHandbookIssued = false;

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
