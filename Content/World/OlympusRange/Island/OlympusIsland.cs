using Luxcinder.Content.Vehicles.Boats;
using Microsoft.Xna.Framework;
using SubworldLibrary;
using Terraria.GameContent.Generation;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.WorldBuilding;

namespace Luxcinder.Content.World.OlympusRange;

internal enum OlympusIslandRegion
{
    WestHarbor,
    CherryBlossomMeadows,
    TwinSnowPeaks,
    PortalValley,
    SkyRuins,
    UndergroundCaverns,
    EastTrench
}

public partial class OlympusIsland : Subworld
{
    internal const int IslandWidth = 8240;
    internal const int IslandHeight = 2976;
    internal const int HarborX = WestShore - 128;
    internal const int DeckY = 1134;
    private const int PreviousIslandWidth = 6720;
    private const int PreviousWidth = 4480;
    private const int PreviousHeight = 4200;
    private const int PreviousHarborX = 730;
    private const int LegacyHarborX = 414;
    private const int LegacyDeckY = 336;
    private const int PierWestOffset = 12;
    private const int SeaY = DeckY + 6;
    internal const int CoastalSeaLevel = SeaY;
    private const int WestShore = 1240;
    private const int StoneLandingX = WestShore - 58;
    private const int StoneHarborX = StoneLandingX + PierWestOffset;
    private const int RangeStart = 2240;
    private const int ValleyCenterX = 4120;
    private const int RangeEnd = 5890;
    private const int EastShore = 6940;
    internal static int EastCoastX => EastShore + CoastOffset;
    private const int AuthoredValleyHalfWidth = 159;
    private const int ValleyHalfWidth = OlympusRangeWorldGen.IslandValleyHalfWidth + OlympusRangeWorldGen.IslandMountainEdgeBuffer;
    internal const int MountainCoreWidth = 2241;

    // Transform authored positions by landform so the same landmarks stay attached to their coast,
    // meadow, slope or valley. Distances inside an individual building are always in tiles.
    private static readonly Point[] LayoutAnchors =
    [
        new(1277, WestShore - 141), new(1418, WestShore), new(2220, RangeStart),
        new(3340 - AuthoredValleyHalfWidth, ValleyCenterX - ValleyHalfWidth), new(3340, ValleyCenterX),
        new(3340 + AuthoredValleyHalfWidth, ValleyCenterX + ValleyHalfWidth), new(4460, RangeEnd),
        new(5300, EastShore), new(6720 - 1, IslandWidth - 1)
    ];

    private static readonly int WestHills = LayoutX(1960);
    private static readonly int EastHills = LayoutX(4770);
    private static readonly int WestMeadowStart = LayoutX(1602);
    private static readonly int EastCliffStart = LayoutX(5248);
    private static readonly int HarborApproachShelfStart = LayoutX(1388);
    private static readonly int HarborApproachShelfEnd = LayoutX(1490);
    private static readonly int LastEastShelf = LayoutX(5435);
    private static readonly (int Left, int Right)[] EastReefShelves =
        [(LayoutX(5319), LayoutX(5337)), (LayoutX(5358), LayoutX(5375)), (LayoutX(5407), LayoutX(5434))];
    private const string GenerationTextRoot = "Mods.Luxcinder.WorldGen.OlympusIsland.";

    public override int Width => IslandWidth;
    public override int Height => IslandHeight;
    public override bool ShouldSave => true;
    public override bool NormalUpdates => true;

    public override void DrawMenu(GameTime gameTime)
    {
        if (!ModContent.GetInstance<OlympusVoyage>().CoversLoadingMenu)
            base.DrawMenu(gameTime);
    }

    internal static bool Active => SubworldSystem.Current is OlympusIsland;
    internal static bool Connected => OlympusMainWorld.Active || SubworldSystem.Current is OlympusConnectedIsland;
    internal static bool Present => Active || OlympusMainWorld.Active;
    internal static bool At(float worldX) => Active || OlympusMainWorld.Active && worldX >= HarborApproachX;
    private static int CoastOffset => Connected ? OlympusConnectedIsland.CurrentOffshoreExtension : 0;
    internal static int SeaLevel => RequiresExpandedCapacity ? SeaY : LegacyDeckY + (SeaY - DeckY);
    private static int HarborTileX => IsCurrentSize ? (OlympusIslandExplorationWorld.HasStoneHarbor ? StoneHarborX : HarborX) + CoastOffset
        : IsPreviousIslandSize ? 1290 + CoastOffset : IsPreviousSize ? PreviousHarborX : LegacyHarborX;
    private static int HarborTileY => RequiresExpandedCapacity ? DeckY : LegacyDeckY;
    internal static float PierWestX => (HarborTileX - PierWestOffset) * 16f;
    internal static float PierDeckY => HarborTileY * 16f;
    internal static float HarborApproachX => PierWestX - 144 * 16f;
    internal static float HarborApproachExitX => HarborApproachX - 24 * 16f;
    internal static float WestPlainMidpoint(int mountainStart)
    {
        float shore = Math.Min(mountainStart, IsCurrentSize ? WestShore + CoastOffset : HarborTileX + (WestShore - HarborX));
        float plainEnd = IsCurrentSize ? WestHills + CoastOffset : MathHelper.Lerp(shore, mountainStart, 0.68f);
        return (shore + plainEnd) * 0.5f;
    }

    internal static float MooredBoatX => PierWestX - BoatMount.HullHalfWidth - 56f;
    internal static float GangwayStartX => MooredBoatX + BoatMount.WalkableDeckHalfWidth - 4f;
    // Reach deck height before the player's hitbox touches the first pier tile.
    internal static float GangwayEndX => PierWestX - 24f;
    private static bool IsCurrentSize => Main.maxTilesX == IslandWidth + CoastOffset && Main.maxTilesY == IslandHeight;
    private static bool IsPreviousSize => Main.maxTilesX == PreviousWidth && Main.maxTilesY == PreviousHeight;
    private static bool IsPreviousIslandSize => Main.maxTilesX == PreviousIslandWidth + CoastOffset && Main.maxTilesY == IslandHeight;
    internal static bool RequiresExpandedCapacity => IsCurrentSize || IsPreviousIslandSize || IsPreviousSize;
    internal static int ValleyMeadowHalfWidth => IsCurrentSize ? OlympusRangeWorldGen.IslandValleyHalfWidth : 146;

    private static int LayoutX(int authoredX)
    {
        int segment = 1;
        while (segment < LayoutAnchors.Length - 1 && authoredX > LayoutAnchors[segment].X) segment++;
        Point from = LayoutAnchors[segment - 1];
        Point to = LayoutAnchors[segment];
        return from.Y + (int)MathF.Round((authoredX - from.X) * (to.Y - from.Y) / (float)(to.X - from.X));
    }

    internal static bool AtHarbor(Point tile) =>
        Math.Abs(tile.X - HarborTileX) <= 20 && Math.Abs(tile.Y - HarborTileY) <= 9;

    public override List<GenPass> Tasks =>
    [
        new PassLegacy("Olympus Island Coast", (progress, _) => GenerateCoast(progress)),
        new PassLegacy("Olympus Island Range", (progress, _) =>
            OlympusRangeWorldGen.GenerateIslandRange(Main.ActiveWorldFileData.Seed, progress, RangeStart + CoastOffset, RangeEnd + CoastOffset, ValleyCenterX + CoastOffset)),
        new PassLegacy("Olympus Island Karst", (progress, _) =>
        {
            progress.Message = GenerationMessage(OlympusIslandRegion.UndergroundCaverns);
            GenerateKarst();
        }),
        new PassLegacy("Olympus Island Blossom Meadows", (progress, _) =>
        {
            progress.Message = GenerationMessage(OlympusIslandRegion.CherryBlossomMeadows);
            GenerateCoastalExploration();
            GrowBlossomMeadows();
            ModContent.GetInstance<OlympusIslandExplorationWorld>().FinishGeneration();
            if (Connected)
            {
                int seed = ModContent.GetInstance<OlympusSeaVoyages>().RouteSeed(Main.ActiveWorldFileData.Seed);
                ModContent.GetInstance<OlympusDarkSeaBuildingEncounters>().PlacePreparedRoute(seed);
            }
        })
    ];

    internal static string GenerationMessage(OlympusIslandRegion region) =>
        Language.GetTextValue(GenerationTextRoot + "Generating",
            Language.GetTextValue(GenerationTextRoot + "Regions." + region));

    private void GenerateCoast(GenerationProgress progress)
    {
        int seed = Main.ActiveWorldFileData.Seed;
        int offset = CoastOffset;
        var offshore = Connected ? ModContent.GetInstance<OlympusSeaVoyages>()
            .GenerateFirst(seed, OlympusConnectedIsland.CurrentSeaWidth, Height, SeaY) : [];
        int start = OlympusMainWorld.SeaStart;
        if (OlympusMainWorld.Active)
            OlympusMainWorld.ShapeShelf(offshore, seed);
        else
        {
            GenVars.structures = new StructureMap();
            Main.spawnTileX = StoneHarborX + offset;
            Main.spawnTileY = DeckY;
            Main.dungeonX = 40;
            Main.dungeonY = 1480;
        }
        GenVars.leftBeachEnd = offset + WestShore - 28;
        GenVars.rightBeachStart = offset + EastShore + 100;
        GenVars.worldSurfaceLow = 1000;
        GenVars.worldSurfaceHigh = 1250;
        Main.worldSurface = 1235;
        Main.rockLayer = 1500;

        progress.Message = GenerationMessage(OlympusIslandRegion.WestHarbor);
        for (int worldX = start; worldX < Main.maxTilesX; worldX++)
        {
            int x = Math.Max(0, worldX - offset);
            if (worldX - start < offshore.Length)
            {
                OlympusDarkSea.WriteSeafloorColumn(worldX, SeaY, Height, offshore[worldX - start]);
                continue;
            }

            if (x == WestMeadowStart)
                progress.Message = Language.GetTextValue(GenerationTextRoot + "PreparingTerrain");
            else if (x == EastCliffStart)
                progress.Message = GenerationMessage(OlympusIslandRegion.EastTrench);

            int floor = CoastSurface(x, seed);
            bool coastal = x < WestShore || x > EastShore;
            bool beach = coastal || x <= WestShore + 76 && x >= WestShore;
            bool rockShelf = x > EastShore && EastReefShelves.Any(shelf => x >= shelf.Left && x <= shelf.Right);
            bool sand = beach && !rockShelf && floor >= SeaY - 12 && floor < SeaY + 148;
            int soil = sand ? 5 + (int)(4 * MathF.Sin(x * .014f) + 4) : 9 + (int)(5 * MathF.Sin(x * .021f) + 5);
            if (x >= RangeStart && x <= RangeEnd)
                soil = (int)MathHelper.Lerp(soil, 2f,
                    MathHelper.SmoothStep(0f, 1f, Math.Min(x - RangeStart, RangeEnd - x) / 250f));
            for (int y = coastal ? Math.Min(SeaY, floor) : floor; y < Height; y++)
            {
                Tile tile = Main.tile[worldX, y];
                if (y < floor)
                {
                    tile.LiquidType = LiquidID.Water;
                    tile.LiquidAmount = byte.MaxValue;
                    continue;
                }

                tile.HasTile = true;
                int depth = y - floor;
                tile.TileType = sand && depth < soil ? TileID.Sand
                    : coastal && floor >= SeaY ? OceanRock(x, y, depth)
                    : depth == 0 && !sand ? TileID.Grass
                    : depth < soil ? TileID.Dirt
                    : TileID.Stone;
            }
        }

        if (offshore.Length > 0)
        {
            OlympusDarkSea.FrameSeafloor(seed, offshore, SeaY, Height);
            Liquid.ReInit();
            WorldGen.WaterCheck();
        }

        progress.Message = GenerationMessage(OlympusIslandRegion.WestHarbor);
        BuildHarbor();
    }

    // Outer basin, broken island slope, then the shallow shelf and harbor.
    // These coordinates include the connected island's offshore approach.
    private static readonly Point[] WestSeaProfile =
    [
        new(0, 2165), new(160, 2127), new(340, 2085), new(485, 2030), new(570, 2047),
        new(665, 1974), new(795, 1900), new(905, 1800), new(1005, 1692), new(1045, 1718),
        new(1115, 1612), new(1205, 1550), new(1250, 1561), new(1310, 1460), new(1405, 1405),
        new(1455, 1420), new(1520, 1335), new(1635, 1272), new(1740, 1256),
        new(1765, 1277), new(1830, 1220), new(1955, 1208), new(2050, 1172), new(OlympusDarkSea.PreviousVoyageWidth - 1, 1145),
        new(WestShore + OlympusConnectedIsland.OffshoreExtension, 1131)
    ];

    private static readonly Point[] CoastProfile =
    new Point[]
    {
        new(1418, 1131), new(1470, 1130), new(1490, 1129), new(1512, 1103), new(1531, 1100),
        new(1550, 1072), new(1570, 1069), new(1590, 1045), new(1665, 1042), new(1718, 1039),
        new(1775, 1047), new(1830, 1043), new(1900, 1047), new(1960, 1034),
        new(2040, 1018), new(2115, 1016), new(2220, 982), new(2325, 1045), new(2430, 1150),
        new(2810, 1240), new(3330, 1226), new(3800, 1236), new(4170, 1180),
        new(4350, 1060), new(4460, 984), new(4552, 1016), new(4630, 1009), new(4770, 1037),
        new(4855, 1045), new(4910, 1041), new(4990, 1046), new(5045, 1042), new(5125, 1038), new(5220, 1047),
        new(5248, 1050), new(5272, 1127), new(5300, 1136),
        new(5316, 1163), new(5338, 1167), new(5358, 1195), new(5388, 1196), new(5407, 1222),
        new(5434, 1225), new(5460, 1445), new(5530, 1520), new(5635, 1780), new(5780, 2040),
        new(5870, 2380), new(5960, 2620), new(6082, 2220), new(6220, 1925),
        new(6305, 2020), new(6430, 2325), new(6562, 2380), new(6719, 2300)
    }.Select(point => new Point(LayoutX(point.X), point.Y)).ToArray();

    private static float ProfileHeight(Point[] profile, float x)
    {
        int segment = 1;
        while (segment < profile.Length - 1 && x > profile[segment].X) segment++;
        Point from = profile[segment - 1];
        Point to = profile[segment];
        float t = (x - from.X) / (to.X - from.X);
        return MathHelper.SmoothStep(from.Y, to.Y, t);
    }

    internal static int WestSeaFloor(float x, int seed)
    {
        float baseY = ProfileHeight(WestSeaProfile, x);
        // Ease the relief into the harbor, and leave the far edge the deepest column.
        float strength = Math.Min(MathHelper.SmoothStep(0f, 1f, x / 160f),
            MathHelper.SmoothStep(0f, 1f, (WestShore + OlympusConnectedIsland.OffshoreExtension - x) / 340f));
        float rock = 12f * MathF.Sin(x * .049f + (seed & 31)) +
            7f * MathF.Sin(x * .131f + .8f * MathF.Sin(x * .019f)) + 3f * MathF.Sin(x * .269f);
        return (int)MathF.Round(Math.Min(WestSeaProfile[0].Y, baseY + strength * rock));
    }

    private static int CoastSurface(int x, int seed)
    {
        if (x < WestShore) return WestSeaFloor(x + OlympusConnectedIsland.OffshoreExtension, seed);
        float baseY = ProfileHeight(CoastProfile, x);
        bool plain = x > WestShore && x < WestHills || x > EastHills && x < EastShore;
        float contourScale = x >= HarborApproachShelfStart && x <= HarborApproachShelfEnd ? .10f
            : plain || x >= EastShore && x < LastEastShelf ? .38f : 1f;
        float contour = (5f * MathF.Sin(x * .021f + (seed & 63)) + 3f * MathF.Sin(x * .043f)) * contourScale;
        float offshore = MathHelper.SmoothStep(0f, 1f, (baseY - SeaY - 105f) / 1100f);
        float fracture = MathF.Sin(x * .071f + (seed & 31) + .63f * MathF.Sin(x * .023f));
        float ledges = MathF.CopySign(MathF.Pow(MathF.Abs(fracture), 1.7f), fracture);
        float shelves = ledges * 66f + 19f * MathF.Sin(x * .207f + 1f) + 4f * MathF.Sin(x * .59f);
        int floor = (int)MathF.Round(baseY + contour + shelves * offshore);
        return ShapeMeadowPools(x, floor);
    }

    private static ushort OceanRock(int x, int y, int depth)
    {
        if (depth > 160) return TileID.Stone;
        float stratum = y + 31f * MathF.Sin(x * .017f) + x * .24f;
        float band = MathF.Sin(stratum * .119f) + .38f * MathF.Sin(stratum * .27f + x * .16f);
        return band > .59f ? TileID.Granite : TileID.Stone;
    }

    private static void BuildHarbor()
    {
        int landing = StoneLandingX + CoastOffset;
        int shore = WestShore + CoastOffset;
        if (!OlympusShoreRuins.BuildWestHarbor(landing, shore, DeckY, SeaY) &&
            !OlympusShoreRuins.BuildWestBridge(landing, shore, DeckY, SeaY))
            throw new InvalidOperationException("Could not connect the Olympus west harbor landing to the shore.");

        OlympusIslandExplorationWorld.RecordStoneHarbor();
    }
}
