using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace Luxcinder.Content.World.NightmareCorruption;

internal enum NightmareArenaCell : byte { Keep, Rock, Air, Platform, Rope }
internal enum NightmareArenaWall : byte { Base, Mottled, Root, Membrane }

/// <summary>Deterministic tile blueprint shared by world generation and the geometry regression host.</summary>
internal sealed class NightmareArenaLayout
{
    internal const int Width = 320;
    internal const int Height = 336;
    internal static readonly Rectangle Arena = new(90, 112, 200, 104);
    internal static readonly Rectangle ClearSpace = new(102, 124, 176, 70);
    internal static readonly Rectangle Activation = new(116, 136, 162, 64);
    internal static readonly Point Mouth = new(80, 56);
    internal static readonly Point Balcony = new(101, 145);
    internal static readonly Point Core = new(190, 171);
    internal static readonly Point[] Spores = { new(160, 170), new(172, 170), new(208, 170), new(220, 170) };

    private static readonly Vector2[] Outline = {
        new(90,142), new(92,132), new(100,124), new(104,120), new(120,116), new(130,116),
        new(138,114), new(154,116), new(166,113), new(180,114), new(190,112), new(204,114),
        new(216,113), new(230,116), new(246,115), new(260,119), new(273,120), new(282,127),
        new(286,137), new(287,149), new(290,156), new(288,169), new(290,176), new(286,190),
        new(282,198), new(274,204), new(265,207), new(250,211), new(236,210), new(225,214),
        new(210,214), new(196,216), new(181,213), new(168,215), new(154,212), new(140,214),
        new(124,211), new(110,211), new(100,202), new(96,193), new(92,181), new(94,170), new(90,158)
    };
    private static readonly Vector2[] Descent = {
        new(80,56), new(86,66), new(70,78), new(54,90), new(58,98),
        new(79,111), new(85,120), new(79,130), new(86,138), new(104,146)
    };

    private readonly NightmareArenaCell[,] _cells = new NightmareArenaCell[Width, Height];
    private readonly NightmareArenaWall[,] _walls = new NightmareArenaWall[Width, Height];
    private readonly bool[,] _rampSlope = new bool[Width, Height];
    private readonly byte[,] _depth = new byte[Width, Height];
    internal int Seed { get; }
    internal int DepthOffset { get; }
    internal Rectangle ChamberBounds => Shift(Arena);
    internal Rectangle TriggerBounds => Shift(Activation);
    internal Point CoreAnchor => Shift(Core);
    internal IEnumerable<Point> SporeAnchors { get { foreach (Point p in Spores) yield return Shift(p); } }
    internal Rectangle ChangedBounds { get; private set; }
    internal NightmareArenaCell this[int x, int y] => Inside(x, y) ? _cells[x, y] : NightmareArenaCell.Keep;
    internal NightmareArenaWall WallAt(int x, int y) => _walls[x, y];
    internal int DepthAt(int x, int y) => _depth[x, y];
    internal bool IsRampSlope(int x, int y) => _rampSlope[x, y];

    internal NightmareArenaLayout(int seed, int depthOffset = 0)
    {
        if (depthOffset < 0 || depthOffset > 96)
            throw new ArgumentOutOfRangeException(nameof(depthOffset));
        Seed = seed;
        DepthOffset = depthOffset;
        CarveRoom();
        CarveDescent();
        CarveTube(Transition(new Vector2(55, 95)), Transition(new Vector2(34, 99)), 4.5f);
        CarveDisk(Transition(new Vector2(30, 98)), 5f);
        GrowRockShell();
        DecorateWalls();
        PlaceSolidRoots();
        PlacePlatforms();
        ComputeChangedBounds();
    }

    private static bool Inside(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height;
    internal static bool IsPassable(NightmareArenaCell cell) => cell is NightmareArenaCell.Air or NightmareArenaCell.Platform or NightmareArenaCell.Rope;

    private void CarveRoom()
    {
        for (int x = Arena.Left; x < Arena.Right; x++)
            for (int y = Arena.Top; y < Arena.Bottom; y++)
            {
                Vector2 p = new(x + 0.5f, y + 0.5f);
                bool inside = InPolygon(p);
                float distance = float.MaxValue;
                for (int i = 0; i < Outline.Length; i++)
                    distance = Math.Min(distance, SegmentDistance(p, Outline[i], Outline[(i + 1) % Outline.Length]));
                // Carve the continuous base cavity before adding the perimeter roots.
                float ripple = Noise(x / 6f, y / 6f) * 1.25f;
                if (ClearSpace.Contains(x, y) || (inside ? distance > -ripple : distance < ripple))
                    _cells[x, y + DepthOffset] = NightmareArenaCell.Air;
            }
    }

    private void CarveDescent()
    {
        for (int segment = 0; segment < Descent.Length - 1; segment++)
            for (int sample = 0; sample <= 40; sample++)
            {
                Vector2 p = Vector2.CatmullRom(Descent[Math.Max(0, segment - 1)], Descent[segment],
                    Descent[segment + 1], Descent[Math.Min(Descent.Length - 1, segment + 2)], sample / 40f);
                p = Transition(p);
                CarveDisk(p, 6.1f + Noise(p.X / 11f, p.Y / 11f) * 0.7f);
            }
    }

    private void CarveTube(Vector2 a, Vector2 b, float radius)
    {
        int steps = Math.Max(1, (int)Vector2.Distance(a, b) * 2);
        for (int i = 0; i <= steps; i++)
            CarveDisk(Vector2.Lerp(a, b, i / (float)steps), radius);
    }

    private void CarveDisk(Vector2 center, float radius)
    {
        for (int x = Math.Max(1, (int)(center.X - radius - 1)); x < Math.Min(Width - 1, center.X + radius + 1); x++)
            for (int y = Math.Max(1, (int)(center.Y - radius - 1)); y < Math.Min(Height - 1, center.Y + radius + 1); y++)
                if (Vector2.DistanceSquared(new Vector2(x + .5f, y + .5f), center) <= radius * radius)
                    _cells[x, y] = NightmareArenaCell.Air;
    }

    private void GrowRockShell()
    {
        Queue<Point> queue = new();
        for (int x = 0; x < Width; x++)
            for (int y = 0; y < Height; y++)
                if (_cells[x, y] == NightmareArenaCell.Air)
                { queue.Enqueue(new Point(x, y)); _depth[x, y] = 1; }
        Point[] steps = { new(1, 0), new(-1, 0), new(0, 1), new(0, -1) };
        while (queue.Count > 0)
        {
            Point p = queue.Dequeue();
            if (_depth[p.X, p.Y] >= 9)
                continue;
            foreach (Point step in steps)
            {
                int x = p.X + step.X, y = p.Y + step.Y;
                if (!Inside(x, y) || _depth[x, y] != 0)
                    continue;
                _depth[x, y] = (byte)(_depth[p.X, p.Y] + 1);
                // Leave the original horizontal cave roof and walls untouched.
                if (y >= 62)
                    _cells[x, y] = NightmareArenaCell.Rock;
                queue.Enqueue(new Point(x, y));
            }
        }
    }

    private void DecorateWalls()
    {
        for (int x = 0; x < Width; x++)
            for (int y = 0; y < Height; y++)
                if (_cells[x, y] != NightmareArenaCell.Keep && Noise(x / 10f, y / 8f) > .28f)
                    _walls[x, y] = NightmareArenaWall.Mottled;

        // Broad, tapering background roots hug the perimeter without adding collisions.
        for (int i = 0; i < 7; i++)
        {
            float x = 111 + i * 25 + (int)(Hash(i, 91) % 15) - 7;
            float reach = 9 + Hash(i, 77) % 17;
            float lean = (int)(Hash(i, 83) % 25) - 12;
            float width = 1.8f + (Hash(i, 87) % 17) / 10f;
            PaintRoot(new(x, 116), new(x + lean, 124), new(x - lean * .7f, 118 + reach), width);
            PaintRoot(new(x + 4, 214), new(x - lean, 201), new(x + lean, 211 - reach), width + .4f);
            PaintRoot(new(x + lean * .4f, 126), new(x + lean + 8, 131), new(x + lean + 11, 135), .9f);
            PaintRoot(new(x - lean * .4f, 203), new(x - lean - 9, 196), new(x - lean - 12, 193), 1.1f);
        }
        PaintRoot(new(94, 145), new(115, 150), new(112, 178), 3.5f);
        PaintRoot(new(286, 147), new(263, 157), new(277, 186), 3.7f);
        PaintRoot(new(36, 98), new(50, 92), new(62, 99), 1.2f, true);
        // The subdued membrane supplies a focal plane without adding a physical obstacle.
        for (int x = 164; x < 219; x++)
            for (int y = 130; y < 178; y++)
            {
                float u = (x - 191f) / 27f, v = (y - 154f) / 24f;
                if (u * u + v * v < .92f + Noise(x / 6f, y / 6f) * .1f && _walls[x, y + DepthOffset] != NightmareArenaWall.Root)
                    _walls[x, y + DepthOffset] = NightmareArenaWall.Membrane;
            }
    }

    private void PlaceSolidRoots()
    {
        // Every mass grows out of the perimeter. Concave backs are filled, so players cannot enter a curl.
        Vector2[][] masses = {
            new[] { new Vector2(20,-6),new(64,-6),new(63,0),new(59,5),new(55,10),new(50,14),new(43,15),new(35,11),new(28,5),new(20,2) },
            new[] { new Vector2(141,-5),new(167,-5),new(168,3),new(166,10),new(161,14),new(157,16),new(160,8),new(153,3),new(145,1) },
            new[] { new Vector2(199,10),new(208,10),new(208,51),new(198,48),new(190,41),new(185,32),new(185,23),new(189,15) },
            new[] { new Vector2(39,109),new(57,109),new(55,102),new(51,96),new(47,93),new(43,99) },
            new[] { new Vector2(73,108),new(83,108),new(81,100),new(77,96),new(75,100) },
            new[] { new Vector2(94,109),new(141,109),new(136,102),new(128,97),new(117,93),new(109,92),new(100,98) },
            new[] { new Vector2(155,108),new(172,108),new(168,101),new(160,94),new(157,95),new(159,102) }
        };
        foreach (Vector2[] polygon in masses)
            for (int x = 0; x < 214; x++)
                for (int y = -7; y < 111; y++)
                    if (InPolygon(new Vector2(x + .5f, y + .5f), polygon))
                        RootRock(Arena.X + x, Arena.Y + y + DepthOffset);

        // A continuous 45-degree upper face, backed by rock all the way to the wall.
        // The first lower arc landing starts immediately beside its foot.
        for (int x = 90; x < 114; x++)
        {
            int top = 149 + Math.Max(0, x - 97);
            int bottom = x < 97 ? 158 : Math.Min(172, top + 7);
            for (int y = top; y < bottom; y++)
                RootRock(x, y + DepthOffset);
            if (x >= 97)
                _rampSlope[x, top + DepthOffset] = true;
        }
    }

    private void RootRock(int x, int y)
    {
        if (!Inside(x, y))
            return;
        _cells[x, y] = NightmareArenaCell.Rock;
        _walls[x, y] = NightmareArenaWall.Root;
        _depth[x, y] = 1;
    }

    private void PaintRoot(Vector2 a, Vector2 control, Vector2 b, float width, bool transition = false)
    {
        a = transition ? Transition(a) : a + new Vector2(0, DepthOffset);
        control = transition ? Transition(control) : control + new Vector2(0, DepthOffset);
        b = transition ? Transition(b) : b + new Vector2(0, DepthOffset);
        for (int i = 0; i <= 80; i++)
        {
            float t = i / 80f, r = width * (1f - t * .8f);
            Vector2 p = (1 - t) * (1 - t) * a + 2 * (1 - t) * t * control + t * t * b;
            for (int x = Math.Max(0, (int)(p.X - r - 1)); x < Math.Min(Width, p.X + r + 1); x++)
                for (int y = Math.Max(0, (int)(p.Y - r - 1)); y < Math.Min(Height, p.Y + r + 1); y++)
                    if (Vector2.DistanceSquared(new Vector2(x + .5f, y + .5f), p) < r * r)
                        _walls[x, y] = NightmareArenaWall.Root;
        }
    }

    private void PlacePlatforms()
    {
        Platform(154, 176, 128);
        Platform(180, 202, 128);
        Platform(206, 228, 128);
        for (int y = 22; y <= 76; y += 6)
        {
            float ry = y < 48 ? 32f : 34f;
            float dy = (y - 48) / ry;
            float half = 72f * MathF.Sqrt(Math.Max(0f, 1f - dy * dy));
            int left = (int)MathF.Round(101 - half), right = (int)MathF.Round(101 + half);
            Platform(90 + left - 12, 90 + left + 12, 112 + y);
            Platform(90 + right - 12, 90 + right + 12, 112 + y);
        }
        Platform(105, 275, 194); // Open runway above the visual fog edge.
        Platform(154, 178, 172); // Four spores remain clear of the outer travel ring.
        Platform(204, 228, 172);
        Platform(186, 195, 174); // Shard/lair floor; the entire encounter moves down six tiles.

        // Reach the runway from the deep floor without entering a dead-end rock pocket.
        Platform(110, 126, 200);
        Platform(116, 132, 206);
        Platform(254, 270, 200);
        Platform(248, 264, 206);
    }

    private void Platform(int left, int right, int y)
    {
        y += DepthOffset;
        for (int x = left; x < right; x++)
            if (_cells[x, y] == NightmareArenaCell.Air)
                _cells[x, y] = NightmareArenaCell.Platform;
    }

    private Vector2 Transition(Vector2 p) => new(p.X, p.Y + DepthOffset * MathHelper.Clamp((p.Y - 56f) / 90f, 0, 1));
    private Point Shift(Point p) => new(p.X, p.Y + DepthOffset);
    private Rectangle Shift(Rectangle r) => new(r.X, r.Y + DepthOffset, r.Width, r.Height);

    private void ComputeChangedBounds()
    {
        int left = Width, top = Height, right = 0, bottom = 0;
        for (int x = 0; x < Width; x++)
            for (int y = 0; y < Height; y++)
                if (_cells[x, y] != NightmareArenaCell.Keep)
                { left = Math.Min(left, x); top = Math.Min(top, y); right = Math.Max(right, x + 1); bottom = Math.Max(bottom, y + 1); }
        ChangedBounds = new(left, top, right - left, bottom - top);
    }

    internal float Noise(float x, float y)
    {
        int ix = (int)MathF.Floor(x), iy = (int)MathF.Floor(y);
        float tx = x - ix, ty = y - iy;
        tx = tx * tx * (3 - 2 * tx);
        ty = ty * ty * (3 - 2 * ty);
        float a = (Hash(ix, iy) & 65535) / 32767.5f - 1, b = (Hash(ix + 1, iy) & 65535) / 32767.5f - 1;
        float c = (Hash(ix, iy + 1) & 65535) / 32767.5f - 1, d = (Hash(ix + 1, iy + 1) & 65535) / 32767.5f - 1;
        return MathHelper.Lerp(MathHelper.Lerp(a, b, tx), MathHelper.Lerp(c, d, tx), ty);
    }

    private uint Hash(int x, int y)
    {
        uint h = unchecked((uint)Seed ^ (uint)x * 374761393u ^ (uint)y * 668265263u);
        h = (h ^ (h >> 13)) * 1274126177u;
        return h ^ (h >> 16);
    }

    private static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float t = MathHelper.Clamp(Vector2.Dot(p - a, ab) / ab.LengthSquared(), 0, 1);
        return Vector2.Distance(p, a + t * ab);
    }

    private static bool InPolygon(Vector2 p) => InPolygon(p, Outline);

    private static bool InPolygon(Vector2 p, Vector2[] polygon)
    {
        bool inside = false;
        for (int i = 0, j = polygon.Length - 1; i < polygon.Length; j = i++)
        {
            Vector2 a = polygon[i], b = polygon[j];
            if ((a.Y > p.Y) != (b.Y > p.Y) && p.X < (b.X - a.X) * (p.Y - a.Y) / (b.Y - a.Y) + a.X)
                inside = !inside;
        }
        return inside;
    }
}