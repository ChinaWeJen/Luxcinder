using System;

namespace Luxcinder.VFXLibrary.UIsEffect.Animation;

public static class UITextRevealAnimation
{
    public static int GetVisibleCharacterCount(
        string text,
        float elapsedSeconds,
        float charactersPerSecond,
        float punctuationPauseSeconds = 0.08f)
    {
        if (string.IsNullOrEmpty(text) || elapsedSeconds <= 0f || charactersPerSecond <= 0f)
            return 0;

        float characterDuration = 1f / charactersPerSecond;
        float consumed = 0f;
        for (int index = 0; index < text.Length; index++)
        {
            consumed += characterDuration;
            if (IsPauseCharacter(text[index]))
                consumed += Math.Max(0f, punctuationPauseSeconds);

            if (consumed > elapsedSeconds)
                return index;
        }

        return text.Length;
    }

    private static bool IsPauseCharacter(char value)
        => value is '.' or ',' or '!' or '?' or ';' or ':' or '。' or '，' or '！' or '？' or '；' or '：';
}
