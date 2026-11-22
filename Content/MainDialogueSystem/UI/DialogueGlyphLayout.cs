using System;
using Luxcinder.Content.MainDialogueSystem.UI.Typewriter;

namespace Luxcinder.Content.MainDialogueSystem.UI;

internal readonly record struct DialogueGlyphToken(string Text, string Markup, int SourceIndex);

internal static class DialogueGlyphLayout
{
    public static DialogueGlyphToken[] Map(string sourceText, string wrappedText)
    {
        DialogueTypewriterDocument source = DialogueTypewriterDocument.Parse(sourceText);
        DialogueTypewriterDocument wrapped = DialogueTypewriterDocument.Parse(wrappedText);
        var tokens = new DialogueGlyphToken[wrapped.ElementCount];
        int sourceIndex = 0;
        for (int index = 0; index < wrapped.ElementCount; index++)
        {
            DialogueTypewriterElement element = wrapped.GetElement(index);
            string token = wrappedText[element.TextStart..element.TextEnd];
            // Soft line breaks are layout only; source whitespace retains its place in the reveal schedule.
            if (!string.IsNullOrWhiteSpace(token))
                while (sourceIndex < source.ElementCount && string.IsNullOrWhiteSpace(TextAt(sourceIndex)))
                    sourceIndex++;
            int mapped = sourceIndex < source.ElementCount && TextAt(sourceIndex) == token ? sourceIndex++ : -1;
            tokens[index] = new DialogueGlyphToken(token, wrapped.RenderElement(index), mapped);
        }
        return tokens;

        string TextAt(int index)
        {
            DialogueTypewriterElement element = source.GetElement(index);
            return sourceText[element.TextStart..element.TextEnd];
        }
    }
}
