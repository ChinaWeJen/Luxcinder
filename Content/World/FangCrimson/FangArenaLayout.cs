using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace Luxcinder.Content.World.FangCrimson;

internal enum FangArenaCell : byte { Keep, Rock, Air, Platform, Web }
internal enum FangArenaWall : byte { Stone, Mottled, Vein, Silk, Cocoon }

/// <summary>The tile blueprint is shared by generation, metadata and traversal checks.</summary>
internal sealed class FangArenaLayout
{
    internal const int Width = 288;
    internal const int Height = 416;
    internal static readonly Rectangle Arena = new(60, 104, 144, 224);
    internal static readonly Rectangle CombatLane = new(98, 126, 68, 186);
    internal static readonly Point Mouth = new(28, 36);
    internal static readonly Point Entry = new(80, 129);
    internal static readonly Point Boss = new(132, 172);
    internal static readonly Point Knot = new(96, 142);
    internal static readonly Point[] Approach = {
        Mouth, new(72, 36), new(84, 50), new(75, 70), new(89, 90), new(78, 110), new(80, 128)
    };

    private readonly FangArenaCell[,] cells = new FangArenaCell[Width, Height];
    private readonly FangArenaWall[,] walls = new FangArenaWall[Width, Height];
    private readonly List<Rectangle> platforms = new();
    internal int Seed { get; }
    internal int DepthOffset { get; }
    internal int LateralOffset { get; }
    internal Rectangle ChamberBounds => Shift(Arena);
    internal Point EntryAnchor => Shift(Entry);
    internal Point BossAnchor => Shift(Boss);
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
        PlaceRoutes();
        ExtendEntrance();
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
    internal static bool Passable(FangArenaCell cell) => cell is FangArenaCell.Air or FangArenaCell.Platform;

    private void CarveChamber()
    {
        for (int y = Arena.Top; y < Arena.Bottom; y++)
        {
            int corner = Math.Max(0, 10 - Math.Min(y - Arena.Top, Arena.Bottom - 1 - y));
            int rib = (int)MathF.Round(2f + 2f * MathF.Sin((y - Arena.Top) * .17f));
            int left = Arena.Left + 3 + corner + rib;
            int right = Arena.Right - 3 - corner - rib;
            for (int x = left; x < right; x++)
                cells[x, y + DepthOffset] = FangArenaCell.Air;
        }
        // These buttresses grow out of the walls; none are floating collision islands.
        for (int i = 0; i < 7; i++)
            for (int dy = -7; dy <= 10; dy++)
            {
                int reach = Math.Max(0, 9 - Math.Abs(dy)) + (int)(Hash(i, 17) % 3);
                int y = Arena.Top + 25 + i * 28 + dy + DepthOffset;
                for (int dx = 0; dx < reach; dx++)
                {
                    cells[Arena.Left + 3 + dx, y] = FangArenaCell.Rock;
                    cells[Arena.Right - 4 - dx, y + 5] = FangArenaCell.Rock;
                }
            }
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
        for (float x = Mouth.X; x <= 72; x += .5f) CarveDisk(new Vector2(x, Mouth.Y));
        for (float y = Mouth.Y; y <= 128 + DepthOffset; y += .5f)
            CarveDisk(ApproachAt(y));
    }

    private void CarveDisk(Vector2 center)
    {
        for (int x = (int)center.X - 7; x <= center.X + 7; x++)
            for (int y = (int)center.Y - 6; y <= center.Y + 6; y++)
                if (Vector2.DistanceSquared(center, new Vector2(x + .5f, y + .5f)) < 6.25f * 6.25f)
                    if (cells[x, y] != FangArenaCell.Platform) cells[x, y] = FangArenaCell.Air;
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
        for (int x = 1; x < Width - 1; x++)
            for (int y = Mouth.Y + 5; y < Height - 1; y++)
                if (cells[x, y] != FangArenaCell.Keep && Hash(x / 7, y / 10) % 5 < 2)
                    walls[x, y] = FangArenaWall.Mottled;
        for (int y = Arena.Top; y < Arena.Bottom; y++)
        {
            float t = y - Arena.Top;
            int vein = (int)(82 + MathF.Sin(t * .039f + (Hash(1, 3) % 60) * .1f) * 8);
            for (int dx = -2; dx <= 2; dx++)
            {
                Wall(vein + dx, y, FangArenaWall.Vein);
                Wall(Arena.Left + Arena.Right - vein - dx, y, FangArenaWall.Vein);
            }
            // Fine silk ribs attach to a broad, dark wall rather than blocking the flight lane.
            if ((y - Arena.Top) % 28 < 2)
                for (int x = Arena.Left + 7; x < Arena.Right - 7; x++)
                    Wall(x, y + (int)(MathF.Sin((x - Arena.Left) * .025f) * 9), FangArenaWall.Silk);
        }
        for (int i = 0; i < 5; i++)
        {
            int cx = 104 + i * 14, cy = 129 + Math.Abs(2 - i) * 6;
            for (int y = cy - 18; y <= cy + 18; y++)
                for (int x = cx - 6; x <= cx + 6; x++)
                {
                    float u = (x - cx) / 6f, v = (y - cy) / 18f;
                    if (u * u + v * v <= 1f) Wall(x, y, FangArenaWall.Cocoon);
                }
            for (int y = Arena.Top + 3; y < cy - 14; y++) Wall(cx, y, FangArenaWall.Silk);
        }
        // Physical cobwebs stay inside the far-edge pockets, away from both ascent routes.
        for (int y = Arena.Top + 14; y < Arena.Bottom - 12; y++)
            for (int x = Arena.Left + 4; x < Arena.Right - 4; x++)
                if (!(x < 92 && y < 140) && (x < 73 || x >= 192) && cells[x, y + DepthOffset] == FangArenaCell.Air && Hash(x / 3, y / 4) % 4 == 0)
                { cells[x, y + DepthOffset] = FangArenaCell.Web; Wall(x, y, FangArenaWall.Silk); }
    }

    private void Wall(int x, int y, FangArenaWall wall)
    {
        y += DepthOffset;
        if (Inside(x, y) && cells[x, y] != FangArenaCell.Keep) walls[x, y] = wall;
    }

    private void PlaceRoutes()
    {
        // Overlapping treads: 4-tile approach and 6-tile chamber rises need no flight equipment.
        Platform(24, 40, 52, false);
        for (int y = 40; y < 128 + DepthOffset; y += 4)
        {
            Vector2 center = ApproachAt(y - 3);
            Platform((int)center.X - 4, y, 8, false);
        }
        for (int y = 126, i = 0; y <= 312; y += 6, i++)
        {
            Platform(76 + i % 2 * 3, y + DepthOffset, 14, true);
            Platform(174 - i % 2 * 3, y - 3 + DepthOffset, 14, true);
        }
        for (int x = 78; x < 186; x += 27) Platform(x, 120 + DepthOffset, 23, true);
        Platform(70, 132 + DepthOffset, 22, true);
        Platform(76, 312 + DepthOffset, 112, true);
        // Short recovery footholds reduce the final fall beneath the runway.
        Platform(83, 318 + DepthOffset, 18, true);
        Platform(163, 318 + DepthOffset, 18, true);
    }

    private void Platform(int x, int y, int width, bool chamber)
    {
        int start = -1;
        for (int xx = x; xx <= x + width; xx++)
        {
            bool clear = xx < x + width && cells[xx, y] == FangArenaCell.Air;
            if (clear && chamber)
                for (int dy = 1; dy <= 3; dy++)
                    clear &= Passable(cells[xx, y - dy]);
            if (clear) { cells[xx, y] = FangArenaCell.Platform; if (start < 0) start = xx; }
            if (!clear && start >= 0) { platforms.Add(new Rectangle(start, y, xx - start, 1)); start = -1; }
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
        Platform(24, 40, 52 + LateralOffset, false);
    }

    private uint Hash(int x, int y)
    {
        unchecked { uint h = (uint)(x * 374761393 + y * 668265263 + Seed * 31); h = (h ^ (h >> 13)) * 1274126177; return h ^ (h >> 16); }
    }
}
