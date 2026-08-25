using System;
using Microsoft.Xna.Framework;

namespace Luxcinder.VFXLibrary.UIsEffect.Drawing;

public static class UIPulseEffect
{
    public static float Sample(float time, float minimum, float maximum, float period, float phase = 0f)
    {
        if (period <= 0f)
            return maximum;

        float wave = 0.5f + MathF.Sin(time * MathHelper.TwoPi / period + phase) * 0.5f;
        return MathHelper.Lerp(minimum, maximum, wave);
    }
}
