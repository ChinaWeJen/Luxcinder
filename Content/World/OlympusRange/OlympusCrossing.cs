using Microsoft.Xna.Framework;
using SubworldLibrary;
using Terraria;
using Terraria.GameContent.Generation;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.Utilities;
using Terraria.WorldBuilding;

namespace Luxcinder.Content.World.OlympusRange;

public sealed class OlympusCrossing : Subworld
{
    private const string CrossingClockKey = "Luxcinder:OlympusCrossingClock";
    private const string CrossingMoonKey = "Luxcinder:OlympusCrossingMoonPhase";
    private const string CrossingSeedKey = "Luxcinder:OlympusCrossingSeed";
    private const int OriginalSeaWidth = 600;
    private const int PreviousSeaWidth = OriginalSeaWidth * 13 / 10;
    private const int SeaWidth = PreviousSeaWidth * 135 / 100;
    private static readonly Vector4 StormLayoutRange = new(147f, 233f, 367f, 457f);
    private const int PreviousSeaHeight = 768;
    internal const int DeckY = 120;
    internal const int WaterY = 121;
    private const float SeaDepthScale = .75f;
    private const int WaterTilePercent = 85;
    private const int PreviousShallowWaterDepth = 37;
    private const int MinDeepSeaDepth = 360;
    private const int MaxDeepSeaDepth = 425;
    private static readonly int[] OriginalSeepSites = [275, 315, 328];
    private static readonly int[] PreviousSeepSites = ScaleSeepSites(PreviousSeaWidth);
    private static readonly int[] ExpandedSeepSites = ScaleSeepSites(SeaWidth);
    private static readonly int SeaHeight = CalculateSeaHeight(PreviousSeaWidth);

    internal static bool Active => SubworldSystem.Current is OlympusCrossing;
    internal static int CurrentSeaWidth => Active && Main.maxTilesX is OriginalSeaWidth or PreviousSeaWidth
        ? Main.maxTilesX
        : SeaWidth;
    internal static ReadOnlySpan<int> SeepSites => CurrentSeaWidth switch
    {
        OriginalSeaWidth => OriginalSeepSites,
        PreviousSeaWidth => PreviousSeepSites,
        _ => ExpandedSeepSites
    };
    private static int WestMooring => (int)MathF.Round(FromLayoutX(82f));
    private static int EastMooring => (int)MathF.Round(FromLayoutX(518f));
    private static float CurrentWidthScale => CurrentSeaWidth / (float)OriginalSeaWidth;

    internal static float ToLayoutX(float x) => x / CurrentWidthScale;
    internal static float FromLayoutX(float x) => x * CurrentWidthScale;
    internal static float LayoutEdgeDistance(float x) => ToLayoutX(Math.Min(x, CurrentSeaWidth - 1 - x));

    private static int[] ScaleSeepSites(int width)
    {
        float widthScale = width / (float)OriginalSeaWidth;
        return Array.ConvertAll(OriginalSeepSites, x => (int)MathF.Round(x * widthScale));
    }

    internal static int SeaFloorY(int x)
    {
        if (Active)
        {
            if (ModContent.GetInstance<OlympusCrossingSeafloor>().FloorYAt(x) is int floor)
                return floor;
            if (Main.maxTilesY == PreviousSeaHeight)
                return PreviousSeaFloorY(x, CurrentSeaWidth);
        }

        return DeepSeaFloorY(x, CurrentSeaWidth);
    }

    private static int DeepSeaFloorY(int x, int width)
    {
        int previousDepth = PreviousSeaFloorY(x, width) - WaterY;
        float relief = Math.Clamp((previousDepth - PreviousShallowWaterDepth) /
            (float)(MaxDeepSeaDepth - PreviousShallowWaterDepth), 0f, 1f);
        return WaterY + (int)MathF.Round(MathHelper.Lerp(MinDeepSeaDepth, MaxDeepSeaDepth, relief));
    }

    private static int CalculateSeaHeight(int width)
    {
        int waterTiles = 0;
        for (int x = 0; x < width; x++)
            waterTiles += DeepSeaFloorY(x, width) - WaterY;

        return WaterY + (int)Math.Round(waterTiles * 100d / (width * WaterTilePercent));
    }

    private static int PreviousSeaFloorY(int x, int width)
    {
        float widthScale = width / (float)OriginalSeaWidth;
        float edgeDistance = Math.Min(x, width - 1 - x) / widthScale;
        float layoutX = x / widthScale;
        float shelf = MathHelper.SmoothStep(0f, 1f, (edgeDistance - 18f) / 220f);
        float broadRidge = ReefRidgeAt(layoutX);
        float trench = TrenchAt(layoutX);
        float undulation = MathF.Sin(layoutX * .012f + 1.1f) * 8f +
            MathF.Sin(layoutX * .031f + MathF.Sin(layoutX * .006f) * 1.4f) * 4f +
            MathF.Sin(layoutX * .097f + .8f) * 2f;
        float outcrop = SeepOutcrop(layoutX);
        float floor = 165f + shelf * 435f + trench * 102f - broadRidge * 42f + undulation - outcrop;
        if (width != OriginalSeaWidth)
            floor = WaterY + (floor - WaterY) * SeaDepthScale;

        return Math.Clamp((int)MathF.Round(floor), WaterY + 18, PreviousSeaHeight - 20);
    }

    private static float ReefRidgeAt(float x)
    {
        float westRidge = MathF.Exp(-MathF.Pow((x - 164f) / 35f, 2f));
        float eastRidge = MathF.Exp(-MathF.Pow((x - 436f) / 39f, 2f));
        return Math.Max(westRidge, eastRidge);
    }

    private static float TrenchAt(float x) => MathF.Exp(-MathF.Pow((x - 300f) / 72f, 2f));

    private static float SeepOutcrop(float x)
    {
        float rise = 0f;
        for (int i = 0; i < OriginalSeepSites.Length; i++)
            rise = Math.Max(rise, MathHelper.SmoothStep(1f, 0f, Math.Abs(x - OriginalSeepSites[i]) / (5f + i)) * (6f + i * 2f));
        return rise;
    }

    internal static float StormStrengthAt(float x)
    {
        float layoutX = ToLayoutX(x);
        return MathHelper.SmoothStep(0f, 1f, (layoutX - StormLayoutRange.X) / (StormLayoutRange.Y - StormLayoutRange.X)) *
            MathHelper.SmoothStep(1f, 0f, (layoutX - StormLayoutRange.Z) / (StormLayoutRange.W - StormLayoutRange.Z));
    }

    internal static Vector4 StormWorldRange => StormLayoutRange * FromLayoutX(16f);

    internal static float WindAt(float x) => Math.Clamp(
        Main.windSpeedCurrent * .72f + MathF.Sin(ToLayoutX(x) * .016f + Main.GlobalTimeWrappedHourly * .23f) * .27f,
        -1f, 1f);

    internal static float NightAmount()
    {
        if (!Main.dayTime) return 1f;

        const double twilight = 5400;
        float morning = MathHelper.SmoothStep(1f, 0f, (float)(Main.time / twilight));
        float evening = MathHelper.SmoothStep(0f, 1f,
            (float)((Main.time - (Main.dayLength - twilight)) / twilight));
        return Math.Max(morning, evening);
    }

    internal static string Text(string key) => Language.GetTextValue("Mods.Luxcinder.OlympusVoyage." + key);
    internal static int ExitSide(Player player) => OlympusVoyage.WorldBoundarySide(player);

    internal static bool AtWestBoat(Player player) =>
        Math.Abs(player.Center.X / 16f - WestMooring) <= 8f &&
        Math.Abs(player.Bottom.Y / 16f - DeckY) <= 6f;

    internal static Vector2 EastBoatPosition(Player player) =>
        new(EastMooring * 16f - player.width * .5f, OlympusVoyageBoat.DeckWorldY(EastMooring * 16f) - player.height);

    public override int Width => SeaWidth;
    public override int Height => SeaHeight;
    public override bool ShouldSave => true;
    public override bool NormalUpdates => true;
    public override LocalizedText DisplayName => Language.GetText("Mods.Luxcinder.OlympusVoyage.Crossing");

#if !LUXCINDER_PRODUCTION
    public override void OnExit() => DevelopmentBridge.CrossingWorkbench.Current?.Stop();
#endif

    public override void DrawMenu(GameTime gameTime)
    {
        // OlympusVoyage composites the same voyage scene before, during, and after the switch.
    }

    public override List<GenPass> Tasks => [new PassLegacy("Olympus Sea Crossing", (progress, _) =>
    {
        progress.Message = Text("Crossing");
        InitializeSeaConditions();
        BuildRoute(SubworldSystem.ReadCopiedWorldData<int>(CrossingSeedKey));
    })];

    public override void CopyMainWorldData()
    {
        SubworldSystem.CopyWorldData(CrossingClockKey, Main.time + (Main.dayTime ? 0d : Main.dayLength));
        SubworldSystem.CopyWorldData(CrossingMoonKey, Main.moonPhase);
        SubworldSystem.CopyWorldData(CrossingSeedKey, Main.ActiveWorldFileData.Seed);
    }

    private static void InitializeSeaConditions()
    {
        double clock = SubworldSystem.ReadCopiedWorldData<double>(CrossingClockKey);
        Main.dayTime = clock < Main.dayLength;
        Main.time = Main.dayTime ? clock : clock - Main.dayLength;
        Main.moonPhase = SubworldSystem.ReadCopiedWorldData<int>(CrossingMoonKey);
        Main.raining = false;
        Main.cloudAlpha = 0f;
    }

    private static void BuildRoute(int seed)
    {
        Main.spawnTileX = WestMooring;
        Main.spawnTileY = DeckY;
        Main.worldSurface = DeckY;
        Main.rockLayer = WaterY + MinDeepSeaDepth;

        var seafloor = OlympusCrossingSeafloor.CreateProfile(seed, SeaWidth, WaterY, SeaHeight, ExpandedSeepSites);
        for (int x = 0; x < SeaWidth; x++)
        {
            var column = seafloor[x];
            for (int y = WaterY; y < SeaHeight; y++)
            {
                if (column.IsSolidAt(y))
                {
                    SetTile(x, y, column.TileAt(y));
                    continue;
                }

                Tile tile = Main.tile[x, y];
                tile.LiquidType = LiquidID.Water;
                tile.LiquidAmount = byte.MaxValue;
            }
        }

        for (int x = 1; x < SeaWidth - 1; x++)
            for (int y = seafloor[x].FloorY; y < SeaHeight - 1; y++)
                if (seafloor[x].IsSolidAt(y))
                    WorldGen.TileFrame(x, y);

        ModContent.GetInstance<OlympusCrossingSeafloor>().Record(seafloor);
        BuildSeafloorEcology(seed, seafloor);
        Liquid.ReInit();
        WorldGen.WaterCheck();
    }

    private static void BuildSeafloorEcology(int seed, ReadOnlySpan<OlympusCrossingSeafloor.Column> seafloor)
    {
        var random = new UnifiedRandom(seed ^ 0x4F4C5953);
        for (int x = 8; x < seafloor.Length - 8; x++)
        {
            var column = seafloor[x];
            if (column.FloorY - WaterY >= 390 && column.Sediment == TileID.Silt && random.NextFloat() < .025f)
                WorldGen.PlaceTile(x, column.FloorY - 1, TileID.ShellPile, mute: true);
        }
    }

    private static void SetTile(int x, int y, ushort type)
    {
        Tile tile = Main.tile[x, y];
        tile.HasTile = true;
        tile.TileType = type;
        tile.LiquidAmount = 0;
    }

}

internal sealed class OlympusCrossingTerrainZones : ModSystem
{
    public override void Load() => On_Player.UpdateBiomes += UpdateBiomes;

    public override void Unload() => On_Player.UpdateBiomes -= UpdateBiomes;

    private static void UpdateBiomes(On_Player.orig_UpdateBiomes orig, Player player)
    {
        orig(player);
        if (!OlympusCrossing.Active) return;

        player.ZoneSkyHeight = false;
        player.ZoneOverworldHeight = player.Center.Y < OlympusCrossing.WaterY * 16f;
        player.ZoneDirtLayerHeight = false;
        player.ZoneRockLayerHeight = false;
        player.ZoneUnderworldHeight = false;
        player.ZoneBeach = false;
    }
}

[Autoload(Side = ModSide.Client)]
internal sealed class OlympusCrossingFraming : ModSystem
{
    public override void Load() => On_WorldGen.SectionTileFrame += FrameSection;

    public override void Unload() => On_WorldGen.SectionTileFrame -= FrameSection;

    private static void FrameSection(On_WorldGen.orig_SectionTileFrame orig, int left, int top, int right, int bottom)
    {
        if (!OlympusCrossing.Active || Main.netMode != NetmodeID.SinglePlayer)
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

public sealed class OlympusCrossingSpawns : GlobalNPC
{
    public override void EditSpawnPool(IDictionary<int, float> pool, NPCSpawnInfo spawnInfo)
    {
        if (!OlympusCrossing.Active) return;

        pool.Clear();
        int x = spawnInfo.SpawnTileX;
        int y = spawnInfo.SpawnTileY;
        if (x < 8 || x >= OlympusCrossing.CurrentSeaWidth - 8) return;

        float layoutX = OlympusCrossing.ToLayoutX(x);
        if (!spawnInfo.Water && Main.dayTime &&
            layoutX is < 125f or > 475f &&
            y is >= OlympusCrossing.WaterY - 14 and <= OlympusCrossing.WaterY + 3)
        {
            pool[NPCID.Seagull] = .10f;
            return;
        }

        if (!spawnInfo.Water || y <= OlympusCrossing.WaterY + 5 || y >= OlympusCrossing.SeaFloorY(x) - 8)
            return;

        Tile tile = Main.tile[x, y];
        if (tile.LiquidType != LiquidID.Water || tile.LiquidAmount < 192) return;

        int depth = y - OlympusCrossing.WaterY;
        float night = OlympusCrossing.NightAmount();
        float storm = OlympusCrossing.StormStrengthAt(x);
        if (depth < OlympusCrossingShark.SharkWaterDepth)
        {
            pool[NPCID.Dolphin] = MathHelper.Lerp(.3f, .04f, Math.Max(night, storm));
            pool[NPCID.SeaSnail] = .055f;
        }
        else if (depth < OlympusCrossingShark.DeepWaterDepth)
        {
            pool[NPCID.BlueJellyfish] = MathHelper.Lerp(.13f, .23f, night);
            pool[NPCID.SeaSnail] = .04f;
        }
        else
        {
            pool[NPCID.AnglerFish] = .12f;
            pool[NPCID.GreenJellyfish] = .14f;
            pool[NPCID.SeaSnail] = .06f;
        }
    }

    public override void EditSpawnRate(Player player, ref int spawnRate, ref int maxSpawns)
    {
        if (OlympusCrossing.Active)
        {
            spawnRate = 480;
            maxSpawns = 4;
        }
    }
}
