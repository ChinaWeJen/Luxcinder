#nullable enable

using System;
using System.Text;

namespace Luxcinder.Content.MainDialogueSystem.UI.Typewriter;

public readonly record struct DialogueTypewriterAdvance(
    int StartTextIndex,
    int AddedTextLength,
    bool ContainsNonWhitespace);

public sealed class DialogueTypewriterSession
{
    private const double MouthOpenSeconds = 0.065d;
    private const double MouthCycleSeconds = 0.11d;
    private double _characterRemainder;
    private double _pauseRemaining;
    private double _playbackSeconds;
    private double _mouthOpenedAt = double.NegativeInfinity;
    private bool _animateMouth;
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
    public bool IsMouthOpen => _playbackSeconds - _mouthOpenedAt < MouthOpenSeconds;
    public DialoguePunctuationPlan Punctuation { get; private set; } = DialoguePunctuationPlan.Empty;

    public void Reset(string? text, bool animateMouth = true)
    {
        Text = text ?? string.Empty;
        _document = DialogueTypewriterDocument.Parse(Text);
        Punctuation = DialoguePunctuationPlan.Parse(Text, _document);
        DisplayedTextElements = 0;
        VisibleText = string.Empty;
        IsTyping = TotalTextElements > 0;
        _playbackSeconds = 0d;
        _mouthOpenedAt = double.NegativeInfinity;
        _animateMouth = animateMouth;
        InvalidateLookaheadCache();
        ClearTimingState();
    }

    public void Clear() => Reset(string.Empty);

    public void Skip()
    {
        DisplayedTextElements = TotalTextElements;
        VisibleText = Text;
        IsTyping = false;
        _mouthOpenedAt = double.NegativeInfinity;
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
        if (!float.IsFinite(elapsedSeconds) || elapsedSeconds <= 0f)
            return default;

        _playbackSeconds += elapsedSeconds;
        if (!IsTyping || IsComplete ||
            !float.IsFinite(charactersPerSecond) || charactersPerSecond <= 0f)
            return default;

        settings ??= DialogueTypewriterSettings.Default;
        double remainingSeconds = elapsedSeconds;
        int startElement = DisplayedTextElements;
        bool containsNonWhitespace = false;
        while (remainingSeconds > 0d && DisplayedTextElements < TotalTextElements)
        {
            if (_pauseRemaining > 0d)
            {
                double consumed = Math.Min(_pauseRemaining, remainingSeconds);
                _pauseRemaining -= consumed;
                remainingSeconds -= consumed;
                if (remainingSeconds <= 0d)
                    break;
            }

            double rate = charactersPerSecond * (double)Punctuation.GetSpeedScale(DisplayedTextElements, settings);
            double needed = (1d - _characterRemainder) / rate;
            if (remainingSeconds + 0.0000001d < needed)
            {
                _characterRemainder += remainingSeconds * rate;
                break;
            }
            remainingSeconds = Math.Max(0d, remainingSeconds - needed);
            _characterRemainder = 0d;
            int elementIndex = DisplayedTextElements;
            DialogueTypewriterElement element = _document.GetElement(DisplayedTextElements);
            DisplayedTextElements++;
            containsNonWhitespace |= ContainsNonWhitespace(Text, element.TextStart, element.TextEnd);
            _pauseRemaining = Punctuation.GetPauseSeconds(elementIndex, settings);

            if (_animateMouth)
            {
                // Timestamp the reveal inside this update so a slow frame does not replay stale mouth poses.
                double revealedAt = _playbackSeconds - remainingSeconds;
                if (_pauseRemaining > 0d)
                    _mouthOpenedAt = double.NegativeInfinity;
                else if (revealedAt - _mouthOpenedAt >= MouthCycleSeconds &&
                    Rune.TryGetRuneAt(Text, element.TextStart, out var rune) && Rune.IsLetterOrDigit(rune))
                    _mouthOpenedAt = revealedAt;
            }
        }

        if (DisplayedTextElements == startElement)
            return default;

        VisibleText = _document.Render(DisplayedTextElements);
        InvalidateLookaheadCache();

        if (IsComplete)
        {
            DisplayedTextElements = TotalTextElements;
            IsTyping = false;
            ClearTimingState();
        }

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
    }

    private void InvalidateLookaheadCache()
    {
        _cachedLookaheadBase = -1;
        _cachedLookaheadCount = -1;
        _cachedLookaheadText = string.Empty;
    }

    private static bool ContainsNonWhitespace(string text, int start, int end)
    {
        for (int i = start; i < end; i++)
        {
            if (!char.IsWhiteSpace(text[i]))
                return true;
        }

        return false;
    }

}
