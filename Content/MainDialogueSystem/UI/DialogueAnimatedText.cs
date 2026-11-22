using System;
using System.Collections.Generic;
using Luxcinder.Content.MainDialogueSystem.UI.Typewriter;
using Luxcinder.Functions.UI.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terraria.UI.Chat;

namespace Luxcinder.Content.MainDialogueSystem.UI;

/// <summary>Animates complete text elements at their final wrapped positions.</summary>
public sealed class DialogueAnimatedText : LuxUIText
{
    private sealed record Glyph(string Text, TextSnippet[] Snippets, Color Tint, Vector2 Offset, int SourceIndex,
        bool IsSpecial, float Scale);
    private readonly DialogueGlyphEntranceAnimation _entrance = new();
    private readonly DialoguePunctuationMotion _punctuationMotion = new();
    private readonly List<Glyph> _glyphs = new();
    private string _sourceText = "";
    private string _layoutText;
    private DynamicSpriteFont _layoutFont;

    public bool UseGlyphEntrance { get; private set; }
    public bool GlyphEntranceComplete => !UseGlyphEntrance || _entrance.IsComplete;

    public DialogueAnimatedText() : base("") { }

    public void ResetGlyphEntrance(string text, bool enabled, int seed, DialoguePunctuationPlan punctuation = null)
    {
        UseGlyphEntrance = enabled;
        _sourceText = text ?? "";
        _entrance.Reset(DialogueTypewriterDocument.Parse(_sourceText).ElementCount, seed);
        _punctuationMotion.Reset(punctuation ?? DialoguePunctuationPlan.Parse(_sourceText));
        _layoutText = null;
        _layoutFont = null;
        _glyphs.Clear();
        if (enabled)
            DisableTypewriter();
    }

    public void UpdateGlyphEntrance(float elapsedSeconds, int releasedCount)
    {
        if (UseGlyphEntrance)
        {
            _entrance.Update(elapsedSeconds, releasedCount);
            _punctuationMotion.Update(elapsedSeconds, releasedCount);
        }
    }

    public void CompleteGlyphEntrance()
    {
        _entrance.Complete();
        _punctuationMotion.Complete();
    }

    protected override void DrawCurrentText(SpriteBatch spriteBatch, DynamicSpriteFont font, string text,
        Vector2 position, Color color, Color shadowColor, Vector2 scale)
    {
        if (!UseGlyphEntrance)
        {
            base.DrawCurrentText(spriteBatch, font, text, position, color, shadowColor, scale);
            return;
        }
        EnsureGlyphLayout(font, text);
        foreach (Glyph glyph in _glyphs)
        {
            DialogueGlyphEntranceFrame frame = _entrance.Sample(glyph.SourceIndex);
            if (frame.Alpha <= 0f)
                continue;
            Vector2 drawPosition = position + glyph.Offset * scale;
            drawPosition.Y += MathF.Round(frame.VerticalOffsetInLineHeights * font.LineSpacing * scale.Y);
            DialoguePunctuationOffset emphasis = _punctuationMotion.Sample(glyph.SourceIndex);
            drawPosition += new Vector2(emphasis.XInLineHeights * font.LineSpacing * scale.X,
                emphasis.YInLineHeights * font.LineSpacing * scale.Y);
            Color tint = new Color(glyph.Tint.ToVector4() * color.ToVector4()) * frame.Alpha;
            Color shadow = shadowColor * frame.Alpha;
            if (!glyph.IsSpecial)
            {
                // Cached graphemes need no per-frame parsing or string splitting.
                foreach (Vector2 direction in ChatManager.ShadowDirections)
                    spriteBatch.DrawString(font, glyph.Text, drawPosition + direction * 1.5f, shadow,
                        0f, Vector2.Zero, scale * glyph.Scale, SpriteEffects.None, 0f);
                spriteBatch.DrawString(font, glyph.Text, drawPosition, tint,
                    0f, Vector2.Zero, scale * glyph.Scale, SpriteEffects.None, 0f);
                continue;
            }
            foreach (TextSnippet snippet in glyph.Snippets)
                snippet.Color = tint;
            ChatManager.DrawColorCodedStringShadow(spriteBatch, font, glyph.Snippets, drawPosition,
                shadow, 0f, Vector2.Zero, scale, -1f, 1.5f);
            ChatManager.DrawColorCodedString(spriteBatch, font, glyph.Snippets, drawPosition,
                tint, 0f, Vector2.Zero, scale, out _, -1f);
        }
    }

    private void EnsureGlyphLayout(DynamicSpriteFont font, string text)
    {
        if (_layoutText == text && ReferenceEquals(_layoutFont, font))
            return;
        _layoutText = text;
        _layoutFont = font;
        _glyphs.Clear();
        Vector2 pen = Vector2.Zero;
        foreach (DialogueGlyphToken token in DialogueGlyphLayout.Map(_sourceText, text))
        {
            if (token.Text.Contains('\n'))
            {
                pen.X = 0f;
                pen.Y += font.LineSpacing;
                continue;
            }
            TextSnippet[] snippets = ChatManager.ParseMessage(token.Markup, Color.White).ToArray();
            ChatManager.ConvertNormalSnippets(snippets);
            if (token.SourceIndex >= 0 && !string.IsNullOrWhiteSpace(token.Text))
            {
                TextSnippet snippet = snippets[0];
                bool special = token.Text.StartsWith('[') ||
                    snippet.UniqueDraw(true, out _, null, Vector2.Zero, Color.White, 1f);
                _glyphs.Add(new Glyph(token.Text, snippets, snippet.Color, pen, token.SourceIndex, special, snippet.Scale));
            }
            pen.X += ChatManager.GetStringSize(font, snippets, Vector2.One).X;
        }
    }
}
