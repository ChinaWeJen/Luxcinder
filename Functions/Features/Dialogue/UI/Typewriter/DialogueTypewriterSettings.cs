#nullable enable

using System;

namespace Luxcinder.Functions.Features.Dialogue.UI.Typewriter;

public sealed class DialogueTypewriterSettings
{
    public static DialogueTypewriterSettings Default { get; } = new();

    public Func<float>? SpeedMultiplierProvider { get; }
    public float SpeedScale { get; }
    public bool EnablePunctuationPauses { get; }
    public float CommaPauseSeconds { get; }
    public float EllipsisPauseSeconds { get; }
    public int CommaSlowCharacters { get; }
    public float CommaSlowSpeedScale { get; }

    public DialogueTypewriterSettings(
        Func<float>? speedMultiplierProvider = null,
        float speedScale = 1f,
        bool enablePunctuationPauses = false,
        float commaPauseSeconds = 0f,
        float ellipsisPauseSeconds = 0f,
        int commaSlowCharacters = 0,
        float commaSlowSpeedScale = 1f)
    {
        SpeedMultiplierProvider = speedMultiplierProvider;
        SpeedScale = Math.Max(0.01f, speedScale);
        EnablePunctuationPauses = enablePunctuationPauses;
        CommaPauseSeconds = Math.Max(0f, commaPauseSeconds);
        EllipsisPauseSeconds = Math.Max(0f, ellipsisPauseSeconds);
        CommaSlowCharacters = Math.Max(0, commaSlowCharacters);
        CommaSlowSpeedScale = Math.Clamp(commaSlowSpeedScale, 0.01f, 1f);
    }

    public float ResolveSpeedMultiplier()
    {
        float multiplier = SpeedMultiplierProvider?.Invoke() ?? 1f;
        return float.IsFinite(multiplier) ? Math.Clamp(multiplier, 0.05f, 10f) : 1f;
    }
}
