using System;
using Microsoft.Xna.Framework;

namespace Luxcinder.VFXLibrary.UIsEffect.Animation;

public sealed class UIErrorShakeSettings
{
    public float Duration { get; set; } = 0.38f;
    public float HorizontalAmplitude { get; set; } = 7f;
    public float VerticalAmplitude { get; set; } = 0.8f;
    public float Oscillations { get; set; } = 3.5f;

    public static UIErrorShakeSettings CreateSubtle() => new() { HorizontalAmplitude = 3f, VerticalAmplitude = 0f, Oscillations = 2.5f };
    public static UIErrorShakeSettings CreateEmphasized() => new() { Duration = 0.48f, HorizontalAmplitude = 11f, VerticalAmplitude = 1.5f, Oscillations = 4.5f };
}

public static class UIErrorShakeAnimation
{
    private static readonly UIErrorShakeSettings DefaultSettings = new();

    public static Vector2 Sample(float elapsedSeconds, UIErrorShakeSettings settings = null)
    {
        settings ??= DefaultSettings;
        float duration = Math.Max(0.001f, settings.Duration);
        float t = MathHelper.Clamp(elapsedSeconds / duration, 0f, 1f);
        float envelope = 1f - UIEasing.SmootherStep(t);
        float phase = t * MathHelper.TwoPi * Math.Max(0f, settings.Oscillations);
        return new Vector2(
            MathF.Sin(phase) * settings.HorizontalAmplitude,
            MathF.Sin(phase * 0.73f + 1.1f) * settings.VerticalAmplitude) * envelope;
    }
}
