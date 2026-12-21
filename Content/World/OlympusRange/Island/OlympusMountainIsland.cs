using SubworldLibrary;
using Terraria.Localization;
using Terraria.ModLoader;

namespace Luxcinder.Content.World.OlympusRange;

public sealed class OlympusMountainIsland : OlympusIsland
{
    // The island coast samples the same profile at this offshore offset.
    internal const int WestGateTileX = OlympusVoyageSea.PreviousEastGateTileX - OlympusConnectedIsland.OffshoreExtension;
    internal static float OffshoreBackdrop(float worldX)
    {
        if (OlympusMainWorld.Active)
        {
            float atSea = OlympusDarkSeaIncidents.Fade((OlympusMainWorld.SeaStart - 176f) * 16f,
                (OlympusMainWorld.SeaStart - 62f) * 16f, worldX);
            return atSea * (1f - OlympusDarkSeaIncidents.Fade(OlympusIsland.HarborApproachX, PierWestX, worldX));
        }
        if (SubworldSystem.Current is not OlympusMountainIsland) return 0f;
        float fadeStart = Math.Max(HarborApproachX, (WestGateTileX + 40) * 16f);
        return 1f - MathHelper.SmoothStep(0f, 1f, (worldX - fadeStart) / Math.Max(16f, PierWestX - fadeStart));
    }

    internal static float HorizonOffset => SubworldSystem.Current is OlympusMountainIsland
        ? WestGateTileX * 16f : OlympusVoyageSea.Active ? OlympusVoyageSea.EastGateTileX * 16f : 0f;

    public override LocalizedText DisplayName => ModContent.GetInstance<OlympusIsland>().DisplayName;
    public override void PostReadFile() => OlympusConnectedIsland.PrepareLoadedCoast();
}
