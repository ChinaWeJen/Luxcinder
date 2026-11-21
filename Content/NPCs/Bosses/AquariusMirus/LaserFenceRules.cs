using System;
using Microsoft.Xna.Framework;

namespace Luxcinder.Content.NPCs.Bosses.AquariusMirus;

internal static class LaserFenceRules
{
    internal const int ReturnTicks = 30;
#if LUXCINDER_PRODUCTION
    internal const int Rounds = 2, Warning = 48;
#else
    internal static int Rounds => (int)global::Luxcinder.Functions.AuthoritySkill.AquariusTuning.Attack.FenceRounds;
    internal static int Warning => Math.Max(48, (int)global::Luxcinder.Functions.AuthoritySkill.AquariusTuning.Attack.FenceWarningTicks);
#endif
    internal const float HitWidth = 8f;
    internal static int MoveTicks(bool fast) => fast ? 24 : 27;
    internal static int EdgeGap(bool fast) => fast ? 5 : 6;
    internal static int CrossGap(bool fast) => fast ? 18 : 24;
    internal static int BeamTicks(bool fast) => 42;
    internal static int CrossWarningStart(bool fast) => MoveTicks(fast) + Warning + EdgeGap(fast) * 3 + 6;
    internal static int CloseTick(bool fast) => CrossWarningStart(fast) + Warning + CrossGap(fast) + BeamTicks(fast);
    internal static int RoundTicks(bool fast) => CloseTick(fast) + 6;
    internal static int Duration(bool fast) => Rounds * RoundTicks(fast) + ReturnTicks;
    internal static int BeamAge(int tick, int edge, bool fast) => edge < 4
        ? tick - MoveTicks(fast) - Warning - edge * EdgeGap(fast)
        : tick - CrossWarningStart(fast) - Warning - (edge - 4) * CrossGap(fast);
    internal static bool BeamActive(int tick, int edge, bool fast) => BeamAge(tick, edge, fast) >= 0
        && (edge < 4 ? tick < CloseTick(fast) : BeamAge(tick, edge, fast) < BeamTicks(fast));
    internal static int PreviewStart(int edge, bool fast) => edge < 4 ? MoveTicks(fast) : CrossWarningStart(fast);
    internal static Vector2 Vertex(Vector2 center, Vector2 radius, float angle, int slot, float radialScale = 1f, float angularOffset = 0f)
    {
        float a = MathHelper.PiOver4 + slot * MathHelper.PiOver2 + angularOffset;
        Vector2 p = new(MathF.Cos(a) * radius.X * radialScale, MathF.Sin(a) * radius.Y * radialScale);
        return center + new Vector2(p.X * MathF.Cos(angle) - p.Y * MathF.Sin(angle), p.X * MathF.Sin(angle) + p.Y * MathF.Cos(angle));
    }
    internal static Vector2 Orbit(Vector2 from, Vector2 to, Vector2 center, float progress, float side)
    {
        float t = Math.Clamp(progress, 0f, 1f);
        if (t <= 0f) return from;
        if (t >= 1f) return to;
        float s = t * t * (3f - 2f * t);
        Vector2 start = from - center;
        float angle = MathF.Atan2(start.Y, start.X) + side * MathHelper.Pi * s;
        Vector2 orbit = center + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * Math.Max(160f, start.Length());
        return Vector2.Lerp(orbit, to, s * s);
    }
    internal static float DistanceToEdge(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 delta = b - a;
        float t = Math.Clamp(Vector2.Dot(p - a, delta) / Math.Max(.001f, delta.LengthSquared()), 0f, 1f);
        return Vector2.Distance(p, a + delta * t);
    }
}
