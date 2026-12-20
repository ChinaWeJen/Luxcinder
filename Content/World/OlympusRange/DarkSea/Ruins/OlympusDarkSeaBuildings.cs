using Terraria.Enums;

namespace Luxcinder.Content.World.OlympusRange;

internal static class OlympusDarkSeaBuildings
{
    internal const string Prefix = "OlympusCrossing.SeaBuilding.";
    private const string AncientIdPrefix = "ancient-";

    internal static bool IsKey(string key) => key?.StartsWith(Prefix, StringComparison.Ordinal) == true;
    internal static bool IsAncientId(string id) => id.StartsWith(AncientIdPrefix, StringComparison.Ordinal);

    internal static Plan ByKey(string key) => IsKey(key) ? ById(key[Prefix.Length..]) : null;

    internal enum Size { Small, Medium, Large }

    internal readonly record struct Cell(ushort? Block, byte Paint, SlopeType Slope, ushort Wall, byte WallPaint);

    internal sealed class Plan(string id, string name, Size size, int width, int height, int waterline, int overhang = 0)
    {
        private readonly Cell[,] _cells = new Cell[width + 2 * overhang, height];
        internal string Id => id;
        internal string Name => name;
        internal string Key => Prefix + id;
        internal bool IsAncient => IsAncientId(id);
        internal bool HasIslandFoundation => overhang > 0;
        internal bool IsHeavy => size == Size.Large || HasIslandFoundation;
        internal Size Scale => size;
        internal int StructureWidth => width;
        internal int Width => _cells.GetLength(0);
        internal int Height => height;
        internal int Waterline => waterline;
        internal Point? Chest { get; private set; }
        internal string Loot { get; private set; }
        internal List<Point> Features { get; } = new();
        internal List<Point> IslandPlants { get; } = new();
        internal Cell At(int x, int y) => _cells[x, y];
        internal int OverhangAtWidth(int totalWidth) => (totalWidth - width) / 2;
        internal ref Cell StructureAt(int x, int y) => ref _cells[x + overhang, y];

        internal void Blocks(int x, int y, int w, int h, ushort type, byte paint = 0)
        {
            for (int row = y; row < y + h; row++)
            for (int col = x; col < x + w; col++)
                StructureAt(col, row) = StructureAt(col, row) with { Block = type, Paint = paint, Slope = SlopeType.Solid };
        }

        internal void Polygon(ushort tile, byte paint, Point[] outline, bool keepExistingBlocks = false)
        {
            // Tile-center intersections give stepped edges and support concave outlines.
            Span<float> crossings = stackalloc float[outline.Length];
            for (int y = outline.Min(point => point.Y); y < outline.Max(point => point.Y); y++)
            {
                float sample = y + .5f;
                int count = 0;
                for (int i = 0; i < outline.Length; i++)
                {
                    Point a = outline[i];
                    Point b = outline[(i + 1) % outline.Length];
                    if ((a.Y > sample) == (b.Y > sample))
                        continue;
                    crossings[count++] = a.X + (sample - a.Y) * (b.X - a.X) / (b.Y - a.Y);
                }

                crossings[..count].Sort();
                for (int i = 0; i < count; i += 2)
                {
                    int left = (int)MathF.Ceiling(crossings[i] - .5f);
                    int right = (int)MathF.Ceiling(crossings[i + 1] - .5f);
                    for (int x = left; x < right; x++)
                        if (!keepExistingBlocks || StructureAt(x, y).Block == null)
                            Blocks(x, y, 1, 1, tile, paint);
                }
            }
        }

        internal void Island(Point[] outline, params Rectangle[] stones)
        {
            Polygon(TileID.Dirt, PaintID.None, outline, keepExistingBlocks: true);
            foreach (Rectangle stone in stones)
            {
                for (int y = stone.Top; y < stone.Bottom; y++)
                for (int x = stone.Left; x < stone.Right; x++)
                {
                    bool chippedCorner = y == stone.Top && x == stone.Left ||
                        y == stone.Bottom - 1 && x == stone.Right - 1;
                    if (!chippedCorner && StructureAt(x, y).Block == TileID.Dirt)
                        Blocks(x, y, 1, 1, TileID.Stone);
                }
            }
        }

        internal void GrassShelf(int left, int top, int width, int plantX, ushort plant = TileID.Plants)
        {
            for (int x = left; x < left + width; x++)
            {
                if (StructureAt(x, top).Block != TileID.Dirt || StructureAt(x, top - 1).Block.HasValue)
                    continue;
                Blocks(x, top, 1, 1, TileID.Grass);
                if (x == plantX)
                {
                    Blocks(x, top - 1, 1, 1, plant);
                    IslandPlants.Add(new(x + overhang, top - 1));
                }
            }
        }

        internal void Walls(int x, int y, int w, int h, ushort type, byte paint = 0)
        {
            int end = HasIslandFoundation ? Math.Min(y + h, waterline) : y + h;
            for (int row = y; row < end; row++)
            for (int col = x; col < x + w; col++)
                StructureAt(col, row) = StructureAt(col, row) with { Wall = type, WallPaint = paint };
        }

        internal void Gap(int x, int y, int w, int h)
        {
            for (int row = y; row < y + h; row++)
            for (int col = x; col < x + w; col++)
                StructureAt(col, row) = default;
        }

        internal void Roof(int x, int y, int w, int h, ushort type, byte paint = 0)
        {
            for (int row = 0; row < h; row++)
            {
                int inset = h - 1 - row;
                int right = x + w - 1 - inset;
                Blocks(x + inset, y + row, w - inset * 2, 1, type, paint);
                StructureAt(x + inset, y + row) = StructureAt(x + inset, y + row) with { Slope = SlopeType.SlopeDownRight };
                StructureAt(right, y + row) = StructureAt(right, y + row) with { Slope = SlopeType.SlopeDownLeft };
            }
        }

        internal void Hull(int x, int y, int w, int h, ushort wall = WallID.Wood)
        {
            for (int row = 0; row < h; row++)
            {
                int inset = row * row / Math.Max(1, h);
                Walls(x + inset, y + row, w - inset * 2, 1, wall,
                    row % 3 == 1 ? PaintID.BrownPaint : PaintID.None);
            }
        }

        internal void Cache(int x, int floor, string loot)
        {
            Chest = new(x + overhang, floor - 2);
            Loot = loot;
        }

        internal void Detail(int x, int y, ushort type = TileID.CopperBrick, byte paint = 0)
        {
            Blocks(x, y, 1, 1, type, paint);
            Features.Add(new(x, y));
        }
    }

    internal static IReadOnlyList<Plan> Plans { get; } =
    [
        Beacon(), Skiff(), ChessTable(), TideGauge(), NetRack(), RainRaft(), Figurehead(),
        RepairSlip(), TicketOffice(), FloatingGarden(), WaveOrgan(),
        CustomsHouse(), Observatory(), .. OlympusDarkSeaAncientRuins.CreatePlans()
    ];

    internal static Plan ById(string id) => Plans.FirstOrDefault(plan => plan.Id == id);

    private static Plan Beacon()
    {
        Plan p = new("two-faced-beacon", "双面航标", Size.Small, 7, 12, 9);
        p.Blocks(0, 8, 7, 1, TileID.WoodBlock);
        p.Hull(0, 9, 7, 2);
        p.Blocks(3, 2, 1, 6, TileID.WoodBlock);
        p.Blocks(1, 2, 5, 1, TileID.WoodBlock);
        p.Blocks(1, 3, 1, 1, TileID.CopperBrick);
        p.Blocks(5, 5, 1, 1, TileID.TinPlating);
        p.Walls(4, 3, 2, 2, WallID.Wood);
        p.Blocks(2, 6, 3, 1, TileID.RichMahogany, PaintID.BrownPaint);
        p.Detail(3, 6, TileID.CopperBrick);
        return p;
    }

    private static Plan Skiff()
    {
        Plan p = new("capsized-skiff", "翻扣舢板", Size.Small, 13, 7, 5);
        p.Roof(0, 1, 13, 2, TileID.WoodBlock, PaintID.TealPaint);
        p.Blocks(0, 3, 1, 1, TileID.WoodBlock, PaintID.TealPaint);
        p.Blocks(12, 3, 1, 1, TileID.WoodBlock, PaintID.TealPaint);
        p.Blocks(0, 4, 1, 1, TileID.WoodBlock);
        p.Blocks(12, 4, 1, 1, TileID.WoodBlock);
        p.Hull(0, 4, 13, 3);
        p.Blocks(10, 1, 1, 1, TileID.WoodBlock);
        p.Blocks(11, 0, 2, 1, TileID.RichMahogany);
        p.Blocks(4, 5, 5, 1, TileID.WoodBlock);
        p.Cache(5, 5, "Rope:32 Glowstick:6");
        return p;
    }

    private static Plan ChessTable()
    {
        Plan p = new("chess-table", "缺角棋桌", Size.Small, 11, 8, 6);
        p.Blocks(0, 5, 11, 1, TileID.WoodBlock);
        p.Hull(0, 6, 11, 2);
        p.Blocks(3, 3, 5, 1, TileID.MarbleBlock);
        p.Blocks(4, 4, 1, 1, TileID.WoodBlock);
        p.Blocks(6, 4, 1, 1, TileID.WoodBlock);
        p.Blocks(8, 4, 2, 1, TileID.RichMahogany);
        p.Blocks(9, 2, 1, 2, TileID.RichMahogany);
        p.Blocks(4, 2, 1, 1, TileID.GrayBrick);
        p.Detail(6, 2, TileID.MarbleBlock);
        return p;
    }

    private static Plan TideGauge()
    {
        Plan p = new("tide-gauge", "吞浪潮尺", Size.Small, 9, 13, 10);
        p.Blocks(0, 9, 9, 1, TileID.TinPlating);
        p.Hull(0, 10, 9, 3, WallID.IronBrick);
        for (int y = 1; y < 12; y++)
            p.Blocks(4, y, 2, 1, TileID.MarbleBlock, y % 2 == 0 ? PaintID.DeepRedPaint : PaintID.None);
        p.Blocks(3, 1, 4, 1, TileID.CopperBrick);
        p.Blocks(6, 7, 2, 1, TileID.GrayBrick);
        p.Detail(7, 8, TileID.TinPlating);
        return p;
    }

    private static Plan NetRack()
    {
        Plan p = new("net-rack", "燕尾晾网架", Size.Small, 15, 10, 8);
        p.Blocks(0, 7, 15, 1, TileID.WoodBlock);
        p.Hull(0, 8, 15, 2);
        p.Blocks(1, 1, 1, 6, TileID.WoodBlock);
        p.Blocks(13, 1, 1, 6, TileID.WoodBlock);
        p.Blocks(7, 3, 1, 4, TileID.WoodBlock);
        for (int x = 2; x < 13; x++)
        {
            int lift = Math.Abs(x - 7) / 2;
            p.Blocks(x, 3 - lift, 1, 1, TileID.Chain);
            p.Walls(x, 4 - lift, 1, x < 7 ? 2 : 3, WallID.Sail, PaintID.BrownPaint);
        }
        p.Gap(5, 4, 1, 2);
        p.Cache(10, 7, "ApprenticeBait:3 FishingPotion:1");
        return p;
    }

    private static Plan RainRaft()
    {
        Plan p = new("rain-raft", "双杯雨筏", Size.Small, 13, 9, 7);
        p.Blocks(0, 6, 13, 1, TileID.WoodBlock);
        p.Hull(0, 7, 13, 2);
        p.Blocks(3, 4, 1, 2, TileID.TinPlating);
        p.Blocks(8, 5, 1, 1, TileID.TinPlating);
        p.Blocks(1, 2, 1, 2, TileID.CopperBrick);
        p.Blocks(5, 2, 1, 2, TileID.CopperBrick);
        p.Blocks(2, 4, 3, 1, TileID.CopperBrick);
        p.Blocks(6, 4, 1, 1, TileID.TinPlating);
        p.Walls(2, 2, 3, 2, WallID.CopperBrick);
        p.Walls(7, 4, 4, 2, WallID.CopperBrick);
        p.Blocks(7, 4, 1, 1, TileID.CopperBrick);
        p.Blocks(10, 4, 1, 1, TileID.CopperBrick);
        p.Blocks(8, 5, 2, 1, TileID.CopperBrick);
        p.Detail(8, 5);
        return p;
    }

    private static Plan Figurehead()
    {
        Plan p = new("broken-figurehead", "半尊白石像", Size.Small, 12, 11, 7);
        p.Blocks(0, 6, 12, 1, TileID.MarbleBlock);
        p.Hull(0, 7, 12, 4, WallID.GrayBrick);
        p.Blocks(4, 4, 6, 2, TileID.MarbleBlock);
        p.Blocks(5, 1, 4, 3, TileID.MarbleBlock);
        p.Blocks(4, 2, 1, 1, TileID.MarbleBlock);
        p.Blocks(2, 0, 1, 4, TileID.MarbleBlock);
        p.Blocks(3, 3, 2, 1, TileID.MarbleBlock);
        p.Blocks(5, 2, 1, 1, TileID.GraniteBlock);
        p.Detail(7, 6, TileID.SandstoneBrick);
        return p;
    }

    private static Plan RepairSlip()
    {
        Plan p = new("repair-slip", "破篷修船台", Size.Medium, 30, 16, 12);
        p.Blocks(0, 10, 30, 1, TileID.WoodBlock);
        p.Hull(0, 11, 30, 5);
        p.Blocks(0, 10, 3, 1, TileID.Platforms);
        p.Blocks(27, 10, 3, 1, TileID.Platforms);
        p.Walls(4, 5, 19, 5, WallID.Wood);
        p.Gap(10, 5, 5, 2);
        p.Roof(2, 1, 24, 4, TileID.RichMahogany, PaintID.TealPaint);
        p.Blocks(5, 5, 1, 4, TileID.WoodenBeam);
        p.Blocks(22, 5, 1, 4, TileID.WoodenBeam);
        p.Blocks(9, 5, 1, 2, TileID.Chain);
        p.Blocks(16, 5, 1, 2, TileID.Chain);
        p.Walls(8, 7, 10, 1, WallID.RichMaogany);
        p.Walls(10, 8, 6, 1, WallID.RichMaogany);
        p.Blocks(18, 9, 5, 1, TileID.RichMahogany);
        p.Cache(14, 10, "Wood:35 Rope:25 HealingPotion:3");
        return p;
    }

    private static Plan TicketOffice()
    {
        Plan p = new("ticket-office", "潜窗渡站", Size.Medium, 34, 22, 13);
        p.Roof(3, 1, 28, 5, TileID.CopperBrick, PaintID.TealPaint);
        p.Walls(6, 6, 22, 14, WallID.GrayBrick);
        p.Gap(9, 7, 4, 2);
        p.Gap(23, 7, 3, 2);
        p.Blocks(6, 6, 1, 5, TileID.MarbleBlock);
        p.Blocks(27, 6, 1, 5, TileID.MarbleBlock);
        p.Blocks(0, 11, 34, 1, TileID.Platforms);
        p.Blocks(7, 11, 19, 1, TileID.SandstoneBrick);
        p.Blocks(7, 18, 20, 2, TileID.SandstoneBrick);
        p.Blocks(12, 16, 6, 1, TileID.WoodBlock);
        p.Detail(14, 16, TileID.CopperBrick);
        p.Blocks(25, 15, 4, 1, TileID.Platforms);
        p.Blocks(10, 12, 1, 3, TileID.WoodenBeam);
        p.Blocks(23, 12, 1, 3, TileID.WoodenBeam);
        p.Cache(19, 18, "GillsPotion:2 Glowstick:12 SilverCoin:25");
        return p;
    }

    private static Plan FloatingGarden()
    {
        Plan p = new("floating-garden", "梯田浮圃", Size.Medium, 28, 20, 16);
        p.Blocks(0, 14, 28, 1, TileID.WoodBlock);
        p.Hull(0, 15, 28, 5);
        p.Walls(4, 9, 21, 5, WallID.Wood);
        p.Walls(11, 5, 14, 4, WallID.Wood);
        Terrace(1, 12, 8);
        Terrace(10, 9, 8);
        Terrace(19, 6, 8);
        p.Blocks(25, 5, 1, 9, TileID.Rope);
        p.Gap(22, 4, 2, 2);
        p.Cache(22, 6, "Daybloom:2 Waterleaf:3 WaterleafSeeds:2");
        return p;

        void Terrace(int x, int y, int w)
        {
            p.Blocks(x, y, w, 1, TileID.CopperBrick);
            p.Blocks(x + 1, y - 1, w - 2, 1, TileID.GreenMossBrick);
            p.Walls(x + 1, y + 1, w - 1, 2, WallID.Wood, PaintID.GreenPaint);
            p.Walls(x + 2, y - 3, 3, 2, WallID.LivingLeaf);
            p.Walls(x + 6, y - 2, 1, 2, WallID.LivingLeaf);
        }
    }

    private static Plan WaveOrgan()
    {
        Plan p = new("wave-organ", "浪琴石廊", Size.Medium, 38, 33, 15, overhang: 6);
        p.Blocks(0, 13, 38, 1, TileID.StoneSlab);
        p.Hull(0, 14, 38, 4, WallID.GrayBrick);
        Arch(2, 6, 10);
        Arch(13, 2, 12);
        Arch(26, 5, 10);
        p.Island([new(-6, 13), new(-2, 13), new(0, 14), new(14, 14), new(18, 15),
            new(23, 14), new(38, 14), new(40, 12), new(44, 12), new(44, 16),
            new(41, 20), new(36, 21), new(34, 25), new(28, 26), new(26, 29),
            new(22, 29), new(18, 33), new(14, 31), new(11, 27), new(7, 27),
            new(4, 23), new(0, 22), new(-3, 19), new(-6, 17)],
            new(2, 17, 6, 3), new(29, 20, 6, 3), new(14, 26, 5, 3));
        p.GrassShelf(-6, 13, 4, -4);
        p.GrassShelf(40, 12, 4, 42, TileID.Plants2);
        return p;

        void Arch(int x, int crown, int w)
        {
            p.Roof(x, crown, w, 3, TileID.SandstoneBrick);
            p.Blocks(x, crown + 3, 1, 13 - crown - 3, TileID.MarbleBlock);
            p.Blocks(x + w - 1, crown + 3, 1, 13 - crown - 3, TileID.MarbleBlock);
            p.Blocks(x + w / 2 - 1, crown + 3, 1, 9 - crown - 3, TileID.Chain);
            p.Blocks(x + w / 2 - 2, 9, 3, 1, TileID.CopperBrick);
            p.Detail(x + w / 2 - 1, 9);
        }
    }

    private static Plan CustomsHouse()
    {
        Plan p = new("customs-house", "断桥海关", Size.Large, 62, 30, 24);
        p.Hull(0, 22, 62, 8, WallID.GrayBrick);
        p.Blocks(0, 22, 62, 1, TileID.Platforms);
        p.Roof(4, 1, 19, 6, TileID.RichMahogany, PaintID.TealPaint);
        p.Roof(45, 8, 15, 5, TileID.RichMahogany, PaintID.RedPaint);
        Tower(7, 7, 13);
        Tower(47, 13, 11);
        p.Blocks(18, 15, 12, 1, TileID.SandstoneBrick);
        p.Blocks(36, 15, 13, 1, TileID.SandstoneBrick);
        p.Walls(20, 16, 7, 2, WallID.GrayBrick);
        p.Walls(39, 16, 8, 2, WallID.GrayBrick);
        p.Blocks(29, 16, 1, 6, TileID.Rope);
        p.Blocks(36, 16, 1, 6, TileID.Chain);
        p.Blocks(31, 21, 8, 1, TileID.RichMahogany);
        p.Gap(50, 19, 2, 2);
        p.Walls(50, 19, 2, 2, WallID.GrayBrick);
        p.Detail(48, 19, TileID.CopperBrick);
        p.Cache(50, 21, "SilverCoin:75 HealingPotion:4 BuilderPotion:2 Rope:35");
        return p;

        void Tower(int x, int y, int w)
        {
            p.Walls(x, y, w, 23 - y, WallID.GrayBrick);
            p.Gap(x + w / 2, y + 1, 3, 4);
            p.Blocks(x, y, 1, 18 - y, TileID.SandstoneBrick);
            p.Blocks(x + w - 1, y, 1, 18 - y, TileID.SandstoneBrick);
            p.Blocks(x + 2, y + 6, w - 4, 1, TileID.Platforms);
            p.Blocks(x + 3, y + 7, 1, 21 - y - 7, TileID.Rope);
            p.Blocks(x, 21, w, 1, TileID.StoneSlab);
        }
    }

    private static Plan Observatory()
    {
        Plan p = new("observatory-ship", "漂浮天象船", Size.Large, 58, 28, 20);
        p.Hull(0, 18, 58, 10, WallID.RichMaogany);
        p.Walls(9, 19, 40, 3, WallID.CopperBrick);
        p.Roof(14, 4, 30, 7, TileID.CopperBrick, PaintID.TealPaint);
        p.Walls(17, 10, 24, 7, WallID.GrayBrick);
        p.Walls(21, 10, 15, 5, WallID.Glass);
        p.Gap(24, 11, 2, 3);
        p.Gap(31, 11, 2, 3);
        p.Blocks(0, 17, 58, 1, TileID.WoodBlock);
        p.Blocks(0, 17, 7, 1, TileID.Platforms);
        p.Blocks(51, 17, 7, 1, TileID.Platforms);
        p.Blocks(14, 11, 1, 3, TileID.CopperBrick);
        p.Blocks(43, 11, 1, 3, TileID.CopperBrick);
        p.Blocks(29, 2, 1, 3, TileID.TinPlating);
        p.Blocks(26, 1, 7, 1, TileID.CopperBrick);
        p.Blocks(24, 2, 2, 1, TileID.CopperBrick);
        p.Blocks(33, 2, 2, 1, TileID.CopperBrick);
        p.Blocks(23, 3, 1, 2, TileID.CopperBrick);
        p.Blocks(35, 3, 1, 2, TileID.CopperBrick);
        p.Blocks(24, 15, 7, 1, TileID.RichMahogany);
        p.Detail(27, 15, TileID.AmberGemspark);
        p.Cache(34, 17, "ShinePotion:4 GillsPotion:3 GoldCoin:1");
        p.Gap(8, 19, 6, 5);
        p.Gap(43, 19, 7, 5);
        p.Blocks(15, 24, 27, 1, TileID.Platforms);
        return p;
    }
}
