using System;
using Microsoft.Xna.Framework;

namespace Luxcinder.Content.NPCs.Bosses.AquariusMirus;

// Shared deterministic motion: clients reconstruct the same poses from the boss clock.
internal static class AquariusIntroTimeline
{
    internal const int ChargeEnd = 78;
    internal const int RiseEnd = 132;
    internal const int FirstPillarTick = 150;
    internal const int PillarInterval = 22;
    internal const int PillarFlightTicks = 66;
    internal const int FormationEnd = FirstPillarTick + 3 * PillarInterval + PillarFlightTicks;
    internal const int Duration = 330;

    internal static int LaunchTick(int slot) => FirstPillarTick + (slot switch
    {
        0 => 0, // Left inner, right inner, left outer, right outer.
        2 => 1,
        1 => 2,
        _ => 3
    }) * PillarInterval;

    internal static float Smooth(float value)
    {
        float t = Math.Clamp(value, 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    internal static Vector2 BodyPosition(float tick, Vector2 origin, Vector2 apex)
    {
        if (tick < ChargeEnd)
        {
            float t = Math.Clamp(tick / ChargeEnd, 0f, 1f);
            return origin + new Vector2(MathF.Sin(tick * 1.7f) * t * 1.6f, Smooth(t) * 14f);
        }

        if (tick < RiseEnd)
        {
            float t = (tick - ChargeEnd) / (RiseEnd - ChargeEnd);
            float ease = 1f - MathF.Pow(1f - t, 3f);
            return Vector2.Lerp(origin + new Vector2(0f, 14f), apex, ease)
                - new Vector2(0f, MathF.Sin(t * MathF.PI) * 18f);
        }

        float hover = MathF.Sin((tick - RiseEnd) * 0.065f) * 3f;
        float settle = Smooth((tick - FormationEnd) / (Duration - FormationEnd));
        return apex + new Vector2(0f, hover * (1f - settle));
    }

    internal static Vector2 PillarStart(int slot, Vector2 origin)
        => origin + new Vector2((slot < 2 ? -1f : 1f) * (slot % 2 == 0 ? 22f : 46f), 32f);

    internal static Vector2 PillarPosition(float age, int slot, Vector2 origin, Vector2 target)
    {
        Vector2 start = PillarStart(slot, origin);
        if (age <= 0f) return start;
        if (age >= PillarFlightTicks) return target;

        // The first leg is vertical; the second fans outward and brakes at its endpoint.
        Vector2 bend = new(start.X, target.Y - 72f);
        if (age < 24f)
        {
            float t = age / 24f;
            return Vector2.Lerp(start, bend, 1f - (1f - t) * (1f - t));
        }

        float u = (age - 24f) / (PillarFlightTicks - 24f);
        float side = slot < 2 ? -1f : 1f;
        Vector2 overshoot = new(side * 10f, -5f);
        if (u < 0.75f)
        {
            float t = Smooth(u / 0.75f);
            return Vector2.Lerp(bend, target + overshoot, t)
                - new Vector2(0f, MathF.Sin(t * MathF.PI) * 26f);
        }
        return Vector2.Lerp(target + overshoot, target, Smooth((u - 0.75f) / 0.25f));
    }
}
