using System;
using Microsoft.Xna.Framework;
using Terraria;

namespace Luxcinder.Content.NPCs.Bosses.SolarChariot;

/// <summary>Three rigid hit regions in source-texture pixels; decorative tips and halos are excluded.</summary>
internal static class ChariotHull
{
    public const int Count = 3;

    public static Vector2 LocalCenter(int part) => part == 0 ? new Vector2(0f, 20f)
        : new Vector2(part == 1 ? -240f : 240f, 28f);
    public static Vector2 HalfSize(int part) => part == 0 ? new Vector2(95f, 93f) : new Vector2(150f, 44f);

    public static Rectangle Bounds(Vector2 center, float rotation, int part)
    {
        Vector2 position = center + LocalCenter(part).RotatedBy(rotation);
        Vector2 half = HalfSize(part);
        float c = MathF.Abs(MathF.Cos(rotation)), s = MathF.Abs(MathF.Sin(rotation));
        Vector2 extent = new(half.X * c + half.Y * s, half.X * s + half.Y * c);
        int left = (int)MathF.Floor(position.X - extent.X), top = (int)MathF.Floor(position.Y - extent.Y);
        return new Rectangle(left, top, (int)MathF.Ceiling(position.X + extent.X) - left,
            (int)MathF.Ceiling(position.Y + extent.Y) - top);
    }

    public static bool Intersects(Vector2 from, Vector2 to, float rotation, Rectangle target)
    {
        if (target.Width <= 0 || target.Height <= 0) return false;
        Vector2 x = new(MathF.Cos(rotation), MathF.Sin(rotation));
        Vector2 y = new(-x.Y, x.X);
        Vector2 targetCenter = new(target.X + target.Width * 0.5f, target.Y + target.Height * 0.5f);
        Vector2 targetHalf = new(target.Width * 0.5f, target.Height * 0.5f);
        for (int part = 0; part < Count; part++)
        {
            Vector2 half = HalfSize(part);
            Vector2 relative = from + LocalCenter(part).RotatedBy(rotation) - targetCenter;
            Vector2 delta = to - from;
            float first = 0f, last = 1f;
            if (Overlap(Vector2.UnitX, x, y, half, targetHalf, relative, delta, ref first, ref last)
                && Overlap(Vector2.UnitY, x, y, half, targetHalf, relative, delta, ref first, ref last)
                && Overlap(x, x, y, half, targetHalf, relative, delta, ref first, ref last)
                && Overlap(y, x, y, half, targetHalf, relative, delta, ref first, ref last))
                return true;
        }
        return false;
    }

    private static bool Overlap(Vector2 axis, Vector2 x, Vector2 y, Vector2 half, Vector2 targetHalf,
        Vector2 relative, Vector2 delta, ref float first, ref float last)
    {
        float radius = half.X * MathF.Abs(Vector2.Dot(axis, x)) + half.Y * MathF.Abs(Vector2.Dot(axis, y))
            + targetHalf.X * MathF.Abs(axis.X) + targetHalf.Y * MathF.Abs(axis.Y);
        float start = Vector2.Dot(relative, axis), travel = Vector2.Dot(delta, axis);
        if (MathF.Abs(travel) < 0.00001f) return MathF.Abs(start) <= radius;
        float a = (-radius - start) / travel, b = (radius - start) / travel;
        if (a > b) (a, b) = (b, a);
        first = Math.Max(first, a);
        last = Math.Min(last, b);
        return first <= last;
    }
}
