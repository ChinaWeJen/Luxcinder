#nullable enable

using System;

namespace Luxcinder.Functions.Features.Dialogue.UI.Typewriter;

public readonly record struct DialogueTypewriterAdvance(
    int StartTextIndex,
    int AddedTextLength,
    bool ContainsNonWhitespace);

public sealed class DialogueTypewriterSession
{
    private float _characterRemainder;
    private float _pauseRemaining;
    private int _slowCharactersRemaining;
    private DialogueTypewriterDocument _document = DialogueTypewriterDocument.Empty;
    private int _cachedLookaheadBase = -1;
    private int _cachedLookaheadCount = -1;
    private string _cachedLookaheadText = string.Empty;

    public string Text { get; private set; } = string.Empty;
    public int DisplayedTextElements { get; private set; }
    public int TotalTextElements => _document.ElementCount;
    public string VisibleText { get; private set; } = string.Empty;
    public bool IsTyping { get; private set; }
    public bool IsComplete => DisplayedTextElements >= TotalTextElements;

    public void Reset(string? text)
    {
        Text = text ?? string.Empty;
        _document = DialogueTypewriterDocument.Parse(Text);
        DisplayedTextElements = 0;
        VisibleText = string.Empty;
        IsTyping = TotalTextElements > 0;
        InvalidateLookaheadCache();
        ClearTimingState();
    }

    public void Clear() => Reset(string.Empty);

    public void Skip()
    {
        DisplayedTextElements = TotalTextElements;
        VisibleText = Text;
        IsTyping = false;
        InvalidateLookaheadCache();
        ClearTimingState();
    }

    public string GetVisibleTextWithLookahead(int additionalTextElements)
    {
        int lookahead = Math.Max(0, additionalTextElements);
        if (lookahead == 0)
            return VisibleText;
        if (_cachedLookaheadBase == DisplayedTextElements && _cachedLookaheadCount == lookahead)
            return _cachedLookaheadText;

        int elementCount = Math.Clamp(DisplayedTextElements + lookahead, 0, TotalTextElements);
        _cachedLookaheadBase = DisplayedTextElements;
        _cachedLookaheadCount = lookahead;
        _cachedLookaheadText = _document.Render(elementCount);
        return _cachedLookaheadText;
    }

    public DialogueTypewriterAdvance Update(
        float elapsedSeconds,
        float charactersPerSecond,
        DialogueTypewriterSettings settings)
    {
        if (!IsTyping || IsComplete ||
            !float.IsFinite(elapsedSeconds) || elapsedSeconds <= 0f ||
            !float.IsFinite(charactersPerSecond) || charactersPerSecond <= 0f)
            return default;

        settings ??= DialogueTypewriterSettings.Default;
        if (_pauseRemaining > 0f)
        {
            _pauseRemaining = Math.Max(0f, _pauseRemaining - elapsedSeconds);
            return default;
        }

        float speedScale = settings.EnablePunctuationPauses && _slowCharactersRemaining > 0
            ? settings.CommaSlowSpeedScale
            : 1f;
        _characterRemainder += elapsedSeconds * charactersPerSecond * speedScale;

        int startElement = DisplayedTextElements;
        bool containsNonWhitespace = false;
        while (_characterRemainder >= 1f && DisplayedTextElements < TotalTextElements)
        {
            _characterRemainder -= 1f;
            DialogueTypewriterElement element = _document.GetElement(DisplayedTextElements);
            DisplayedTextElements++;
            containsNonWhitespace |= ContainsNonWhitespace(Text, element.TextStart, element.TextEnd);

            if (settings.EnablePunctuationPauses &&
                TryGetPunctuationPauseSeconds(Text, element.TextStart, element.TextEnd, settings, out float pauseSeconds))
            {
                _pauseRemaining = pauseSeconds;
                _slowCharactersRemaining = IsComma(Text, element.TextStart, element.TextEnd)
                    ? settings.CommaSlowCharacters
                    : 0;
                _characterRemainder = 0f;
                break;
            }

            if (_slowCharactersRemaining > 0 && char.IsLetterOrDigit(Text, element.TextStart))
                _slowCharactersRemaining--;
        }

        VisibleText = _document.Render(DisplayedTextElements);
        InvalidateLookaheadCache();

        if (IsComplete)
        {
            DisplayedTextElements = TotalTextElements;
            IsTyping = false;
            ClearTimingState();
        }

        if (DisplayedTextElements == startElement)
            return default;

        int startTextIndex = _document.GetElement(startElement).SourceStart;
        int endTextIndex = _document.GetElement(DisplayedTextElements - 1).SourceEnd;
        return new DialogueTypewriterAdvance(
            startTextIndex,
            endTextIndex - startTextIndex,
            containsNonWhitespace);
    }

    private void ClearTimingState()
    {
        _characterRemainder = 0f;
        _pauseRemaining = 0f;
        _slowCharactersRemaining = 0;
    }

    private void InvalidateLookaheadCache()
    {
        _cachedLookaheadBase = -1;
        _cachedLookaheadCount = -1;
        _cachedLookaheadText = string.Empty;
    }

    private static bool IsComma(string text, int start, int end) =>
        end - start == 1 && (text[start] == '，' || text[start] == ',');

    private static bool ContainsNonWhitespace(string text, int start, int end)
    {
        for (int i = start; i < end; i++)
        {
            if (!char.IsWhiteSpace(text[i]))
                return true;
        }

        return false;
    }

    private static bool TryGetPunctuationPauseSeconds(
        string text,
        int elementStart,
        int elementEnd,
        DialogueTypewriterSettings settings,
        out float pauseSeconds)
    {
        pauseSeconds = 0f;
        if ((uint)elementStart >= (uint)text.Length || elementEnd <= elementStart || elementEnd > text.Length)
            return false;

        char c = text[elementStart];
        if (IsComma(text, elementStart, elementEnd))
        {
            pauseSeconds = settings.CommaPauseSeconds;
            return pauseSeconds > 0f;
        }

        if (elementEnd - elementStart == 1 && c == '…')
        {
            bool isEnd = elementEnd == text.Length || text[elementEnd] != '…';
            if (isEnd)
            {
                pauseSeconds = settings.EllipsisPauseSeconds;
                return pauseSeconds > 0f;
            }
        }

        if (elementEnd - elementStart != 1 || c != '.')
            return false;

        int run = 1;
        for (int i = elementStart - 1; i >= 0 && text[i] == '.'; i--)
            run++;

        bool isRunEnd = elementEnd == text.Length || text[elementEnd] != '.';
        if (!isRunEnd || run < 3)
            return false;

        pauseSeconds = settings.EllipsisPauseSeconds;
        return pauseSeconds > 0f;
    }

}
