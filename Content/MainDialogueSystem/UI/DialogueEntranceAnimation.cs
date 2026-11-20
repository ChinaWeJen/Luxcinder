using System;

namespace Luxcinder.Content.MainDialogueSystem.UI;

public readonly record struct DialogueEntranceFrame(
    float AvatarProgress,
    float AvatarOffsetX,
    float AvatarAlpha,
    float PanelProgress,
    float PanelRotation,
    float PanelAlpha,
    float NameplateProgress,
    float NameplateRotation,
    float NameplateAlpha,
    float FrameProgress,
    float FrameOffsetX,
    float FrameAlpha,
    float NameplateOffsetX,
    float NameplateOffsetY,
    bool IsComplete);

public readonly record struct NameplateBreathFrame(
    int WidthDeltaPixels,
    int HeightDeltaPixels,
    int VerticalOffsetPixels);

public static class DialogueEntranceAnimation
{
    public const float FrameDuration = 0.38f;
    public const float AvatarDuration = 0.38f;
    public const float AvatarStartTime = FrameDuration;
    public const float PanelStartTime = AvatarStartTime + AvatarDuration;
    public const float PanelDuration = 0.44f;
    public const float NameplateStartProgress = 0.85f;
    public const float NameplateDuration = 0.52f;
    public const float NameplateBreathPeriod = DialogueIdleAnimation.BreathPeriod;
    public static float Duration => TotalDuration;

    private const float FrameSlidePixels = 54f;
    private const float AvatarSlidePixels = 28f;
    private const float EfficientAvatarStartTime = 0.16f;
    private const float EfficientPanelStartTime = 0.34f;
    private const float EfficientNameplateStartProgress = 0.65f;
    private const float PanelStartAngle = 10f * MathF.PI / 180f;
    private const float NameplateStartAngle = 6f * MathF.PI / 180f;
    private const float BackOvershoot = 2.7f;
    private const float NameplateBreathWidthRangePixels = 1.25f;
    private const float NameplateBreathRangePixels = 2f;

    public static readonly float NameplateStartTime = PanelStartTime + PanelDuration * NameplateStartProgress;
    private static readonly float TotalDuration = NameplateStartTime + NameplateDuration;

    public static float GetDuration(bool overlapEntrance) => overlapEntrance
        ? EfficientPanelStartTime + PanelDuration * EfficientNameplateStartProgress + NameplateDuration
        : Duration;

    public static DialogueEntranceFrame Sample(float elapsedSeconds, bool overlapEntrance = false)
    {
        float elapsed = float.IsFinite(elapsedSeconds) ? Math.Max(0f, elapsedSeconds) : 0f;
        float avatarStart = overlapEntrance ? EfficientAvatarStartTime : AvatarStartTime;
        float panelStart = overlapEntrance ? EfficientPanelStartTime : PanelStartTime;
        float nameplateStart = overlapEntrance
            ? panelStart + PanelDuration * EfficientNameplateStartProgress
            : NameplateStartTime;
        float frameProgress = Clamp01(elapsed / FrameDuration);
        float frameTravel = EaseOutBack(frameProgress, 2.6f);
        float avatar = Clamp01((elapsed - avatarStart) / AvatarDuration);
        float avatarEase = SmootherStep(avatar);
        float avatarTravel = EaseOutBack(avatar, 2.2f);
        float panel = EaseOutBack((elapsed - panelStart) / PanelDuration, BackOvershoot);
        float nameplateProgress = Clamp01((elapsed - nameplateStart) / NameplateDuration);
        float nameplateTravel = EaseOutBack(nameplateProgress, 2.4f);
        float nameplateRotation = EaseOutBack(nameplateProgress, 1.2f);
        float upwardArc = 16f * MathF.Sin(MathF.PI * nameplateProgress);

        return new DialogueEntranceFrame(
            AvatarProgress: avatar,
            AvatarOffsetX: -AvatarSlidePixels * (1f - avatarTravel),
            AvatarAlpha: avatarEase,
            PanelProgress: Clamp01((elapsed - panelStart) / PanelDuration),
            PanelRotation: PanelStartAngle * (1f - panel),
            PanelAlpha: EaseOutCubic((elapsed - panelStart) / 0.14f),
            NameplateProgress: nameplateProgress,
            NameplateRotation: NameplateStartAngle * (1f - nameplateRotation),
            NameplateAlpha: SmootherStep((elapsed - nameplateStart) / 0.22f),
            FrameProgress: frameProgress,
            FrameOffsetX: -FrameSlidePixels * (1f - frameTravel),
            FrameAlpha: SmootherStep(frameProgress),
            NameplateOffsetX: -6f * (1f - nameplateTravel),
            NameplateOffsetY: 64f * (1f - nameplateTravel) - upwardArc,
            IsComplete: elapsed >= GetDuration(overlapEntrance));
    }

    public static NameplateBreathFrame SampleNameplateBreath(float elapsedSeconds)
    {
        float elapsed = float.IsFinite(elapsedSeconds) ? Math.Max(0f, elapsedSeconds) : 0f;
        float phase = elapsed * (MathF.Tau / NameplateBreathPeriod);
        float gain = SmootherStep(elapsed / DialogueIdleAnimation.BlendDuration);
        float breath = MathF.Sin(phase) * gain;
        int widthDelta = (int)MathF.Round(NameplateBreathWidthRangePixels * breath);
        int heightDelta = (int)MathF.Round(NameplateBreathRangePixels * breath);
        int verticalOffset = (int)MathF.Round(-0.5f * (breath + 1f) * gain);
        return new NameplateBreathFrame(widthDelta, heightDelta, verticalOffset);
    }

    private static float EaseOutCubic(float value)
    {
        float t = 1f - Clamp01(value);
        return 1f - t * t * t;
    }

    private static float EaseOutBack(float value, float overshoot)
    {
        float t = Clamp01(value) - 1f;
        return 1f + (overshoot + 1f) * t * t * t + overshoot * t * t;
    }

    private static float SmootherStep(float value)
    {
        float t = Clamp01(value);
        return t * t * t * (t * (t * 6f - 15f) + 10f);
    }

    private static float Clamp01(float value) => Math.Clamp(value, 0f, 1f);
}
