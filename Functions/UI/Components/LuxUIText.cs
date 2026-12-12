using Luxcinder.Core.Renderer;
using Luxcinder.Functions.UI.Core;
using Luxcinder.VFXLibrary.UIsEffect.Composition;
using ReLogic.Graphics;
using System;
using Terraria;
using Terraria.GameContent;
using Terraria.Localization;
using Terraria.UI;
using Terraria.UI.Chat;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Luxcinder.Functions.UI.Components;

public class LuxUIText : LuxUIContainer
{
    #region 字段

    private string _text = "";
    private LocalizedText _localizedText;
    private string _visibleText = "";
    private float _textScale = 1f;
    private Vector2 _gfxOffset;
    private bool _isLarge;
    private Color _color = Color.White;
    private Color _shadowColor = Color.Black;
    private DynamicSpriteFont _customFont;

    private bool _typewriterEnabled;
    private string _typewriterVisibleText = "";
    private string _wrappedTypewriterVisibleText = "";
    private string _wrappedTextSource;
    private string _wrappedTypewriterSource;
    private float _wrappedTextWidth = float.NaN;
    private float _wrappedTypewriterWidth = float.NaN;

    private readonly UITextCrossFadeEffect _crossFade = new();

    #endregion

    #region 属性

    public TextLayout TextLayout { get; set; }

    public bool SizeToTypewriterVisibleText { get; set; }

    public string Text => _text;

    public float TextOriginX { get; set; }

    public float TextOriginY { get; set; }

    public bool ApplyTextOrigin { get; set; }
    public SamplerState SamplerStateOverride { get; set; }
    public float TextRotation { get; set; }

    public Color TextColor
    {
        get => _color;
        set => _color = value;
    }

    public Color ShadowColor
    {
        get => _shadowColor;
        set => _shadowColor = value;
    }

    public Vector2 GfxOffset
    {
        get => _gfxOffset;
        set => _gfxOffset = value;
    }

    public float TextScale
    {
        get => _textScale;
        set
        {
            float v = Math.Max(0.01f, value);
            if (Math.Abs(_textScale - v) < 0.001f) return;
            _textScale = v;
            InvalidateWrapCache();
        }
    }

    public event Action OnInternalTextChange;

    public DynamicSpriteFont CustomFont
    {
        get => _customFont;
        set
        {
            if (ReferenceEquals(_customFont, value))
                return;
            _customFont = value;
            InvalidateWrapCache();
        }
    }

    #endregion

    public void SetTypewriterVisibleText(string visibleText)
    {
        visibleText ??= "";
        if (_typewriterEnabled && string.Equals(_typewriterVisibleText, visibleText, StringComparison.Ordinal))
            return;

        _typewriterEnabled = true;
        _typewriterVisibleText = visibleText;
        _wrappedTypewriterSource = null;
        _wrappedTypewriterWidth = float.NaN;
    }

    public void DisableTypewriter()
    {
        _typewriterEnabled = false;
        _typewriterVisibleText = "";
        _wrappedTypewriterVisibleText = "";
        _wrappedTypewriterSource = null;
        _wrappedTypewriterWidth = float.NaN;
    }

    public void BeginQuickFadeFromCurrent(float fadeOutSeconds, float fadeInSeconds)
    {
        _crossFade.Begin(GetDrawText(), fadeOutSeconds, fadeInSeconds);
    }

    public LuxUIText(string text, float textScale = 1f, bool large = false)
    {
        TextLayout = TextLayout.Inline;
        TextOriginX = 0.5f;
        TextOriginY = 0f;
        InternalSetText(text, textScale, large);
    }

    public LuxUIText(LocalizedText text, float textScale = 1f, bool large = false)
        : this(text.Value, textScale, large)
    {
        _localizedText = text;
    }

    #region 依赖解析

    public override void InitializeDependencies()
    {
        base.InitializeDependencies();
    }

    public override void ResolveDependencies()
    {

        base.ResolveDependencies();
    }

    private DynamicSpriteFont GetFont()
    {
        return _customFont ?? (_isLarge ? FontAssets.DeathText.Value : FontAssets.MouseText.Value);
    }

    #endregion

    #region 尺寸解析

    protected override float ResolveWidth(CalculatedStyle topMostDimensions)
    {
        var font = GetFont();

        return TextLayout switch
        {
            TextLayout.Inline => ChatManager.GetStringSize(font, _text, Vector2.One).X * _textScale
                + PaddingLeft + PaddingRight + MarginLeft + MarginRight,
            TextLayout.Block => base.ResolveWidth(topMostDimensions),
            TextLayout.AutoWrap => base.ResolveWidth(topMostDimensions),
            _ => base.ResolveWidth(topMostDimensions)
        };
    }

    protected override float ResolveHeight(CalculatedStyle topMostDimensions)
    {
        var font = GetFont();

        return TextLayout switch
        {
            TextLayout.Inline => ChatManager.GetStringSize(font, _visibleText, Vector2.One).Y * _textScale
                + PaddingTop + PaddingBottom + MarginTop + MarginBottom,
            TextLayout.Block => base.ResolveHeight(topMostDimensions),
            TextLayout.AutoWrap => ResolveAutoWrapHeight(font),
            _ => base.ResolveHeight(topMostDimensions)
        };

        float ResolveAutoWrapHeight(DynamicSpriteFont f)
        {
            float scale = Math.Max(0.0001f, _textScale);
            float wrapWidth = Math.Max(1f, ResolvedInnerWidth / scale);
            if (!string.Equals(_wrappedTextSource, _text, StringComparison.Ordinal) || _wrappedTextWidth != wrapWidth)
            {
                _visibleText = f.CreateWrappedText(_text, wrapWidth);
                _wrappedTextSource = _text;
                _wrappedTextWidth = wrapWidth;
            }

            _wrappedTypewriterVisibleText = !_typewriterEnabled
                ? ""
                : string.Equals(_typewriterVisibleText, _text, StringComparison.Ordinal)
                    ? _visibleText
                    : GetWrappedTypewriterText(f, wrapWidth);
            string measuredText = SizeToTypewriterVisibleText && _typewriterEnabled
                ? _wrappedTypewriterVisibleText
                : _visibleText;
            return ChatManager.GetStringSize(f, measuredText, Vector2.One).Y * _textScale
                   + PaddingTop + PaddingBottom + MarginTop + MarginBottom;
        }

        string GetWrappedTypewriterText(DynamicSpriteFont f, float wrapWidth)
        {
            if (!string.Equals(_wrappedTypewriterSource, _typewriterVisibleText, StringComparison.Ordinal) ||
                _wrappedTypewriterWidth != wrapWidth)
            {
                _wrappedTypewriterVisibleText = f.CreateWrappedText(_typewriterVisibleText, wrapWidth);
                _wrappedTypewriterSource = _typewriterVisibleText;
                _wrappedTypewriterWidth = wrapWidth;
            }

            return _wrappedTypewriterVisibleText;
        }
    }

    #endregion

    #region 文本设置

    public void SetText(string text)
    {
        SetText(text, _textScale, _isLarge);
    }

    public void SetText(LocalizedText text)
    {
        SetText(text, _textScale, _isLarge);
    }

    public void SetText(string text, float textScale, bool large)
    {
        _localizedText = null;
        InternalSetText(text, textScale, large);
    }

    public void SetText(LocalizedText text, float textScale, bool large)
    {
        _localizedText = text;
        InternalSetText(text.Value, textScale, large);
    }

    private void InternalSetText(string text, float textScale, bool large)
    {
        _text = text ?? "";
        _isLarge = large;
        _textScale = textScale;
        _visibleText = _text;
        InvalidateWrapCache();
        OnInternalTextChange?.Invoke();
    }

    private void InvalidateWrapCache()
    {
        _wrappedTextSource = null;
        _wrappedTypewriterSource = null;
        _wrappedTextWidth = float.NaN;
        _wrappedTypewriterWidth = float.NaN;
    }

    #endregion

    #region 绘制

    protected override void DrawSelf(SpriteBatchX spriteBatch)
    {
        var dimension = GetDimensions();
        var position = dimension.Position() + _gfxOffset;
        Vector2 rotationPivot = position;
        var font = GetFont();
        var baseScale = new Vector2(_textScale);

        string drawText = GetDrawText();
        if (ApplyTextOrigin && !string.IsNullOrEmpty(drawText))
        {
            Vector2 textSize = ChatManager.GetStringSize(font, drawText, Vector2.One) * _textScale;
            position -= new Vector2(textSize.X * TextOriginX, textSize.Y * TextOriginY);
        }
        float prevAlpha = 0f;
        float curAlpha = 1f;
        bool hasPrev = _crossFade.IsActive;
        string prevText = hasPrev ? _crossFade.PreviousText : null;
        if (hasPrev)
        {
            _crossFade.GetOpacity(out prevAlpha, out curAlpha);

            if (prevAlpha <= 0.001f && curAlpha >= 0.999f)
            {
                hasPrev = false;
                prevText = null;
                curAlpha = 1f;
            }
        }

        var shadowColor = new Color(0, 0, 0, (byte)(_color.A * curAlpha));
        var curColor = _color * curAlpha;

        Matrix transform = spriteBatch.CurrentState.TransformMatrix;
        if (MathF.Abs(TextRotation) >= 0.0001f)
        {
            // Rotate the whole paragraph around its alignment anchor, including shadows and crossfades.
            transform = Matrix.CreateTranslation(-rotationPivot.X, -rotationPivot.Y, 0f) *
                Matrix.CreateRotationZ(TextRotation) *
                Matrix.CreateTranslation(rotationPivot.X, rotationPivot.Y, 0f) * transform;
        }
        spriteBatch.Push(SpriteSortMode.Deferred, BlendState.AlphaBlend,
            SamplerStateOverride ?? spriteBatch.CurrentState.SamplerState,
            spriteBatch.CurrentState.DepthStencilState, spriteBatch.CurrentState.RasterizerState,
            spriteBatch.CurrentState.Effect, transform, spriteBatch.CurrentState.ScissorRectangle);

        if (hasPrev && prevText != null)
        {
            float a = prevAlpha;
            if (a > 0.001f)
            {
                var prevColor = _color * a;
                var prevShadow = new Color(0, 0, 0, (byte)(_color.A * a));
                var prevSnippets = ChatManager.ParseMessage(prevText, prevColor).ToArray();
                ChatManager.ConvertNormalSnippets(prevSnippets);
                ChatManager.DrawColorCodedStringShadow(
                    spriteBatch.WrappedSpriteBatch, font, prevSnippets, position,
                    prevShadow, 0f, Vector2.Zero, baseScale, -1f, 1.5f);
                ChatManager.DrawColorCodedString(
                    spriteBatch.WrappedSpriteBatch, font, prevSnippets, position,
                    prevColor, 0f, Vector2.Zero, baseScale, out var _, -1f);
            }
        }

        DrawCurrentText(spriteBatch.WrappedSpriteBatch, font, drawText, position, curColor, shadowColor, baseScale);

        spriteBatch.Pop();
    }

    protected virtual void DrawCurrentText(SpriteBatch spriteBatch, DynamicSpriteFont font, string text,
        Vector2 position, Color color, Color shadowColor, Vector2 scale)
    {
        var snippets = ChatManager.ParseMessage(text, color).ToArray();
        ChatManager.ConvertNormalSnippets(snippets);
        ChatManager.DrawColorCodedStringShadow(
            spriteBatch, font, snippets, position,
            shadowColor, 0f, Vector2.Zero, scale, -1f, 1.5f);
        ChatManager.DrawColorCodedString(
            spriteBatch, font, snippets, position,
            color, 0f, Vector2.Zero, scale, out var _, -1f);
    }

    #endregion

    public override void Update(GameTime gameTime)
    {
        if (_localizedText != null && _text != _localizedText.Value)
            InternalSetText(_localizedText.Value, _textScale, _isLarge);
        if (!string.IsNullOrEmpty(GetDrawText()))
            _crossFade.Update((float)gameTime.ElapsedGameTime.TotalSeconds);

        base.Update(gameTime);
    }

    private string GetDrawText()
    {
        if (!_typewriterEnabled)
            return _visibleText;
        return TextLayout == TextLayout.AutoWrap
            ? _wrappedTypewriterVisibleText
            : _typewriterVisibleText;
    }

}
