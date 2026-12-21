using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.WorldBuilding;
using SubworldLibrary;

namespace Luxcinder.Content.World.OlympusRange;

public sealed class OlympusConnectedIsland : OlympusIsland
{
    internal const int OffshoreExtension = 880;
    private const int AddedSeaWidth = OlympusDarkSea.SeaWidth - OlympusDarkSea.PreviousVoyageWidth;
    internal const int ExpandedWidth = IslandWidth + OffshoreExtension + AddedSeaWidth;
    internal const int GateTileX = 140;
    internal const int ArrivalTileX = GateTileX + 6;

    internal static int CurrentOffshoreExtension => OlympusMainWorld.Active ? OlympusMainWorld.SeaStart + OffshoreExtension + AddedSeaWidth : Main.maxTilesX == ExpandedWidth
        ? OffshoreExtension + AddedSeaWidth : OffshoreExtension;
    internal static int CurrentSeaWidth => OlympusMainWorld.Active ? OlympusDarkSea.SeaWidth : OlympusDarkSea.PreviousVoyageWidth + CurrentOffshoreExtension - OffshoreExtension;

    public override int Width => ExpandedWidth;
    public override LocalizedText DisplayName => ModContent.GetInstance<OlympusIsland>().DisplayName;

    public override void CopyMainWorldData()
    {
        SubworldSystem.CopyWorldData("Luxcinder:VoyageTime", Main.time + (Main.dayTime ? 0d : Main.dayLength));
        SubworldSystem.CopyWorldData("Luxcinder:VoyageMoon", Main.moonPhase);
        OlympusDarkSea.CopyVoyageWeather();
    }

    public override void ReadCopiedMainWorldData()
    {
        if (!Connected) return;
        double time = SubworldSystem.ReadCopiedWorldData<double>("Luxcinder:VoyageTime");
        Main.dayTime = time < Main.dayLength;
        Main.time = Main.dayTime ? time : time - Main.dayLength;
        Main.moonPhase = SubworldSystem.ReadCopiedWorldData<int>("Luxcinder:VoyageMoon");
        OlympusDarkSea.RestoreVoyageWeather();
    }

    public override void OnLoad()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient) return;

        ModContent.GetInstance<OlympusDarkSeaSeafloor>().RecoverVoyageProfile();
        ModContent.GetInstance<OlympusSeaVoyages>().ResumePending();
    }

    public override void PostReadFile() => PrepareLoadedCoast();

    internal static void PrepareLoadedCoast()
    {
        GenVars.waterLine = Main.maxTilesY;
        // The sea is filled to its final level during generation. Register active
        // liquids once and let the normal world updates settle isolated pockets after spawn.
        Liquid.quickSettle = false;
        WorldGen.WaterCheck();
        Main.weatherCounter = WorldGen.genRand.Next(3600, 18000);
        Cloud.resetClouds();
        NPC.setFireFlyChance();
        if (Main.slimeRainTime > 0d) Main.StartSlimeRain(false);
        NPC.SetWorldSpecificMonstersByWorldID();
    }

#if !LUXCINDER_PRODUCTION
    public override void OnExit() => DevelopmentBridge.DarkSeaWorkbench.Current?.Stop();
#endif
}
