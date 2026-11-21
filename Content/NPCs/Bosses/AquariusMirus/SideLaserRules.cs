using System;
using Microsoft.Xna.Framework;

namespace Luxcinder.Content.NPCs.Bosses.AquariusMirus;

internal static class SideLaserRules
{
    internal const int Shots = 6, Setup = 54, MoveTicks = 14, Warning = 18, Recovery = 30;
    internal const float Spacing = 184;
    internal static int BeatTicks(bool fast) => fast ? 34 : 38;
    internal static int FireTick(int shot, bool fast) => Setup + shot * BeatTicks(fast) + MoveTicks + Warning;
    internal static int ReturnStart(bool fast) => FireTick(Shots - 1, fast) + 72;
    internal static int Duration(bool fast) => ReturnStart(fast) + Recovery;
    internal static int Rank(int slot, int shot) => (slot - shot % 4 + 4) % 4;
    internal static float Smooth(float t) { t = Math.Clamp(t, 0, 1); return t * t * (3 - 2 * t); }
    internal static Vector2 Recycle(Vector2 from, Vector2 to, float progress, float side, bool wrap)
    {
        float t = Smooth(progress);
        Vector2 result = Vector2.Lerp(from, to, t);
        if (wrap) result.X += side * 150 * MathF.Sin(t * MathHelper.Pi);
        return result;
    }
}
