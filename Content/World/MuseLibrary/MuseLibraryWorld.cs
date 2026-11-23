using System.IO;
using Luxcinder.Content.World.OlympusRange;
using Terraria.GameContent.Generation;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.WorldBuilding;
using WorldTileSnapshot = Luxcinder.Content.World.FangCrimson.FangArenaTileSnapshot;

namespace Luxcinder.Content.World.MuseLibrary;

public sealed class MuseLibraryWorld : ModSystem
{
    internal static Point? Origin { get; private set; }
    private List<Point> prospect;

    public override void ModifyWorldGenTasks(List<GenPass> tasks, ref double totalWeight)
    {
        int index = tasks.FindIndex(t => t.Name == "Altars");
        if (index < 0)
            index = tasks.FindIndex(t => t.Name == "Life Crystals");
        if (index < 0)
            return;
        // These vanilla passes scatter loot and mechanisms without consulting StructureMap.
        // Give only their generators a rock face. Other mods get the original terrain and
        // original reservations, including when they run between two of these passes.
        for (int i = index; i < tasks.Count; i++)
        {
            GenPass pass = tasks[i];
            if (pass.Name is not ("Altars" or "Hives" or "Jungle Chests" or "Life Crystals" or "Statues" or "Buried Chests" or "Water Chests" or
                "Jungle Chests Placement" or "Traps" or "Micro Biomes"))
                continue;
            tasks[i] = new PassLegacy(pass.Name, (progress, config) =>
            {
                if (prospect == null)
                { pass.Apply(progress, config); return; }
                var saved = new List<(Point Location, WorldTileSnapshot Original)>(prospect.Count);
                ushort marker = (ushort)TileType<MuseSurveyRock>();
                try
                {
                    foreach (Point p in prospect)
                    {
                        Tile tile = Main.tile[p.X, p.Y];
                        if (MuseCavernSurvey.IsBuilt(tile))
                            continue;
                        saved.Add((p, new WorldTileSnapshot(tile)));
                        tile.TileType = marker;
                        tile.HasTile = true;
                    }
                    pass.Apply(progress, config);
                }
                finally
                {
                    foreach (var (p, original) in saved)
                    {
                        Tile tile = Main.tile[p.X, p.Y];
                        if (tile.TileType != marker)
                            continue;
                        // A trap outside the margin can still lay wire across solid ground.
                        bool red = tile.RedWire, blue = tile.BlueWire, green = tile.GreenWire, yellow = tile.YellowWire;
                        original.Restore(tile);
                        tile.RedWire |= red;
                        tile.BlueWire |= blue;
                        tile.GreenWire |= green;
                        tile.YellowWire |= yellow;
                    }
                }
            }, pass.Weight);
            if (!pass.Enabled)
                tasks[i].Disable();
        }
        tasks.Insert(index, new PassLegacy("Luxcinder_MuseLibrarySurvey", (progress, config) =>
        {
            if (!TryLocate(out var plan, out Point origin, out Point mouth))
                return;
            var footprint = new HashSet<Point>();
            void Include(Rectangle area)
            {
                area.Inflate(5, 5);
                for (int x = area.Left; x < area.Right; x++)
                    for (int y = area.Top; y < area.Bottom; y++)
                        footprint.Add(new(x, y));
            }
            foreach (var local in plan.Spans)
            { var area = local; area.Offset(origin); Include(area); }
            Include(MuseCavernSurvey.Tunnel(origin, mouth));
            prospect = footprint.ToList();
            Mod.Logger.Info($"[MuseLibrary] Surveyed Olympus cavern at {origin} with east link {mouth}.");
        }));
    }
    public override void ClearWorld() { Origin = null; prospect = null; }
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

    private bool TryLocate(out MuseCavernPlan plan, out Point origin, out Point mouth)
    {
        plan = null;
        origin = mouth = default;
        if (!OlympusRangeWorldSystem.TryGetRegion(out int left, out int right))
            return false;
        int highest = (int)Main.rockLayer + 12;
        if (OlympusRangeWorldSystem.TryGetRootCaveBounds(out _, out _, out _, out int roots))
            highest = Math.Max(highest, roots + 14);
        int lowest = Main.UnderworldLayer - 24;
        plan = MuseCavernPlan.Read(Mod);
        var search = new MuseCavernSurvey(left, right, highest, lowest);
        if (!search.Find(plan, out origin, out mouth))
        {
            Mod.Logger.Info($"[MuseLibrary] No clear site beneath Olympus {left}..{right}, y={highest}..{lowest}. {search.Summary}");
            return false;
        }
        return true;
    }

    public override void PostWorldGen()
    {
        prospect = null;
        if (!TryLocate(out var plan, out var origin, out var mouth))
            return;
        var chamber = new MuseLibraryRoom(plan, origin);
        chamber.Build(mouth);
        foreach (Rectangle run in plan.Spans)
        {
            var area = run;
            area.Offset(origin);
            GenVars.structures.AddProtectedStructure(area, 1);
        }
        GenVars.structures.AddProtectedStructure(MuseCavernSurvey.Tunnel(origin, mouth), 1);
        Origin = origin;
        Mod.Logger.Info($"[MuseLibrary] Cavern {origin}, east cave mouth {mouth}, basin floor {origin.Y + 373}, underworld {Main.UnderworldLayer}.");
    }
}

internal sealed class MuseCavernPlan
{
    internal readonly string[] Rows;
    internal readonly int Width, Height;
    internal readonly List<Rectangle> Spans = [];
    internal char this[int x, int y] => (uint)y < Rows.Length && (uint)x < Rows[y].Length ? Rows[y][x] : ' ';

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
                { index = Spans.Count; Spans.Add(new(start, y, x - start, 1)); }
                next.Add(key, index);
            }
            active = next;
        }
    }

    internal static MuseCavernPlan Read(Mod mod)
    {
        using var reader = new StreamReader(mod.GetFileStream("Content/World/MuseLibrary/MuseCavern.plan"));
        string line;
        do
        { line = reader.ReadLine(); } while (line != null && line.StartsWith('#'));
        int[] size = line.Split(' ').Select(int.Parse).ToArray();
        var rows = new List<string>();
        while ((line = reader.ReadLine()) != null)
            rows.Add(line);
        return new(size[0], size[1], rows.ToArray());
    }
}

internal sealed class MuseCavernSurvey
{
    // The natural drift opens onto the upper forecourt, above the sealed east wall.
    private static readonly Point Forecourt = new(404, 129);
    private readonly int left, right, highest, lowest;
    private readonly int[,] blocked;
    private readonly bool[] any = Enumerable.Repeat(true, TileLoader.TileCount).ToArray();
    internal string Summary { get; private set; }
    internal static bool IsBuilt(Tile t) =>
        t.HasTile && !IsNatural(t.TileType) || t.WallType >= WallID.Count || Main.wallDungeon[t.WallType] ||
        Main.wallHouse[t.WallType] || t.WallType == WallID.LihzahrdBrickUnsafe || t.RedWire || t.BlueWire ||
        t.GreenWire || t.YellowWire || t.HasActuator || t.LiquidAmount > 0 && t.LiquidType is LiquidID.Shimmer or LiquidID.Honey;

    private static bool IsNatural(ushort n) =>
         n < TileID.Count && (TileID.Sets.Ore[n] || TileID.Sets.Conversion.Stone[n] || TileID.Sets.Conversion.Ice[n] ||
                TileID.Sets.Conversion.Grass[n] || TileID.Sets.Conversion.JungleGrass[n] || TileID.Sets.Conversion.Moss[n] ||
                TileID.Sets.Conversion.Sand[n] || TileID.Sets.Conversion.Sandstone[n] || TileID.Sets.Conversion.HardenedSand[n] ||
                Main.tileCut[n] || n is TileID.SnowBlock or TileID.Slush or TileID.BreakableIce or TileID.Dirt or TileID.Mud or TileID.Marble or TileID.Granite or
                TileID.Silt or TileID.Ash or TileID.Obsidian or TileID.ClayBlock or TileID.Cobweb or TileID.Stalactite or
                >= TileID.Sapphire and <= TileID.Diamond or TileID.AmberStoneBlock or TileID.PlantDetritus or
                TileID.SmallPiles or TileID.LargePiles or TileID.LargePiles2 or TileID.Pots or TileID.ExposedGems or
                TileID.DyePlants or TileID.WaterDrip or TileID.LavaDrip or TileID.HoneyDrip or TileID.Trees or TileID.MushroomTrees or
                TileID.MushroomGrass or TileID.MushroomPlants);

    internal MuseCavernSurvey(int left, int right, int highest, int lowest)
    {
        this.left = left = Math.Max(40, left);
        this.right = right = Math.Min(Main.maxTilesX - 40, right);
        this.highest = highest;
        this.lowest = lowest;
        blocked = new int[Math.Max(1, right - left + 2), Math.Max(1, lowest - highest + 2)];
        for (int x = left; x <= right; x++)
        {
            int sum = 0;
            for (int y = highest; y <= lowest; y++)
            {
                Tile t = Main.tile[x, y];
                if (IsBuilt(t))
                    sum++;
                blocked[x - left + 1, y - highest + 1] = blocked[x - left, y - highest + 1] + sum;
            }
        }
    }
    private int Conflicts(Rectangle rect)
    {
        int x = rect.Left - left, y = rect.Top - highest, r = x + rect.Width, b = y + rect.Height;
        if (x < 0 || y < 0 || r >= blocked.GetLength(0) || b >= blocked.GetLength(1))
            return 100000;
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
    private bool FindJoin(Point origin, out Point mouth)
    {
        Point door = origin + Forecourt;
        for (int run = 6; run <= 42 && door.X + run + 7 < right; run++)
        {
            int x = door.X + run, y = door.Y;
            if (!Open(x, y - 1) || !Open(x, y - 5) || !Open(x + 2, y - 3) || !Open(x + 4, y - 4))
                continue;
            int air = 0;
            for (int dx = 0; dx < 8; dx++)
                for (int dy = -7; dy <= 1; dy++)
                    if (Open(x + dx, y + dy))
                        air++;
            if (air < 43)
                continue;
            mouth = new Point(x, y);
            Rectangle cut = Tunnel(origin, mouth);
            if (Conflicts(cut) == 0 && GenVars.structures.CanPlace(cut, any, 2))
                return true;
        }
        mouth = default;
        return false;
    }
    internal bool Find(MuseCavernPlan plan, out Point origin, out Point mouth)
    {
        // Large spans are the cheapest rejection before probing short segments or StructureMap.
        Rectangle[] spans = plan.Spans.OrderByDescending(r => r.Width * r.Height).ToArray();
        int maxY = lowest - plan.Height;
        int best = int.MaxValue, clean = 0, joined = 0;
        Point bestPoint = default;
        for (int step = 0; step <= maxY - highest; step++)
        {
            int y = maxY - step;
            for (int x = left + 2; x <= right - plan.Width - 2; x++)
            {
                origin = new Point(x, y);
                bool good = true;
                int conflicts = 0;
                foreach (Rectangle local in spans)
                {
                    var rect = local;
                    rect.Offset(origin);
                    conflicts += Conflicts(rect);
                    if (conflicts >= Math.Max(1, best))
                        break;
                }
                if (conflicts < best)
                { best = conflicts; bestPoint = origin; }
                if (conflicts > 0)
                    continue;
                clean++;
                if (!FindJoin(origin, out mouth))
                    continue;
                joined++;
                foreach (Rectangle local in spans)
                {
                    var rect = local;
                    rect.Offset(origin);
                    if (!GenVars.structures.CanPlace(rect, any, 2))
                    { good = false; break; }
                }
                if (good)
                    return true;
            }
        }
        Summary = $"Best tile conflicts={best} at {bestPoint}, clear={clean}, linked={joined}.";
        if (best is > 0 and < 12)
        {
            foreach (Rectangle span in spans)
                for (int x = span.Left; x < span.Right; x++)
                    for (int y = span.Top; y < span.Bottom; y++)
                    {
                        Tile t = Main.tile[bestPoint.X + x, bestPoint.Y + y];
                        if (IsBuilt(t))
                            Summary += $" ({x},{y}: tile={(t.HasTile ? t.TileType : -1)}, wall={t.WallType}, liquid={t.LiquidType}/{t.LiquidAmount})";
                    }
        }
        origin = mouth = default;
        return false;
    }
}
