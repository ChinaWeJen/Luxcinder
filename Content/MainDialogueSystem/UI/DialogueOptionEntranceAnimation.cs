using System;

namespace Luxcinder.Content.MainDialogueSystem.UI;

public readonly record struct DialogueOptionEntranceFrame(
    float HorizontalOffsetInWidths, float StackDepth, float Alpha, bool HasStarted, bool CanInteract);

/// <summary>Choices share one exit. Each new choice pushes the earlier choices up and right.</summary>
public static class DialogueOptionEntranceAnimation
{
    public const float EnterDuration = 0.32f;
    public const float SpawnInterval = 0.28f;
    public const float PushDuration = 0.26f;
    public const float ExtractDistanceInWidths = 1.05f;

    public static float Duration(int count) => count <= 0 ? 0f : (count - 1) * SpawnInterval + EnterDuration;

    public static DialogueOptionEntranceFrame Sample(float elapsedSeconds, int index, int count)
    {
        float elapsed = float.IsFinite(elapsedSeconds) ? Math.Max(0f, elapsedSeconds) : 0f;
        float age = elapsed - Math.Max(0, index) * SpawnInterval;
        float enter = EaseOutCubic(age / EnterDuration);
        float depth = 0f;
        for (int next = index + 1; next < count; next++)
            depth += EaseOutBack((elapsed - next * SpawnInterval) / PushDuration);

        return new DialogueOptionEntranceFrame(
            -ExtractDistanceInWidths * (1f - enter), depth, EaseOutCubic(age / 0.10f),
            age >= 0f, elapsed >= Duration(count));
    }

    private static float EaseOutCubic(float value)
    {
        float t = 1f - Math.Clamp(value, 0f, 1f);
        return 1f - t * t * t;
    }

    private static float EaseOutBack(float value)
    {
        float t = Math.Clamp(value, 0f, 1f) - 1f;
        const float overshoot = 1.2f;
        return 1f + (overshoot + 1f) * t * t * t + overshoot * t * t;
    }
}
