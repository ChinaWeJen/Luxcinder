using System;
using Vector2 = System.Numerics.Vector2;

namespace Luxcinder.Content.MainDialogueSystem.UI;

/// <summary>A bounded rubber pull followed by a small, frame-rate-independent spring return.</summary>
public sealed class DialogueElasticDrag
{
    private const float Frequency = 13f;
    private const float Damping = 0.72f;
    private Vector2 _velocity;
    private Vector2 _virtualStart;
    private float _limit;
    public Vector2 Offset { get; private set; }
    public bool IsHeld { get; private set; }

    public void Begin(float maximumDisplacement)
    {
        _limit = float.IsFinite(maximumDisplacement) ? Math.Max(1f, maximumDisplacement) : 1f;
        float length = Offset.Length();
        if (length > _limit)
            Offset *= _limit / length;
        // Invert the resistance curve so grabbing a returning panel never changes its position.
        float ratio = Math.Clamp(length / _limit, 0f, 1f);
        _virtualStart = length > 0.001f
            ? Vector2.Normalize(Offset) * (_limit * 4f * (1f - MathF.Cbrt(1f - ratio)))
            : Vector2.Zero;
        _velocity = Vector2.Zero;
        IsHeld = true;
    }

    public void Pull(float deltaX, float deltaY)
    {
        if (!IsHeld || !float.IsFinite(deltaX) || !float.IsFinite(deltaY))
            return;
        Vector2 raw = _virtualStart + new Vector2(deltaX, deltaY);
        float distance = raw.Length();
        float t = Math.Clamp(distance / (_limit * 4f), 0f, 1f);
        float resistance = 1f - MathF.Pow(1f - t, 3f);
        Offset = distance > 0.001f ? raw / distance * (_limit * resistance) : Vector2.Zero;
    }

    public void Release() => IsHeld = false;

    public void Update(float elapsedSeconds)
    {
        if (IsHeld || !float.IsFinite(elapsedSeconds) || elapsedSeconds <= 0f)
            return;
        float decayRate = Frequency * Damping;
        float dampedFrequency = Frequency * MathF.Sqrt(1f - Damping * Damping);
        float phase = dampedFrequency * elapsedSeconds;
        float decay = MathF.Exp(-decayRate * elapsedSeconds);
        float cosine = MathF.Cos(phase), sine = MathF.Sin(phase);
        Vector2 position = Offset;
        Offset = decay * (position * cosine + (_velocity + decayRate * position) / dampedFrequency * sine);
        _velocity = decay * (_velocity * cosine -
            (decayRate * _velocity + Frequency * Frequency * position) / dampedFrequency * sine);
        if (Offset.LengthSquared() < 0.0001f && _velocity.LengthSquared() < 0.0001f)
            Offset = _velocity = Vector2.Zero;
    }

    public void Reset()
    {
        Offset = _velocity = _virtualStart = Vector2.Zero;
        IsHeld = false;
    }
}
