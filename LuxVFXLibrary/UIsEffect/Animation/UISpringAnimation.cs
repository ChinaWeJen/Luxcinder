using System;

namespace Luxcinder.VFXLibrary.UIsEffect.Animation;

public static class UISpringAnimation
{
    public static void Update(
        ref float value,
        ref float velocity,
        float target,
        float elapsedSeconds,
        float strength,
        float damping)
    {
        float dt = Math.Clamp(elapsedSeconds, 0f, 0.1f);
        int steps = Math.Max(1, (int)MathF.Ceiling(dt / (1f / 120f)));
        float step = dt / steps;

        for (int i = 0; i < steps; i++)
        {
            velocity += (target - value) * Math.Max(0f, strength) * step;
            velocity *= MathF.Exp(-Math.Max(0f, damping) * step);
            value += velocity * step;
        }
    }
}
