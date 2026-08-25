using Microsoft.Xna.Framework;

namespace Luxcinder.VFXLibrary.UIsEffect.Animation;

public sealed class UIScaleFadeSettings
{
    public float HiddenScale { get; set; } = 0.94f;
    public float VisibleScale { get; set; } = 1f;
    public float HiddenOpacity { get; set; }
    public float VisibleOpacity { get; set; } = 1f;
    public float VerticalOffsetPixels { get; set; } = 8f;

    public static UIScaleFadeSettings CreateSubtle() => new() { HiddenScale = 0.975f, VerticalOffsetPixels = 4f };
    public static UIScaleFadeSettings CreateEmphasized() => new() { HiddenScale = 0.88f, VerticalOffsetPixels = 16f };
}

public readonly struct UIScaleFadeSample
{
    public UIScaleFadeSample(float scale, float opacity, Vector2 offset)
    {
        Scale = scale;
        Opacity = opacity;
        Offset = offset;
    }

    public float Scale { get; }
    public float Opacity { get; }
    public Vector2 Offset { get; }
}

public static class UIScaleFadeTransition
{
    private static readonly UIScaleFadeSettings DefaultSettings = new();

    public static UIScaleFadeSample Sample(float progress, bool entering, UIScaleFadeSettings settings = null)
    {
        settings ??= DefaultSettings;
        float t = MathHelper.Clamp(progress, 0f, 1f);
        float eased = entering ? UIEasing.EaseOutCubic(t) : UIEasing.SmootherStep(t);
        float visible = entering ? eased : 1f - eased;
        return new UIScaleFadeSample(
            MathHelper.Lerp(settings.HiddenScale, settings.VisibleScale, visible),
            MathHelper.Lerp(settings.HiddenOpacity, settings.VisibleOpacity, visible),
            new Vector2(0f, settings.VerticalOffsetPixels * (1f - visible)));
    }
}
