using Plan = Luxcinder.Content.World.OlympusRange.OlympusDarkSeaBuildings.Plan;
using Size = Luxcinder.Content.World.OlympusRange.OlympusDarkSeaBuildings.Size;

namespace Luxcinder.Content.World.OlympusRange;

internal static partial class OlympusDarkSeaAncientRuins
{
    internal const string BrokenCrownLighthouseId = "ancient-broken-crown-lighthouse";
    internal const string BrokenCrownLighthouseKey = OlympusDarkSeaBuildings.Prefix + BrokenCrownLighthouseId;
    private const int IslandWaterline = 55;
    private const int TowerRise = 32;
    private static readonly Point[] LighthouseTrees = [new(27, 51), new(86, 48), new(103, 49)];

    internal static Point BrokenCrownLens(int width) => new(width / 2 + 1, 8);

    internal static bool IsLighthouseVegetation(ushort type) => type is TileID.Trees or TileID.Plants or TileID.Plants2;

    private static Plan BrokenCrownLighthouse()
    {
        Plan p = new(BrokenCrownLighthouseId, "断冠灯塔", Size.Large, 120,
            76 + TowerRise, IslandWaterline + TowerRise, overhang: 5);
        LighthouseIsland(p);
        LighthouseFooting(p);
        LighthouseShaft(p);
        LighthouseLantern(p);
        // Cut the passage after both piers are in place so masonry cannot close the dock entrance.
        p.Gap(52, 72, 7, 1);
        p.Gap(49, 73, 11, 1);
        p.Gap(45, 74, 15, 4);
        return p;
    }

    private static void LighthouseFooting(Plan p)
    {
        p.Blocks(51, 81, 26, 1, TileID.GrayBrick);
        p.Blocks(48, 79, 31, 2, TileID.GrayBrick);
        p.Blocks(46, 78, 33, 1, TileID.StoneSlab);
        p.Blocks(49, 77, 5, 1, TileID.MarbleBlock, PaintID.GrayPaint);
        p.Blocks(63, 77, 15, 1, TileID.StoneSlab);

        // An open arch leads from the dock approach to the ascent rope.
        p.Walls(48, 69, 16, 9, WallID.StoneSlab, PaintID.GrayPaint);
        p.Polygon(TileID.GrayBrick, PaintID.None, [new(47, 76), new(47, 73), new(51, 70),
            new(53, 68), new(60, 68), new(63, 71), new(64, 75), new(64, 78), new(61, 78),
            new(61, 73), new(59, 71), new(54, 71), new(51, 74), new(51, 76)]);
        p.Blocks(52, 70, 2, 1, TileID.MarbleBlock, PaintID.GrayPaint);
        p.Blocks(55, 68, 3, 2, TileID.StoneSlab);
        p.Blocks(61, 73, 1, 2, TileID.MarbleBlock, PaintID.GrayPaint);
    }

    private static void LighthouseShaft(Plan p)
    {
        Stone(p, TileID.GrayBrick, new(49, 18), new(57, 18), new(57, 34), new(56, 38),
            new(56, 51), new(54, 55), new(55, 63), new(57, 66), new(56, 68), new(51, 71),
            new(48, 74), new(45, 75), new(46, 69), new(48, 65), new(47, 59), new(49, 55),
            new(48, 50), new(48, 44), new(49, 39), new(50, 31), new(49, 26));
        Stone(p, TileID.GrayBrick, new(65, 18), new(73, 18), new(72, 26), new(74, 30),
            new(73, 37), new(72, 43), new(74, 47), new(71, 52), new(72, 58), new(75, 61),
            new(74, 67), new(77, 70), new(77, 74), new(80, 77), new(79, 80), new(71, 80),
            new(70, 75), new(67, 70), new(65, 67), new(66, 62), new(64, 58), new(66, 51),
            new(65, 44), new(67, 37), new(65, 31));

        // Broken masonry courses frame the darker shaft behind the climb.
        p.Walls(55, 18, 12, 28, WallID.GrayBrick);
        p.Walls(54, 46, 16, 22, WallID.StoneSlab, PaintID.GrayPaint);
        p.Walls(60, 20, 3, 45, WallID.IronBrick, PaintID.GrayPaint);
        p.Gap(57, 23, 3, 6);
        p.Gap(64, 36, 6, 7);
        p.Gap(54, 48, 4, 7);
        p.Gap(62, 55, 7, 8);
        p.Gap(56, 64, 4, 5);

        Facing(50, 20, 3, 16, TileID.StoneSlab);
        Facing(49, 40, 2, 11, TileID.StoneSlab);
        Facing(49, 57, 3, 11, TileID.StoneSlab);
        Facing(54, 28, 3, 5, TileID.GrayBrick, PaintID.GrayPaint);
        Facing(51, 49, 3, 5, TileID.GrayBrick, PaintID.GrayPaint);
        Facing(70, 27, 4, 16, TileID.GrayBrick, PaintID.GrayPaint);
        Facing(70, 49, 5, 19, TileID.GrayBrick, PaintID.GrayPaint);
        Facing(74, 70, 5, 8, TileID.GrayBrick, PaintID.GrayPaint);

        // Lintels and sills cross intact piers, with shorter fragments at the breaks.
        p.Blocks(49, 22, 7, 1, TileID.StoneSlab);
        p.Blocks(53, 23, 3, 1, TileID.MarbleBlock, PaintID.GrayPaint);
        p.Blocks(69, 33, 5, 1, TileID.StoneSlab);
        p.Blocks(66, 34, 3, 1, TileID.MarbleBlock, PaintID.GrayPaint);
        p.Blocks(47, 45, 7, 2, TileID.StoneSlab);
        p.Blocks(48, 45, 3, 1, TileID.MarbleBlock, PaintID.GrayPaint);
        p.Blocks(49, 54, 5, 1, TileID.StoneSlab);
        p.Blocks(69, 53, 5, 2, TileID.StoneSlab);
        p.Blocks(68, 63, 7, 1, TileID.StoneSlab);
        p.Blocks(46, 66, 5, 1, TileID.StoneSlab);
        p.Blocks(73, 72, 5, 1, TileID.StoneSlab);
        p.Blocks(74, 73, 2, 1, TileID.MarbleBlock, PaintID.GrayPaint);
        p.Blocks(55, 30, 2, 1, TileID.IronBrick);
        p.Blocks(51, 41, 2, 1, TileID.IronBrick);
        p.Blocks(70, 46, 2, 1, TileID.IronBrick);
        p.Blocks(50, 56, 2, 1, TileID.GreenMossBrick);
        p.Blocks(74, 62, 1, 2, TileID.GreenMossBrick);

        p.Blocks(60, 18, 1, 60, TileID.Rope);
        for (int y = 73; y >= 23; y -= 5)
        {
            int left = y % 2 == 0 ? 53 : 61;
            p.Blocks(left, y, 7, 1, TileID.Platforms);
        }

        void Facing(int left, int top, int width, int height, ushort tile, byte paint = PaintID.None)
        {
            for (int y = top; y < top + height; y++)
            for (int x = left; x < left + width; x++)
                if (p.StructureAt(x, y).Block == TileID.GrayBrick)
                    p.Blocks(x, y, 1, 1, tile, paint);
        }
    }

    private static void LighthouseLantern(Plan p)
    {
        // A heavy gallery cornice leaves the rope entrance clear between its brackets.
        p.Blocks(43, 17, 14, 1, TileID.StoneSlab);
        p.Blocks(57, 17, 8, 1, TileID.Platforms);
        p.Blocks(65, 17, 14, 1, TileID.StoneSlab);
        p.Blocks(45, 18, 12, 2, TileID.GrayBrick);
        p.Blocks(65, 18, 12, 2, TileID.GrayBrick, PaintID.GrayPaint);
        p.Blocks(44, 17, 9, 1, TileID.MarbleBlock, PaintID.GrayPaint);
        p.Blocks(70, 17, 7, 1, TileID.MarbleBlock, PaintID.GrayPaint);

        p.Walls(47, 9, 7, 8, WallID.CopperBrick, PaintID.BrownPaint);
        p.Walls(69, 11, 6, 6, WallID.CopperBrick, PaintID.GrayPaint);
        p.Blocks(47, 9, 2, 8, TileID.CopperBrick, PaintID.TealPaint);
        p.Blocks(50, 9, 1, 7, TileID.IronBrick);
        p.Blocks(53, 8, 1, 9, TileID.CopperBrick, PaintID.BrownPaint);
        p.Blocks(73, 10, 2, 2, TileID.CopperBrick, PaintID.TealPaint);
        p.Blocks(73, 14, 2, 3, TileID.CopperBrick, PaintID.BrownPaint);
        p.Blocks(44, 14, 1, 3, TileID.WoodenBeam);
        p.Blocks(77, 15, 1, 2, TileID.WoodenBeam);
        p.Blocks(47, 15, 7, 1, TileID.IronBrick);
        p.Blocks(70, 15, 5, 1, TileID.IronBrick);

        // The two roof fragments curl away from the open lantern.
        p.Polygon(TileID.CopperBrick, PaintID.BrownPaint, [new(45, 10), new(48, 6), new(52, 5),
            new(56, 3), new(58, 1), new(58, 0), new(62, 0), new(62, 2), new(64, 3),
            new(60, 6), new(58, 6), new(55, 9), new(51, 9), new(50, 10)]);
        p.Polygon(TileID.CopperBrick, PaintID.TealPaint, [new(47, 8), new(49, 6), new(52, 5),
            new(56, 3), new(59, 1), new(60, 1), new(59, 3), new(57, 4), new(54, 6), new(51, 7)]);
        p.Polygon(TileID.CopperBrick, PaintID.BrownPaint, [new(67, 7), new(69, 4), new(71, 4),
            new(73, 6), new(76, 6), new(78, 9), new(78, 11), new(75, 10), new(72, 9), new(69, 9)]);
        p.Blocks(70, 5, 2, 1, TileID.CopperBrick, PaintID.TealPaint);
        p.Blocks(76, 8, 1, 2, TileID.CopperBrick, PaintID.TealPaint);

        Point lens = BrokenCrownLens(p.StructureWidth);
        p.Blocks(lens.X - 2, lens.Y + 6, 5, 1, TileID.StoneSlab);
        p.Blocks(lens.X - 1, lens.Y + 5, 3, 1, TileID.IronBrick);
        p.Blocks(lens.X, lens.Y + 1, 1, 4, TileID.CopperBrick, PaintID.BrownPaint);
        p.Blocks(lens.X - 1, lens.Y - 1, 3, 1, TileID.IronBrick);
        p.Blocks(lens.X - 1, lens.Y, 1, 2, TileID.CopperBrick, PaintID.BrownPaint);
        p.Blocks(lens.X + 1, lens.Y, 1, 2, TileID.CopperBrick, PaintID.BrownPaint);
        p.Detail(lens.X, lens.Y, TileID.AmberGemspark);
        p.Cache(67, 17, "?CloudinaBottle,HermesBoots,LuckyHorseshoe Amber:4 PlatinumBar:4");
    }

    private static void LighthouseIsland(Plan p)
    {
        // Soil shelves taper into bedrock, with smaller fragments in the shallower layers.
        Point[] outline = [new(-5, 53), new(-1, 53), new(5, 56), new(12, 54), new(17, 54), new(20, 52), new(25, 52),
            new(28, 51), new(34, 51), new(37, 50), new(42, 50), new(46, 49), new(50, 49),
            new(53, 47), new(58, 46), new(62, 46), new(66, 45), new(70, 46), new(74, 46),
            new(78, 47), new(82, 47), new(86, 48), new(91, 48), new(93, 47), new(98, 48),
            new(103, 49), new(107, 49), new(110, 51), new(114, 51), new(121, 52), new(125, 52),
            new(125, 55), new(121, 57), new(114, 57), new(111, 59), new(105, 59), new(101, 62),
            new(96, 62), new(92, 65), new(85, 65), new(82, 68), new(76, 68), new(72, 71),
            new(68, 71), new(65, 74), new(61, 76), new(56, 75), new(52, 73), new(47, 73),
            new(44, 70), new(38, 70), new(35, 67), new(30, 66), new(27, 64), new(23, 64),
            new(19, 61), new(15, 61), new(13, 59), new(10, 59), new(8, 58), new(3, 58), new(-5, 56)];
        Rectangle[] deposits = [new(14, 57, 3, 2), new(35, 56, 3, 2), new(62, 57, 3, 2),
            new(91, 56, 4, 2), new(110, 57, 4, 2), new(20, 60, 6, 3), new(30, 61, 4, 2),
            new(48, 59, 3, 2), new(74, 60, 5, 3), new(99, 60, 5, 3), new(33, 65, 7, 3),
            new(45, 64, 6, 3), new(54, 63, 4, 2), new(66, 66, 6, 3), new(83, 64, 7, 4),
            new(91, 62, 3, 2), new(46, 69, 7, 4), new(53, 70, 9, 5), new(58, 73, 9, 3),
            new(65, 71, 6, 4), new(73, 68, 6, 3)];
        p.Island(outline.Select(point => point + new Point(0, TowerRise)).ToArray(),
            deposits.Select(stone => new Rectangle(stone.X, stone.Y + TowerRise, stone.Width, stone.Height)).ToArray());

        Deck(1, 54, 12, 1, TileID.Platforms);
        Deck(3, 55, 1, 3, TileID.WoodenBeam);
        Deck(8, 55, 1, 3, TileID.WoodenBeam);
        Deck(14, 54, 4, 1, TileID.StoneSlab);
        Deck(21, 52, 4, 1, TileID.StoneSlab);
        Deck(31, 51, 4, 1, TileID.StoneSlab);
        Deck(39, 50, 4, 1, TileID.StoneSlab);
        Deck(46, 49, 4, 1, TileID.StoneSlab);
        Deck(51, 47, 6, 1, TileID.StoneSlab);

        foreach ((int left, int right) in new[] { (15, 29), (35, 46), (74, 94), (97, 114) })
        {
            for (int x = left; x < right; x++)
            {
                for (int y = 45 + TowerRise; y < p.Waterline; y++)
                {
                    var block = p.StructureAt(x, y).Block;
                    if (!block.HasValue)
                        continue;
                    if (block == TileID.Dirt)
                        p.Blocks(x, y, 1, 1, TileID.Grass);
                    break;
                }
            }
        }
        p.GrassShelf(-5, 53 + TowerRise, 4, -3);
        p.GrassShelf(121, 52 + TowerRise, 4, 122, TileID.Plants2);

        void Deck(int x, int y, int width, int height, ushort tile) => p.Blocks(x, y + TowerRise, width, height, tile);
    }

    internal static void GrowLighthouseVegetation(Plan plan, Point origin)
    {
        foreach (Point root in LighthouseTrees)
            WorldGen.GrowTree(origin.X + root.X + plan.OverhangAtWidth(plan.Width), origin.Y + root.Y + TowerRise);

        for (int x = 3; x < plan.Width - 2; x += 6)
        for (int y = 45 + TowerRise; y < plan.Waterline; y++)
        {
            if (plan.At(x, y).Block != TileID.Grass)
                continue;

            int worldX = origin.X + x;
            int worldY = origin.Y + y - 1;
            Tile air = Main.tile[worldX, worldY];
            if (!air.HasTile && air.LiquidAmount == 0)
                WorldGen.PlaceTile(worldX, worldY, x % 12 == 3 ? TileID.Plants2 : TileID.Plants, mute: true);
            break;
        }
    }
}
