#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Luxcinder.Content.MainDialogueSystem.UI.Typewriter;

internal readonly record struct DialogueTypewriterElement(
    int SourceStart,
    int SourceEnd,
    int TextStart,
    int TextEnd);

internal sealed class DialogueTypewriterDocument
{
    public static readonly DialogueTypewriterDocument Empty = new(string.Empty, [], []);

    private readonly string _source;
    private readonly Segment[] _segments;
    private readonly DialogueTypewriterElement[] _elements;

    private DialogueTypewriterDocument(
        string source,
        Segment[] segments,
        DialogueTypewriterElement[] elements)
    {
        _source = source;
        _segments = segments;
        _elements = elements;
    }

    public int ElementCount => _elements.Length;

    public DialogueTypewriterElement GetElement(int index) => _elements[index];

    public string RenderElement(int index)
    {
        foreach (Segment segment in _segments)
        {
            if (index < segment.ElementCount)
                return segment.RenderElement(_source, index);
            index -= segment.ElementCount;
        }
        throw new ArgumentOutOfRangeException(nameof(index));
    }

    public string Render(int elementCount)
    {
        elementCount = Math.Clamp(elementCount, 0, ElementCount);
        if (elementCount == 0)
            return string.Empty;
        if (elementCount == ElementCount)
            return _source;

        var result = new StringBuilder();
        int remaining = elementCount;
        foreach (Segment segment in _segments)
        {
            if (remaining <= 0)
                break;

            int revealed = Math.Min(remaining, segment.ElementCount);
            segment.AppendTo(result, _source, revealed);
            remaining -= revealed;
        }

        return result.ToString();
    }

    public static DialogueTypewriterDocument Parse(string source)
    {
        if (string.IsNullOrEmpty(source))
            return Empty;

        var segments = new List<Segment>();
        var elements = new List<DialogueTypewriterElement>();
        int plainStart = 0;
        int index = 0;
        while (index < source.Length)
        {
            if (source[index] != '[' || !TryParseTag(source, index, out ParsedTag tag))
            {
                index++;
                continue;
            }

            AddPlainSegment(source, plainStart, index, segments, elements);
            if (tag.IsColorTag && tag.ContentStart < tag.ContentEnd)
            {
                int[] contentElements = StringInfo.ParseCombiningCharacters(source[tag.ContentStart..tag.ContentEnd]);
                for (int i = 0; i < contentElements.Length; i++)
                {
                    int textStart = tag.ContentStart + contentElements[i];
                    int textEnd = i + 1 < contentElements.Length
                        ? tag.ContentStart + contentElements[i + 1]
                        : tag.ContentEnd;
                    elements.Add(new DialogueTypewriterElement(textStart, textEnd, textStart, textEnd));
                }

                segments.Add(Segment.Color(tag.Start, tag.ContentStart, tag.ContentEnd, tag.End, contentElements));
            }
            else
            {
                elements.Add(new DialogueTypewriterElement(tag.Start, tag.End, tag.Start, tag.End));
                segments.Add(Segment.AtomicTag(tag.Start, tag.End));
            }

            index = tag.End;
            plainStart = index;
        }

        AddPlainSegment(source, plainStart, source.Length, segments, elements);
        return new DialogueTypewriterDocument(source, segments.ToArray(), elements.ToArray());
    }

    private static void AddPlainSegment(
        string source,
        int start,
        int end,
        List<Segment> segments,
        List<DialogueTypewriterElement> elements)
    {
        if (start >= end)
            return;

        int[] starts = StringInfo.ParseCombiningCharacters(source[start..end]);
        for (int i = 0; i < starts.Length; i++)
        {
            int textStart = start + starts[i];
            int textEnd = i + 1 < starts.Length ? start + starts[i + 1] : end;
            elements.Add(new DialogueTypewriterElement(textStart, textEnd, textStart, textEnd));
        }

        segments.Add(Segment.Plain(start, end, starts));
    }

    private static bool TryParseTag(string source, int start, out ParsedTag tag)
    {
        tag = default;
        int colon = source.IndexOf(':', start + 1);
        int close = source.IndexOf(']', start + 1);
        if (colon < 0 || close < 0 || colon > close || colon == start + 1)
            return false;

        int slash = source.IndexOf('/', start + 1, colon - start - 1);
        int nameEnd = slash >= 0 ? slash : colon;
        for (int i = start + 1; i < nameEnd; i++)
        {
            if (!char.IsAsciiLetter(source[i]))
                return false;
        }

        bool isColor = nameEnd == start + 2 &&
                       (source[start + 1] == 'c' || source[start + 1] == 'C') &&
                       slash >= 0 && slash + 1 < colon;
        tag = new ParsedTag(start, close + 1, colon + 1, close, isColor);
        return true;
    }

    private readonly record struct ParsedTag(
        int Start,
        int End,
        int ContentStart,
        int ContentEnd,
        bool IsColorTag);

    private sealed class Segment
    {
        private readonly int _start;
        private readonly int _end;
        private readonly int _contentStart;
        private readonly int _contentEnd;
        private readonly int[] _elementStarts;
        private readonly SegmentKind _kind;

        private Segment(
            SegmentKind kind,
            int start,
            int end,
            int contentStart,
            int contentEnd,
            int[] elementStarts)
        {
            _kind = kind;
            _start = start;
            _end = end;
            _contentStart = contentStart;
            _contentEnd = contentEnd;
            _elementStarts = elementStarts;
        }

        public int ElementCount => _kind == SegmentKind.AtomicTag ? 1 : _elementStarts.Length;

        public static Segment Plain(int start, int end, int[] elementStarts) =>
            new(SegmentKind.Plain, start, end, start, end, elementStarts);

        public static Segment Color(
            int start,
            int contentStart,
            int contentEnd,
            int end,
            int[] elementStarts) =>
            new(SegmentKind.Color, start, end, contentStart, contentEnd, elementStarts);

        public static Segment AtomicTag(int start, int end) =>
            new(SegmentKind.AtomicTag, start, end, start, end, []);

        public void AppendTo(StringBuilder result, string source, int revealedElements)
        {
            if (_kind == SegmentKind.AtomicTag)
            {
                result.Append(source, _start, _end - _start);
                return;
            }

            int revealedEnd = revealedElements < _elementStarts.Length
                ? _contentStart + _elementStarts[revealedElements]
                : _contentEnd;
            if (_kind == SegmentKind.Plain)
            {
                result.Append(source, _start, revealedEnd - _start);
                return;
            }

            result.Append(source, _start, _contentStart - _start);
            result.Append(source, _contentStart, revealedEnd - _contentStart);
            result.Append(']');
        }

        public string RenderElement(string source, int index)
        {
            if (_kind == SegmentKind.AtomicTag)
                return source[_start.._end];
            int start = _contentStart + _elementStarts[index];
            int end = index + 1 < _elementStarts.Length
                ? _contentStart + _elementStarts[index + 1] : _contentEnd;
            string text = source[start..end];
            return _kind == SegmentKind.Color ? source[_start.._contentStart] + text + "]" : text;
        }
    }

    private enum SegmentKind
    {
        Plain,
        Color,
        AtomicTag,
    }
}
