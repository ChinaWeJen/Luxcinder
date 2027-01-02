using Microsoft.Xna.Framework;
using SubworldLibrary;
using Terraria;
using Terraria.GameContent.Generation;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.WorldBuilding;

namespace Luxcinder.Content.World.OlympusRange;
public sealed partial class OlympusDarkSea : Subworld
{
    private const string CrossingClockKey = "Luxcinder:OlympusCrossingClock";
    private const string CrossingMoonKey = "Luxcinder:OlympusCrossingMoonPhase";
    private const string CrossingSeedKey = "Luxcinder:OlympusCrossingSeed";
    private const string VoyageWeatherKey = "Luxcinder:OlympusVoyageWeather";
    internal const int OriginalSeaWidth = 600;
    private const int PreviousSeaWidth = OriginalSeaWidth * 13 / 10;
    private const int SavedSeaWidth = PreviousSeaWidth * 135 / 100;
    internal const int PreviousVoyageWidth = SavedSeaWidth * 2;
    internal const int SeaWidth = PreviousVoyageWidth * 3 / 2;
    // The coastal fades cross half strength at 5% and 95% of the map width.
    private static readonly Vector4 StormLayoutRange = new(12f, 48f, 552f, 588f);
    private static readonly Vector4 ConnectedStormLayoutRange = new(52f, 96f, 530f, 585f);
#if !LUXCINDER_PRODUCTION
    private static readonly Vector4 CalmPreviewStormLayoutRange = new(147f, 233f, 367f, 457f);
#endif
    private const int PreviousSeaHeight = 768;
    private const int SeaHeight = 582;
    internal const int LegacyWaterY = 121;
    internal static int WaterY => OlympusVoyageSea.Active ? OlympusIsland.CoastalSeaLevel :
        OlympusIsland.Connected ? OlympusIsland.SeaLevel : LegacyWaterY;
    internal static int DeckY => WaterY - 1;
    private const float SeaDepthScale = .75f;
    private const int MinDeepSeaDepth = 360;
    internal const int MaxDeepSeaDepth = 436;
    private static readonly int[] OriginalSeepSites = [275, 315, 328];
    private static readonly int[] PreviousSeepSites = ScaleSeepSites(PreviousSeaWidth);
    private static readonly int[] SavedSeepSites = ScaleSeepSites(SavedSeaWidth);
    private static readonly int[] PreviousVoyageSeepSites = ScaleSeepSites(PreviousVoyageWidth);
    private static readonly int[] ExpandedSeepSites = ScaleSeepSites(SeaWidth);

    internal static bool LegacyActive => SubworldSystem.Current is OlympusDarkSea;
    internal static bool VoyageActive => OlympusVoyageSea.Active || OlympusIsland.Connected;
    internal static bool Active => LegacyActive || VoyageActive;
    internal static bool Local => At(Main.LocalPlayer.Center.X);
    internal static bool At(float worldX) => LegacyActive ||
        (VoyageActive && worldX >= OlympusMainWorld.SeaStart * 16f && worldX < SeaEnd * 16f);

    internal static float CoastBlend(float worldX)
    {
        if (LegacyActive) return 1f;
        if (!VoyageActive) return 0f;

        int east = OlympusVoyageSea.Active ? OlympusVoyageSea.EastGateTileX : SeaEnd;
        return 1f - MathHelper.SmoothStep(0f, 1f, (worldX / 16f - (east - 220f)) / 220f);
    }

    internal static float WaterBlend(float worldX)
    {
        if (!VoyageActive) return LegacyActive ? 1f : 0f;
        float tilesFromGate = worldX / 16f - OlympusMainWorld.SeaStart - OlympusConnectedIsland.GateTileX;
        return MathHelper.SmoothStep(0f, 1f, (tilesFromGate - 12f) / 182f) * CoastBlend(worldX);
    }

    internal static int CurrentSeaWidth => LegacyActive || OlympusVoyageSea.Active
        ? Main.maxTilesX : OlympusIsland.Connected ? OlympusConnectedIsland.CurrentSeaWidth : SeaWidth;
    internal static int SeaEnd => OlympusMainWorld.SeaStart + CurrentSeaWidth;
    private static int[] _mainlandSeeps = [];
    private static int _seepOrigin;
    internal static ReadOnlySpan<int> SeepSites
    {
        get
        {
            int origin = OlympusMainWorld.SeaStart;
            if (origin == 0) return SeepSitesForWidth(CurrentSeaWidth);
            if (_seepOrigin != origin)
            {
                _mainlandSeeps = Array.ConvertAll(ExpandedSeepSites, x => origin + x);
                _seepOrigin = origin;
            }
            return _mainlandSeeps;
        }
    }
    internal static ReadOnlySpan<int> SeepSitesForWidth(int width) => width switch
    {
        OriginalSeaWidth => OriginalSeepSites,
        PreviousSeaWidth => PreviousSeepSites,
        SavedSeaWidth => SavedSeepSites,
        PreviousVoyageWidth => PreviousVoyageSeepSites,
        _ => ExpandedSeepSites
    };
    private static int WestMooring => (int)MathF.Round(FromLayoutX(82f));
    private static int EastMooring => (int)MathF.Round(FromLayoutX(518f));
    private static float CurrentWidthScale => CurrentSeaWidth / (float)OriginalSeaWidth;

    internal static float ToLayoutX(float x) => (x - OlympusMainWorld.SeaStart) / CurrentWidthScale;
    internal static float FromLayoutX(float x) => OlympusMainWorld.SeaStart + x * CurrentWidthScale;
    internal static float LayoutEdgeDistance(float x) => Math.Min(x - OlympusMainWorld.SeaStart, SeaEnd - 1 - x) / CurrentWidthScale;

    internal static string Text(string key) => Language.GetTextValue("Mods.Luxcinder.OlympusVoyage." + key);
    internal static int ExitSide(Player player) => OlympusVoyage.WorldBoundarySide(player);

    internal static bool AtWestBoat(Player player) =>
        Math.Abs(player.Center.X / 16f - WestMooring) <= 8f &&
        Math.Abs(player.Bottom.Y / 16f - DeckY) <= 6f;

    internal static Vector2 EastBoatPosition(Player player) =>
        new(EastMooring * 16f - player.width * .5f, OlympusVoyageBoat.DeckWorldY(EastMooring * 16f) - player.height);

    public override int Width => SeaWidth;
    public override int Height => SeaHeight;
    // SubworldLibrary derives the world file name from this registration name.
    public override string Name => "OlympusCrossing";
    public override bool ShouldSave => true;
    public override bool NormalUpdates => true;
    public override LocalizedText DisplayName => Language.GetText("Mods.Luxcinder.OlympusVoyage.DarkSea");

#if !LUXCINDER_PRODUCTION
    public override void OnExit() => DevelopmentBridge.DarkSeaWorkbench.Current?.Stop();
#endif

    public override void DrawMenu(GameTime gameTime)
    {
        if (!ModContent.GetInstance<OlympusVoyage>().CoversLoadingMenu)
            base.DrawMenu(gameTime);
    }

    public override List<GenPass> Tasks => [new PassLegacy("Olympus Dark Sea", (progress, _) =>
    {
        progress.Message = Text("DarkSea");
        InitializeSeaConditions();
        BuildRoute(SubworldSystem.ReadCopiedWorldData<int>(CrossingSeedKey));
    })];
}

internal sealed class OlympusDarkSeaTerrainZones : ModSystem
{
    public override void Load()
    {
        On_Player.UpdateBiomes += UpdateBiomes;
        On_WorldGen.oceanDepths += OceanDepths;
    }

    public override void Unload()
    {
        On_Player.UpdateBiomes -= UpdateBiomes;
        On_WorldGen.oceanDepths -= OceanDepths;
    }

    private static bool OceanDepths(On_WorldGen.orig_oceanDepths orig, int x, int y)
    {
        if (orig(x, y)) return true;
        if (WorldGen.gen || !OlympusMainWorld.Active || (double)y > WorldGen.oceanLevel) return false;
        return IsExpandedOcean(x) || OlympusIsland.IsMarineCoast(x, out _);
    }

    private static bool IsExpandedOcean(int tileX) =>
        tileX >= OlympusMainWorld.SeaStart - 320 && tileX < OlympusDarkSea.SeaEnd;

    private static void UpdateBiomes(On_Player.orig_UpdateBiomes orig, Player player)
    {
        orig(player);
        if (!WorldGen.gen && OlympusMainWorld.Active)
        {
            int tileX = (int)(player.Center.X / 16f);
            int tileY = (int)(player.Center.Y / 16f);
            bool expandedCoast = (IsExpandedOcean(tileX) || OlympusIsland.IsMarineCoast(tileX, out _)) &&
                (double)tileY <= WorldGen.oceanLevel;
            if (OlympusMainlandSea.IsNearEastOcean(player) || expandedCoast)
            {
                player.ZoneBeach = true;
                ClearDesertZones(player);
            }
        }
        if (!OlympusDarkSea.At(player.Center.X)) return;

        player.ZoneSkyHeight = false;
        player.ZoneOverworldHeight = player.Center.Y < OlympusDarkSea.WaterY * 16f;
        player.ZoneDirtLayerHeight = false;
        player.ZoneRockLayerHeight = false;
        player.ZoneUnderworldHeight = false;
        player.ZoneBeach = OlympusDarkSea.VoyageActive && OlympusDarkSea.WaterBlend(player.Center.X) < 1f;
        ClearDesertZones(player);
    }

    private static void ClearDesertZones(Player player)
    {
        player.ZoneDesert = false;
        player.ZoneUndergroundDesert = false;
        player.ZoneSandstorm = false;
    }
}

[Autoload(Side = ModSide.Client)]
internal sealed class OlympusDarkSeaFraming : ModSystem
{
    public override void Load() => On_WorldGen.SectionTileFrame += FrameSection;

    public override void Unload() => On_WorldGen.SectionTileFrame -= FrameSection;

    private static void FrameSection(On_WorldGen.orig_SectionTileFrame orig, int left, int top, int right, int bottom)
    {
        if (!(OlympusDarkSea.LegacyActive || OlympusVoyageSea.Active ||
            OlympusMainWorld.Active && left * 200 >= OlympusMainWorld.SeaStart && (right + 1) * 200 <= OlympusDarkSea.SeaEnd) || Main.netMode != NetmodeID.SinglePlayer)
        {
            orig(left, top, right, bottom);
            return;
        }

        // Generation already registers liquid boundaries. Framing a newly visible section must not queue its full ocean.
        bool noLiquidCheck = WorldGen.noLiquidCheck;
        WorldGen.noLiquidCheck = true;
        try { orig(left, top, right, bottom); }
        finally { WorldGen.noLiquidCheck = noLiquidCheck; }
    }
}

public sealed class OlympusDarkSeaSpawns : GlobalNPC
{
    public override void EditSpawnPool(IDictionary<int, float> pool, NPCSpawnInfo spawnInfo)
    {
        int x = spawnInfo.SpawnTileX;
        int y = spawnInfo.SpawnTileY;
        if (!OlympusDarkSea.At(x * 16f) || OlympusIsland.IsMarineCoast(x, out _)) return;

        pool.Clear();
        if (x < OlympusMainWorld.SeaStart + 8 || x >= OlympusDarkSea.SeaEnd - 8) return;

        float layoutX = OlympusDarkSea.ToLayoutX(x);
        if (!spawnInfo.Water && Main.dayTime &&
            layoutX is < 125f or > 475f &&
            y >= OlympusDarkSea.WaterY - 14 && y <= OlympusDarkSea.WaterY + 3)
        {
            if (!OlympusMarineEcology.IsPopulated(x, y, 3, type: NPCID.Seagull))
                pool[NPCID.Seagull] = .10f;
            return;
        }

        if (!spawnInfo.Water || y <= OlympusDarkSea.WaterY + 5 || !OlympusMarineEcology.IsWaterSpawn(x, y) ||
            OlympusMarineEcology.IsPopulated(x, y, OlympusMarineWildlife.CrossingPopulation))
            return;

        int depth = y - OlympusDarkSea.WaterY;
        float night = OlympusDarkSea.NightAmount();
        float storm = OlympusDarkSea.StormStrengthAt(x);
        if (depth < OlympusDarkSeaShark.SharkWaterDepth)
        {
            pool[NPCID.Dolphin] = MathHelper.Lerp(.42f, .04f, Math.Max(night, storm));
            pool[NPCID.SeaTurtle] = .14f;
            pool[NPCID.Goldfish] = .48f;
            pool[NPCID.SeaSnail] = .28f;
            if (depth < 46) pool[NPCID.Crab] = .19f;
        }
        else if (depth < OlympusDarkSeaShark.DeepWaterDepth)
        {
            pool[NPCID.PinkJellyfish] = MathHelper.Lerp(.28f, .53f, night);
            pool[NPCID.BlueJellyfish] = MathHelper.Lerp(.4f, .22f, night);
            pool[NPCID.Squid] = .28f;
            pool[NPCID.SeaSnail] = .24f;
        }
        else
        {
            pool[NPCID.AnglerFish] = .30f;
            pool[NPCID.GreenJellyfish] = .27f;
            pool[NPCID.Squid] = .36f;
        }
    }

    public override void EditSpawnRate(Player player, ref int spawnRate, ref int maxSpawns)
    {
        Point tile = player.Center.ToTileCoordinates();
        OlympusMarineHabitat habitat = OlympusMarineWildlife.HabitatAt(tile.X);
        if (habitat == OlympusMarineHabitat.Outside) return;
        if (!OlympusEncounters.EventActive && player.townNPCs < 3f && WorldGen.InWorld(tile.X, tile.Y, 2) &&
            tile.Y >= OlympusMarineWildlife.Waterline(habitat) && OlympusMarineEcology.IsWater(Main.tile[tile.X, tile.Y]))
        {
            spawnRate = Math.Min(spawnRate, habitat == OlympusMarineHabitat.Crossing ? 225 : 180);
            maxSpawns = Math.Max(maxSpawns, habitat == OlympusMarineHabitat.Crossing
                ? OlympusMarineWildlife.CrossingPopulation : OlympusMarineWildlife.CoastalPopulation);
        }
        else if (habitat == OlympusMarineHabitat.Crossing)
        {
            spawnRate = 480;
            maxSpawns = 4;
        }
    }
}
