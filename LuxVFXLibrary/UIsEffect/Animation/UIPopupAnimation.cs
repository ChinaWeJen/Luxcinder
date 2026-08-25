using System;
using Microsoft.Xna.Framework;

namespace Luxcinder.VFXLibrary.UIsEffect.Animation;

public sealed class UIPopupAnimationSettings
{
    public float PopDuration { get; set; } = 0.2f;
    public float BouncePixels { get; set; } = 8f;
    public float DriftPixels { get; set; } = 4f;
    public float ScaleAmount { get; set; } = 0.06f;
    public float WobblePixels { get; set; }
    public float WobbleSpeed { get; set; } = 3.2f;
    public float WobblePhase { get; set; } = 0.15f;

    public static UIPopupAnimationSettings CreateSubtle() => new()
    {
        BouncePixels = 4f,
        DriftPixels = 3f,
        ScaleAmount = 0.035f
    };

    public static UIPopupAnimationSettings CreateEmphasized() => new()
    {
        PopDuration = 0.24f,
        BouncePixels = 12f,
        DriftPixels = 7f,
        ScaleAmount = 0.1f,
        WobblePixels = 2f
    };
}

public readonly struct UIPopupAnimationSample
{
    public UIPopupAnimationSample(Vector2 offset, float scaleMultiplier)
    {
        Offset = offset;
        ScaleMultiplier = scaleMultiplier;
    }

    public Vector2 Offset { get; }
    public float ScaleMultiplier { get; }
}

public static class UIPopupAnimation
{
    public static UIPopupAnimationSample Sample(float age, float totalDuration, UIPopupAnimationSettings settings)
    {
        if (settings == null)
            return new UIPopupAnimationSample(Vector2.Zero, 1f);

        float life = MathHelper.Clamp(age / Math.Max(0.001f, totalDuration), 0f, 1f);
        float pop = MathHelper.Clamp(age / Math.Max(0.001f, settings.PopDuration), 0f, 1f);
        float easedPop = UIEasing.SmootherStep(pop);
        float arc = MathF.Sin(easedPop * MathF.PI);
        float x = MathF.Sin((age + settings.WobblePhase) * settings.WobbleSpeed) * (1f - life) * settings.WobblePixels;
        float y = -arc * settings.BouncePixels - life * settings.DriftPixels;
        return new UIPopupAnimationSample(new Vector2(x, y), 1f + arc * settings.ScaleAmount);
    }
}
