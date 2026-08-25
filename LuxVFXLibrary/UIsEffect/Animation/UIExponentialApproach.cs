using System;
using Microsoft.Xna.Framework;

namespace Luxcinder.VFXLibrary.UIsEffect.Animation;

public static class UIExponentialApproach
{
    public static float Update(float current, float target, float response, float elapsedSeconds)
    {
        if (response <= 0f)
            return target;

        float dt = Math.Max(0f, elapsedSeconds);
        return MathHelper.Lerp(current, target, 1f - MathF.Exp(-response * dt));
    }
}
