using System;
using Microsoft.Xna.Framework;

namespace Luxcinder.Content.NPCs.Bosses.AquariusMirus;

internal static class LaserLockRules
{
    internal const int FadeTicks = 36;
    internal static int AimLock => Warning - 12;
#if LUXCINDER_PRODUCTION
    internal const int Warning = 48;
#else
    internal static int Warning => Math.Max(48, (int)global::Luxcinder.Functions.AuthoritySkill.AquariusTuning.Attack.LockWarningTicks);
#endif
    internal const int DropEnd = 18, ChargeEnd = 36, LaunchEnd = 60, ReturnTicks = 36;
    internal const float Speed = 160, HitWidth = 8;
    internal static int ShotInterval(bool fast) =>
#if LUXCINDER_PRODUCTION
        fast ? 66 : 72;
#else
        Math.Max(Warning + 18, (int)(global::Luxcinder.Functions.AuthoritySkill.AquariusTuning.Attack.LockShotInterval * (fast ? 66f / 72 : 1)));
#endif
    internal static int FireTick(int shot, bool fast) => LaunchEnd + shot * ShotInterval(fast) + Warning;
    internal static int ReturnStart(bool fast) => FireTick(3, fast) + 72;
    internal static int Duration(bool fast) => ReturnStart(fast) + ReturnTicks;
    private static float Smooth(float value)
    {
        float t = Math.Clamp(value, 0, 1);
        return t * t * (3 - 2 * t);
    }
    internal static float HeightOffset(float tick, bool fast, float drop = 80, float lift = 64)
    {
        if (tick < DropEnd) return drop * Smooth(tick / DropEnd);
        if (tick < ChargeEnd) return drop;
        if (tick < LaunchEnd)
        {
            float t = Math.Clamp((tick - ChargeEnd) / (LaunchEnd - ChargeEnd), 0, 1);
            return MathHelper.Lerp(drop, -lift, 1 - MathF.Pow(1 - t, 3));
        }
        return -lift * (1 - Smooth((tick - ReturnStart(fast)) / ReturnTicks));
    }
    internal static float PillarSpread(float tick, bool fast) => 1 + .3f
        * Smooth((tick - ChargeEnd) / (LaunchEnd - ChargeEnd))
        * (1 - Smooth((tick - ReturnStart(fast)) / ReturnTicks));
    internal static Vector2 BodyScale(float tick)
    {
        if (tick < DropEnd) return Vector2.One;
        if (tick < ChargeEnd) return Vector2.Lerp(Vector2.One, new Vector2(1.08f, .86f), Smooth((tick - DropEnd) / (ChargeEnd - DropEnd)));
        float t = Math.Clamp((tick - ChargeEnd) / 8f, 0, 1);
        Vector2 jumping = Vector2.Lerp(new Vector2(1.08f, .86f), new Vector2(.95f, 1.1f), t);
        return Vector2.Lerp(jumping, Vector2.One, Smooth((tick - ChargeEnd - 8) / (LaunchEnd - ChargeEnd - 8)));
    }
    internal static float Opacity(int fade) => 1f - Math.Clamp(fade / (float)FadeTicks, 0, 1);
    internal static bool CanDamage(bool stopped, int fade) => !stopped || fade < 6;
    internal static float ExitDistance(Vector2 source, Vector2 direction, Vector2 min, Vector2 max)
    {
        float x = Math.Abs(direction.X) < .0001f ? float.PositiveInfinity : ((direction.X > 0 ? max.X : min.X) - source.X) / direction.X;
        float y = Math.Abs(direction.Y) < .0001f ? float.PositiveInfinity : ((direction.Y > 0 ? max.Y : min.Y) - source.Y) / direction.Y;
        return Math.Clamp(Math.Min(x, y), 0, 4800);
    }
}
