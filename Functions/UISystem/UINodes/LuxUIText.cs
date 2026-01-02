using Luxcinder.Core.Renderer;
using Luxcinder.Functions.UISystem.UICore;
using ReLogic.Graphics;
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
        var font = GetFont();
        _visibleText = TextLayout == TextLayout.AutoWrap
            ? font.CreateWrappedText(_text, ResolvedInnerWidth / _textScale)
            : _text;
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
            TextLayout.AutoWrap => ChatManager.GetStringSize(font, _visibleText, Vector2.One).Y * _textScale
                + PaddingTop + PaddingBottom + MarginTop + MarginBottom,
            _ => base.ResolveHeight(topMostDimensions)
        };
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
        var shadowColor = new Color(0, 0, 0, _color.A);
        var baseScale = new Vector2(_textScale);
        var snippets = ChatManager.ParseMessage(_visibleText, _color).ToArray();

        spriteBatch.Push(SpriteSortMode.Deferred, BlendState.AlphaBlend);
        ChatManager.ConvertNormalSnippets(snippets);
        ChatManager.DrawColorCodedStringShadow(
            spriteBatch.WrappedSpriteBatch, font, snippets, position,
            shadowColor, 0f, Vector2.Zero, baseScale, -1f, 1.5f);
        ChatManager.DrawColorCodedString(
            spriteBatch.WrappedSpriteBatch, font, snippets, position,
            _color, 0f, Vector2.Zero, baseScale, out var _, -1f);
        spriteBatch.Pop();
    }

    #endregion
}
