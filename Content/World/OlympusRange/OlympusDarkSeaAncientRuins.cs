using Size = Luxcinder.Content.World.OlympusRange.OlympusDarkSeaBuildings.Size;
using Plan = Luxcinder.Content.World.OlympusRange.OlympusDarkSeaBuildings.Plan;

namespace Luxcinder.Content.World.OlympusRange;

internal static class OlympusDarkSeaAncientRuins
{
    internal const int MaxWidth = 148;

    internal static Plan[] CreatePlans() =>
    [
        TideMarker(), FallenLintel(), OverturnedBasin(), RooflessShrine(), SaltWell(),
        BellTower(), BrokenSeaWall(), CrownRing(), DrownedStairway()
    ];

    private static Plan TideMarker()
    {
        Plan p = new("ancient-tide-marker", "潮蚀界碑", Size.Small, 8, 8, 5);
        Timber(p, 0, 4, 8, 4);
        p.Blocks(2, 3, 4, 1, TileID.StoneSlab);
        p.Blocks(2, 1, 3, 2, TileID.SandstoneBrick);
        p.Blocks(3, 0, 2, 1, TileID.MarbleBlock);
        p.Blocks(3, 2, 1, 1, TileID.CopperBrick, PaintID.TealPaint);
        return p;
    }

    private static Plan FallenLintel()
    {
        Plan p = new("ancient-fallen-lintel", "折落门楣", Size.Small, 15, 8, 5);
        Timber(p, 0, 4, 7, 4);
        Timber(p, 10, 4, 5, 3);
        Stone(p, TileID.GrayBrick, new(1, 4), new(5, 2), new(8, 2), new(11, 0), new(14, 0),
            new(14, 2), new(11, 3), new(9, 3), new(6, 5), new(2, 6));
        p.Blocks(4, 2, 3, 1, TileID.StoneSlab);
        p.Blocks(10, 1, 3, 1, TileID.StoneSlab);
        p.Blocks(7, 3, 3, 1, TileID.GrayBrick);
        p.Gap(8, 2, 1, 1);
        p.Blocks(12, 4, 2, 1, TileID.GrayBrick);
        return p;
    }

    private static Plan OverturnedBasin()
    {
        Plan p = new("ancient-overturned-basin", "倒覆祭盆", Size.Small, 20, 13, 8);
        Timber(p, 0, 7, 20, 6);
        Stone(p, TileID.SandstoneBrick, new(1, 7), new(4, 5), new(5, 3), new(9, 0), new(13, 0),
            new(13, 2), new(16, 3), new(17, 5), new(19, 7), new(16, 8), new(4, 8));
        Arch(p, 5, 3, 10, 7);
        p.Blocks(9, 1, 2, 1, TileID.MarbleBlock);
        p.Gap(12, 0, 1, 2);
        return p;
    }

    private static Plan RooflessShrine()
    {
        Plan p = new("ancient-roofless-shrine", "缺顶祈殿", Size.Medium, 34, 25, 17);
        Timber(p, 0, 16, 34, 9);
        p.Blocks(4, 15, 26, 1, TileID.StoneSlab);
        p.Blocks(0, 16, 4, 1, TileID.Platforms);
        p.Blocks(30, 16, 4, 1, TileID.Platforms);
        Stone(p, TileID.SandstoneBrick, new(4, 5), new(5, 3), new(11, 0), new(15, 0), new(14, 2),
            new(11, 2), new(9, 4), new(6, 5));
        Column(p, 6, 4, 4, 15);
        Column(p, 14, 8, 3, 15);
        Column(p, 23, 9, 3, 15);
        p.Blocks(28, 13, 2, 2, TileID.GrayBrick);
        p.Walls(9, 7, 3, 4, WallID.SandstoneBrick);
        p.Walls(9, 11, 6, 4, WallID.SandstoneBrick);
        p.Gap(11, 8, 1, 2);
        return p;
    }

    private static Plan SaltWell()
    {
        Plan p = new("ancient-salt-well", "盐井回廊", Size.Medium, 46, 31, 19);
        FloatChambers(p, 0, 17, 18, 14, flooded: false);
        FloatChambers(p, 28, 16, 18, 12, flooded: true);
        Stone(p, TileID.GrayBrick, new(3, 17), new(3, 8), new(5, 5), new(11, 5), new(11, 3),
            new(15, 3), new(16, 5), new(22, 5), new(24, 7), new(29, 5), new(29, 1), new(32, 0),
            new(34, 3), new(34, 8), new(37, 9), new(38, 11), new(43, 12), new(44, 17));
        Arch(p, 6, 8, 9, 17);
        Arch(p, 18, 9, 10, 18);
        Arch(p, 34, 13, 6, 18);
        p.Blocks(1, 17, 3, 1, TileID.Platforms);
        p.Blocks(42, 17, 4, 1, TileID.Platforms);
        p.Blocks(5, 9, 1, 1, TileID.MarbleBlock);
        p.Blocks(42, 14, 1, 1, TileID.GreenMossBrick);
        p.Gap(31, 2, 1, 2);
        p.Gap(16, 5, 2, 1);
        return p;
    }

    private static Plan BellTower()
    {
        Plan p = new("ancient-bell-tower", "沉梯钟塔", Size.Medium, 30, 45, 35);
        FloatChambers(p, 0, 33, 30, 12, flooded: false);
        Stone(p, TileID.GrayBrick, new(5, 33), new(5, 29), new(8, 27), new(8, 19), new(10, 16),
            new(10, 6), new(13, 5), new(13, 2), new(16, 0), new(18, 0), new(20, 3), new(21, 7),
            new(23, 9), new(23, 16), new(20, 19), new(22, 23), new(22, 32), new(25, 33));
        Arch(p, 13, 5, 7, 17);
        Arch(p, 10, 22, 8, 33);
        p.Blocks(16, 5, 1, 5, TileID.Chain);
        p.Blocks(14, 10, 3, 2, TileID.CopperBrick, PaintID.BrownPaint);
        p.Blocks(8, 18, 12, 1, TileID.StoneSlab);
        p.Blocks(0, 34, 6, 1, TileID.Platforms);
        p.Blocks(4, 30, 4, 1, TileID.Platforms);
        p.Blocks(6, 26, 3, 1, TileID.Platforms);
        p.Blocks(3, 27, 1, 7, TileID.Rope);
        p.Blocks(23, 32, 4, 1, TileID.Platforms);
        p.Gap(21, 11, 2, 3);
        p.Gap(18, 18, 2, 1);
        return p;
    }

    private static Plan BrokenSeaWall()
    {
        Plan p = new("ancient-broken-sea-wall", "浮城断垣", Size.Large, 108, 48, 34);
        FloatChambers(p, 0, 32, 44, 16, flooded: true);
        FloatChambers(p, 68, 31, 40, 14, flooded: false);
        Stone(p, TileID.GrayBrick, new(1, 32), new(4, 24), new(8, 24), new(8, 15), new(11, 12),
            new(16, 11), new(18, 13), new(19, 9), new(23, 6), new(23, 3), new(26, 3), new(26, 0),
            new(30, 0), new(30, 4), new(33, 4), new(33, 9), new(36, 10), new(36, 16), new(39, 17),
            new(39, 23), new(42, 23), new(44, 31), new(44, 33), new(2, 33));
        Stone(p, TileID.GrayBrick, new(68, 31), new(69, 23), new(72, 20), new(78, 17), new(82, 18),
            new(86, 15), new(88, 11), new(92, 8), new(96, 9), new(97, 13), new(100, 15), new(104, 16),
            new(104, 22), new(106, 23), new(106, 31));
        Arch(p, 10, 21, 10, 32);
        Arch(p, 24, 18, 12, 32);
        Arch(p, 26, 7, 5, 15);
        Arch(p, 73, 23, 9, 31);
        Arch(p, 88, 16, 8, 31);
        p.Blocks(1, 33, 5, 1, TileID.Platforms);
        p.Blocks(37, 31, 7, 1, TileID.Platforms);
        p.Blocks(68, 32, 7, 1, TileID.Platforms);
        p.Blocks(103, 32, 5, 1, TileID.Platforms);
        p.Blocks(21, 18, 1, 14, TileID.Rope);
        p.Blocks(84, 20, 1, 11, TileID.Rope);
        p.Blocks(33, 16, 3, 1, TileID.StoneSlab);
        p.Blocks(99, 21, 2, 1, TileID.GreenMossBrick);
        p.Gap(16, 12, 1, 2);
        p.Gap(97, 14, 2, 1);
        return p;
    }

    private static Plan CrownRing()
    {
        Plan p = new("ancient-crown-ring", "裂冠环殿", Size.Large, 92, 63, 49);
        FloatChambers(p, 2, 47, 88, 16, flooded: true);
        for (int y = 0; y < 46; y++)
        for (int x = 4; x < 88; x++)
        {
            float dx = (x + .5f - 46f) / 42f;
            float dy = (y + .5f - 23f) / 23f;
            float radiusSquared = dx * dx + dy * dy;
            if (radiusSquared is < .57f or > 1f || (y < 12 && x >= 32 + y / 3 && x < 58 - y / 2))
                continue;
            bool weathered = y > 30 || (x < 24 && y > 16 && y < 24) || (x > 63 && y < 10);
            p.Blocks(x, y, 1, 1, radiusSquared > .88f ? TileID.StoneSlab : TileID.MarbleBlock,
                weathered ? PaintID.GrayPaint : PaintID.None);
        }

        Column(p, 11, 31, 6, 47);
        Column(p, 26, 39, 5, 47);
        Column(p, 62, 39, 5, 47);
        Column(p, 77, 31, 6, 47);
        p.Blocks(17, 45, 18, 1, TileID.StoneSlab);
        p.Blocks(39, 46, 15, 1, TileID.StoneSlab);
        p.Blocks(61, 45, 19, 1, TileID.StoneSlab);
        p.Blocks(2, 48, 9, 1, TileID.Platforms);
        p.Blocks(81, 48, 9, 1, TileID.Platforms);
        p.Blocks(34, 43, 1, 5, TileID.Rope);
        p.Blocks(64, 34, 1, 5, TileID.Chain);
        p.Gap(5, 15, 3, 2);
        p.Gap(76, 8, 3, 1);
        p.Gap(79, 32, 2, 2);
        p.Gap(34, 47, 5, 3);
        p.Gap(54, 47, 6, 3);
        return p;
    }

    private static Plan DrownedStairway()
    {
        Plan p = new("ancient-drowned-stairway", "漫水千阶", Size.Large, MaxWidth, 56, 44);
        FloatChambers(p, 0, 42, 34, 12, flooded: true);
        FloatChambers(p, 57, 41, 54, 15, flooded: false);
        FloatChambers(p, 134, 43, 14, 9, flooded: true);
        Stone(p, TileID.SandstoneBrick, new(2, 42), new(6, 38), new(12, 38), new(12, 34), new(18, 34),
            new(18, 30), new(25, 30), new(26, 34), new(29, 36), new(29, 40), new(34, 42));
        Stone(p, TileID.SandstoneBrick, new(57, 41), new(57, 37), new(62, 37), new(62, 33),
            new(67, 33), new(67, 29), new(72, 29), new(72, 25), new(77, 25), new(77, 21),
            new(82, 21), new(82, 17), new(87, 17), new(87, 13), new(92, 13), new(92, 9),
            new(97, 9), new(97, 5), new(102, 5), new(105, 0), new(109, 0), new(109, 6),
            new(111, 10), new(109, 15), new(111, 20), new(108, 25), new(109, 30), new(111, 34), new(111, 41));
        Stone(p, TileID.SandstoneBrick, new(134, 43), new(135, 40), new(138, 39), new(138, 36),
            new(141, 35), new(141, 33), new(145, 32), new(145, 37), new(148, 42), new(148, 44));
        Arch(p, 64, 33, 10, 41);
        Arch(p, 87, 22, 13, 41);
        for (int step = 0; step < 10; step++)
            p.Blocks(57 + step * 5, 37 - step * 4, 5, 1, TileID.StoneSlab);
        p.Blocks(0, 42, 4, 1, TileID.Platforms);
        p.Blocks(30, 43, 4, 1, TileID.Platforms);
        p.Blocks(57, 40, 5, 1, TileID.Platforms);
        p.Blocks(107, 41, 4, 1, TileID.Platforms);
        p.Blocks(134, 42, 4, 1, TileID.Platforms);
        p.Blocks(148 - 4, 43, 4, 1, TileID.Platforms);
        p.Blocks(60, 37, 1, 3, TileID.Rope);
        p.Gap(24, 32, 2, 1);
        p.Gap(106, 10, 3, 2);
        p.Gap(76, 29, 1, 2);
        return p;
    }

    private static void Timber(Plan p, int x, int deck, int width, int height)
    {
        p.Hull(x, deck, width, height, WallID.Planked);
        p.Blocks(x, deck, width, 1, TileID.BorealWood, PaintID.BrownPaint);
        p.Blocks(x + 1, deck + 1, width - 2, 1, TileID.RichMahogany, PaintID.BrownPaint);
    }

    private static void FloatChambers(Plan p, int x, int deck, int width, int height, bool flooded)
    {
        p.Blocks(x, deck, width, 1, TileID.StoneSlab);
        for (int row = 1; row < height; row++)
        {
            int inset = row * row * Math.Min(7, width / 4) / (height * height);
            for (int col = inset; col < width - inset; col++)
            {
                bool frame = col == inset || col == width - inset - 1 || row == height - 1 || col % 11 == 0;
                bool breach = flooded && col >= width - 9 && col < width - 5 && row > 2;
                if (!breach)
                    p.Walls(x + col, deck + row, 1, 1, frame ? WallID.TinPlating : WallID.Planked,
                        frame ? PaintID.GrayPaint : PaintID.BrownPaint);
                else if (row % 3 == 0)
                    p.Walls(x + col, deck + row, 1, 1, WallID.CopperBrick, PaintID.TealPaint);
            }
        }
    }

    private static void Column(Plan p, int x, int top, int width, int floor)
    {
        p.Blocks(x, top + 1, width, floor - top - 1, TileID.MarbleBlock);
        p.Blocks(x + 1, top, width - 1, 1, TileID.GrayBrick);
        p.Blocks(x - 1, floor - 2, width + 2, 2, TileID.StoneSlab);
    }

    private static void Arch(Plan p, int x, int top, int width, int floor)
    {
        float radius = width * .5f;
        for (int y = top; y < floor; y++)
        {
            float rise = Math.Max(0f, radius - (y - top + .5f));
            float halfWidth = MathF.Sqrt(radius * radius - rise * rise);
            int inset = (int)MathF.Round(radius - halfWidth);
            p.Gap(x + inset, y, width - inset * 2, 1);
        }
    }

    private static void Stone(Plan p, ushort tile, params Point[] outline)
    {
        // Scan the authored silhouette by tile center. Paired intersections also support broken, concave outlines.
        Span<float> crossings = stackalloc float[outline.Length];
        byte paint = tile == TileID.SandstoneBrick ? PaintID.GrayPaint : PaintID.None;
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
                p.Blocks(left, y, right - left, 1, tile, paint);
            }
        }
    }
}
