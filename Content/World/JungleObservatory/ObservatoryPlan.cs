using System.IO;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.World.JungleObservatory;

// Both layers share a sparse footprint. A blank preserves native terrain between galleries.
internal sealed class ObservatoryPlan
{
    internal const int Width = 184, Top = -32, Height = 284;
    private const int RowsInPlan = Height - Top;
    internal const int BridgeFloor = 17, EastBank = 164, ExitX = 162, ExitFloor = 193;
    private const string Asset = "Content/World/JungleObservatory/BuriedEntrance.plan";
    private const string TreeAsset = "Content/World/JungleObservatory/ShoulderMahogany.plan";
    internal readonly record struct Cell(ushort Tile, ushort Wall, bool Water, sbyte Stair);
    internal readonly record struct TreePart(Point Offset, ushort Tile, bool Actuated);
    internal readonly record struct Furniture(int Item, int Left, int Floor, int Facing, bool Supplies);
    internal readonly List<Furniture> Fittings = [];
    internal readonly List<Rectangle> Spans = [];
    private readonly Cell[,] cells = new Cell[Width, RowsInPlan];
    internal Point LeftTreeRoot { get; private set; }
    internal Point RightTreeRoot { get; private set; }
    internal TreePart[] Tree { get; private set; }
    internal Cell CellAt(int x, int y) => cells[x, y - Top];
    internal readonly int[] SurfaceTop = new int[EastBank + 1];
    internal int Containers { get; private set; }

    internal static ObservatoryPlan Read(Mod mod)
    {
        var plan = new ObservatoryPlan { Tree = ReadTree(mod) };
        using var reader = new StreamReader(mod.GetFileStream(Asset, false));
        string line;
        do line = reader.ReadLine(); while (line != null && line.StartsWith('#'));
        if (line != $"{Width} {RowsInPlan}") throw new InvalidDataException(Asset);
        var front = Rows(reader, "[tiles]");
        var back = Rows(reader, "[walls]");
        var runs = new Dictionary<(int Left, int Width), int>();
        Array.Fill(plan.SurfaceTop, Height);
        for (int row = 0; row < RowsInPlan; row++)
        for (int x = 0; x < Width;)
        {
            if (front[row][x] == ' ') { x++; continue; }
            int y = row + Top;
            int start = x;
            while (x < Width && front[row][x] != ' ')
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
            if (f.Length is < 4 or > 5) throw new InvalidDataException(row);
            int item = ItemID.Search.GetId(f[0]);
            plan.Fittings.Add(new(item, int.Parse(f[1]), int.Parse(f[2]), int.Parse(f[3]), f.Length == 5 && f[4] == "supplies"));
            if (item is ItemID.RichMahoganyChest or ItemID.RichMahoganyDresser) plan.Containers++;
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
                _ => throw new InvalidDataException($"Unknown tree cell '{c}' in {TreeAsset}.")
            };
            parts.Add(new TreePart(new Point(x - rootX, y - rootY), tile, c == 'A'));
        }
        return parts.ToArray();
    }

    private static string[] Rows(StreamReader reader, string section)
    {
        if (reader.ReadLine() != section) throw new InvalidDataException(section);
        var rows = new string[RowsInPlan];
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
