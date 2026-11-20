using System;
using Luxcinder.Configs;

namespace Luxcinder.Content.MainDialogueSystem.UI;

/// <summary>Controls interface motion; dialogue and glyph playback keep their own real-time clock.</summary>
public readonly record struct DialogueAnimationTiming(float SpeedMultiplier, bool OverlapEntrance)
{
    public static DialogueAnimationTiming For(DialogueAnimationPreset preset) => preset switch
    {
        DialogueAnimationPreset.Soft => new(1f, false),
        DialogueAnimationPreset.Efficient => new(1.45f, true),
        _ => new(1.2f, false),
    };

    public float ScaleDelta(float elapsedSeconds) => float.IsFinite(elapsedSeconds)
        ? Math.Max(0f, elapsedSeconds) * SpeedMultiplier
        : 0f;
}
