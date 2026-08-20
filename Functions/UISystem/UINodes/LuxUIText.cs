using Luxcinder.Core.Renderer;
using Luxcinder.Functions.UISystem.UICore;
using ReLogic.Graphics;
using System;
using Terraria;
using Terraria.GameContent;
using Terraria.Localization;
using Terraria.UI;
using Terraria.UI.Chat;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Luxcinder.Functions.UISystem.UINodes;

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
    private int _typewriterRawChars = -1;

    private string _fadePrevText;
    private float _fadeTimer;
    private float _fadeOutDuration;
    private float _fadeInDuration;

    #endregion

    #region 属性

    /// <summary>
    /// 文本布局模式
    /// </summary>
    public TextLayout TextLayout { get; set; }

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
        set => _customFont = value;
    }

    #endregion

    /// <summary>
    /// 启用“打字机”显示：布局仍以完整文本为准，但绘制时只显示前 N 个字符（按原始文本计数）。
    /// </summary>
    public void SetTypewriterVisibleCharacters(int rawCharCount)
    {
        _typewriterEnabled = true;
        _typewriterRawChars = Math.Max(0, rawCharCount);
    }

    public void DisableTypewriter()
    {
        _typewriterEnabled = false;
        _typewriterRawChars = -1;
    }

    /// <summary>
    /// 触发一次“快速渐出 + 渐入”的文本过渡（用于段落切换时让视觉更柔和）。
    /// </summary>
    public void BeginQuickFadeFromCurrent(float fadeOutSeconds, float fadeInSeconds)
    {
        _fadePrevText = GetDrawText();
        _fadeTimer = 0f;
        _fadeOutDuration = Math.Max(0f, fadeOutSeconds);
        _fadeInDuration = Math.Max(0f, fadeInSeconds);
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
        // AutoWrap 的 _visibleText 统一在 ResolveHeight 里按“当前已解析的宽度”生成，保证布局与绘制一致。
        _visibleText = _text;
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
            _visibleText = f.CreateWrappedText(_text, wrapWidth);
            return ChatManager.GetStringSize(f, _visibleText, Vector2.One).Y * _textScale
                   + PaddingTop + PaddingBottom + MarginTop + MarginBottom;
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
        _text = text;
        _isLarge = large;
        _textScale = textScale;
        OnInternalTextChange?.Invoke();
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
        bool hasPrev = !string.IsNullOrEmpty(_fadePrevText) && (_fadeOutDuration > 0f || _fadeInDuration > 0f);
        string prevText = hasPrev ? _fadePrevText : null;
        if (hasPrev)
        {
            prevAlpha = _fadeOutDuration <= 0f ? 0f : (1f - SmootherStep01(_fadeTimer / _fadeOutDuration));
            curAlpha = _fadeInDuration <= 0f ? 1f : SmootherStep01(_fadeTimer / _fadeInDuration);

            // 过渡结束：清理 prev 文本，避免每帧多一次 ParseMessage。
            if (prevAlpha <= 0.001f && curAlpha >= 0.999f)
            {
                _fadePrevText = null;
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
        if ((_fadeOutDuration > 0f || _fadeInDuration > 0f) &&
            !string.IsNullOrEmpty(_fadePrevText) &&
            !string.IsNullOrEmpty(GetDrawText()))
        {
            _fadeTimer += (float)gameTime.ElapsedGameTime.TotalSeconds;
        }
        else
        {
            _fadeTimer = 0f;
        }

        base.Update(gameTime);
    }

    private string GetDrawText()
    {
        if (!_typewriterEnabled)
            return _visibleText;

        if (_typewriterRawChars < 0 || string.IsNullOrEmpty(_text))
            return "";

        if (_typewriterRawChars >= _text.Length)
            return _visibleText;

        return GetWrappedPrefixForRawCount(_typewriterRawChars);
    }

    private string GetWrappedPrefixForRawCount(int rawCount)
    {
        if (rawCount <= 0)
            return "";

        // 快路径：如果没有自动换行或 wrapped 与 raw 完全一致，直接 substring。
        if (_visibleText == _text)
            return _text[..Math.Min(rawCount, _text.Length)];

        // 通过“扫描 wrapped + 对齐 raw”来得到稳定的前缀：
        // - wrapped 里可能插入了 '\n'（换行），它不消耗 raw 字符计数。
        // - 遇到无法对齐的情况，回退到对 raw 前缀再次 CreateWrappedText（可能会有轻微重排，但不会抖布局）。
        int rawIndex = 0;
        int endIndex = 0;

        for (int i = 0; i < _visibleText.Length; i++)
        {
            char c = _visibleText[i];

            if (rawIndex >= rawCount)
                break;

            if (c == '\n')
            {
                // raw 里如果也是 '\n'，则消耗一个 raw 字符；否则视为 wrapped 插入的换行。
                if (rawIndex < _text.Length && _text[rawIndex] == '\n')
                    rawIndex++;

                endIndex = i + 1;
                continue;
            }

            if (rawIndex < _text.Length && c == _text[rawIndex])
            {
                rawIndex++;
                endIndex = i + 1;
                continue;
            }

            // 对齐失败：回退。
            var font = GetFont();
            string rawPrefix = _text[..Math.Min(rawCount, _text.Length)];
            return TextLayout == TextLayout.AutoWrap
                ? font.CreateWrappedText(rawPrefix, ResolvedInnerWidth / _textScale)
                : rawPrefix;
        }

        return _visibleText[..endIndex];
    }

    private static float SmootherStep01(float t)
    {
        t = MathHelper.Clamp(t, 0f, 1f);
        return t * t * t * (t * (t * 6f - 15f) + 10f);
    }
}
