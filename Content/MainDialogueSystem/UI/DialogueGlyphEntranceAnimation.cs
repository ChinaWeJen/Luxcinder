using System;

namespace Luxcinder.Content.MainDialogueSystem.UI;

public readonly record struct DialogueGlyphEntranceFrame(float VerticalOffsetInLineHeights, float Alpha);

/// <summary>Tracks released text elements independently from wrapping, resizing, and draw frequency.</summary>
public sealed class DialogueGlyphEntranceAnimation
{
    public const float Duration = 0.24f;
    public const float TravelInLineHeights = 0.55f;
    private float[] _releasedAt = Array.Empty<float>();
    private float _elapsed;
    private uint _seed;
    private int _releasedCount;

    public bool IsComplete => _releasedCount == _releasedAt.Length &&
        (_releasedCount == 0 || _elapsed - _releasedAt[^1] >= Duration);

    public void Reset(int elementCount, int seed)
    {
        _releasedAt = new float[Math.Max(0, elementCount)];
        Array.Fill(_releasedAt, float.PositiveInfinity);
        _elapsed = 0f;
        _releasedCount = 0;
        _seed = unchecked((uint)seed);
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
        Array.Fill(_releasedAt, _elapsed - Duration - 0.001f);
        _releasedCount = _releasedAt.Length;
    }

    public DialogueGlyphEntranceFrame Sample(int elementIndex)
    {
        if ((uint)elementIndex >= (uint)_releasedCount)
            return default;
        float age = _elapsed - _releasedAt[elementIndex];
        float t = Math.Clamp(age / Duration, 0f, 1f);
        float remaining = 1f - t;
        float fade = Math.Clamp(t / 0.7f, 0f, 1f);
        float alpha = fade * fade * (3f - 2f * fade);
        return new DialogueGlyphEntranceFrame(Direction(elementIndex) * TravelInLineHeights *
            remaining * remaining * remaining, alpha);
    }

    private int Direction(int index)
    {
        // Hash once per element/paragraph seed so drawing never consumes game randomness.
        uint value = unchecked(_seed + (uint)index * 0x9E3779B9u);
        value ^= value >> 16;
        value = unchecked(value * 0x7FEB352Du);
        value ^= value >> 15;
        value = unchecked(value * 0x846CA68Bu);
        value ^= value >> 16;
        return (value & 1u) == 0 ? -1 : 1;
    }
}
