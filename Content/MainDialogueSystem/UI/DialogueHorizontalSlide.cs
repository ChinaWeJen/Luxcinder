using System;

namespace Luxcinder.Content.MainDialogueSystem.UI;

/// <summary>A critically damped translation that can change direction without resetting its velocity.</summary>
public sealed class DialogueHorizontalSlide
{
    private const float Response = 12f;
    public float Offset { get; private set; }
    private float _velocity;

    public void Reset()
    {
        Offset = _velocity = 0f;
    }

    public void Update(float target, float elapsedSeconds)
    {
        if (!float.IsFinite(target) || !float.IsFinite(elapsedSeconds) || elapsedSeconds <= 0f)
            return;
        float displacement = Offset - target;
        float coefficient = _velocity + Response * displacement;
        float decay = MathF.Exp(-Response * elapsedSeconds);
        Offset = target + (displacement + coefficient * elapsedSeconds) * decay;
        _velocity = (_velocity - Response * coefficient * elapsedSeconds) * decay;
        if (MathF.Abs(Offset - target) < 0.01f && MathF.Abs(_velocity) < 0.01f)
        {
            Offset = target;
            _velocity = 0f;
        }
    }

    public static float GetTargetOffset(DialogueCompositionRect dialogue, DialogueCompositionRect popup,
        float viewportWidth)
    {
        if (popup.Width <= 0f || popup.Height <= 0f || popup.X + popup.Width * 0.5f >= viewportWidth * 0.5f)
            return 0f;
        float gap = viewportWidth * (24f / 1920f);
        float desired = Math.Max(0f, popup.Right + gap - dialogue.X);
        float available = Math.Max(0f, viewportWidth * 0.98f - dialogue.Right - gap);
        return Math.Min(desired, available);
    }
}
