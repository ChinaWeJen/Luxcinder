using System;
using Microsoft.Xna.Framework;

namespace Luxcinder.Content.NPCs.Bosses.AquariusMirus;

internal static class AquariusPuzzleRules
{
    internal const int RetryTicks = 180, RestTicks = 120, SafeHoldTicks = 24;
    internal static int NextAttack(int completed, bool secondPhase, bool tridentAlive)
    {
        int[] first = { 1, 0, 1, 2 };
        int[] second = { 3, 1, 0, 1, 2, 1 };
        int choice = secondPhase ? second[completed % second.Length] : first[completed % first.Length];
        return choice == 3 && !tridentAlive ? 1 : choice;
    }
    internal static int GateLife(int maximum, byte consumed) => (consumed & 1) == 0
        ? (int)((long)maximum * 60 / 100) : (consumed & 2) == 0 ? (int)((long)maximum * 10 / 100) : 0;
    internal static int MechanismDamage(int life, int maximum, byte consumed, int percent)
        => Math.Max(0, Math.Min((int)(((long)maximum * percent + 99) / 100), life - GateLife(maximum, consumed)));
    internal static int FailureDamage(int playerMaximum) => (int)Math.Clamp((long)playerMaximum * 15 / 100, 15, 60);
    internal static bool SegmentHits(Vector2 from, Vector2 to, Vector2 point, float radius)
        => LaserFenceRules.DistanceToEdge(point, from, to) <= radius;
}
