using Terraria.ModLoader;
using Terraria.Utilities;
using Terraria.WorldBuilding;

namespace Luxcinder.Content.World.OlympusRange;

public partial class OlympusIsland
{
    private static void GenerateCoastalExploration()
    {
        int seed = Main.ActiveWorldFileData.Seed;
        var random = new UnifiedRandom(seed ^ 0x43706173);
        int offset = CoastOffset;

        Place(OlympusMinorRuins.Kind.TideGauge, 1548, 1573, 1558, 4);
        Place(OlympusMinorRuins.Kind.BrokenChannel, 1832, 1900, 1854, 4);
        Place(OlympusMinorRuins.Kind.CliffBeacon, 5190, 5238, 5225, 4);
        Place(OlympusMinorRuins.Kind.MooringGate, 5369, 5378, 5373, 5, wet: true);

        for (int x = EastCliffStart + 3; x < LayoutX(5272); x += 4)
        {
            int high = CoastSurface(x - 4, seed);
            int low = CoastSurface(x, seed);
            if (low - high > 3) PlaceClimb(x + offset, high - 1, low);
        }

        ushort copper = WorldOre(WorldGen.SavedOreTiers.Copper, TileID.Copper);
        ushort iron = WorldOre(WorldGen.SavedOreTiers.Iron, TileID.Iron);
        int shallow = 0;
        for (int i = 0; i < 8; i++)
        {
            int start = i < 4 ? 1480 + i * 185 : 4515 + (i - 4) * 164;
            for (int attempt = 0; attempt < 12; attempt++)
            {
                int x = LayoutX(start + random.Next(20, 130));
                int height = CoastSurface(x, seed);
                int y = height + random.Next(13, 32);
                if (!PlaceVein(x + offset, y, random.NextBool() ? 1 : -1, i % 3 == 0 ? copper : iron, random)) continue;
                shallow++;
                break;
            }
        }

        int reefGems = 0;
        foreach (int center in new[] { 5322, 5408, 5421 })
            for (int dx = 0; dx < 8; dx++)
            {
                int x = LayoutX(center) + dx;
                if (!PlaceVein(x + offset, CoastSurface(x, seed), 1, TileID.Sapphire, random, size: 5)) continue;
                reefGems++;
                break;
            }
        GenerateMarineCoasts(seed);
        ModContent.GetInstance<Luxcinder>().Logger.Info($"[OlympusIsland] Coastal veins: {shallow} shallow, {reefGems} reef.");

        void Place(OlympusMinorRuins.Kind kind, int left, int right, int target, int maxRise, bool wet = false)
        {
            target = LayoutX(target) + random.Next(-3, 4);
            left = LayoutX(left);
            right = LayoutX(right);
            foreach (int x in Enumerable.Range(left, right - left + 1).OrderBy(x => Math.Abs(x - target)))
            {
                var site = OlympusMinorRuins.SurveyShelf(kind, x + offset, wx => CoastSurface(wx - offset, seed), maxRise, random.NextBool());
                if (site != null && OlympusMinorRuins.Place(site, wet)) break;
            }
        }
    }

    private static void GenerateMarineCoasts(int seed)
    {
        var random = new UnifiedRandom(seed ^ 0x53484F52);
        var crossingFloor = ModContent.GetInstance<OlympusDarkSeaSeafloor>();
        int offset = CoastOffset;
        for (int x = 8; x < Main.maxTilesX - 8; x++)
        {
            if (!IsMarineCoast(x, out bool east)) continue;
            int floor = (Connected ? crossingFloor.FloorYAt(x) : null) ?? CoastSurface(x - offset, seed);
            OlympusMarineEcology.DecorateCoast(seed, x, floor, SeaLevel, east, random);
        }
    }

    private static void PlaceClimb(int x, int top, int floor)
    {
        var area = new Rectangle(x, top, 1, floor - top);
        if (!GenVars.structures.CanPlace(area)) return;
        for (int y = top; y < floor; y++)
        {
            Tile cell = Main.tile[x, y];
            if (!cell.HasTile && cell.LiquidAmount == 0) OlympusMinorRuins.Put(x, y, TileID.Rope);
        }
        WorldGen.RangeFrame(x - 1, top - 1, x + 1, floor);
    }

    private static ushort WorldOre(int type, ushort fallback) => type > 0 && type < TileID.Count ? (ushort)type : fallback;

    private static bool PlaceVein(int x, int y, int inward, ushort type, UnifiedRandom random, int size = 9)
    {
        var area = new Rectangle(inward < 0 ? x - size + 1 : x, y - 2, size, 8);
        if (!GenVars.structures.CanPlace(area)) return false;
        List<Point> cells = [];
        int tail = y;
        for (int step = 0; step < size; step++)
        {
            int tx = x + inward * step;
            if (step > 0 && step % 2 == 0) tail = Math.Clamp(tail + random.Next(-1, 2), y - 1, y + 3);
            var core = new Point(tx, tail);
            if (step > 0 && !IsRock(core) && tail < y + 3) core.Y = ++tail;
            if (!IsRock(core)) break;
            cells.Add(core);
            var edge = new Point(tx, tail + 1);
            if (step > 0 && step < size - 1 && random.NextBool() && IsRock(edge)) cells.Add(edge);
        }
        if (cells.Count < Math.Min(size, 5)) return false;
        foreach (Point cell in cells) Main.tile[cell.X, cell.Y].TileType = type;
        WorldGen.RangeFrame(area.Left - 1, area.Top - 1, area.Right, area.Bottom);
        return true;

        static bool IsRock(Point point)
        {
            Tile tile = Main.tile[point.X, point.Y];
            return tile.HasTile && OlympusMinorRuins.NaturalRock(tile.TileType);
        }
    }
}
