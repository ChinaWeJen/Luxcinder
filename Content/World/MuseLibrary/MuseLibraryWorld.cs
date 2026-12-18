using System.IO;
using Luxcinder.Content.World.OlympusRange;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.WorldBuilding;

namespace Luxcinder.Content.World.MuseLibrary;

public sealed class MuseLibraryWorld : ModSystem
{
    internal static Point? Origin { get; private set; }

    public override void ClearWorld() => Origin = null;
    public override void SaveWorldData(TagCompound tag)
    {
        if (Origin is Point p)
            tag["cavern"] = p;
    }
    public override void LoadWorldData(TagCompound tag) =>
        Origin = tag.TryGet("cavern", out Point p) && WorldGen.InWorld(p.X, p.Y, 10) ? p : null;
    public override void NetSend(BinaryWriter writer)
    {
        writer.Write(Origin.HasValue);
        if (Origin is Point p)
        { writer.Write(p.X); writer.Write(p.Y); }
    }
    public override void NetReceive(BinaryReader reader) =>
        Origin = reader.ReadBoolean() ? new Point(reader.ReadInt32(), reader.ReadInt32()) : null;

    internal void BuildAtOlympus(int? islandValleyCenter = null)
    {
        if (Origin.HasValue) return;
        var plan = MuseCavernPlan.Read(Mod);
        var rim = new MuseCavernRim(plan);
        var minimum = rim.MinimumFootprint();
        var (highest, lowest, deepestOrigin) = DepthRange(plan.Height);
        if (highest > deepestOrigin)
        {
            Mod.Logger.Warn($"[MuseLibrary] The cavern layer above the underworld is too short for the {plan.Height}-tile plan.");
            return;
        }
        bool hasRange = OlympusRangeWorldSystem.TryGetRegion(out int left, out int right);
        int targetX = islandValleyCenter ?? (hasRange ? (left + right) / 2 : BuildingSitePreference.Read(Mod, "muse")?.X ?? Main.maxTilesX / 2);
        var target = new Point(targetX, Math.Max(highest, deepestOrigin - 16) + plan.Height / 2);
        if (TryPlaceNearRange(left, right)) return;
        Mod.Logger.Warn($"[MuseLibrary] No safe deep location for the full-scale library, terrain top {highest}, underworld {Main.UnderworldLayer}.");

        bool TryPlaceNearRange(int mountainLeft, int mountainRight)
        {
            if (islandValleyCenter is int center)
            {
                // Measure the cavern center, including the west wing, against the valley axis.
                const int centerTolerance = 110;
                var valley = new MuseCavernSurvey(center - centerTolerance, center + centerTolerance, highest, lowest, plan.Width);
                return TryLayout(valley, plan, false, null) || TryLayout(valley, minimum, true, null);
            }
            if (hasRange)
            {
                var strict = new MuseCavernSurvey(mountainLeft, mountainRight, highest, lowest, plan.Width);
                if (TryLayout(strict, plan, false, null) || TryLayout(strict, minimum, true, null)) return true;
            }

            var excavation = new MuseCavernExcavation(allowVanillaMinorStructures: true);
            int[] offsets = hasRange ? [0, 96, 256, Main.maxTilesX] : [Main.maxTilesX];
            foreach (int offset in offsets)
            {
                int west = Math.Max(40, mountainLeft - offset);
                int east = Math.Min(Main.maxTilesX - 41, mountainRight + offset);
                var survey = new MuseCavernSurvey(west, east, highest, lowest, plan.Width, excavation);
                if (TryLayout(survey, plan, false, excavation) ||
                    TryLayout(survey, plan, false, excavation, shapeAroundProtectedTerrain: true)) return true;
            }
            return false;
        }

        bool TryLayout(MuseCavernSurvey survey, MuseCavernPlan footprint, bool fitRim, MuseCavernExcavation excavation,
            bool shapeAroundProtectedTerrain = false)
        {
            foreach (var (layout, origin, mouth, naturalJoin) in Candidates(survey, plan, footprint, target,
                fitRim ? rim : null, shapeAroundProtectedTerrain))
            {
                var tunnel = MuseCavernSurvey.Tunnel(origin, mouth);
                var areas = layout.PlacementSpans().Select(span => { span.Offset(origin); return span; }).Append(tunnel).ToArray();
                var lifted = excavation?.Intersecting(areas) ?? [];
                if (areas.All(area => !survey.Occupied(area)) &&
                    FinalStructurePlacement.AreUnreserved(areas, 2, excavation?.AllowVanillaMinorStructures == true) &&
                    FinalStructurePlacement.TryBuild(Mod, "MuseLibrary", areas.Concat(lifted.Select(chest => chest.Bounds)), () =>
                    {
                        foreach (var chest in lifted) chest.Lift();
                        new MuseLibraryRoom(layout, origin).Build(mouth);
                        MuseCavernExcavation.Rehouse(lifted, layout, origin);
                    }))
                {
                    foreach (var area in areas) GenVars.structures.AddProtectedStructure(area, 1);
                    Origin = origin;
                    int center = origin.X + layout.Width / 2 - MuseCavernPlan.WestExtension;
                    bool belowOlympus = hasRange && center >= left && center <= right;
                    Mod.Logger.Info($"[MuseLibrary] Cavern {origin}, size={layout.Width}x{layout.Height}, east entrance {mouth}, natural={naturalJoin}, rimFitted={fitRim || shapeAroundProtectedTerrain}, excavated={excavation != null}, relocatedChests={lifted.Length}, belowOlympus={belowOlympus}, underworld={Main.UnderworldLayer}.");
                    return true;
                }
            }
            return false;
        }
    }

    internal IReadOnlyList<int> FindDeepAlignments()
    {
        var plan = MuseCavernPlan.Read(Mod);
        var (top, bottom, deepestOrigin) = DepthRange(plan.Height);
        if (top > deepestOrigin) return [];
        var excavation = new MuseCavernExcavation(allowVanillaMinorStructures: true);
        var survey = new MuseCavernSurvey(40, Main.maxTilesX - 41, top, bottom, plan.Width, excavation);
        int x = BuildingSitePreference.Read(Mod, "muse")?.X ?? Main.maxTilesX / 2;
        var target = new Point(x, Math.Max(top, deepestOrigin - 16) + plan.Height / 2);
        int centerOffset = plan.Width / 2 - MuseCavernPlan.WestExtension;
        var centers = new List<int>();
        bool NewColumn(int originX)
        {
            int center = originX + centerOffset;
            return Math.Abs(center - Main.spawnTileX) > 64 && centers.All(x => Math.Abs(x - center) >= 420);
        }

        foreach (var (layout, origin, mouth, _) in Candidates(survey, plan, plan, target, null, true, NewColumn))
        {
            var areas = layout.PlacementSpans().Select(area => { area.Offset(origin); return area; })
                .Append(MuseCavernSurvey.Tunnel(origin, mouth)).ToArray();
            if (!areas.All(area => !survey.Occupied(area)) || !FinalStructurePlacement.AreUnreserved(areas, 2, allowVanillaMinorStructures: true)) continue;
            centers.Add(origin.X + centerOffset);
            if (centers.Count == 3) break;
        }
        return centers;
    }

    private static (int Highest, int Lowest, int DeepestOrigin) DepthRange(int height)
    {
        const int underworldBuffer = 12;
        int bottom = Main.UnderworldLayer - underworldBuffer;
        int deepestOrigin = bottom - height + 1;
        return ((int)Main.rockLayer + 4, bottom, deepestOrigin);
    }

    private static IEnumerable<(MuseCavernPlan Layout, Point Origin, Point Mouth, bool NaturalJoin)> Candidates(
        MuseCavernSurvey survey, MuseCavernPlan plan, MuseCavernPlan footprint, Point target, MuseCavernRim rim, bool fitRock,
        Func<int, bool> includeColumn = null)
    {
        var rejected = new HashSet<Point>();
        int clearance = rim != null ? MuseCavernRim.Clearance : fitRock ? 0 : 2;
        for (int attempt = 0; attempt < (fitRock ? 48 : 12); attempt++)
        {
            if (!survey.Find(footprint, target, out Point origin, out Point mouth, out bool naturalJoin, clearance, rejected, fitRock, includeColumn))
                yield break;
            var layout = fitRock ? plan.AroundProtectedTerrain(origin, survey) : rim?.FollowTerrain(origin, survey) ?? plan;
            if (layout != null)
            {
                yield return (layout, origin, mouth, naturalJoin);
                rejected.Add(origin);
            }
            else
            {
                // Adjacent origins usually meet the same protected rock mass.
                for (int dx = -12; dx <= 12; dx++)
                    for (int dy = -4; dy <= 4; dy++) rejected.Add(origin + new Point(dx, dy));
            }
        }
    }
}

internal sealed class MuseCavernPlan
{
    // The saved origin anchors the building. Column zero of the plan is this far west of it.
    internal const int WestExtension = 496;
    internal Dictionary<Point, BuildingCellFinish> Finishes { get; private set; }
    internal readonly Dictionary<Point, string> Artwork = [];
    internal readonly Dictionary<Point, char> Foreground = [];
    internal readonly string[] Rows;
    internal readonly int Width, Height;
    internal readonly List<Rectangle> Spans = [];
    private bool[,] requiredCells;
    internal char this[int x, int y]
    {
        get
        {
            int column = x + WestExtension;
            return (uint)y < Rows.Length && (uint)column < Rows[y].Length ? Rows[y][column] : ' ';
        }
    }

    private MuseCavernPlan(int width, int height, string[] rows)
    {
        Width = width;
        Height = height;
        Rows = rows;
        if (rows.Length != height || rows.Any(s => s.Length > width))
            throw new InvalidDataException("Invalid Muse cavern dimensions.");
        var active = new Dictionary<(int, int), int>();
        for (int y = 0; y < height; y++)
        {
            var next = new Dictionary<(int, int), int>();
            for (int x = 0; x < rows[y].Length;)
            {
                if (rows[y][x] == ' ')
                { x++; continue; }
                int start = x++;
                while (x < rows[y].Length && rows[y][x] != ' ')
                    x++;
                var key = (start, x - start);
                if (active.TryGetValue(key, out int index))
                {
                    Rectangle run = Spans[index];
                    run.Height++;
                    Spans[index] = run;
                }
                else
                { index = Spans.Count; Spans.Add(new(start - WestExtension, y, x - start, 1)); }
                next.Add(key, index);
            }
            active = next;
        }
    }

    internal MuseCavernPlan WithRows(string[] rows)
    {
        var copy = new MuseCavernPlan(Width, Height, rows) { Finishes = Finishes };
        foreach (var pair in Artwork) copy.Artwork.Add(pair.Key, pair.Value);
        foreach (var pair in Foreground)
            copy.Foreground.Add(pair.Key, pair.Value);
        return copy;
    }

    internal IEnumerable<Rectangle> PlacementSpans()
    {
        foreach (Rectangle span in Spans) yield return span;
        foreach (Point cell in Artwork.Keys.Concat(Finishes.Keys).Concat(Foreground.Keys).Distinct())
        {
            int x = cell.X - WestExtension;
            if (this[x, cell.Y] == ' ') yield return new Rectangle(x, cell.Y, 1, 1);
        }
    }

    private static bool IsLooseRock(char cell) => cell is ' ' or 'c' or 'r' or 'K' or 'D' or 'N';

    internal IEnumerable<Rectangle> RequiredSpans()
    {
        var required = RequiredCells();
        for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width;)
            {
                if (!required[x, y]) { x++; continue; }
                int start = x++;
                while (x < Width && required[x, y]) x++;
                yield return new Rectangle(start - WestExtension, y, x - start, 1);
            }
    }

    private bool[,] RequiredCells()
    {
        if (requiredCells != null) return requiredCells;
        var required = new bool[Width, Height];
        for (int y = 0; y < Height; y++)
            for (int x = 0; x < Rows[y].Length; x++)
                if (!IsLooseRock(Rows[y][x])) Preserve(x, y);
        foreach (Point cell in Artwork.Keys.Concat(Finishes.Keys).Concat(Foreground.Keys)) Preserve(cell.X, cell.Y);
        return requiredCells = required;

        void Preserve(int x, int y)
        {
            const int support = 1;
            for (int dx = Math.Max(0, x - support); dx <= Math.Min(Width - 1, x + support); dx++)
                for (int dy = Math.Max(0, y - support); dy <= Math.Min(Height - 1, y + support); dy++)
                    required[dx, dy] = true;
        }
    }

    internal MuseCavernPlan AroundProtectedTerrain(Point origin, MuseCavernSurvey survey)
    {
        // Keep protected structures outside the excavation. The Dungeon can remain inside
        // the cavern, while other major terrain features need a continuous exterior boundary.
        int maxPreserved = Spans.Sum(span => span.Width * span.Height) / 8;
        int extraPreserved = 0;
        var preserved = new List<Point>();
        var required = RequiredCells();
        var cuts = new char[Height][];
        for (int y = 0; y < Height; y++)
        {
            var row = Rows[y].ToCharArray();
            for (int x = 0; x < row.Length; x++)
            {
                if (row[x] == ' ' || required[x, y] ||
                    !survey.Occupied(new Rectangle(origin.X + x - WestExtension - 2, origin.Y + y - 2, 5, 5)))
                    continue;
                if (preserved.Count == maxPreserved) return null;
                preserved.Add(new Point(x, y));
                row[x] = ' ';
            }
            cuts[y] = row;
        }
        if (!PreservedTerrainIsConnected()) return null;
        string[] rows = cuts.Select(row => new string(row)).ToArray();
        if (!WestCavernConnected(rows)) return null;
        return WithRows(rows);

        bool PreservedTerrainIsConnected()
        {
            var remaining = preserved.ToHashSet();
            var queue = new Queue<Point>();
            var section = new List<Point>();
            foreach (var start in preserved)
            {
                if (!remaining.Remove(start)) continue;
                queue.Enqueue(start);
                section.Clear();
                bool reachesEdge = false, dungeon = false;
                while (queue.TryDequeue(out Point p))
                {
                    section.Add(p);
                    Tile tile = Main.tile[origin.X + p.X - WestExtension, origin.Y + p.Y];
                    dungeon |= Main.wallDungeon[tile.WallType] || tile.HasTile && Main.tileDungeon[tile.TileType];
                    Visit(p.X - 1, p.Y);
                    Visit(p.X + 1, p.Y);
                    Visit(p.X, p.Y - 1);
                    Visit(p.X, p.Y + 1);
                }
                if (!reachesEdge && !dungeon && !MoveBoundaryOutside(section)) return false;

                void Visit(int x, int y)
                {
                    if (this[x - WestExtension, y] == ' ') reachesEdge = true;
                    else if (remaining.Remove(new Point(x, y))) queue.Enqueue(new Point(x, y));
                }
            }
            return true;
        }

        bool MoveBoundaryOutside(List<Point> section)
        {
            List<Point> nearestEdge = null;
            foreach (bool vertical in new[] { true, false })
            foreach (int direction in new[] { -1, 1 })
            {
                var fringe = new List<Point>();
                bool valid = true;
                foreach (var line in section.GroupBy(p => vertical ? p.X : p.Y))
                {
                    int Along(Point p) => vertical ? p.Y : p.X;
                    Point Position(int along) => vertical ? new(line.Key, along) : new(along, line.Key);
                    int start = direction < 0 ? line.Min(Along) : line.Max(Along);
                    for (Point p = Position(start + direction); this[p.X - WestExtension, p.Y] != ' ';
                        p = Position(Along(p) + direction))
                    {
                        if (required[p.X, p.Y]) { valid = false; break; }
                        if (cuts[p.Y][p.X] != ' ') fringe.Add(p);
                    }
                    if (!valid || preserved.Count + extraPreserved + fringe.Count > maxPreserved) { valid = false; break; }
                }
                if (valid && (nearestEdge == null || fringe.Count < nearestEdge.Count)) nearestEdge = fringe;
            }
            if (nearestEdge == null) return false;
            foreach (Point p in nearestEdge) cuts[p.Y][p.X] = ' ';
            extraPreserved += nearestEdge.Count;
            return true;
        }

        static bool WestCavernConnected(string[] rows)
        {
            const int seam = WestExtension - 1;
            var cells = new Queue<Point>();
            var visited = new bool[WestExtension, rows.Length];
            for (int y = 115; y < 205; y++) Visit(seam, y);
            while (cells.TryDequeue(out Point p))
            {
                if (p.X < 94) return true;
                Visit(p.X - 1, p.Y);
                Visit(p.X + 1, p.Y);
                Visit(p.X, p.Y - 1);
                Visit(p.X, p.Y + 1);
            }
            return false;

            void Visit(int x, int y)
            {
                if ((uint)x >= WestExtension || (uint)y >= rows.Length || (uint)x >= rows[y].Length ||
                    visited[x, y] || rows[y][x] != 'c') return;
                visited[x, y] = true;
                cells.Enqueue(new Point(x, y));
            }
        }
    }

    internal static MuseCavernPlan Read(Mod mod)
    {
        using var reader = new StreamReader(mod.GetFileStream("Content/World/MuseLibrary/MuseCavern.plan"));
        string line;
        var foreground = new Dictionary<Point, char>();
        var artwork = new Dictionary<Point, string>();
        while ((line = reader.ReadLine()) != null && line.StartsWith('#'))
        {
            if (line.StartsWith("#art ", StringComparison.Ordinal))
            {
                var parts = line.Split(' ');
                if (parts.Length != 4) throw new InvalidDataException(line);
                artwork.Add(new(int.Parse(parts[1]), int.Parse(parts[2])), parts[3]);
                continue;
            }
            if (!line.StartsWith("#front ", StringComparison.Ordinal)) continue;
            var fields = line.Split(' ');
            if (fields.Length != 4 || fields[3].Length != 1 || !"rKDN~AGqfgmp.".Contains(fields[3][0]))
                throw new InvalidDataException(line);
            foreground.Add(new(int.Parse(fields[1]), int.Parse(fields[2])), fields[3][0]);
        }
        int[] size = line.Split(' ').Select(int.Parse).ToArray();
        var rows = new List<string>();
        while ((line = reader.ReadLine()) != null)
            rows.Add(line);
        var plan = new MuseCavernPlan(size[0], size[1], rows.ToArray())
        {
            Finishes = BuildingCellFinish.Read(mod, "Content/World/MuseLibrary/MuseCavern.plan", "muse")
        };
        foreach (var pair in artwork)
        {
            if ((uint)pair.Key.X >= plan.Width || (uint)pair.Key.Y >= plan.Height) throw new InvalidDataException("Artwork outside layout.");
            plan.Artwork.Add(pair.Key, pair.Value);
        }
        foreach (var (cell, symbol) in foreground)
        {
            if ((uint)cell.X >= plan.Width || (uint)cell.Y >= plan.Height) throw new InvalidDataException("Foreground outside layout.");
            plan.Foreground.Add(cell,symbol);
        }
        return plan;
    }
}

internal sealed class MuseCavernSurvey
{
    // The east passage opens onto the forecourt above the sealed wall.
    private static readonly Point Forecourt = new(404, 129);
    private const int ExcavatedRun = 18;
    private readonly Rectangle bounds;
    private readonly int rangeLeft, rangeRight;
    private readonly int[,] blocked;
    private readonly FinalStructurePlacement relaxedSurvey;

    internal string Summary { get; private set; }

    private static bool IsBuilt(Tile t) =>
        t.HasTile && !IsNatural(t.TileType) || t.WallType >= WallID.Count || Main.wallDungeon[t.WallType] ||
        Main.wallHouse[t.WallType] || t.WallType == WallID.LihzahrdBrickUnsafe || t.BlueWire ||
        t.GreenWire || t.YellowWire || t.HasActuator || t.LiquidAmount > 0 && t.LiquidType is LiquidID.Shimmer or LiquidID.Honey;

    private static bool IsNatural(ushort n) =>
        n < TileID.Count && (TileID.Sets.Ore[n] || TileID.Sets.Conversion.Stone[n] || TileID.Sets.Conversion.Ice[n] ||
            TileID.Sets.Conversion.Grass[n] || TileID.Sets.Conversion.JungleGrass[n] || TileID.Sets.Conversion.Moss[n] ||
            TileID.Sets.Conversion.Sand[n] || TileID.Sets.Conversion.Sandstone[n] || TileID.Sets.Conversion.HardenedSand[n] ||
            Main.tileCut[n] || TileID.Sets.IsVine[n] || TileID.Sets.IsATreeTrunk[n] ||
            n is TileID.SnowBlock or TileID.Slush or TileID.BreakableIce or TileID.Dirt or TileID.Mud or TileID.Marble or TileID.Granite or
            TileID.Silt or TileID.Ash or TileID.Obsidian or TileID.ClayBlock or TileID.Cobweb or TileID.Stalactite or TileID.LongMoss or
            >= TileID.Sapphire and <= TileID.Diamond or TileID.AmberStoneBlock or TileID.PlantDetritus or TileID.GemSaplings or TileID.Heart or
            TileID.SmallPiles or TileID.LargePiles or TileID.LargePiles2 or TileID.Pots or TileID.ExposedGems or
            TileID.DyePlants or TileID.WaterDrip or TileID.LavaDrip or TileID.HoneyDrip or TileID.MushroomGrass or TileID.MushroomPlants or
            TileID.MinecartTrack or TileID.HoneyBlock ||
            // Vanilla scatters these with red wiring throughout otherwise natural caverns.
            n is TileID.Statues or TileID.PressurePlates or TileID.Traps or TileID.Boulder or TileID.Explosives or
                TileID.Detonator or TileID.GeyserTrap or TileID.BoulderStatue or TileID.ActiveStoneBlock or TileID.InactiveStoneBlock);

    internal MuseCavernSurvey(int left, int right, int highest, int lowest, int width, MuseCavernExcavation excavation = null)
    {
        rangeLeft = left;
        rangeRight = right;
        int center = width / 2 - MuseCavernPlan.WestExtension;
        left = Math.Max(40, left - width / 2 - 4);
        right = Math.Min(Main.maxTilesX - 41, right - center + Math.Max(width - MuseCavernPlan.WestExtension, Forecourt.X + 94) + 4);
        bounds = new Rectangle(left, highest, right - left + 1, Math.Max(0, lowest - highest + 1));
        if (excavation != null)
        {
            relaxedSurvey = excavation.Survey(bounds);
            return;
        }
        blocked = new int[bounds.Width + 1, bounds.Height + 1];

        // Olympus publishes its footprint before this survey. Its registry also contains
        // StructureMap reservations and explicit exclusions registered by other generators.
        var exclusionBounds = bounds;
        exclusionBounds.Inflate(2, 2);
        foreach (Rectangle exclusion in OlympusRangeWorldGen.GetWorldGenExclusions(exclusionBounds))
        {
            var padded = exclusion;
            padded.Inflate(2, 2);
            Rectangle overlap = Rectangle.Intersect(bounds, padded);
            for (int x = overlap.Left; x < overlap.Right; x++)
                for (int y = overlap.Top; y < overlap.Bottom; y++)
                    blocked[x - left + 1, y - highest + 1] = 1;
        }

        TileTypeData[] types = Main.tile.GetData<TileTypeData>();
        TileWallWireStateData[] states = Main.tile.GetData<TileWallWireStateData>();
        WallTypeData[] walls = Main.tile.GetData<WallTypeData>();
        LiquidData[] liquids = Main.tile.GetData<LiquidData>();
        // Tilemap allocates full network sections beyond the playable height.
        int rowCount = Main.tile.Height;
        for (int x = 1; x <= bounds.Width; x++)
        {
            int column = 0;
            int gx = left + x - 1;
            int baseIdx = gx * rowCount + highest;
            for (int y = 1; y <= bounds.Height; y++)
            {
                bool built = blocked[x, y] != 0;
                if (!built)
                {
                    int idx = baseIdx + y - 1;
                    TileWallWireStateData st = states[idx];
                    ushort type = types[idx].Type;
                    ushort wall = walls[idx].Type;
                    LiquidData ld = liquids[idx];
                    built = (st.HasTile && !IsNatural(type)) || wall >= WallID.Count ||
                        Main.wallDungeon[wall] || Main.wallHouse[wall] || wall == WallID.LihzahrdBrickUnsafe ||
                        st.BlueWire || st.GreenWire || st.YellowWire || st.HasActuator ||
                        (ld.Amount > 0 && (ld.LiquidType == LiquidID.Shimmer || ld.LiquidType == LiquidID.Honey));
                }
                if (built) column++;
                blocked[x, y] = blocked[x - 1, y] + column;
            }
        }
    }

    private int Conflicts(Rectangle rect)
    {
        if (relaxedSurvey != null) return relaxedSurvey.CountOccupied(rect);
        if (!bounds.Contains(rect))
            return int.MaxValue;
        int x = rect.Left - bounds.Left, y = rect.Top - bounds.Top;
        int r = x + rect.Width, b = y + rect.Height;
        return blocked[r, b] - blocked[x, b] - blocked[r, y] + blocked[x, y];
    }

    internal static Rectangle Tunnel(Point origin, Point mouth)
    {
        Point door = origin + Forecourt;
        return new(door.X, door.Y - 6, mouth.X - door.X, 8);
    }

    private static bool Open(int x, int y)
    {
        Tile t = Main.tile[x, y];
        return (!t.HasTile || !Main.tileSolid[t.TileType]) && t.LiquidAmount == 0;
    }

    private bool FindNaturalJoin(Point origin, out Point mouth)
    {
        Point door = origin + Forecourt;
        for (int run = 6; run <= 84 && door.X + run + 8 <= bounds.Right; run++)
        {
            int x = door.X + run, y = door.Y;
            if (!Open(x, y - 1) || !Open(x, y - 5) || !Open(x + 2, y - 3) || !Open(x + 4, y - 4))
                continue;
            mouth = new Point(x, y);
            if (Conflicts(Tunnel(origin, mouth)) != 0 || Conflicts(new Rectangle(x, y - 7, 8, 9)) != 0)
                continue;
            int air = 0;
            for (int dx = 0; dx < 8; dx++)
                for (int dy = -7; dy <= 1; dy++)
                    if (Open(x + dx, y + dy))
                        air++;
            if (air >= 43)
                return true;
        }
        mouth = default;
        return false;
    }

    internal bool Occupied(Rectangle area) => Conflicts(area) != 0;

    internal bool Find(MuseCavernPlan plan, Point target, out Point origin, out Point mouth, out bool naturalJoin, int clearance = 0,
        HashSet<Point> rejected = null, bool coreOnly = false, Func<int, bool> includeColumn = null)
    {
        var footprint = coreOnly ? plan.RequiredSpans() : plan.PlacementSpans();
        Rectangle[] spans = footprint.Select(r => { r.Inflate(clearance, clearance); return r; })
            .OrderByDescending(r => r.Width * r.Height).ToArray();
        int maxY = bounds.Bottom - plan.Height;
        int midpoint = plan.Width / 2 - MuseCavernPlan.WestExtension;
        int minX = Math.Max(bounds.Left - plan.Spans.Min(r => r.Left) + clearance + 2, rangeLeft - midpoint);
        int maxX = Math.Min(bounds.Right - Math.Max(plan.Width - MuseCavernPlan.WestExtension, Forecourt.X + ExcavatedRun + 1) - 2,
            rangeRight - midpoint);
        int[] columns = Enumerable.Range(minX, Math.Max(0, maxX - minX + 1))
            .Where(x => includeColumn?.Invoke(x) != false)
            .OrderBy(x => Math.Abs(x + midpoint - target.X)).ToArray();
        int[] rows = Enumerable.Range(bounds.Top, Math.Max(0, maxY - bounds.Top + 1))
            .OrderBy(y => Math.Abs(y + plan.Height / 2 - target.Y)).ToArray();
        int clear = 0;
        if (FindWithin(columns, rows, spans, rejected, ref clear, out origin, out mouth, out naturalJoin))
            return true;

        Summary = $"Searched {columns.Length} columns and {rows.Length} depths. " +
            $"Clear footprints without a safe entrance: {clear}.";
        return false;
    }

    private bool FindWithin(int[] columns, int[] rows, Rectangle[] spans, HashSet<Point> rejected, ref int clear,
        out Point origin, out Point mouth, out bool naturalJoin)
    {
        foreach (int y in rows)
        {
            Point? fallback = null;
            foreach (int x in columns)
            {
                origin = new Point(x, y);
                if (rejected?.Contains(origin) == true || !Fits(spans, origin))
                    continue;
                clear++;
                if (FindNaturalJoin(origin, out mouth))
                {
                    naturalJoin = true;
                    return true;
                }
                if (!fallback.HasValue && Conflicts(Tunnel(origin, ExcavatedMouth(origin))) == 0)
                    fallback = origin;
            }
            if (fallback is Point chosen)
            {
                origin = chosen;
                mouth = ExcavatedMouth(origin);
                naturalJoin = false;
                return true;
            }
        }
        origin = mouth = default;
        naturalJoin = false;
        return false;
    }

    private bool Fits(Rectangle[] spans, Point origin)
    {
        foreach (Rectangle local in spans)
        {
            var area = local;
            area.Offset(origin);
            if (Conflicts(area) != 0)
                return false;
        }
        return true;
    }

    private static Point ExcavatedMouth(Point origin) => origin + Forecourt + new Point(ExcavatedRun, 0);
}
