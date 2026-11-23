using System.IO;
using Terraria.Enums;
using Terraria.ObjectData;
using WorldTileSnapshot = Luxcinder.Content.World.FangCrimson.FangArenaTileSnapshot;

namespace Luxcinder.Content.World.MuseLibrary;

internal sealed class MuseLibraryRoom(MuseCavernPlan plan, Point origin)
{
    private readonly ushort glass = (ushort)WallType<OculusGlass>();
    private readonly ushort cavern = (ushort)WallType<LibraryCaveWall>();
    private readonly ushort frieze = (ushort)TileType<MuseFrieze>();
    private readonly int stonePlatform = ContentSamples.ItemsByType[ItemID.StonePlatform].placeStyle;
    private Tile At(int x, int y) => Main.tile[origin.X + x, origin.Y + y];

    internal void Build(Point mouth)
    {
        foreach (Rectangle run in plan.Spans)
            for (int y = run.Top; y < run.Bottom; y++)
                for (int x = run.Left; x < run.Right; x++)
                {
                    char cell = plan[x, y];
                    Tile t = At(x, y);
                    WorldTileSnapshot.ClearNativeData(t);
                    switch (cell)
                    {
                        case 'r':
                            Stone(x, y, TileID.Stone);
                            t.WallType = WallID.CaveUnsafe;
                            break;
                        case 'G':
                            Stone(x, y, TileID.Glass);
                            goto case 'j';
                        case 'j':
                            t.WallType = (ushort)WallType<MuseGalleryGlass>();
                            break;
                        case 'q':
                            Stone(x, y, (ushort)TileType<MuseArchiveLintel>());
                            t.WallType = WallID.GrayBrick;
                            break;
                        case 'f':
                            Stone(x, y, frieze);
                            t.TileFrameX = (short)(x % 4 * 18);
                            t.WallType = WallID.GrayBrick;
                            break;
                        case 'c':
                            t.WallType = cavern;
                            break;
                        case 'v':
                            t.WallType = glass;
                            break;
                        case 'g':
                            Stone(x, y, TileID.Glass);
                            t.WallType = glass;
                            break;
                        case 'm':
                            Masonry(x, y);
                            break;
                        case 'p':
                            Platform(x, y);
                            t.WallType = WallID.GrayBrick;
                            break;
                        case 'w':
                            t.LiquidType = LiquidID.Water;
                            t.LiquidAmount = 255;
                            t.WallType = WallID.GrayBrick;
                            break;
                        case 's':
                            Back(x, y, WallID.GrayBrick, PaintID.GrayPaint);
                            break;
                        case 'b' or 'a' or 'h' or 'l' or 't':
                            t.WallType = WallID.GrayBrick;
                            break;
                        default:
                            throw new InvalidDataException($"Unknown library cell '{cell}'.");
                    }
                }
        var tunnel = MuseCavernSurvey.Tunnel(origin, mouth);
        for (int x = tunnel.Left; x < tunnel.Right; x++)
            for (int y = tunnel.Top; y < tunnel.Bottom; y++)
            {
                int lx = x - origin.X, ly = y - origin.Y;
                Tile t = Main.tile[x, y];
                WorldTileSnapshot.ClearNativeData(t);
                t.WallType = WallID.CaveUnsafe;
                if (y == tunnel.Top || y >= tunnel.Bottom - 2)
                    Stone(lx, ly, TileID.Stone);
            }
        FitArchitecture();
        foreach (Rectangle run in plan.Spans)
            WorldGen.RangeFrame(origin.X + run.Left - 1, origin.Y + run.Top - 1, origin.X + run.Right + 1, origin.Y + run.Bottom + 1);
        WorldGen.RangeFrame(tunnel.Left - 1, tunnel.Top - 1, tunnel.Right + 1, tunnel.Bottom + 1);
        Furnish();
    }

    private void Stone(int x, int y, ushort type, byte paint = 0)
    {
        Tile t = At(x, y);
        t.ClearTile();
        t.HasTile = true;
        t.TileType = type;
        t.TileColor = paint;
        t.TileFrameX = t.TileFrameY = 0;
    }
    private void Platform(int x, int y, int direction = 0)
    {
        Stone(x, y, TileID.Platforms);
        Tile t = At(x, y);
        t.TileFrameY = (short)(18 * stonePlatform);
        if (direction != 0)
            // SlopeType names the solid side. A tread descending to the right
            // has its high (solid) edge on the left.
            t.Slope = direction > 0 ? SlopeType.SlopeDownLeft : SlopeType.SlopeDownRight;
    }
    private void Masonry(int x, int y)
    {
        bool pier = (x is >= 143 and < 156 or >= 172 and < 185) && y is >= 247 and < 296;
        Stone(x, y, TileID.GrayBrick, pier && x % 4 == 0 ? PaintID.GrayPaint : (byte)0);
        At(x, y).WallType = WallID.GrayBrick;
        if ((y == 235 && x < 263 || y == 256 && x is >= 302 and <= 359 || y == 299 && x is >= 214 and <= 303 ||
            pier && y is 249 or 291) &&
            plan[x, y - 1] == 'm')
        {
            Stone(x, y, frieze);
            At(x, y).TileFrameX = (short)(x % 4 * 18);
        }
    }
    private void Back(int x, int y, ushort wall, byte paint = 0)
    {
        Tile t = At(x, y);
        t.WallType = wall;
        t.WallColor = paint;
    }
    private void Arch(int center, int top, int spring, int bottom, int radius, char room)
    {
        for (int dx = -radius; dx <= radius; dx++)
        {
            int roof = spring - (int)Math.Round((spring - top) * Math.Sqrt(1 - dx * dx / (double)(radius * radius)));
            for (int y = roof; y < bottom; y++)
                if (plan[center + dx, y] == room)
                    Back(center + dx, y, WallID.GrayBrick, y == roof || Math.Abs(dx) == radius ? PaintID.WhitePaint : PaintID.GrayPaint);
        }
    }
    private void Landing(int x1, int x2, int y)
    {
        for (int x = x1; x <= x2; x++)
        {
            Tile t = At(x, y);
            if (!t.HasTile || t.Slope == SlopeType.Solid && (!Main.tileSolid[t.TileType] || Main.tileSolidTop[t.TileType]))
                Platform(x, y);
        }
    }

    // x,y is the edge of the top landing. The first slope must meet it at the
    // same height so a character approaching from below can actually step up.
    private void Flight(int x, int y, int direction, int rise)
    {
        int first = direction > 0 ? x : x - 1;
        for (int i = 0; i < rise; i++)
        {
            int sx = first + direction * i, sy = y + i;
            Platform(sx, sy, direction);
            if (!At(sx, sy + 1).HasTile)
            {
                Stone(sx, sy + 1, (ushort)TileType<MuseStairStringer>());
                At(sx, sy + 1).TileFrameX = (short)(direction > 0 ? 0 : 18);
            }
        }
        int end = x + direction * rise;
        if (direction > 0)
        {
            Landing(x - 2, x - 1, y);
            Landing(end, end + 1, y + rise);
        }
        else
        {
            Landing(x, x + 1, y);
            Landing(end - 2, end - 1, y + rise);
        }
    }

    private void Column(int center, int top, int bottom)
    {
        ushort type = (ushort)TileType<MuseDoricColumn>();
        for (int j = top; j <= bottom; j++)
            for (int i = 0; i < 5; i++)
            {
                int row = j == top ? 0 : j == top + 1 ? 1 : j == bottom ? 5 : j == bottom - 1 ? 4 : (j - top) % 4 == 0 ? 3 : 2;
                int x = center - 2 + i;
                Stone(x, j, type);
                Tile t = At(x, j);
                t.TileFrameX = (short)(18 * i);
                t.TileFrameY = (short)(18 * row);
            }
    }

    private void Promenade()
    {
        foreach (int center in new[] { 300, 312, 341, 353 })
            Column(center, 117, 136);
        foreach (var (cx, radius, crown) in new[] { (266, 9, 147), (291, 9, 148), (316, 8, 147), (346, 7, 149), (365, 7, 151) })
        {
            const int sill = 159;
            for (int dx = -radius; dx <= radius; dx++)
            {
                int arch = 154 - (int)Math.Round((154 - crown) * Math.Sqrt(1 - dx * dx / (double)(radius * radius)));
                for (int y = arch; y <= sill; y++)
                {
                    int x = cx + dx;
                    if (plan[x, y] != 'h')
                        continue;
                    if (y == arch || Math.Abs(dx) == radius || y == sill)
                        Back(x, y, WallID.GrayBrick, PaintID.WhitePaint);
                    else
                        Back(x, y, (ushort)WallType<MuseGalleryGlass>());
                }
            }
        }
        // Approach over the outside of the east abutment. The portico well is
        // the only opening through the terrace into the arcade.
        Flight(381, 129, -1, 8);
        // Keep the middle of the well clear for a straight descent. The stone
        // return stair folds against the east jamb and meets the same landing.
        for (int top = 137; top < 161; top += 12)
        {
            Flight(335, top, -1, 6);
            Flight(329, top + 6, 1, 6);
        }
        Flight(320, 161, -1, 3);
        Flight(335, 161, 1, 3);
        // The west-facing glazed overlook has one unbroken masonry sill.
        Landing(274, 280, 164);
        Flight(277, 164, -1, 18);
        Landing(255, 271, 182);
        Flight(270, 182, 1, 8);
        Flight(278, 190, -1, 14);
        Flight(264, 204, 1, 13);
        Flight(277, 217, -1, 13);
        Landing(259, 266, 230);
        // These treads meet every library balcony at walking height.
        Flight(379, 164, -1, 18);
        Flight(361, 182, 1, 18);
        Flight(379, 200, -1, 18);
        Flight(361, 218, 1, 18);
        Flight(379, 236, -1, 17);
        foreach (int y in new[] { 182, 200, 218, 236 })
            Landing(359, 382, y);
        Landing(352, 363, 253);
        Flight(357, 253, -1, 16);
        Flight(341, 269, 1, 15);
        Flight(356, 284, -1, 11);
        Landing(299, 362, 296);
        Landing(339, 344, 269);
        Landing(353, 360, 284);
        Flight(218, 276, 1, 10);
        Flight(228, 286, -1, 10);
        Flight(299, 276, -1, 10);
        Flight(289, 286, 1, 10);
        Flight(347, 296, -1, 12);
        Flight(335, 308, 1, 12);
        Landing(328, 349, 320);
    }

    private void Gallery(int x1, int x2, int y)
    {
        for (int x = x1; x <= x2; x++)
        {
            Stone(x, y, TileID.RichMahogany, PaintID.BrownPaint);
            if ((x - x1) % 7 == 0)
                Stone(x, y + 1, TileID.RichMahoganyBeam, PaintID.BrownPaint);
        }
    }
    private void Balcony(int left, int right, int floor)
    {
        for (int x = left; x <= right; x++)
        {
            if (plan[x, floor] != 'b')
                continue;
            Stone(x, floor, TileID.GrayBrick);
            int end = Math.Min(x - left, right - x);
            if (end < 4 && plan[x, floor + 1] == 'b')
                Stone(x, floor + 1, frieze);
        }
    }

    private void FitArchitecture()
    {
        // Two facing book galleries overlook a tall, open delivery hall. The bridges
        // occupy alternate levels so a reader below can see the hoist and the upper loggia.
        foreach (int x in new[] { 287, 306, 355, 375 })
            Arch(x, 170, 180, 252, 8, 'b');
        foreach (int y in new[] { 182, 200, 218, 236 })
        {
            Balcony(280 + (y > 220 ? 10 : 0), 318, y);
            Balcony(348, 360, y);
        }
        foreach (int y in new[] { 182, 218 })
        {
            Gallery(319, 347, y);
            for (int x = 319; x <= 347; x++)
            {
                Back(x, y - 3, WallID.GrayBrick, PaintID.WhitePaint);
                if ((x - 319) % 7 == 0)
                    for (int yy = y - 2; yy < y; yy++)
                        Back(x, yy, WallID.GrayBrick, PaintID.WhitePaint);
            }
        }
        // A continuous stone arch transfers the hoist load to both sides of the room.
        for (int dx = -16; dx <= 16; dx++)
        {
            int y = 178 - (int)Math.Round(8 * Math.Sqrt(1 - dx * dx / 256.0));
            for (int t = 0; t < 2; t++)
                Stone(333 + dx, y + t, TileID.GrayBrick);
        }
        for (int y = 175; y <= 245; y++)
        {
            if (y is not (182 or 218))
                Stone(327, y, (ushort)TileType<MuseLiftRail>());
            if (y < 203 && y != 182)
                Stone(339, y, (ushort)TileType<MuseLiftRail>());
        }
        for (int x = 325; x <= 329; x++)
            Platform(x, 246);
        for (int x = 337; x <= 341; x++)
            Platform(x, 204);
        for (int x = 336; x <= 342; x++)
            Back(x, 204, WallID.GrayBrick, PaintID.GrayPaint);
        for (int y = 196; y < 204; y++)
            for (int x = 338; x <= 340; x++)
                Back(x, y, WallID.GrayBrick, PaintID.WhitePaint);

        // Nine bays share the same spring line. The upper gallery lets players read
        // the catalogue seals while the transfer ledger stays on the floor below.
        for (int i = 0; i < 9; i++)
            Arch(218 + i * 10, 255, 262, 294, 4, 'a');
        for (int x = 214; x <= 302; x++)
            Platform(x, 276);

        foreach (int x in new[] { 318, 336, 352 })
            Arch(x, 261, 268, 294, 6, 'l');
        for (int x = 313; x <= 342; x++)
            Stone(x, 321, TileID.GrayBrick);

        // Two parallel falls carry a horizontal sling above the working waterline.
        for (int y = 297; y < 320; y++)
            foreach (int x in new[] { 315, 325 })
                Stone(x, y, (ushort)TileType<MuseLiftRail>());
        for (int x = 313; x <= 327; x++)
            Platform(x, 320);
        for (int y = 199; y < 231; y++)
            foreach (int x in new[] { 138, 151 })
                Back(x, y, WallID.GrayBrick);
        for (int x = 138; x <= 151; x++)
            Back(x, 199, WallID.GrayBrick);
        Promenade();
    }

    private bool Object(int left, int floor, int type, int style)
    {
        var d = TileObjectData.GetTileData(type, style);
        return d != null && WorldGen.PlaceObject(origin.X + left + d.Origin.X, origin.Y + floor - d.Height + d.Origin.Y,
            type, mute: true, style: style);
    }
    private void Furniture(int left, int floor, int itemId, byte paint = 0)
    {
        Item item = ContentSamples.ItemsByType[itemId];
        if (!Object(left, floor, item.createTile, item.placeStyle) || paint == 0)
            return;
        var d = TileObjectData.GetTileData(item.createTile, item.placeStyle);
        for (int x = left; x < left + d.Width; x++)
            for (int y = floor - d.Height; y < floor; y++)
                At(x, y).TileColor = paint;
    }
    private void Bank(int left, int right, int floor, int tiers)
    {
        for (int row = 0; row < tiers; row++)
        {
            int y = floor - 5 * row;
            if (row > 0)
                for (int x = left; x <= right; x++)
                { Platform(x, y); WorldGen.SquareTileFrame(origin.X + x, origin.Y + y); }
            for (int x = left; x + 2 <= right; x += 4)
            {
                Object(x, y, TileType<MuseShelves>(), (x / 4 + row) % 3);
            }
        }
    }

    private void Light(int x, int y)
    {
        Object(x, y + 1, TileType<MuseSconce>(), 0);
    }

    private void Furnish()
    {
        foreach (var (x, y, style) in new[] { (318, 137, 0), (316, 253, 1), (246, 296, 2), (318, 321, 3), (165, 231, 4) })
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                Stone(x + dx, y, TileID.GrayBrick);
                for (int dy = 1; dy <= 3; dy++)
                    At(x + dx, y - dy).ClearTile();
                WorldGen.SquareTileFrame(origin.X + x + dx, origin.Y + y);
            }
            if (!Object(x - 1, y, TileType<LibraryStation>(), style))
                throw new InvalidOperationException($"Missing catalogue fitting {style} at {x},{y}.");
        }
        if (!Object(323, 113, TileType<MusePediment>(), 0))
            throw new InvalidOperationException("Missing lyre above the entrance.");
        if (!Object(328, 200, TileType<MuseWinch>(), 0))
            throw new InvalidOperationException("Missing scroll hoist in the catalogue atrium.");
        foreach (int y in new[] { 182, 200, 218, 236 })
        {
            Bank(y > 220 ? 294 : 283, 312, y, 2);
            Bank(348, 359, y, 2);
        }
        Bank(365, 378, 253, 2);
        Bank(231, 240, 296, 2);
        Bank(273, 284, 296, 2);
        for (int i = 0; i < 9; i++)
            if (!Object(217 + 10 * i, 276, TileType<MuseSeal>(), i))
                throw new InvalidOperationException($"Missing archive seal {i}.");
        Furniture(306, 253, ItemID.RichMahoganyTable, PaintID.BrownPaint);
        Furniture(309, 253, ItemID.RichMahoganyChair, PaintID.BrownPaint);
        Furniture(251, 296, ItemID.RichMahoganyDresser, PaintID.BrownPaint);
        Furniture(258, 296, ItemID.RichMahoganyTable, PaintID.BrownPaint);
        Furniture(259, 294, ItemID.Book);
        foreach (int x in new[] { 314, 352 })
        {
            Furniture(x, 295, ItemID.RichMahoganyWorkBench, PaintID.BrownPaint);
            Furniture(x + 1, 294, ItemID.Bottle);
        }
        foreach (int x in new[] { 182, 190, 200 })
            Furniture(x, 231, ItemID.Bench, PaintID.BrownPaint);
        foreach (int x in new[] { 286, 310, 352, 374 })
            foreach (int y in new[] { 173, 191, 209, 227, 245 })
                Light(x, y);
        foreach (int x in new[] { 321, 345 })
            foreach (int y in new[] { 178, 195, 213, 230, 247 })
                Light(x, y);
        foreach (int x in new[] { 225, 257, 287 })
            Light(x, 282);
        foreach (int x in new[] { 335, 359, 388 })
            Light(x, 290);
        foreach (int x in new[] { 144, 172, 199, 234, 267 })
            Light(x, 241);
        Light(321, 313);
        Light(330, 333);
        Light(318, 350);
        for (int i = 0; i < 9; i++)
            Light(218 + i * 10, 264 + (i % 2) * 3);
        foreach (var (x, y) in new[] { (306, 131), (347, 132), (324, 108), (320, 147), (336, 155), (303, 158), (354, 158), (378, 158), (245, 177), (267, 218), (345, 283),
            (270, 199), (270, 222), (215, 287), (244, 289), (267, 289), (298, 288), (318, 281), (336, 280), (353, 284),
            (319, 311), (346, 306), (142, 261), (185, 261), (142, 284), (185, 284), (333, 177) })
            Light(x, y);
    }
}
