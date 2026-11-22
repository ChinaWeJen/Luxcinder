using System;
using System.Collections.Generic;

namespace Luxcinder.Content.MainDialogueSystem.UI.Typewriter;

public readonly record struct DialogueGlyphPunctuation(int ShakeCount, int ShakeTrigger, int ShakeOrder,
    int FloatCount, int FloatTrigger, int FloatOrder);

/// <summary>Analyzes visible graphemes once, independently of markup, wrapping and presentation speed.</summary>
public sealed class DialoguePunctuationPlan
{
    private readonly char[] _marks;
    private readonly bool[] _commas;
    private readonly int[] _afterComma;
    private readonly int[] _beforePeriod;
    private readonly DialogueGlyphPunctuation[] _glyphs;
    public int ElementCount => _marks.Length;
    public static DialoguePunctuationPlan Empty { get; } = Parse("");

    private DialoguePunctuationPlan(int count)
    {
        _marks = new char[count];
        _commas = new bool[count];
        _afterComma = new int[count];
        _beforePeriod = new int[count];
        _glyphs = new DialogueGlyphPunctuation[count];
    }

    public static DialoguePunctuationPlan Parse(string text) => Parse(text, DialogueTypewriterDocument.Parse(text));

    internal static DialoguePunctuationPlan Parse(string text, DialogueTypewriterDocument document)
    {
        var plan = new DialoguePunctuationPlan(document.ElementCount);
        var content = new bool[document.ElementCount];
        var visible = new bool[document.ElementCount];
        for (int i = 0; i < document.ElementCount; i++)
        {
            var element = document.GetElement(i);
            string token = text[element.TextStart..element.TextEnd];
            if (token.Length == 1)
                plan._marks[i] = token[0];
            visible[i] = !string.IsNullOrWhiteSpace(token) && token[0] != '[';
            content[i] = visible[i] &&
                !char.IsPunctuation(token[0]) && !char.IsControl(token[0]);
        }

        int commaDistance = 0;
        bool afterComma = false;
        for (int i = 0; i < document.ElementCount; i++)
        {
            char mark = plan._marks[i];
            bool numericSeparator = i > 0 && i + 1 < document.ElementCount &&
                char.IsDigit(plan._marks[i - 1]) && char.IsDigit(plan._marks[i + 1]);
            plan._commas[i] = mark is '，' or ',' && !numericSeparator;
            if (plan._commas[i])
            {
                afterComma = true;
                commaDistance = 0;
            }
            else if (plan.IsTerminal(i) || mark is ';' or '；')
                afterComma = false;
            else if (afterComma && content[i])
                plan._afterComma[i] = ++commaDistance;

            if (mark == '。' || mark == '.' && !numericSeparator &&
                (i == 0 || plan._marks[i - 1] != '.') &&
                (i + 1 == document.ElementCount || plan._marks[i + 1] != '.'))
            {
                int distance = 0;
                for (int j = i - 1; j >= 0; j--)
                {
                    if (plan.IsTerminal(j) || plan._marks[j] is ',' or '，' or ';' or '；')
                        break;
                    if (content[j])
                        plan._beforePeriod[j] = ++distance;
                }
            }
        }

        for (int i = 0; i < document.ElementCount; i++)
        {
            bool shake = plan._marks[i] is '!' or '！';
            bool floating = plan._marks[i] is '?' or '？';
            if (!shake && !floating)
                continue;
            int end = i + 1;
            while (end < document.ElementCount && (shake
                ? plan._marks[end] is '!' or '！'
                : plan._marks[end] is '?' or '？'))
                end++;
            int count = Math.Min(end - i, shake ? 3 : 2);
            bool wholeSentence = shake ? count >= 3 : count >= 2;
            int remaining = wholeSentence ? int.MaxValue : shake ? count == 2 ? 8 : 4 : 6;
            var affected = new List<int>();
            bool seenContent = false;
            for (int j = i - 1; j >= 0 && remaining > 0; j--)
            {
                // Mixed trailing marks such as !? share their preceding sentence.
                if (plan.IsTerminal(j))
                {
                    if (!seenContent && plan._marks[j] is '!' or '！' or '?' or '？')
                        continue;
                    break;
                }
                if (!wholeSentence && plan._marks[j] is ',' or '，' or ';' or '；')
                    break;
                if (content[j] || wholeSentence && visible[j])
                {
                    affected.Add(j);
                    seenContent |= content[j];
                    remaining--;
                }
            }
            affected.Reverse();
            for (int j = i; j < end; j++)
                affected.Add(j);
            for (int order = 0; order < affected.Count; order++)
            {
                int index = affected[order];
                var glyph = plan._glyphs[index];
                if (shake && count >= glyph.ShakeCount)
                    glyph = glyph with { ShakeCount = count, ShakeTrigger = i, ShakeOrder = order };
                if (floating && count >= glyph.FloatCount)
                    glyph = glyph with { FloatCount = count, FloatTrigger = i, FloatOrder = order };
                plan._glyphs[index] = glyph;
            }
            i = end - 1;
        }
        return plan;
    }

    public DialogueGlyphPunctuation GetGlyph(int index) => (uint)index < (uint)_glyphs.Length ? _glyphs[index] : default;

    public float GetSpeedScale(int index, DialogueTypewriterSettings settings)
    {
        if (!settings.EnablePunctuationPauses || (uint)index >= (uint)ElementCount)
            return 1f;
        float scale = 1f;
        int after = _afterComma[index], before = _beforePeriod[index];
        if (after > 0 && after <= settings.CommaSlowCharacters)
        {
            float recovery = settings.CommaSlowCharacters <= 1 ? 0f :
                (after - 1f) / (settings.CommaSlowCharacters - 1f);
            scale = settings.CommaSlowSpeedScale + (1f - settings.CommaSlowSpeedScale) * recovery;
        }
        if (before > 0 && before <= settings.SentenceEndSlowCharacters)
        {
            float approach = (settings.SentenceEndSlowCharacters - before + 1f) / settings.SentenceEndSlowCharacters;
            scale = Math.Min(scale, 1f - (1f - settings.SentenceEndSlowSpeedScale) * approach);
        }
        return scale;
    }

    public float GetPauseSeconds(int index, DialogueTypewriterSettings settings)
    {
        if (!settings.EnablePunctuationPauses || (uint)index >= (uint)ElementCount)
            return 0f;
        if (_commas[index])
            return settings.CommaPauseSeconds;
        char mark = _marks[index];
        if (mark == '…' && (index + 1 == ElementCount || _marks[index + 1] != '…'))
            return settings.EllipsisPauseSeconds;
        if (mark != '.' || index + 1 < ElementCount && _marks[index + 1] == '.')
            return 0f;
        int run = 1;
        for (int j = index - 1; j >= 0 && _marks[j] == '.'; j--) run++;
        return run >= 3 ? settings.EllipsisPauseSeconds : 0f;
    }

    private bool IsTerminal(int index)
    {
        char mark = _marks[index];
        if (mark == '.' && index > 0 && index + 1 < ElementCount &&
            char.IsDigit(_marks[index - 1]) && char.IsDigit(_marks[index + 1]))
            return false;
        return mark is '。' or '.' or '!' or '！' or '?' or '？' or '…' or '\n' or '\r';
    }
}
