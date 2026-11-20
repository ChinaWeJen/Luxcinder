using System;
using Luxcinder.Content.MainDialogueSystem.UI.Typewriter;

namespace Luxcinder.Content.MainDialogueSystem.UI;

public readonly record struct DialoguePunctuationOffset(float XInLineHeights, float YInLineHeights);

/// <summary>Runs punctuation emphasis after its mark is revealed without delaying dialogue completion.</summary>
public sealed class DialoguePunctuationMotion
{
    private DialoguePunctuationPlan _plan = DialoguePunctuationPlan.Empty;
    private float[] _releasedAt = Array.Empty<float>();
    private int _releasedCount;
    private float _elapsed;

    public void Reset(DialoguePunctuationPlan plan)
    {
        _plan = plan;
        _releasedAt = new float[plan.ElementCount];
        Array.Fill(_releasedAt, float.PositiveInfinity);
        _releasedCount = 0;
        _elapsed = 0f;
    }

    public void Update(float elapsedSeconds, int releasedCount)
    {
        if (!float.IsFinite(elapsedSeconds) || elapsedSeconds <= 0f)
            return;
        _elapsed += elapsedSeconds;
        int count = Math.Clamp(releasedCount, _releasedCount, _releasedAt.Length);
        while (_releasedCount < count)
            _releasedAt[_releasedCount++] = _elapsed;
    }

    public void Complete()
    {
        while (_releasedCount < _releasedAt.Length)
            _releasedAt[_releasedCount++] = _elapsed;
    }

    public DialoguePunctuationOffset Sample(int index)
    {
        if ((uint)index >= (uint)_releasedCount)
            return default;
        var glyph = _plan.GetGlyph(index);
        float x = 0f, y = 0f;
        if (glyph.ShakeCount > 0 && glyph.ShakeTrigger < _releasedCount)
        {
            float age = _elapsed - _releasedAt[glyph.ShakeTrigger];
            float gain = FadeIn(age / 0.18f);
            if (glyph.ShakeCount < 3)
            {
                float phase = age * MathF.Tau * 9f + index * 1.618f;
                float amplitude = (glyph.ShakeCount == 1 ? 0.030f : 0.042f) * gain;
                x += amplitude * (0.72f * MathF.Sin(phase) + 0.28f * MathF.Sin(phase * 1.71f));
                y += amplitude * 0.62f * MathF.Sin(phase * 0.83f + 1.2f);
            }
            else
            {
                float phase = age * MathF.Tau * 7f - glyph.ShakeOrder * 0.58f;
                float wave = 0.55f + 0.45f * MathF.Sin(age * MathF.Tau * 1.65f - glyph.ShakeOrder * 0.48f);
                x += 0.015f * gain * MathF.Sin(phase);
                y += 0.044f * gain * wave * MathF.Sin(phase);
            }
        }
        if (glyph.FloatCount > 0 && glyph.FloatTrigger < _releasedCount)
        {
            float age = _elapsed - _releasedAt[glyph.FloatTrigger];
            float amplitude = 0.032f * FadeIn(age / 0.35f);
            float phase = age * MathF.Tau / 2.8f - glyph.FloatOrder * 0.28f;
            x += amplitude * 0.35f * MathF.Sin(phase * 0.75f);
            y += amplitude * MathF.Sin(phase);
        }
        return new DialoguePunctuationOffset(x, y);
    }

    private static float FadeIn(float value)
    {
        float t = Math.Clamp(value, 0f, 1f);
        return t * t * (3f - 2f * t);
    }
}
