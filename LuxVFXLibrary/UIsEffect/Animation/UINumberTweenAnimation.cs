using System;
using Microsoft.Xna.Framework;

namespace Luxcinder.VFXLibrary.UIsEffect.Animation;

public static class UINumberTweenAnimation
{
    public static double Sample(double from, double to, float progress)
    {
        float eased = UIEasing.SmootherStep(MathHelper.Clamp(progress, 0f, 1f));
        return from + (to - from) * eased;
    }

    public static long SampleInteger(long from, long to, float progress)
        => (long)Math.Round(Sample(from, to, progress), MidpointRounding.AwayFromZero);
}
