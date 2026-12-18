using Terraria.Localization;
using Terraria.ModLoader;

namespace Luxcinder.Content.World.OlympusRange;

public sealed class OlympusMountainIsland : OlympusIsland
{
    // The island coast samples the same profile at this offshore offset.
    internal const int WestGateTileX = OlympusVoyageSea.PreviousEastGateTileX - OlympusConnectedIsland.OffshoreExtension;

    public override LocalizedText DisplayName => ModContent.GetInstance<OlympusIsland>().DisplayName;
    public override void PostReadFile() => OlympusConnectedIsland.PrepareLoadedCoast();
}
