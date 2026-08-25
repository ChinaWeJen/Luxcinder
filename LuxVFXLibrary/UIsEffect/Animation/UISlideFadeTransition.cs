using Microsoft.Xna.Framework;

namespace Luxcinder.VFXLibrary.UIsEffect.Animation;

public readonly struct UISlideFadeSample
{
    public UISlideFadeSample(float position, float opacity)
    {
        Position = position;
        Opacity = opacity;
    }

    public float Position { get; }
    public float Opacity { get; }
}

public static class UISlideFadeTransition
{
    public static UISlideFadeSample Enter(float offscreenPosition, float targetPosition, float progress)
    {
        float t = MathHelper.Clamp(progress, 0f, 1f);
        return new UISlideFadeSample(
            MathHelper.Lerp(offscreenPosition, targetPosition, UIEasing.EaseOutCubic(t)),
            UIEasing.SmootherStep(MathHelper.Clamp(t * 1.08f, 0f, 1f)));
    }

    public static UISlideFadeSample Exit(float targetPosition, float offscreenPosition, float progress)
    {
        float t = MathHelper.Clamp(progress, 0f, 1f);
        return new UISlideFadeSample(
            MathHelper.Lerp(targetPosition, offscreenPosition, UIEasing.EaseInCubic(t)),
            1f - UIEasing.SmootherStep(t));
    }
}
