using System;

namespace Luxcinder.Content.MainDialogueSystem.UI;

public static class DialogueTextSizing
{
    public const int FontRasterScale = 4;
    public const float BodyScale = 40f / 11f / FontRasterScale;
    public const float CaptionScale = 30f / 11f / FontRasterScale;
    public const float NameScaleMultiplier = 1.7f;
    public const float BodyScaleMultiplier = 0.8f;
    public const float NameScale = CaptionScale * NameScaleMultiplier;
    public const float UiScale = 22f / 11f / FontRasterScale;

    public static float FindPanelExtension(float maximumExtension, Func<float, bool> fits)
    {
        if (maximumExtension <= 0f || fits(0f))
            return 0f;
        if (!fits(maximumExtension))
            return maximumExtension;
        float low = 0f, high = maximumExtension;
        // Find the smallest useful extension, then snap upward to reference pixels.
        for (int i = 0; i < 10; i++)
        {
            float middle = (low + high) * 0.5f;
            if (fits(middle))
                high = middle;
            else
                low = middle;
        }
        return Math.Min(maximumExtension, MathF.Ceiling(high));
    }

    public static float Fit(float preferredScale, Func<float, bool> fits)
    {
        float minimumScale = preferredScale * 0.25f;
        float scale = preferredScale;
        while (scale > minimumScale && !fits(scale))
            scale = Math.Max(minimumScale, scale - preferredScale * 0.05f);
        return scale;
    }
}
