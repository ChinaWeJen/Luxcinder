using System;

namespace Luxcinder.Content.MainDialogueSystem.UI;

public readonly record struct DialogueFloatOffset(int X, int Y);

public readonly record struct DialogueIdleFrame(DialogueFloatOffset Avatar, DialogueFloatOffset Panel, float PanelRotation,
    DialogueFloatOffset Nameplate, float NameplateRotation);

public static class DialogueIdleAnimation
{
    public const float BreathPeriod = 6.4f;
    public const float BlendDuration = 1.2f;
    public const float MaximumPanelRotation = 0.48f * MathF.PI / 180f;
    public const float MaximumNameplateRotation = 0.85f * MathF.PI / 180f;

    public static DialogueIdleFrame Sample(float elapsedSeconds)
    {
        float elapsed = Sanitize(elapsedSeconds);
        float gain = FadeIn(elapsed);
        float horizontalPhase = elapsed * MathF.Tau / 8.6f + 0.25f;
        float breathPhase = elapsed * MathF.Tau / BreathPeriod;
        float horizontal = MathF.Sin(horizontalPhase);
        float breath = MathF.Sin(breathPhase);
        // Squared harmonics make right/up excursions smaller without discontinuous velocities.
        var avatar = new DialogueFloatOffset(
            Pixel((3f * horizontal - 2f * horizontal * horizontal) * gain),
            Pixel((3.8f * breath + 2.2f * breath * breath) * gain));
        float panelX = 3.4f * horizontal - 0.8f * horizontal * horizontal;
        float panelY = 4.2f * breath + breath * breath;
        var panel = new DialogueFloatOffset(
            Pixel(panelX * gain), Pixel(panelY * gain));
        var nameplate = new DialogueFloatOffset(
            Pixel((panelX + 0.6f * MathF.Sin(horizontalPhase + 0.3f)) * gain),
            Pixel((panelY + 0.8f * MathF.Sin(breathPhase + 0.35f)) * gain));
        float rotation = MaximumPanelRotation * MathF.Sin(breathPhase + 0.15f) * gain;
        // Opposite signs keep the visible text moving together despite the opposite hinge positions.
        float nameRotation = -MaximumNameplateRotation * MathF.Sin(breathPhase - 0.18f) * gain;
        return new DialogueIdleFrame(avatar, panel, rotation, nameplate, nameRotation);
    }

    public static DialogueFloatOffset SampleOption(float elapsedSeconds, int index, float settledSeconds)
    {
        float elapsed = Sanitize(elapsedSeconds);
        DialogueFloatOffset panel = Sample(elapsed).Panel;
        float gain = FadeIn(Sanitize(settledSeconds));
        float phase = Math.Max(0, index) * 0.22f;
        return new DialogueFloatOffset(
            panel.X + Pixel(1.2f * MathF.Sin(elapsed * MathF.Tau / 8.6f + phase + 0.25f) * gain),
            panel.Y + Pixel(1.6f * MathF.Sin(elapsed * MathF.Tau / BreathPeriod + phase - 0.15f) * gain));
    }

    private static float FadeIn(float elapsed)
    {
        float t = Math.Clamp(elapsed / BlendDuration, 0f, 1f);
        return t * t * t * (t * (t * 6f - 15f) + 10f);
    }

    private static int Pixel(float value) => (int)MathF.Round(value);
    private static float Sanitize(float value) => float.IsFinite(value) ? Math.Max(0f, value) : 0f;
}
