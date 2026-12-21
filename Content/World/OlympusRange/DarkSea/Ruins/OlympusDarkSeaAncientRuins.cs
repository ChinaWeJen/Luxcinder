using Size = Luxcinder.Content.World.OlympusRange.OlympusDarkSeaBuildings.Size;
using Plan = Luxcinder.Content.World.OlympusRange.OlympusDarkSeaBuildings.Plan;

namespace Luxcinder.Content.World.OlympusRange;

internal static partial class OlympusDarkSeaAncientRuins
{
    internal static Plan[] CreatePlans() =>
    [
        TideMarker(), FallenLintel(), OverturnedBasin(), RooflessShrine(), SaltWell(),
        BellTower(), BrokenSeaWall(), CrownRing(), DrownedStairway(), BrokenCrownLighthouse()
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
        Plan p = new("ancient-roofless-shrine", "缺顶祈殿", Size.Medium, 34, 35, 17, overhang: 6);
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
        p.Island([new(-6, 15), new(-2, 15), new(0, 17), new(12, 17), new(17, 18),
            new(23, 17), new(34, 17), new(36, 14), new(40, 14), new(39, 19),
            new(35, 24), new(30, 25), new(29, 28), new(24, 30), new(19, 30),
            new(16, 35), new(11, 34), new(8, 30), new(4, 28), new(3, 24),
            new(-2, 23), new(-3, 19), new(-6, 18)],
            new(3, 19, 6, 3), new(27, 22, 6, 3), new(11, 28, 5, 3));
        p.GrassShelf(-6, 15, 4, -4);
        p.GrassShelf(36, 14, 4, 38, TileID.Plants2);
        return p;
    }

    private static Plan SaltWell()
    {
        Plan p = new("ancient-salt-well", "盐井回廊", Size.Medium, 46, 37, 19, overhang: 6);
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
        p.Island([new(-6, 16), new(-1, 16), new(0, 18), new(18, 18), new(20, 21),
            new(17, 24), new(18, 29), new(13, 31), new(10, 37), new(5, 35), new(4, 31),
            new(0, 29), new(-1, 25), new(-4, 23), new(-6, 19)],
            new(0, 20, 5, 3), new(9, 29, 5, 3));
        p.Island([new(26, 18), new(30, 17), new(45, 17), new(48, 16), new(52, 16),
            new(52, 19), new(49, 23), new(44, 26), new(42, 31), new(37, 34), new(33, 32),
            new(32, 28), new(28, 27), new(29, 24), new(25, 21)],
            new(42, 19, 5, 3), new(34, 25, 5, 3));
        p.GrassShelf(-6, 16, 5, -3, TileID.Plants2);
        p.GrassShelf(48, 16, 4, 49);
        return p;
    }

    private static Plan BellTower()
    {
        Plan p = new("ancient-bell-tower", "沉梯钟塔", Size.Medium, 30, 55, 35, overhang: 5);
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
        p.Island([new(-5, 33), new(-1, 33), new(0, 34), new(10, 34), new(14, 35),
            new(20, 34), new(30, 34), new(31, 32), new(35, 32), new(35, 36),
            new(31, 40), new(27, 41), new(25, 46), new(21, 47), new(20, 52),
            new(15, 55), new(11, 53), new(8, 49), new(4, 49), new(1, 45),
            new(0, 42), new(-4, 40), new(-5, 37)],
            new(2, 36, 6, 3), new(22, 40, 6, 3), new(11, 47, 5, 3));
        p.GrassShelf(-5, 33, 4, -3);
        p.GrassShelf(31, 32, 4, 33, TileID.Plants2);
        return p;
    }

    private static Plan BrokenSeaWall()
    {
        Plan p = new("ancient-broken-sea-wall", "浮城断垣", Size.Large, 108, 57, 34, overhang: 7);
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
        p.Island([new(-7, 32), new(-2, 32), new(2, 33), new(18, 33), new(22, 35), new(34, 33), new(42, 34),
            new(44, 38), new(41, 43), new(36, 45), new(35, 49), new(28, 53),
            new(24, 53), new(22, 56), new(17, 55), new(13, 51), new(11, 46),
            new(5, 45), new(3, 41), new(-3, 40), new(-7, 36)],
            new(7, 37, 7, 4), new(27, 42, 8, 4), new(18, 50, 5, 4));
        p.Island([new(70, 32), new(86, 32), new(91, 34), new(103, 32), new(110, 31),
            new(115, 31), new(115, 35), new(111, 39), new(104, 42), new(102, 42), new(101, 47), new(96, 49),
            new(94, 53), new(89, 57), new(84, 55), new(83, 50), new(77, 48),
            new(75, 45), new(70, 43), new(67, 38)],
            new(78, 36, 6, 3), new(94, 43, 7, 4), new(86, 50, 4, 3));
        p.GrassShelf(-7, 32, 5, -5, TileID.Plants2);
        p.GrassShelf(110, 31, 5, 112);
        return p;
    }

    private static Plan CrownRing()
    {
        Plan p = new("ancient-crown-ring", "裂冠环殿", Size.Large, 92, 79, 49, overhang: 7);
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
        p.Island([new(-7, 46), new(-2, 46), new(5, 48), new(33, 48), new(34, 53), new(42, 54), new(49, 52),
            new(59, 53), new(61, 48), new(86, 48), new(94, 47), new(99, 47), new(99, 51), new(95, 54), new(88, 56),
            new(83, 58), new(82, 63), new(73, 66), new(71, 71), new(62, 73),
            new(57, 78), new(51, 79), new(45, 75), new(36, 76), new(32, 72),
            new(26, 72), new(23, 67), new(15, 66), new(13, 61), new(6, 59), new(2, 54), new(-4, 53), new(-7, 50)],
            new(12, 53, 9, 4), new(30, 59, 8, 5), new(65, 54, 9, 4),
            new(63, 64, 7, 4), new(46, 70, 7, 4));
        p.GrassShelf(-7, 46, 5, -5);
        p.GrassShelf(94, 47, 5, 96, TileID.Plants2);
        return p;
    }

    private static Plan DrownedStairway()
    {
        Plan p = new("ancient-drowned-stairway", "漫水千阶", Size.Large, 148, 73, 44, overhang: 7);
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
        p.Island([new(-7, 42), new(-2, 42), new(2, 43), new(30, 43), new(33, 47), new(28, 50), new(27, 54),
            new(21, 58), new(18, 58), new(14, 62), new(10, 60), new(9, 56),
            new(5, 54), new(4, 50), new(0, 48), new(-5, 47), new(-7, 45)],
            new(8, 47, 7, 3), new(19, 53, 6, 3));
        p.Island([new(60, 42), new(78, 42), new(80, 44), new(91, 43), new(99, 42), new(109, 42),
            new(112, 46), new(108, 50), new(109, 53), new(103, 57), new(102, 63), new(96, 65),
            new(90, 72), new(84, 73), new(80, 67), new(73, 68), new(68, 63),
            new(67, 59), new(61, 56), new(60, 51), new(57, 48)],
            new(64, 47, 8, 4), new(96, 46, 8, 3), new(91, 56, 8, 5), new(81, 63, 6, 4));
        p.Island([new(135, 44), new(146, 44), new(150, 42), new(155, 42), new(155, 46), new(151, 49), new(144, 50),
            new(144, 54), new(140, 57), new(137, 54), new(137, 51), new(134, 49), new(133, 46)],
            new Rectangle(139, 47, 5, 3));
        p.GrassShelf(-7, 42, 5, -5);
        p.GrassShelf(150, 42, 5, 152, TileID.Plants2);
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

    private static void Stone(Plan p, ushort tile, params Point[] outline) =>
        p.Polygon(tile, tile == TileID.SandstoneBrick ? PaintID.GrayPaint : PaintID.None, outline);
}
