using System;
using Microsoft.Xna.Framework;

namespace Luxcinder.Content.NPCs.Bosses.AquariusMirus;

internal static class TridentAttackRules
{
    internal const int TideWarn = 48, TideOutEnd = 78, TideReturnStart = 102, TideEnd = 150;
    internal const int TripleWarn = 54, TripleSpacing = 15;
    internal static int Choose(int previous, bool projectionUnlocked, int roll)
    {
        if (previous < 0) return 0;
        int count = projectionUnlocked ? 4 : 3;
        return (previous % count + 1 + Math.Abs(roll % (count - 1))) % count;
    }
    internal static bool TideDanger(float tick) => tick >= TideWarn && tick < TideOutEnd
        || tick >= TideReturnStart && tick < TideEnd;
    internal static Vector2 TidePosition(float tick, Vector2 start, Vector2 target, Vector2 home, float side)
    {
        if (tick <= TideWarn) return start;
        Vector2 direction = target - start;
        direction = direction.LengthSquared() < .001f ? Vector2.UnitY : Vector2.Normalize(direction);
        Vector2 end = target + direction * 240f;
        if (tick < TideOutEnd) return Vector2.Lerp(start, end, GloomSeaTridentTimeline.Smooth((tick - TideWarn) / (TideOutEnd - TideWarn)));
        if (tick < TideReturnStart) return end;
        float t = Math.Clamp((tick - TideReturnStart) / (TideEnd - TideReturnStart), 0f, 1f);
        Vector2 control = (end + home) * .5f + new Vector2(side * 200f, -180f);
        return (1f - t) * (1f - t) * end + 2f * (1f - t) * t * control + t * t * home;
    }
    internal static int HazardAge(int timeLeft) => 150 - timeLeft;
    internal static bool HazardDanger(int age, int release, bool wave) => age >= release && age < release + (wave ? 24 : 28);
}
