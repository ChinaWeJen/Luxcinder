using System;

namespace Luxcinder.VFXLibrary.UIsEffect.Animation;

public static class UIFadeTimeline
{
    public static float GetAlpha(float age, float fadeIn, float hold, float fadeOut)
    {
        if (age < 0f)
            return 0f;

        if (fadeIn > 0f && age < fadeIn)
            return UIEasing.SmootherStep(age / fadeIn);

        float holdEnd = Math.Max(0f, fadeIn) + Math.Max(0f, hold);
        if (age <= holdEnd)
            return 1f;

        float end = holdEnd + Math.Max(0f, fadeOut);
        if (fadeOut > 0f && age < end)
            return 1f - UIEasing.SmootherStep((age - holdEnd) / fadeOut);

        return 0f;
    }
}
