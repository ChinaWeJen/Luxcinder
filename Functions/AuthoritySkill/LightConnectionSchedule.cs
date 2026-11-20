using System;

namespace Luxcinder.Functions.AuthoritySkill;

internal static class LightConnectionSchedule
{
    internal static byte ObserveThresholds(int life, int lifeMax, byte consumed, byte pending)
    {
        if (life <= 0 || lifeMax <= 0) return pending;
        if ((long)life * 100 <= (long)lifeMax * 60) pending |= 1;
        if ((long)life * 100 <= (long)lifeMax * 10) pending |= 2;
        return (byte)(pending & ~consumed);
    }
    internal static byte NextThreshold(byte pending) => (byte)((pending & 1) != 0 ? 1 : (pending & 2) != 0 ? 2 : 0);
    internal static void AdvanceClock(ref float clock, bool active)
    {
        if (active) clock = -1;
        else clock = clock < 0 ? 1 : Math.Min(480, clock + 1);
    }
    internal static bool ContactAllowed(float clock) => clock >= 60f;
}
