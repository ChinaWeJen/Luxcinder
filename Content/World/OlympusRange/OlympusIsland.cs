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

public sealed partial class OlympusIsland : Subworld
{
    internal const int IslandWidth = 6720;
    internal const int IslandHeight = 2976;
    internal const int HarborX = 1290;
    internal const int DeckY = 1134;
    private const int PreviousWidth = 4480;
    private const int PreviousHeight = 4200;
    private const int PreviousHarborX = 730;
    private const int LegacyHarborX = 414;
    private const int LegacyDeckY = 336;
    private const int PierWestOffset = 12;
    private const int SeaY = DeckY + 6;
    private const int ValleyCenterX = 3340;
    private const int OriginalRangeStart = 2220;
    private const int OriginalRangeEnd = 4460;
    // The valley stays fixed. A little extra flank width preserves the cave-room clearance at both peaks.
    internal const float MountainFlankWidthScale = 0.64f;
    private const int OriginalRangeHalfWidth = (OriginalRangeEnd - OriginalRangeStart) / 2;
    private const int OriginalFlankWidth = OriginalRangeHalfWidth - OlympusRangeWorldGen.IslandValleyHalfWidth - OlympusRangeWorldGen.IslandMountainEdgeBuffer;
    private static readonly int ScaledFlankWidth = (int)Math.Round(OriginalFlankWidth * MountainFlankWidthScale);
    private static readonly int RangeStart = ValleyCenterX - OlympusRangeWorldGen.IslandValleyHalfWidth - OlympusRangeWorldGen.IslandMountainEdgeBuffer - ScaledFlankWidth;
    private static readonly int RangeEnd = ValleyCenterX + OlympusRangeWorldGen.IslandValleyHalfWidth + OlympusRangeWorldGen.IslandMountainEdgeBuffer + ScaledFlankWidth;
    internal const int MountainCoreWidth = OriginalRangeEnd - OriginalRangeStart + 1;
    private const int WestShore = 1418;
    private const int EastShore = 5300;
    private const int WestHills = 1960;
    private const int EastHills = 4770;
    private const int WestMeadowStart = 1602;
    private const int EastCliffStart = 5248;
    private const string GenerationTextRoot = "Mods.Luxcinder.WorldGen.OlympusIsland.";

    public override int Width => IslandWidth;
    public override int Height => IslandHeight;
    public override bool ShouldSave => true;
    public override bool NormalUpdates => true;

    public override void DrawMenu(GameTime gameTime)
    {
        // OlympusVoyage composites the same voyage scene before, during, and after the switch.
    }

    internal static bool Active => SubworldSystem.Current is OlympusIsland;
    internal static int SeaLevel => RequiresExpandedCapacity ? SeaY : LegacyDeckY + (SeaY - DeckY);
    private static int HarborTileX => IsCurrentSize ? HarborX : IsPreviousSize ? PreviousHarborX : LegacyHarborX;
    private static int HarborTileY => RequiresExpandedCapacity ? DeckY : LegacyDeckY;
    internal static float PierWestX => (HarborTileX - PierWestOffset) * 16f;
    internal static float PierDeckY => HarborTileY * 16f;
    internal static float HarborApproachX => PierWestX - 144 * 16f;
    internal static float HarborApproachExitX => HarborApproachX - 24 * 16f;
    internal static float MooredBoatX => PierWestX - BoatMount.HullHalfWidth - 56f;
    internal static float GangwayStartX => MooredBoatX + BoatMount.WalkableDeckHalfWidth - 4f;
    // Reach deck height before the player's hitbox touches the first pier tile.
    internal static float GangwayEndX => PierWestX - 24f;
    private static bool IsCurrentSize => Main.maxTilesX == IslandWidth && Main.maxTilesY == IslandHeight;
    private static bool IsPreviousSize => Main.maxTilesX == PreviousWidth && Main.maxTilesY == PreviousHeight;
    internal static bool RequiresExpandedCapacity => IsCurrentSize || IsPreviousSize;

    internal static int CompressMountainFeatureX(int authoredX)
    {
        int valleyWallHalfWidth = OlympusRangeWorldGen.IslandValleyHalfWidth + OlympusRangeWorldGen.IslandMountainEdgeBuffer;
        int westWall = ValleyCenterX - valleyWallHalfWidth;
        int eastWall = ValleyCenterX + valleyWallHalfWidth;
        if (authoredX < westWall)
            return westWall - (int)Math.Round((westWall - authoredX) * MountainFlankWidthScale);
        if (authoredX > eastWall)
            return eastWall + (int)Math.Round((authoredX - eastWall) * MountainFlankWidthScale);
        return authoredX;
    }

    internal static bool AtHarbor(Point tile) =>
        Math.Abs(tile.X - HarborTileX) <= 20 && Math.Abs(tile.Y - HarborTileY) <= 9;

    public override List<GenPass> Tasks =>
    [
        new PassLegacy("Olympus Island Coast", (progress, _) => GenerateCoast(progress)),
        new PassLegacy("Olympus Island Range", (progress, _) =>
            OlympusRangeWorldGen.GenerateIslandRange(Main.ActiveWorldFileData.Seed, progress, RangeStart, RangeEnd)),
        new PassLegacy("Olympus Island Karst", (progress, _) =>
        {
            progress.Message = GenerationMessage(OlympusIslandRegion.UndergroundCaverns);
            GenerateKarst();
        }),
        new PassLegacy("Olympus Island Blossom Meadows", (progress, _) =>
        {
            progress.Message = GenerationMessage(OlympusIslandRegion.CherryBlossomMeadows);
            GrowBlossomMeadows();
        })
    ];

    internal static string GenerationMessage(OlympusIslandRegion region) =>
        Language.GetTextValue(GenerationTextRoot + "Generating",
            Language.GetTextValue(GenerationTextRoot + "Regions." + region));

    private void GenerateCoast(GenerationProgress progress)
    {
        int seed = Main.ActiveWorldFileData.Seed;
        GenVars.structures = new StructureMap();
        GenVars.leftBeachEnd = WestShore - 28;
        GenVars.rightBeachStart = EastShore + 100;
        GenVars.worldSurfaceLow = 1000;
        GenVars.worldSurfaceHigh = 1250;
        Main.worldSurface = 1235;
        Main.rockLayer = 1500;
        Main.spawnTileX = HarborX;
        Main.spawnTileY = DeckY;
        Main.dungeonX = 40;
        Main.dungeonY = 1480;

        progress.Message = GenerationMessage(OlympusIslandRegion.WestHarbor);
        for (int x = 0; x < Width; x++)
        {
            if (x == WestMeadowStart)
                progress.Message = Language.GetTextValue(GenerationTextRoot + "PreparingTerrain");
            else if (x == EastCliffStart)
                progress.Message = GenerationMessage(OlympusIslandRegion.EastTrench);

            int floor = CoastSurface(x, seed);
            bool coastal = x < WestShore || x > EastShore;
            bool beach = coastal || x <= WestShore + 76 && x >= WestShore;
            bool sand = beach && floor >= SeaY - 12 && floor < SeaY + 148;
            int soil = sand ? 5 + (int)(4 * MathF.Sin(x * .014f) + 4) : 9 + (int)(5 * MathF.Sin(x * .021f) + 5);
            if (x >= RangeStart && x <= RangeEnd)
                soil = (int)MathHelper.Lerp(soil, 2f,
                    MathHelper.SmoothStep(0f, 1f, Math.Min(x - RangeStart, RangeEnd - x) / 250f));
            for (int y = coastal ? Math.Min(SeaY, floor) : floor; y < Height; y++)
            {
                Tile tile = Main.tile[x, y];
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

        progress.Message = GenerationMessage(OlympusIslandRegion.WestHarbor);
        BuildHarbor();
    }

    // The shelf rises into low coastal plains before the foothills start.
    // On the east coast separate fault blocks enclose a deeper trench.
    private static readonly Point[] CoastProfile =
    [
        new(0, 2410), new(180, 2330), new(305, 2480), new(420, 2195), new(598, 2250),
        new(750, 1980), new(865, 2050), new(935, 1760), new(1055, 1605), new(1175, 1450),
        new(1223, 1300), new(1277, 1234), new(1313, 1208), new(1356, 1172), new(WestShore, 1131),
        new(1470, 1130), new(1490, 1129), new(1512, 1103), new(1531, 1100),
        new(1550, 1072), new(1570, 1069), new(1590, 1045),
        new(1665, 1042), new(1718, 1039), new(1775, 1047), new(1830, 1043), new(1900, 1047), new(WestHills, 1034),
        new(2040, 997), new(2115, 1016), new(RangeStart, 982), new(2430, 1206),
        new(2810, 1240), new(3330, 1226), new(3800, 1236), new(4170, 1180),
        new(RangeEnd, 984), new(4552, 1016), new(4630, 993), new(EastHills, 1037),
        new(4855, 1045), new(4910, 1041), new(4990, 1046), new(5045, 1042), new(5125, 1038), new(5220, 1047),
        new(EastCliffStart, 1050), new(5272, 1127), new(EastShore, 1136),
        new(5375, 1240), new(5428, 1445), new(5530, 1520), new(5635, 1780), new(5780, 2040),
        new(5870, 2380), new(5960, 2620), new(6082, 2220), new(6220, 1925),
        new(6305, 2020), new(6430, 2325), new(6562, 2380), new(IslandWidth - 1, 2300)
    ];

    private static int CoastSurface(int x, int seed)
    {
        int segment = 1;
        while (segment < CoastProfile.Length - 1 && x > CoastProfile[segment].X) segment++;
        Point from = CoastProfile[segment - 1];
        Point to = CoastProfile[segment];
        float t = (x - from.X) / (float)(to.X - from.X);
        float baseY = MathHelper.SmoothStep(from.Y, to.Y, t);
        bool plain = x > WestShore && x < WestHills || x > EastHills && x < EastShore;
        float contourScale = x >= 1388 && x <= 1490 ? .10f : plain ? .38f : 1f;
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
        for (int x = HarborX - PierWestOffset; x <= WestShore; x++)
        {
            // Leave the last few tiles of the pier flush with the shore.
            Tile deck = Main.tile[x, DeckY];
            if (deck.HasTile) break;
            deck.HasTile = true;
            deck.TileType = TileID.WoodBlock;
            if (x % 16 != 0) continue;
            for (int y = DeckY + 1; y < SeaY + 165 && !Main.tile[x, y].HasTile; y++)
            {
                Tile support = Main.tile[x, y];
                support.HasTile = true;
                support.TileType = TileID.WoodBlock;
                support.LiquidAmount = 0;
            }
        }

        int lightX = HarborX + 32;
        for (int y = DeckY - 16; y < DeckY; y++)
        {
            for (int x = lightX - 3; x <= lightX + 3; x++)
            {
                Tile tower = Main.tile[x, y];
                if (y == DeckY - 16 || y == DeckY - 12 || x == lightX - 3 || x == lightX + 3)
                {
                    tower.HasTile = true;
                    tower.TileType = y < DeckY - 12 ? TileID.WoodBlock : TileID.GrayBrick;
                }
                else
                    tower.WallType = WallID.Wood;
            }
        }
        // Keep the lower deck open under the signal lamp.
        for (int x = lightX - 3; x <= lightX + 3; x++)
            for (int y = DeckY - 4; y < DeckY; y++)
                Main.tile[x, y].ClearTile();
        WorldGen.PlaceTile(lightX, DeckY - 13, TileID.Torches, mute: true);

        WorldGen.RangeFrame(HarborX - 14, DeckY - 18, WestShore + 2, SeaY + 165);
    }
}
