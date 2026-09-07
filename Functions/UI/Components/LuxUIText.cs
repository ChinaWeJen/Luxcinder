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

/// <summary>
/// 文本组件，支持自动换行、颜色代码、阴影等效果
/// </summary>
public class LuxUIText : LuxUIContainer
{
    #region 字段

    private string _text = "";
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

    /// <summary>
    /// 文本布局模式
    /// </summary>
    public TextLayout TextLayout { get; set; }

    public bool SizeToTypewriterVisibleText { get; set; }

    /// <summary>
    /// 原始文本内容
    /// </summary>
    public string Text => _text;

    /// <summary>
    /// 文本横向原点偏移
    /// </summary>
    public float TextOriginX { get; set; }

    /// <summary>
    /// 文本纵向原点偏移
    /// </summary>
    public float TextOriginY { get; set; }

    /// <summary>
    /// 文本颜色
    /// </summary>
    public Color TextColor
    {
        get => _color;
        set => _color = value;
    }

    /// <summary>
    /// 阴影颜色
    /// </summary>
    public Color ShadowColor
    {
        get => _shadowColor;
        set => _shadowColor = value;
    }

    /// <summary>
    /// 图形偏移量
    /// </summary>
    public Vector2 GfxOffset
    {
        get => _gfxOffset;
        set => _gfxOffset = value;
    }

    /// <summary>
    /// 文本内部变更事件
    /// </summary>
    public event Action OnInternalTextChange;

    /// <summary>
    /// 自定义字体（设置后将忽略 large 参数）
    /// </summary>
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

    /// <summary>
    /// 启用打字机显示。传入文本必须是可独立解析的完整 Terraria 富文本。
    /// </summary>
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

    /// <summary>
    /// 触发一次“快速渐出 + 渐入”的文本过渡（用于段落切换时让视觉更柔和）。
    /// </summary>
    public void BeginQuickFadeFromCurrent(float fadeOutSeconds, float fadeInSeconds)
    {
        _crossFade.Begin(GetDrawText(), fadeOutSeconds, fadeInSeconds);
    }

    /// <summary>
    /// 初始化文本组件
    /// </summary>
    public LuxUIText(string text, float textScale = 1f, bool large = false)
    {
        TextLayout = TextLayout.Inline;
        TextOriginX = 0.5f;
        TextOriginY = 0f;
        InternalSetText(text, textScale, large);
    }

    /// <summary>
    /// 初始化本地化文本组件
    /// </summary>
    public LuxUIText(LocalizedText text, float textScale = 1f, bool large = false)
        : this(text.Value, textScale, large)
    {
    }

    #region 依赖解析

    public override void InitializeDependencies()
    {
        base.InitializeDependencies();
    }

    public override void ResolveDependencies()
    {
        // 重要：不要在这里做 AutoWrap 计算。
        // LuxUI 的依赖解析顺序是：先 ResolveDependencies 再 Recalculate，
        // 在此阶段 ResolvedInnerWidth 仍可能是上一帧/默认值，导致 wrapped 文本与高度计算不同步，出现：
        // - 高度估算偏小 -> 后续组件（按钮/物品槽）“侵入”文本区域
        // - UIScale/分辨率变化时 UI 抖动、闪烁、点击区域错位
        //
        // AutoWrap 统一在 ResolveHeight 中按当前宽度生成并缓存。
        base.ResolveDependencies();
    }

    /// <summary>
    /// 获取当前字体（优先使用自定义字体）
    /// </summary>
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

    /// <summary>
    /// 设置文本内容
    /// </summary>
    public void SetText(string text)
    {
        InternalSetText(text, _textScale, _isLarge);
    }

    /// <summary>
    /// 设置本地化文本内容
    /// </summary>
    public void SetText(LocalizedText text)
    {
        InternalSetText(text.Value, _textScale, _isLarge);
    }

    /// <summary>
    /// 设置文本内容及格式
    /// </summary>
    public void SetText(string text, float textScale, bool large)
    {
        InternalSetText(text, textScale, large);
    }

    /// <summary>
    /// 设置本地化文本内容及格式
    /// </summary>
    public void SetText(LocalizedText text, float textScale, bool large)
    {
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
        var font = GetFont();
        var baseScale = new Vector2(_textScale);

        string drawText = GetDrawText();
        float prevAlpha = 0f;
        float curAlpha = 1f;
        bool hasPrev = _crossFade.IsActive;
        string prevText = hasPrev ? _crossFade.PreviousText : null;
        if (hasPrev)
        {
            _crossFade.GetOpacity(out prevAlpha, out curAlpha);

            // 过渡结束：清理 prev 文本，避免每帧多一次 ParseMessage。
            if (prevAlpha <= 0.001f && curAlpha >= 0.999f)
            {
                hasPrev = false;
                prevText = null;
                curAlpha = 1f;
            }
        }

        var shadowColor = new Color(0, 0, 0, (byte)(_color.A * curAlpha));
        var curColor = _color * curAlpha;

        spriteBatch.Push(SpriteSortMode.Deferred, BlendState.AlphaBlend);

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

        var snippets = ChatManager.ParseMessage(drawText, curColor).ToArray();
        ChatManager.ConvertNormalSnippets(snippets);
        ChatManager.DrawColorCodedStringShadow(
            spriteBatch.WrappedSpriteBatch, font, snippets, position,
            shadowColor, 0f, Vector2.Zero, baseScale, -1f, 1.5f);
        ChatManager.DrawColorCodedString(
            spriteBatch.WrappedSpriteBatch, font, snippets, position,
            curColor, 0f, Vector2.Zero, baseScale, out var _, -1f);

        spriteBatch.Pop();
    }

    #endregion

    public override void Update(GameTime gameTime)
    {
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
