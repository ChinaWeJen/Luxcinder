using System.IO;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.World.JungleObservatory;

// Both layers share a sparse footprint. A blank preserves native terrain between galleries.
internal sealed class ObservatoryPlan(int width, int rowsInPlan)
{
    internal const int Top = -32;
    internal int Width => width;
    internal int Height => rowsInPlan + Top;
    internal const int BridgeFloor = 17, EastBank = 164, ExitX = 162, ExitFloor = 193;
    private const string Asset = "Content/World/JungleObservatory/BuriedEntrance.plan";
    private const string TreeAsset = "Content/World/JungleObservatory/ShoulderMahogany.plan";
    internal readonly record struct Cell(ushort Tile, ushort Wall, bool Water, sbyte Stair);
    internal readonly record struct TreePart(Point Offset, ushort Tile, bool Actuated, BuildingCellFinish? Finish);
    internal readonly record struct Furniture(int Item, int Left, int Floor, int Facing, BuildingChest.Stock Supplies);
    internal readonly List<Furniture> Fittings = [];
    internal readonly List<Rectangle> Spans = [];
    private readonly Cell[,] cells = new Cell[width, rowsInPlan];
    internal Point LeftTreeRoot { get; private set; }
    internal Point RightTreeRoot { get; private set; }
    internal Dictionary<Point, BuildingCellFinish> Finishes { get; private set; }
    internal TreePart[] Tree { get; private set; }
    internal Cell CellAt(int x, int y) => cells[x, y - Top];
    internal readonly int[] SurfaceTop = new int[EastBank + 1];
    internal int Containers { get; private set; }

    internal static ObservatoryPlan Read(Mod mod)
    {
        using var reader = new StreamReader(mod.GetFileStream(Asset, false));
        string line;
        do line = reader.ReadLine(); while (line != null && line.StartsWith('#'));
        string[] dims = line?.Split(' ') ?? [];
        if (dims.Length != 2 || !int.TryParse(dims[0], out int width) || !int.TryParse(dims[1], out int height) ||
            width < 184 || height < 316 || (long)width * height > 1000000) throw new InvalidDataException(Asset);
        var plan = new ObservatoryPlan(width, height) { Tree = ReadTree(mod), Finishes = BuildingCellFinish.Read(mod, Asset, "station") };
        var front = plan.Rows(reader, "[tiles]");
        var back = plan.Rows(reader, "[walls]");
        var runs = new Dictionary<(int Left, int Width), int>();
        Array.Fill(plan.SurfaceTop, plan.Height);
        for (int row = 0; row < height; row++)
        for (int x = 0; x < width;)
        {
            if (front[row][x] == ' ') { x++; continue; }
            int y = row + Top;
            int start = x;
            while (x < width && front[row][x] != ' ')
            {
                char tile = front[row][x];
                if (tile == '<') plan.LeftTreeRoot = new Point(x, y);
                if (tile == '>') plan.RightTreeRoot = new Point(x, y);
                plan.cells[x, row] = new(TileType(tile), WallType(back[row][x]), tile == '~',
                    tile == '/' ? (sbyte)1 : tile == '\\' ? (sbyte)-1 : (sbyte)0);
                if (x <= EastBank && y < plan.SurfaceTop[x]) plan.SurfaceTop[x] = y;
                x++;
            }
            var key = (start, x - start);
            if (runs.TryGetValue(key, out int index) && plan.Spans[index].Bottom == y)
            {
                Rectangle span = plan.Spans[index];
                span.Height++;
                plan.Spans[index] = span;
            }
            else
            {
                runs[key] = plan.Spans.Count;
                plan.Spans.Add(new Rectangle(start, y, x - start, 1));
            }
        }
        if (plan.LeftTreeRoot.X == 0 || plan.RightTreeRoot.X <= plan.LeftTreeRoot.X ||
            reader.ReadLine() != "[furniture]") throw new InvalidDataException(Asset);
        while (reader.ReadLine() is { } row)
        {
            string[] f = row.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (f.Length < 4) throw new InvalidDataException(row);
            int item = f[0].Contains('/') ? BuildingModFurniture.Resolve(f[0]) : ItemID.Search.GetId(f[0]);
            bool container = item >= 0 && new Item(item).createTile is TileID.Containers or TileID.Containers2 or TileID.Dressers;
            if (f.Length - 4 > (container ? Chest.maxItems : 0)) throw new InvalidDataException(row);
            plan.Fittings.Add(new(item, int.Parse(f[1]), int.Parse(f[2]), int.Parse(f[3]), BuildingChest.ReadStock(f.AsSpan(4), ':')));
            if (container) plan.Containers++;
        }
        return plan;
    }

    private static TreePart[] ReadTree(Mod mod)
    {
        using var reader = new StreamReader(mod.GetFileStream(TreeAsset, newFileStream: true));
        var rows = new List<string>();
        while (reader.ReadLine() is { } row)
            if (!row.StartsWith('#')) rows.Add(row);
        int rootY = rows.FindIndex(row => row.Contains('@'));
        if (rootY < 0) throw new InvalidDataException($"Missing root in {TreeAsset}.");
        int rootX = rows[rootY].IndexOf('@');
        var parts = new List<TreePart>();
        var finishes = BuildingCellFinish.Read(mod, TreeAsset, "tree");
        for (int y = 0; y < rows.Count; y++)
        for (int x = 0; x < rows[y].Length; x++)
        {
            char c = rows[y][x];
            if (c == ' ') continue;
            ushort tile = c switch
            {
                '@' or 'W' or 'A' => TileID.LivingMahogany,
                'L' => TileID.LivingMahoganyLeaves,
                'g' => TileID.JungleGrass,
                'v' => TileID.JungleVines,
                '.' => 0,
                _ => throw new InvalidDataException($"Unknown tree cell '{c}' in {TreeAsset}.")
            };
            parts.Add(new TreePart(new Point(x - rootX, y - rootY), tile, c == 'A', finishes.TryGetValue(new(x,y), out var finish) ? finish : null));
        }
        return parts.ToArray();
    }

    private string[] Rows(StreamReader reader, string section)
    {
        if (reader.ReadLine() != section) throw new InvalidDataException(section);
        var rows = new string[rowsInPlan];
        for (int y = 0; y < rows.Length; y++)
        {
            string row = reader.ReadLine() ?? throw new EndOfStreamException(Asset);
            if (row.Length > Width) throw new InvalidDataException($"Wide row {y} in {section}.");
            rows[y] = row.PadRight(Width);
        }
        return rows;
    }

    private static ushort TileType(char c) => c switch
    {
        '.' or '~' => 0, 'r' => TileID.Stone, 'b' => TileID.GrayBrick, 'k' => TileID.Mudstone,
        'a' => TileID.StoneSlab, 'm' => TileID.Mud, 's' => TileID.Silt, 'w' => TileID.RichMahogany,
        'S' => TileID.SilverCoinPile, 'G' => TileID.GoldCoinPile,
        't' => TileID.LivingMahogany, 'g' or '<' or '>' => TileID.JungleGrass, 'f' => TileID.JunglePlants,
        'h' => TileID.JunglePlants2, 'v' => TileID.JungleVines, 'p' or '/' or '\\' => TileID.Platforms,
        _ => throw new InvalidDataException($"Unknown station tile '{c}'.")
    };

    private static ushort WallType(char c) => c switch
    {
        '.' => 0, 'i' => WallID.Glass, 'm' => WallID.MudstoneBrick, 'p' => WallID.Planked,
        'w' => WallID.RichMaogany, 't' => WallID.LivingWood, 'c' => WallID.CopperPlating,
        's' => WallID.StoneSlab, 'e' => WallID.JungleUnsafe1, 'j' => WallID.JungleUnsafe2,
        'h' => WallID.JungleUnsafe3, _ => throw new InvalidDataException($"Unknown station wall '{c}'.")
    };
}
