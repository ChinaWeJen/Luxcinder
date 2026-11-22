using System;

namespace Luxcinder.Content.MainDialogueSystem.UI;

public readonly record struct DialogueExitFrame(float OptionsProgress, float OptionsAlpha, float PanelsProgress,
    float AvatarProgress, float AvatarOffsetInWidths, float AvatarAlpha, bool IsComplete);

/// <summary>Retracts all choices together, then the panels, then the shared portrait/frame group.</summary>
public static class DialogueExitAnimation
{
    public const float OptionsDuration = 0.28f;
    public const float PanelsDuration = 0.40f;
    public const float AvatarDuration = 0.34f;
    public static float Duration(bool hasOptions) => (hasOptions ? OptionsDuration : 0f) + PanelsDuration + AvatarDuration;

    public static DialogueExitFrame Sample(float elapsedSeconds, bool hasOptions)
    {
        float elapsed = float.IsFinite(elapsedSeconds) ? Math.Max(0f, elapsedSeconds) : 0f;
        float optionsEnd = hasOptions ? OptionsDuration : 0f;
        float options = hasOptions ? Ease(elapsed / OptionsDuration) : 1f;
        float panels = Ease((elapsed - optionsEnd) / PanelsDuration);
        float avatar = Ease((elapsed - optionsEnd - PanelsDuration) / AvatarDuration);
        return new DialogueExitFrame(options, 1f - Ease((options - 0.8f) / 0.2f), panels, avatar,
            -0.42f * avatar, 1f - avatar, elapsed >= Duration(hasOptions));
    }

    public static DialogueCompositionRect RetractOption(DialogueCompositionRect start, DialogueCompositionRect hiddenSlot,
        float progress) => start with
    {
        X = MathF.Round(start.X + (hiddenSlot.X - start.X) * progress),
        Y = MathF.Round(start.Y + (hiddenSlot.Y - start.Y) * progress),
    };

    public static float RetractDistance(DialogueCompositionRect bounds, float pivotX, float pivotY,
        float rotation, float clipLeft)
    {
        float cosine = MathF.Cos(rotation), sine = MathF.Sin(rotation);
        float right = Math.Max(Math.Max(RotatedX(bounds.X, bounds.Y), RotatedX(bounds.Right, bounds.Y)),
            Math.Max(RotatedX(bounds.X, bounds.Bottom), RotatedX(bounds.Right, bounds.Bottom)));
        return Math.Max(0f, right - clipLeft + 2f);

        float RotatedX(float x, float y) => pivotX + (x - pivotX) * cosine - (y - pivotY) * sine;
    }

    private static float Ease(float value)
    {
        float t = Math.Clamp(value, 0f, 1f);
        return Math.Clamp(t * t * t * (t * (t * 6f - 15f) + 10f), 0f, 1f);
    }
}
