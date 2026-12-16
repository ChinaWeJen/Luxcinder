using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace Luxcinder.Content.World.FangCrimson;

internal enum FangArenaCell : byte { Keep, Rock, Air, Platform, Web, Water, StairPlatform }
internal enum FangArenaWall : byte { Stone, Mottled, Vein, Silk, Cocoon }

/// <summary>The tile blueprint is shared by generation, metadata and traversal checks.</summary>
internal sealed class FangArenaLayout
{
    internal const int Width = 288;
    internal const int Height = 480;
    internal static readonly Rectangle Arena = new(60, 104, 144, 224);
    internal static readonly Rectangle CombatLane = new(98, 126, 68, 186);
    internal static readonly Point Mouth = new(28, 36);
    internal static readonly Point Entry = new(80, 129);
    internal static readonly Point Boss = new(132, 172);
    internal static readonly Point Knot = new(96, 142);
    internal const int RunwayY = 312;
    internal const int EntranceFloorY = 40;
    private const int EntranceApron = 8;
    internal const int PoolSurfaceY = 350;
    internal static readonly Rectangle CanopyWebArea = new(106, 112, 52, 15);
    private const int BasinShoulderY = 322;
    private const int BasinTipY = 380;
    private static readonly Point[] RoofSpikes = {
        new(68, 9), new(81, 15), new(95, 7), new(108, 19), new(129, 12),
        new(143, 22), new(165, 10), new(179, 17), new(196, 12)
    };
    private static readonly Point[] Approach = {
        Mouth, new(62, 36), new(77, 48), new(69, 61), new(86, 71),
        new(89, 82), new(65, 99), new(69, 112), new(81, 119), new(80, 128)
    };

    private readonly FangArenaCell[,] cells = new FangArenaCell[Width, Height];
    private readonly FangArenaWall[,] walls = new FangArenaWall[Width, Height];
    private readonly List<Rectangle> platforms = new();
    internal int Seed { get; }
    internal int DepthOffset { get; }
    internal int LateralOffset { get; }
    internal Rectangle ChamberBounds => Shift(Arena);
    internal Rectangle CanopyWebBounds => Shift(CanopyWebArea);
    internal Point EntryAnchor => Shift(Entry);
    internal Point BossAnchor => Shift(Boss);
    internal Rectangle EntranceFloor => new(Mouth.X - 1 - EntranceApron, EntranceFloorY,
        Approach[1].X - Mouth.X + LateralOffset + 2 + EntranceApron, 1);
    internal Rectangle ChangedBounds { get; private set; }
    internal IReadOnlyList<Rectangle> Platforms => platforms;
    internal FangArenaCell this[int x, int y] => Inside(x, y) ? cells[x, y] : FangArenaCell.Keep;
    internal FangArenaWall WallAt(int x, int y) => walls[x, y];

    internal FangArenaLayout(int seed, int depthOffset = 0, int lateralOffset = 0)
    {
        if (depthOffset < 0 || depthOffset > 72)
            throw new ArgumentOutOfRangeException(nameof(depthOffset));
        if (lateralOffset < 0 || lateralOffset > 64)
            throw new ArgumentOutOfRangeException(nameof(lateralOffset));
        Seed = seed;
        DepthOffset = depthOffset;
        LateralOffset = lateralOffset;
        CarveChamber();
        CarveApproach();
        GrowShell();
        PaintNest();
        PlaceChamberPlatforms();
        BreakChamberPlatforms();
        PlaceSlopedStairs();
        ExtendEntrance();
        PlaceEntranceFloor();
        int minX = Width, minY = Height, maxX = 0, maxY = 0;
        for (int x = 0; x < Width; x++)
            for (int y = 0; y < Height; y++)
                if (cells[x, y] != FangArenaCell.Keep)
                { minX = Math.Min(minX, x); minY = Math.Min(minY, y); maxX = Math.Max(maxX, x); maxY = Math.Max(maxY, y); }
        ChangedBounds = new Rectangle(minX, minY, maxX - minX + 1, maxY - minY + 1);
    }

    private Rectangle Shift(Rectangle r) => new(r.X + LateralOffset, r.Y + DepthOffset, r.Width, r.Height);
    private Point Shift(Point p) => new(p.X + LateralOffset, p.Y + DepthOffset);
    private static bool Inside(int x, int y) => x > 0 && y > 0 && x < Width - 1 && y < Height - 1;
    internal static bool IsPlatform(FangArenaCell cell) => cell is FangArenaCell.Platform or FangArenaCell.StairPlatform;
    internal static bool Passable(FangArenaCell cell) => cell is FangArenaCell.Air or FangArenaCell.Water || IsPlatform(cell);

    private void CarveChamber()
    {
        int phase = (int)(Hash(12, 17) % 31);
        int tip = 118 + (int)(Hash(14, 23) % 10);
        int[] ceiling = new int[Arena.Width];
        for (int x = Arena.Left; x < Arena.Right; x++)
        {
            int rim = 94 + (int)MathF.Round(3 * MathF.Sin(x * .094f) + 2 * MathF.Sin(x * .24f))
                + (int)(Hash(x / 2, 88) % 3);
            int roof = rim;
            foreach (Point spike in RoofSpikes)
            {
                int center = spike.X + (int)(Hash(spike.X, 45) % 5) - 2;
                int width = 4 + (int)(Hash(spike.X, 52) % 5);
                int distance = Math.Abs(x - center);
                if (distance >= width) continue;
                int shoulder = distance == 0 ? 1 : 0;
                roof = Math.Max(roof, rim + spike.Y * (width - distance) / width + shoulder);
            }
            int webClearance = x >= CanopyWebArea.Left && x < CanopyWebArea.Right ? CanopyWebArea.Top : 116;
            ceiling[x - Arena.Left] = Math.Min(webClearance, roof);
        }

        for (int y = 89; y <= BasinTipY; y++)
        {
            int left = Arena.Left + 6 + RockEdge(y, phase);
            int right = Arena.Right - 6 - RockEdge(y, phase + 49);
            if (y >= BasinShoulderY)
            {
                float t = (y - BasinShoulderY) / (float)(BasinTipY - BasinShoulderY);
                float leftTaper = t < .4f ? t * 1.35f : .54f + (t - .4f) * (.46f / .6f);
                float rightTaper = t < .58f ? t * .83f : .48f + (t - .58f) * (.52f / .42f);
                left = (int)MathHelper.Lerp(left, tip - 1, leftTaper);
                right = (int)MathHelper.Lerp(right, tip + 3, rightTaper);
                float rim = MathF.Sin(t * MathF.PI);
                left += (int)MathF.Round(rim * (3.2f * MathF.Sin(t * 21f + phase) + 1.5f * MathF.Sin(t * 38f)));
                right += (int)MathF.Round(rim * (3.8f * MathF.Sin(t * 17f - phase) + 1.2f * MathF.Sin(t * 32f)));
            }
            for (int x = left; x < right; x++)
                if (y >= ceiling[x - Arena.Left])
                    cells[x, y + DepthOffset] = y < PoolSurfaceY ? FangArenaCell.Air : FangArenaCell.Water;
        }
    }

    private int RockEdge(int y, int phase)
    {
        float t = y + phase;
        float shelves = 2.8f * MathF.Sin(t * .067f) + 1.7f * MathF.Sin(t * .171f);
        return (int)MathF.Round(shelves) + (int)(Hash(y / 3, phase) % 3);
    }

    private Vector2 ApproachPoint(int index)
    {
        Point p = Approach[index];
        return new Vector2(p.X, p.Y + DepthOffset * (p.Y - Mouth.Y) / (128f - Mouth.Y));
    }

    private Vector2 ApproachAt(float y)
    {
        for (int i = 0; i < Approach.Length - 1; i++)
        {
            Vector2 a = ApproachPoint(i), b = ApproachPoint(i + 1);
            if (b.Y <= a.Y) continue;
            if (y <= b.Y)
                return Vector2.Lerp(a, b, Math.Clamp((y - a.Y) / (b.Y - a.Y), 0f, 1f));
        }
        return ApproachPoint(Approach.Length - 1);
    }

    private void CarveApproach()
    {
        // Exit the altar-dense floor laterally before descending into new rock.
        for (float x = Mouth.X; x <= Approach[1].X; x += .5f) CarveDisk(new Vector2(x, Mouth.Y));
        for (float y = Mouth.Y; y <= 128 + DepthOffset; y += .5f)
            CarveDisk(ApproachAt(y));
    }

    private void CarveDisk(Vector2 center)
    {
        for (int x = (int)center.X - 10; x <= center.X + 10; x++)
            for (int y = (int)center.Y - 8; y <= center.Y + 8; y++)
            {
                float dx = x + .5f - center.X;
                float dy = y + .5f - center.Y;
                float widening = .8f * MathF.Sin(y * .23f) + .6f * MathF.Sin(x * .37f + y * .32f);
                float radius = Math.Max(5.25f, 5.5f + widening + (Hash(x / 2, y / 2) % 4) * .48f);
                if (dx * dx + dy * dy * 1.26f < radius * radius)
                    cells[x, y] = FangArenaCell.Air;
            }
    }

    private void GrowShell()
    {
        var depth = new byte[Width, Height];
        Queue<Point> queue = new();
        for (int x = 1; x < Width - 1; x++)
            for (int y = 1; y < Height - 1; y++)
                if (cells[x, y] != FangArenaCell.Keep)
                { depth[x, y] = 1; queue.Enqueue(new Point(x, y)); }
        Point[] steps = { new(1, 0), new(-1, 0), new(0, 1), new(0, -1) };
        while (queue.Count > 0)
        {
            Point p = queue.Dequeue();
            if (depth[p.X, p.Y] >= 8) continue;
            foreach (Point step in steps)
            {
                int x = p.X + step.X, y = p.Y + step.Y;
                if (!Inside(x, y) || depth[x, y] != 0) continue;
                depth[x, y] = (byte)(depth[p.X, p.Y] + 1);
                // Preserve the original cave above the mouth instead of sealing the entrance.
                if (y >= Mouth.Y + 16) cells[x, y] = FangArenaCell.Rock;
                queue.Enqueue(new Point(x, y));
            }
        }
    }

    private void PaintNest()
    {
        float phase = (Hash(1, 3) % 64) * .1f;
        PaintCaveWalls(phase);
        PaintVeins(phase);
        PaintCanopy();
        PaintApproach();

        // Physical cobwebs stay inside the far-edge pockets, away from both ascent routes.
        for (int y = Arena.Top + 14; y < Arena.Bottom - 12; y++)
            for (int x = Arena.Left + 4; x < Arena.Right - 4; x++)
                if (!(x < 92 && y < 140) && (x < 73 || x >= 192) &&
                    cells[x, y + DepthOffset] == FangArenaCell.Air && Hash(x / 3, y / 4) % 4 == 0)
                { cells[x, y + DepthOffset] = FangArenaCell.Web; Wall(x, y, FangArenaWall.Silk); }
    }

    private void PaintCaveWalls(float phase)
    {
        for (int y = Mouth.Y + 5; y <= BasinTipY + 7; y++)
        {
            for (int x = Mouth.X - 7; x < Arena.Right + 8; x++)
            {
                float edge = MathF.Abs(x - Arena.Center.X) / (Arena.Width * .5f);
                float stratum = MathF.Sin(x * .072f + y * .109f + phase)
                    + .63f * MathF.Sin(x * .13f - y * .081f);
                if (stratum + edge * .8f > .85f + (Hash(x, y) % 7) * .037f)
                    Wall(x, y, FangArenaWall.Mottled);
            }
        }
    }

    private void PaintVeins(float phase)
    {
        for (int side = 0; side < 2; side++)
        {
            int direction = side == 0 ? 1 : -1;
            int edge = side == 0 ? Arena.Left + 9 : Arena.Right - 10;
            for (int y = Arena.Top; y < Arena.Bottom + 4; y++)
            {
                float t = y - Arena.Top;
                float bend = MathF.Sin(t * .049f + phase + side * 2.4f);
                int x = edge + direction * (int)(10 + 8 * bend + 3 * MathF.Sin(t * .117f));
                int width = 1 + (int)(2 * MathF.Abs(bend));
                for (int dx = -width; dx <= width; dx++)
                    Wall(x + dx, y, FangArenaWall.Vein);
            }
            int offset = side * 17;
            for (int y = Arena.Top + 62 + offset; y < Arena.Bottom - 16; y += 48)
            {
                int reach = 17 + (int)(Hash(side, y) % 15);
                for (int dx = 0; dx < reach; dx++)
                    Wall(edge + dx * direction, y - (int)(13f * MathF.Sin(dx / (float)reach * 1.6f)), FangArenaWall.Silk);
            }
        }
    }

    private void PaintCanopy()
    {
        PaintCocoon(91, 119, 4, 10, -2);
        PaintCocoon(99, 128, 4, 14, 2);
        PaintCocoon(165, 124, 5, 12, -2);
        PaintCocoon(176, 119, 4, 9, 2);
        for (int x = CanopyWebArea.Left; x < CanopyWebArea.Right; x++)
            for (int y = CanopyWebArea.Top; y < CanopyWebArea.Bottom; y++)
                Wall(x, y, FangArenaWall.Stone);
    }

    private void PaintApproach()
    {
        for (int y = Mouth.Y + 6; y < Arena.Top + DepthOffset; y++)
        {
            int center = (int)ApproachAt(y).X;
            int side = y < Mouth.Y + 36 ? -1 : 1;
            Wall(center + side * 5, y - DepthOffset, FangArenaWall.Vein);
            if (y % 17 is 0 or 1)
                Wall(center + side * 3, y - DepthOffset, FangArenaWall.Silk);
        }
    }

    private void PaintCocoon(int centerX, int centerY, int width, int height, int lean)
    {
        for (int y = Arena.Top; y < centerY - height; y++)
            Wall(centerX - lean, y, FangArenaWall.Silk);
        for (int dy = -height; dy <= height; dy++)
        {
            float v = dy / (float)height;
            int middle = centerX + (int)MathF.Round(lean * v);
            int radius = (int)MathF.Round(width * MathF.Sqrt(1 - v * v) * (1 + .19f * v));
            for (int x = middle - radius; x <= middle + radius; x++)
                Wall(x, centerY + dy, x == middle - radius || (dy + x) % 9 == 0
                    ? FangArenaWall.Silk : FangArenaWall.Cocoon);
        }
    }

    private void Wall(int x, int y, FangArenaWall wall)
    {
        y += DepthOffset;
        if (Inside(x, y) && cells[x, y] != FangArenaCell.Keep) walls[x, y] = wall;
    }

    private void PlaceChamberPlatforms()
    {
        for (int y = 126, i = 0; y <= RunwayY; y += 6, i++)
        {
            Platform(76 + i % 2 * 3, y, 14);
            Platform(174 - i % 2 * 3, y - 3, 14);
        }
        for (int x = 78; x < 186; x += 27)
        {
            int y = x + 23 > CanopyWebArea.Left && x < CanopyWebArea.Right ? 130 : 120;
            Platform(x, y, 23);
        }
        Platform(70, 132, 22);
        Platform(76, RunwayY, 112);
        Platform(83, 318, 18);
        Platform(163, 318, 18);
    }

    private void Platform(int x, int y, int width)
    {
        int row = y + DepthOffset;
        for (int xx = x; xx < x + width; xx++)
        {
            bool clear = cells[xx, row] == FangArenaCell.Air;
            for (int dy = 1; clear && dy <= 3; dy++)
                clear = Passable(cells[xx, row - dy]);
            if (clear) cells[xx, row] = FangArenaCell.Platform;
        }
    }

    private void BreakChamberPlatforms()
    {
        for (int y = Arena.Top; y < Arena.Bottom; y++)
        {
            int row = y + DepthOffset;
            int x = Arena.Left;
            while (x < Arena.Right)
            {
                if (cells[x, row] != FangArenaCell.Platform)
                {
                    x++;
                    continue;
                }
                int left = x;
                while (x < Arena.Right && cells[x, row] == FangArenaCell.Platform) x++;
                int length = x - left;
                if (length < 7)
                {
                    platforms.Add(new Rectangle(left, row, length, 1));
                    continue;
                }

                // Keep at least three usable blocks at each end of a broken span.
                int count = 1 + (int)(Hash(left, y) % Math.Min(3, length - 6));
                int gap = left + 3 + (int)(Hash(left + 71, y) % (length - count - 5));
                for (int xx = gap; xx < gap + count; xx++)
                    cells[xx, row] = FangArenaCell.Air;
                platforms.Add(new Rectangle(left, row, gap - left, 1));
                platforms.Add(new Rectangle(gap + count, row, x - gap - count, 1));
            }
        }
    }

    private void PlaceSlopedStairs()
    {
        PlaceSlopedStair(new Point(94, 162), new Point(130, 170), new Point(167, 175));
        PlaceSlopedStair(new Point(150, 204), new Point(162, 202), new Point(175, 199));
        PlaceSlopedStair(new Point(99, 217), new Point(119, 222), new Point(143, 227));
        PlaceSlopedStair(new Point(95, 255), new Point(130, 262), new Point(166, 256));
        PlaceSlopedStair(new Point(143, 286), new Point(159, 284), new Point(173, 281));
    }

    private void PlaceSlopedStair(Point start, Point bend, Point end)
    {
        const int treadWidth = 4;
        for (int x = start.X; x <= end.X; x += treadWidth)
        {
            Point a = x < bend.X ? start : bend;
            Point b = x < bend.X ? bend : end;
            int y = (int)MathF.Round(MathHelper.Lerp(a.Y, b.Y, (x - a.X) / (float)(b.X - a.X))) + DepthOffset;
            int right = Math.Min(x + treadWidth, end.X + 1);
            if (this[x - 1, y] == FangArenaCell.Platform || this[right, y] == FangArenaCell.Platform) continue;
            for (int xx = x; xx < right; xx++)
                if (this[xx, y] == FangArenaCell.Air && Passable(this[xx, y - 1]) && Passable(this[xx, y - 2]))
                    cells[xx, y] = FangArenaCell.StairPlatform;
        }
    }

    private void ExtendEntrance()
    {
        if (LateralOffset == 0) return;
        // Translate the nest, not its mouth. The extra horizontal throat bypasses heart clusters.
        for (int x = Width - 1; x >= 0; x--)
            for (int y = 0; y < Height; y++)
            {
                cells[x, y] = x >= LateralOffset ? cells[x - LateralOffset, y] : FangArenaCell.Keep;
                walls[x, y] = x >= LateralOffset ? walls[x - LateralOffset, y] : FangArenaWall.Stone;
            }
        for (int i = 0; i < platforms.Count; i++)
        { Rectangle p = platforms[i]; p.X += LateralOffset; platforms[i] = p; }
        for (float x = Mouth.X; x <= Mouth.X + LateralOffset; x += .5f) CarveDisk(new Vector2(x, Mouth.Y));
    }

    private void PlaceEntranceFloor()
    {
        Rectangle floor = EntranceFloor;
        for (int x = floor.Left; x < floor.Right; x++)
        {
            // Clear the mouth apron as well, so the extended ledge opens into the host cave.
            for (int y = floor.Y - 4; y < floor.Y; y++)
                cells[x, y] = FangArenaCell.Air;
            cells[x, floor.Y] = FangArenaCell.Rock;
            int skirt = 1 + (int)(Hash(x / 3, floor.Y) % 3);
            for (int y = floor.Y + 1; y <= floor.Y + skirt; y++)
                cells[x, y] = FangArenaCell.Rock;
        }
    }

    private uint Hash(int x, int y)
    {
        unchecked { uint h = (uint)(x * 374761393 + y * 668265263 + Seed * 31); h = (h ^ (h >> 13)) * 1274126177; return h ^ (h >> 16); }
    }
}
