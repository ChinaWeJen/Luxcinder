using Terraria.ModLoader;
using Terraria.WorldBuilding;
using Terraria.Utilities;

namespace Luxcinder.Content.World.OlympusRange;

public partial class OlympusIsland
{
    private readonly record struct CavernSection(int X, int Y, int Radius);
    private readonly record struct CavernSlice(int Y, int Left, int Right)
    {
        internal int Center => (Left + Right) / 2;
        internal int Width => Right - Left + 1;
    }

    private static void GenerateKarst()
    {
        int seed = Main.ActiveWorldFileData.Seed;
        int westEntry = LayoutX(2157);
        int eastEntry = LayoutX(4569);
        var west = Carve([
            new(westEntry, KarstEntranceSurface(westEntry, seed) - 4, 5),
            Section(2164, 1152, 8), Section(2121, 1212, 16), Section(2179, 1278, 11),
            Section(2230, 1347, 43), Section(2355, 1404, 66), Section(2445, 1482, 22),
            Section(2412, 1569, 38), Section(2322, 1665, 90), Section(2198, 1737, 55),
            Section(2240, 1818, 17), Section(2364, 1896, 39), Section(2495, 1941, 106),
            Section(2600, 2007, 63), Section(2580, 2082, 21), Section(2492, 2145, 49),
            Section(2390, 2211, 83), Section(2335, 2280, 20), Section(2348, 2310, 0)
        ], WallID.Cave3Unsafe, seed);
        var east = Carve([
            new(eastEntry, KarstEntranceSurface(eastEntry, seed) - 5, 5),
            Section(4574, 1164, 9), Section(4636, 1230, 14), Section(4605, 1314, 27),
            Section(4512, 1383, 62), Section(4374, 1440, 93), Section(4315, 1524, 24),
            Section(4385, 1632, 51), Section(4525, 1692, 91), Section(4585, 1770, 41),
            Section(4544, 1848, 17), Section(4414, 1923, 47), Section(4254, 1986, 124),
            Section(4164, 2058, 77), Section(4230, 2140, 19), Section(4414, 2220, 74),
            Section(4477, 2270, 51), Section(4440, 2320, 0)
        ], WallID.Cave4Unsafe, seed + 67);
        int veins = DressCavern(west, westSide: true, seed ^ 0x1355AC) + DressCavern(east, westSide: false, seed ^ 0x4D47AC);
        ModContent.GetInstance<Luxcinder>().Logger.Info($"[OlympusIsland] Karst veins: {veins}; open rows: {west.Count} west, {east.Count} east.");
    }

    private static int KarstEntranceSurface(int x, int seed)
    {
        int floor = CoastSurface(x, seed);
        int worldX = x + CoastOffset;
        while (floor > 10 && WorldGen.SolidTile(worldX, floor - 1)) floor--;
        return floor;
    }

    private static CavernSection Section(int x, int y, int radius) =>
        new(LayoutX(x), y, radius);

    private static List<CavernSlice> Carve(CavernSection[] sections, ushort wall, int seed)
    {
        int firstY = sections[0].Y;
        var slices = new List<CavernSlice>(sections[^1].Y - firstY);
        for (int i = 1; i < sections.Length; i++)
        {
            CavernSection from = sections[i - 1], to = sections[i];
            for (int y = from.Y; y < to.Y; y++)
            {
                float t = (y - from.Y) / (float)(to.Y - from.Y);
                float radius = MathHelper.SmoothStep(from.Radius, to.Radius, t);
                float roughness = Math.Clamp((y - firstY - 55f) / 130f, 0f, 1f);
                int center = CoastOffset + (int)MathF.Round(MathHelper.SmoothStep(from.X, to.X, t) +
                    roughness * (9f * MathF.Sin(y * .033f + (seed & 63)) + 4f * MathF.Sin(y * .086f)));
                float fault = roughness * (9f * MathF.Sin(y * .044f) + 3f * MathF.Sin(y * .123f));
                int left = center - (int)Math.Max(1f, radius + fault);
                int right = center + (int)Math.Max(1f, radius - .7f * fault);
                CavernSlice previous = slices.Count > 0 ? slices[^1] : default;
                if (!FindCavernSlice(y, left, right, previous, out CavernSlice slice)) continue;
                slices.Add(slice);

                for (int x = slice.Left; x <= slice.Right; x++)
                {
                    Tile tile = Main.tile[x, y];
                    bool wasSolid = tile.HasTile;
                    tile.ClearTile();
                    if (wasSolid || y > firstY + 16)
                        tile.WallType = wall;
                }
            }
        }
        return slices;
    }

    private static bool FindCavernSlice(int y, int left, int right, CavernSlice previous, out CavernSlice slice)
    {
        bool continuous = previous.Width >= 3 && previous.Y == y - 1;
        if ((!continuous || Math.Min(right, previous.Right) - Math.Max(left, previous.Left) >= 1) && Clear(left, right))
        {
            slice = new(y, left, right);
            return true;
        }

        // A nearby reservation can take one side of a chamber. Follow the open side and widen again below it.
        int first = continuous ? previous.Left + 1 : left - 35;
        int last = continuous ? previous.Right - 1 : right + 35;
        int target = Math.Clamp((left + right) / 2, first, last);
        for (int offset = 0; offset <= Math.Max(target - first, last - target); offset++)
        {
            if (TryCenter(target + offset, out slice) || offset > 0 && TryCenter(target - offset, out slice)) return true;
        }
        slice = default;
        return false;

        bool Clear(int from, int to) => GenVars.structures.CanPlace(new(from, y, to - from + 1, 1));

        bool TryCenter(int x, out CavernSlice result)
        {
            result = default;
            if (x < first || x > last || !Clear(x - 1, x + 1)) return false;
            int low = x - 1;
            int high = x + 1;
            for (int edge = Math.Min(left, low); edge < low; edge = (edge + low + 1) / 2)
                if (Clear(edge, high)) { low = edge; break; }
            for (int edge = Math.Max(right, high); edge > high; edge = (edge + high) / 2)
                if (Clear(low, edge)) { high = edge; break; }
            result = new(y, low, high);
            return true;
        }
    }

    private static int DressCavern(List<CavernSlice> slices, bool westSide, int seed)
    {
        var random = new UnifiedRandom(seed);
        var kind = westSide ? OlympusMinorRuins.Kind.Cistern : OlympusMinorRuins.Kind.MineRamp;
        int wantedY = westSide ? 1428 : 2032;
        var ruin = PlaceCavernRuin(slices, kind, wantedY, westSide);
        if (ruin != null) JoinCavernLedge(slices, ruin, westSide);
        AddCavernRopes(slices);

        int placed = 0;
        ushort silver = WorldOre(WorldGen.SavedOreTiers.Silver, TileID.Silver);
        ushort iron = WorldOre(WorldGen.SavedOreTiers.Iron, TileID.Iron);
        for (int depth = 0; depth < 5; depth++)
        {
            int target = 1330 + depth * 195;
            foreach (var slice in slices.Where(slice => slice.Width >= 12 && Math.Abs(slice.Y - target) <= 45)
                         .OrderBy(slice => Math.Abs(slice.Y - target)))
            {
                bool left = (depth % 2 == 0) == westSide;
                int x = left ? slice.Left - 1 : slice.Right + 1;
                ushort type = depth switch
                {
                    0 => iron,
                    1 => westSide ? TileID.Topaz : TileID.Amethyst,
                    2 or 4 => silver,
                    _ => westSide ? TileID.Emerald : TileID.Sapphire
                };
                if (!PlaceVein(x, slice.Y, left ? -1 : 1, type, random, size: depth > 1 ? 9 : 6)) continue;
                placed++;
                break;
            }
        }

        foreach (var slice in slices)
        {
            if (slice.Y < 1230 || slice.Width < 14) continue;
            if (!random.NextBool(westSide ? 3 : 6)) continue;
            bool left = random.NextBool();
            int x = left ? slice.Left - 1 : slice.Right + 1;
            Tile tile = Main.tile[x, slice.Y];
            var area = new Rectangle(x, slice.Y, 1, 1);
            if (tile.HasTile && tile.TileType == TileID.Stone && GenVars.structures.CanPlace(area))
            {
                tile.TileType = westSide && MathF.Sin(slice.Y * .071f) > -.3f ? TileID.GreenMoss : TileID.BlueMoss;
                WorldGen.TileFrame(x, slice.Y, noBreak: true);
            }
        }

        foreach (int target in westSide ? new[] { 1380, 1665, 1940 } : new[] { 1455, 1700, 2050 })
            TryBuildCavernPool(slices, target, random.NextBool());
        return placed;
    }

    private static OlympusMinorRuins.Site PlaceCavernRuin(List<CavernSlice> slices, OlympusMinorRuins.Kind kind, int target, bool left)
    {
        var (width, height) = OlympusMinorRuins.Size(kind);
        foreach (var slice in slices.Where(slice => slice.Width >= 2 * (width + 5) && Math.Abs(slice.Y - target) <= 160)
                     .OrderBy(slice => Math.Abs(slice.Y - target)))
        {
            var around = slices.Where(row => row.Y >= slice.Y - height && row.Y <= slice.Y + 1).ToArray();
            if (around.Length != height + 2) continue;
            int x = left ? around.Max(row => row.Left) : around.Min(row => row.Right) - width + 1;
            if (left ? x + width > slice.Center - 3 : x < slice.Center + 4) continue;

            int bank = left ? slice.Left : slice.Right;
            int edge = left ? x : x + width - 1;
            var bankArea = new Rectangle(Math.Min(bank, edge), slice.Y, Math.Abs(bank - edge) + 1, 2);
            if (!GenVars.structures.CanPlace(bankArea)) continue;
            var site = new OlympusMinorRuins.Site(kind, new Point(x, slice.Y), Enumerable.Repeat(slice.Y + 1, width).ToArray(), height, !left);
            if (!OlympusMinorRuins.Place(site)) continue;
            for (int bx = bankArea.Left; bx < bankArea.Right; bx++)
                for (int y = bankArea.Top; y < bankArea.Bottom; y++)
                    if (!Main.tile[bx, y].HasTile) OlympusMinorRuins.Put(bx, y, TileID.Stone);
            WorldGen.RangeFrame(bankArea.Left - 1, bankArea.Top - 1, bankArea.Right, bankArea.Bottom);
            return site;
        }
        return null;
    }

    private static void JoinCavernLedge(List<CavernSlice> slices, OlympusMinorRuins.Site ruin, bool left)
    {
        var row = slices.Find(slice => slice.Y == ruin.Floor.Y);
        int edge = left ? ruin.Bounds.Right : ruin.Bounds.Left - 1;
        for (int x = edge; left ? x < row.Center - 2 : x > row.Center + 2; x += left ? 1 : -1)
        {
            if (Main.tile[x, row.Y].HasTile) break;
            WorldGen.PlaceTile(x, row.Y, TileID.Platforms, mute: true);
        }
    }

    private static void AddCavernRopes(List<CavernSlice> slices)
    {
        int x = 0;
        int previousY = -2;
        foreach (var slice in slices)
        {
            int inset = slice.Width >= 7 ? 3 : 1;
            int next = previousY + 1 == slice.Y
                ? Math.Clamp(x, slice.Left + inset, slice.Right - inset) : slice.Center;
            if (previousY + 1 != slice.Y) x = next;
            // A short horizontal link keeps each change of direction reachable from the previous rope.
            for (int tx = Math.Max(slice.Left, Math.Min(x, next)); tx <= Math.Min(slice.Right, Math.Max(x, next)); tx++)
            {
                if (Main.tile[tx, slice.Y].HasTile) continue;
                OlympusMinorRuins.Put(tx, slice.Y, TileID.Rope);
                WorldGen.TileFrame(tx, slice.Y, noBreak: true);
                if (previousY + 1 == slice.Y) WorldGen.TileFrame(tx, previousY, noBreak: true);
            }
            x = next;
            previousY = slice.Y;
        }
    }

    private static void TryBuildCavernPool(List<CavernSlice> slices, int target, bool left)
    {
        foreach (var row in slices.Where(row => row.Width >= 34 && Math.Abs(row.Y - target) < 30)
                     .OrderBy(row => Math.Abs(row.Y - target)))
        {
            int x = left ? row.Left : row.Right - 6;
            var area = new Rectangle(x, row.Y, 7, 4);
            if (!GenVars.structures.CanPlace(area, padding: 1)) continue;
            if (Enumerable.Range(x + 1, 5).Any(tx => Main.tile[tx, row.Y].HasTile)) continue;
            for (int i = 0; i < 7; i++)
            {
                int tx = x + i;
                bool lip = i is 0 or 6;
                if (lip) OlympusMinorRuins.Put(tx, row.Y, TileID.Stone);
                else
                {
                    Tile water = Main.tile[tx, row.Y];
                    water.LiquidType = LiquidID.Water;
                    water.LiquidAmount = byte.MaxValue;
                }
                if (!Main.tile[tx, row.Y + 1].HasTile) OlympusMinorRuins.Put(tx, row.Y + 1, TileID.Stone);
                if ((left ? i < 4 : i > 2) && !Main.tile[tx, row.Y + 2].HasTile) OlympusMinorRuins.Put(tx, row.Y + 2, TileID.Stone);
            }
            WorldGen.RangeFrame(area.Left - 1, area.Top - 1, area.Right, area.Bottom);
            return;
        }
    }
}
