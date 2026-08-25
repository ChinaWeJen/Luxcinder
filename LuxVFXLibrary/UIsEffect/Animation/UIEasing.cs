using Microsoft.Xna.Framework;

namespace Luxcinder.VFXLibrary.UIsEffect.Animation;

public static class UIEasing
{
    public static float SmoothStep(float value)
    {
        float t = MathHelper.Clamp(value, 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    public static float SmootherStep(float value)
    {
        float t = MathHelper.Clamp(value, 0f, 1f);
        return t * t * t * (t * (t * 6f - 15f) + 10f);
    }

    public static float EaseInCubic(float value)
    {
        float t = MathHelper.Clamp(value, 0f, 1f);
        return t * t * t;
    }

    public static float EaseOutCubic(float value)
    {
        float t = 1f - MathHelper.Clamp(value, 0f, 1f);
        return 1f - t * t * t;
    }

    public static float EaseOutQuadratic(float value)
    {
        float t = 1f - MathHelper.Clamp(value, 0f, 1f);
        return 1f - t * t;
    }

    public static float EaseOutBack(float value, float overshoot = 1.70158f)
    {
        float t = MathHelper.Clamp(value, 0f, 1f) - 1f;
        return 1f + (overshoot + 1f) * t * t * t + overshoot * t * t;
    }
}
