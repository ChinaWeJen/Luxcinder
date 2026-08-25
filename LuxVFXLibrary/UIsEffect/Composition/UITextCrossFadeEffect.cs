using System;
using Luxcinder.VFXLibrary.UIsEffect.Animation;

namespace Luxcinder.VFXLibrary.UIsEffect.Composition;

public sealed class UITextCrossFadeEffect
{
    private float _elapsed;
    private float _fadeOutDuration;
    private float _fadeInDuration;

    public string PreviousText { get; private set; }
    public bool IsActive => !string.IsNullOrEmpty(PreviousText) && (_fadeOutDuration > 0f || _fadeInDuration > 0f);

    public void Begin(string previousText, float fadeOutDuration, float fadeInDuration)
    {
        PreviousText = previousText;
        _elapsed = 0f;
        _fadeOutDuration = Math.Max(0f, fadeOutDuration);
        _fadeInDuration = Math.Max(0f, fadeInDuration);
    }

    public void Update(float elapsedSeconds)
    {
        if (IsActive)
            _elapsed += Math.Max(0f, elapsedSeconds);
    }

    public void GetOpacity(out float previous, out float current)
    {
        previous = _fadeOutDuration <= 0f
            ? 0f
            : 1f - UIEasing.SmootherStep(_elapsed / _fadeOutDuration);
        current = _fadeInDuration <= 0f
            ? 1f
            : UIEasing.SmootherStep(_elapsed / _fadeInDuration);

        if (previous <= 0.001f && current >= 0.999f)
            Clear();
    }

    public void Clear()
    {
        PreviousText = null;
        _elapsed = 0f;
        _fadeOutDuration = 0f;
        _fadeInDuration = 0f;
    }
}
