using Microsoft.Xna.Framework;

namespace Luxcinder.VFXLibrary.UIsEffect.Animation;

public sealed class UIHoverPressAnimation
{
    public float HoverResponse { get; set; } = 14f;
    public float PressResponse { get; set; } = 24f;
    public float HoverScale { get; set; } = 1.04f;
    public float PressScale { get; set; } = 0.96f;
    public float HoverLiftPixels { get; set; }
    public float HoverBrightness { get; set; }

    public float HoverProgress { get; private set; }
    public float PressProgress { get; private set; }

    public void Update(bool hovered, bool pressed, float elapsedSeconds)
    {
        HoverProgress = UIExponentialApproach.Update(HoverProgress, hovered ? 1f : 0f, HoverResponse, elapsedSeconds);
        PressProgress = UIExponentialApproach.Update(PressProgress, pressed ? 1f : 0f, PressResponse, elapsedSeconds);
    }

    public float GetScale()
    {
        float hoverScale = MathHelper.Lerp(1f, HoverScale, HoverProgress);
        return MathHelper.Lerp(hoverScale, PressScale, PressProgress);
    }

    public float GetOffsetY() => -HoverLiftPixels * HoverProgress;

    public float GetBrightness() => 1f + HoverBrightness * HoverProgress;

    public static UIHoverPressAnimation CreateSubtle() => new()
    {
        HoverScale = 1.02f,
        PressScale = 0.98f,
        HoverResponse = 12f,
        PressResponse = 20f
    };

    public static UIHoverPressAnimation CreateEmphasized() => new()
    {
        HoverScale = 1.07f,
        PressScale = 0.93f,
        HoverResponse = 18f,
        PressResponse = 32f,
        HoverLiftPixels = 2f,
        HoverBrightness = 0.08f
    };

    public void Reset()
    {
        HoverProgress = 0f;
        PressProgress = 0f;
    }
}
