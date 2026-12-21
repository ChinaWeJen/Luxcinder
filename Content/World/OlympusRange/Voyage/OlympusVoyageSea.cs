using SubworldLibrary;
using Terraria.GameContent.Generation;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.WorldBuilding;

namespace Luxcinder.Content.World.OlympusRange;

public sealed class OlympusVoyageSea : Subworld
{
    internal const int PreviousEastGateTileX = 1950;
    internal static int EastGateTileX => PreviousEastGateTileX +
        (OlympusDarkSea.CurrentSeaWidth - OlympusDarkSea.PreviousVoyageWidth);
    internal const int SeaHeight = 2400;
    internal static bool Active => SubworldSystem.Current is OlympusVoyageSea;

    public override int Width => OlympusDarkSea.SeaWidth;
    public override int Height => SeaHeight;
    public override bool ShouldSave => true;
    public override bool NormalUpdates => true;
    public override LocalizedText DisplayName => ModContent.GetInstance<OlympusDarkSea>().DisplayName;

    public override List<GenPass> Tasks => [new PassLegacy("Olympus Voyage Sea", (progress, _) =>
    {
        progress.Message = DisplayName.Value;
        int seed = Main.ActiveWorldFileData.Seed;
        int waterY = OlympusIsland.CoastalSeaLevel;
        Main.worldSurface = 1235;
        Main.rockLayer = 1500;
        Main.spawnTileX = OlympusConnectedIsland.ArrivalTileX;
        Main.spawnTileY = waterY - 1;
        GenVars.structures = new StructureMap();

        var voyages = ModContent.GetInstance<OlympusSeaVoyages>();
        var columns = voyages.GenerateFirst(seed, Width, Height, waterY);
        for (int x = 0; x < Width; x++)
            OlympusDarkSea.WriteSeafloorColumn(x, waterY, Height, columns[x]);
        OlympusDarkSea.FrameSeafloor(seed, columns, waterY, Height);
        Liquid.ReInit();
        WorldGen.WaterCheck();
        ModContent.GetInstance<OlympusDarkSeaBuildingEncounters>().PlacePreparedRoute(voyages.RouteSeed(seed));
    })];

    public override void DrawMenu(GameTime gameTime)
    {
        if (!ModContent.GetInstance<OlympusVoyage>().CoversLoadingMenu)
            base.DrawMenu(gameTime);
    }

    public override void PostReadFile() => OlympusConnectedIsland.PrepareLoadedCoast();

    public override void OnLoad()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient) return;

        ModContent.GetInstance<OlympusDarkSeaSeafloor>().RecoverVoyageProfile();
        ModContent.GetInstance<OlympusSeaVoyages>().ResumePending();
    }
}
