using Luxcinder.Content.World.OlympusRange;
using Terraria.ModLoader;

namespace Luxcinder.Content.World.WholeBuildings;

internal static class BuildingCollision
{
    internal const float Skin = .0625f;
    private const float Epsilon = .001f;
    private const int TileSize = 16;

    internal readonly record struct Hit(float Time, Vector2 Normal);

    internal static bool Sweep(WholeBuilding body, BuildingPose pose, Vector2 center, Vector2 half, Vector2 delta,
        bool platforms, out Hit hit, Func<int, int, Tile, bool> exclude = null)
    {
        var query = new Query(pose, center, half, delta, body?.Bounds);
        hit = new Hit(float.PositiveInfinity, Vector2.Zero);
        Span<Vector2> vertices = stackalloc Vector2[4];
        for (int y = query.Tiles.Top; y < query.Tiles.Bottom; y++)
        for (int x = query.Tiles.Left; x < query.Tiles.Right; x++)
        {
            Tile tile = Main.tile[x, y];
            if (!tile.HasUnactuatedTile || body != null && !body.OwnsBlock(x, y, tile) || exclude?.Invoke(x, y, tile) == true)
                continue;

            Vector2 origin = new Vector2(x * TileSize, y * TileSize) - query.Center;
            ushort type = tile.TileType;
            if (Main.tileSolid[type] && !Main.tileSolidTop[type])
            {
                int count = BuildPolygon(tile.BlockType, origin, vertices);
                if (SweepPolygon(vertices[..count], query.X, query.Y, half, query.Motion, out Hit contact))
                    KeepFirst(ref hit, contact, query.Pose);
            }
            else if (platforms && TileID.Sets.Platforms[type] &&
                SweepPlatform(tile.BlockType, origin, query, half, out Hit contact))
                KeepFirst(ref hit, contact, query.Pose);
        }
        return float.IsFinite(hit.Time);
    }

    internal static bool Overlaps(WholeBuilding body, BuildingPose pose, Vector2 center, Vector2 half, out Vector2 correction,
        Func<int, int, Tile, bool> exclude = null, float boxAngle = 0f, bool includeCrate = false)
    {
        var query = new Query(pose, center, half, Vector2.Zero, body?.Bounds, boxAngle);
        correction = Vector2.Zero;
        float deepest = 0f;
        Span<Vector2> vertices = stackalloc Vector2[4];
        for (int y = query.Tiles.Top; y < query.Tiles.Bottom; y++)
        for (int x = query.Tiles.Left; x < query.Tiles.Right; x++)
        {
            Tile tile = Main.tile[x, y];
            if (!tile.HasUnactuatedTile ||
                body != null && !body.OwnsBlock(x, y, tile) || exclude?.Invoke(x, y, tile) == true)
                continue;
            ushort type = tile.TileType;
            if ((!Main.tileSolid[type] || Main.tileSolidTop[type]) &&
                !(includeCrate && type == ModContent.TileType<OlympusFloatingWoodenCrate>()))
                continue;

            Vector2 origin = new Vector2(x * TileSize, y * TileSize) - query.Center;
            int count = BuildPolygon(tile.BlockType, origin, vertices);
            if (OverlapPolygon(vertices[..count], query.X, query.Y, half, out Vector2 normal, out float depth) && depth > deepest)
            {
                deepest = depth;
                correction = pose.Rotate(normal) * (depth + Skin);
            }
        }
        return deepest > 0f;
    }

    private readonly struct Query
    {
        internal readonly BuildingPose Pose;
        internal readonly Vector2 Center, X, Y, Motion;
        internal readonly Rectangle Tiles;

        internal Query(BuildingPose pose, Vector2 center, Vector2 half, Vector2 delta, Rectangle? bounds, float angle = 0f)
        {
            Pose = pose;
            Center = pose.ToRest(center);
            Vector2 axis = angle == 0f ? Vector2.UnitX : new Vector2(MathF.Cos(angle), MathF.Sin(angle));
            X = pose.Unrotate(axis);
            Y = pose.Unrotate(new Vector2(-axis.Y, axis.X));
            Motion = pose.Unrotate(delta);
            Vector2 extent = new(MathF.Abs(X.X) * half.X + MathF.Abs(Y.X) * half.Y,
                MathF.Abs(X.Y) * half.X + MathF.Abs(Y.Y) * half.Y);
            Vector2 min = Center + Vector2.Min(Vector2.Zero, Motion) - extent - Vector2.One;
            Vector2 max = Center + Vector2.Max(Vector2.Zero, Motion) + extent + Vector2.One;
            Point first = min.ToTileCoordinates();
            Point last = max.ToTileCoordinates();
            Rectangle world = new(1, 1, Main.maxTilesX - 2, Main.maxTilesY - 2);
            Tiles = Rectangle.Intersect(bounds ?? world,
                new Rectangle(first.X, first.Y, last.X - first.X + 1, last.Y - first.Y + 1));
        }
    }

    private static void KeepFirst(ref Hit best, Hit candidate, BuildingPose pose)
    {
        Vector2 normal = pose.Rotate(candidate.Normal);
        if (candidate.Time < best.Time - Epsilon ||
            MathF.Abs(candidate.Time - best.Time) <= Epsilon && normal.Y < best.Normal.Y)
            best = new Hit(candidate.Time, normal);
    }

    internal static int BuildPolygon(BlockType shape, Vector2 origin, Span<Vector2> polygon)
    {
        Vector2 topLeft = origin;
        Vector2 topRight = origin + new Vector2(TileSize, 0);
        Vector2 bottomRight = origin + new Vector2(TileSize, TileSize);
        Vector2 bottomLeft = origin + new Vector2(0, TileSize);
        switch (shape)
        {
            case BlockType.SlopeDownRight:
                polygon[0] = topLeft; polygon[1] = bottomRight; polygon[2] = bottomLeft;
                return 3;
            case BlockType.SlopeDownLeft:
                polygon[0] = topRight; polygon[1] = bottomRight; polygon[2] = bottomLeft;
                return 3;
            case BlockType.SlopeUpRight:
                polygon[0] = topLeft; polygon[1] = topRight; polygon[2] = bottomLeft;
                return 3;
            case BlockType.SlopeUpLeft:
                polygon[0] = topLeft; polygon[1] = topRight; polygon[2] = bottomRight;
                return 3;
        }
        float top = shape == BlockType.HalfBlock ? 8f : 0f;
        polygon[0] = topLeft + new Vector2(0f, top);
        polygon[1] = topRight + new Vector2(0f, top);
        polygon[2] = bottomRight;
        polygon[3] = bottomLeft;
        return 4;
    }

    private static Vector2 Axis(ReadOnlySpan<Vector2> polygon, int index, Vector2 x, Vector2 y)
    {
        // The rectangles and vanilla 45-degree triangles need at most five separating axes.
        if (index < 4)
            return index switch { 0 => x, 1 => y, 2 => Vector2.UnitX, _ => Vector2.UnitY };
        for (int edge = 0; edge < polygon.Length; edge++)
        {
            Vector2 side = polygon[(edge + 1) % polygon.Length] - polygon[edge];
            if (side.X != 0f && side.Y != 0f)
                return new Vector2(MathF.Sign(side.Y), -MathF.Sign(side.X)) * .70710678f;
        }
        return Vector2.UnitY;
    }

    private static void Project(ReadOnlySpan<Vector2> polygon, Vector2 axis, Vector2 x, Vector2 y, Vector2 half,
        out float min, out float max)
    {
        min = max = Vector2.Dot(polygon[0], axis);
        for (int i = 1; i < polygon.Length; i++)
        {
            float distance = Vector2.Dot(polygon[i], axis);
            min = Math.Min(min, distance);
            max = Math.Max(max, distance);
        }
        float radius = Radius(axis, x, y, half);
        min -= radius;
        max += radius;
    }

    private static float Radius(Vector2 axis, Vector2 x, Vector2 y, Vector2 half) =>
        MathF.Abs(Vector2.Dot(axis, x)) * half.X + MathF.Abs(Vector2.Dot(axis, y)) * half.Y;

    private static bool SweepPolygon(ReadOnlySpan<Vector2> polygon, Vector2 x, Vector2 y, Vector2 half,
        Vector2 delta, out Hit hit)
    {
        hit = default;
        float entry = float.NegativeInfinity;
        float exit = float.PositiveInfinity;
        Vector2 normal = Vector2.Zero;
        for (int i = 0; i < (polygon.Length == 3 ? 5 : 4); i++)
        {
            Vector2 axis = Axis(polygon, i, x, y);
            Project(polygon, axis, x, y, half, out float min, out float max);
            float speed = Vector2.Dot(delta, axis);
            if (MathF.Abs(speed) <= Epsilon)
            {
                if (min >= -Epsilon || max <= Epsilon)
                    return false;
                continue;
            }
            float first = (speed > 0f ? min : max) / speed;
            float last = (speed > 0f ? max : min) / speed;
            if (first > entry)
            {
                entry = first;
                normal = speed > 0f ? -axis : axis;
            }
            exit = Math.Min(exit, last);
            if (entry >= exit)
                return false;
        }
        if (entry < -Epsilon || entry > 1f || exit <= Epsilon)
            return false;
        hit = new Hit(Math.Max(0f, entry), normal);
        return true;
    }

    private static bool OverlapPolygon(ReadOnlySpan<Vector2> polygon, Vector2 x, Vector2 y, Vector2 half,
        out Vector2 normal, out float depth)
    {
        normal = Vector2.Zero;
        depth = float.PositiveInfinity;
        for (int i = 0; i < (polygon.Length == 3 ? 5 : 4); i++)
        {
            Vector2 axis = Axis(polygon, i, x, y);
            Project(polygon, axis, x, y, half, out float min, out float max);
            if (min >= -Epsilon || max <= Epsilon)
                return false;
            float separation = Math.Min(-min, max);
            if (separation < depth)
            {
                depth = separation;
                normal = -min < max ? -axis : axis;
            }
        }
        return true;
    }

    private static bool SweepPlatform(BlockType shape, Vector2 origin, Query query, Vector2 half, out Hit hit)
    {
        hit = default;
        Vector2 a = origin + new Vector2(0f, shape == BlockType.SlopeDownLeft ? TileSize : 0f);
        Vector2 b = origin + new Vector2(TileSize, shape == BlockType.SlopeDownRight ? TileSize : 0f);
        Vector2 tangent = Vector2.Normalize(b - a);
        Vector2 normal = new(tangent.Y, -tangent.X);
        float distance = -Vector2.Dot(a, normal) - Radius(normal, query.X, query.Y, half);
        float speed = Vector2.Dot(query.Motion, normal);
        if (distance < -Skin || speed >= -Epsilon)
            return false;
        float time = Math.Max(0f, -distance / speed);
        if (time > 1f)
            return false;

        // At the plane crossing the supporting corner must overlap the finite segment.
        Vector2 center = query.Motion * time;
        float minimum = Vector2.Dot(a, tangent);
        float maximum = Vector2.Dot(b, tangent);
        Vector2 contact = center;
        float spread = 0f;
        AddSide(query.X, half.X);
        AddSide(query.Y, half.Y);
        float along = Vector2.Dot(contact, tangent);
        if (along + spread <= minimum + Epsilon || along - spread >= maximum - Epsilon)
            return false;
        hit = new Hit(time, normal);
        return true;

        void AddSide(Vector2 axis, float length)
        {
            float projection = Vector2.Dot(axis, normal);
            if (MathF.Abs(projection) <= Epsilon)
                spread += MathF.Abs(Vector2.Dot(axis, tangent)) * length;
            else
                contact -= axis * (MathF.Sign(projection) * length);
        }
    }
}
