using Luxcinder.Core.Renderer;
using Luxcinder.Functions.UI.Core;
using Luxcinder.Functions.UI.Layout;
using Luxcinder.VFXLibrary.UIsEffect.Drawing;
using ReLogic.Content;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria.UI;

namespace Luxcinder.Functions.UI.Components;

/// <summary>
/// 九宫格面板组件，支持任意尺寸的自适应缩放
/// </summary>
public class LuxUIPanel : LuxUIContainer
{
    #region 字段

    private readonly int _cornerTop;
    private readonly int _cornerLeft;
    private readonly int _cornerRight;
    private readonly int _cornerBottom;
    private Asset<Texture2D> _panel9GridTexture;
    private Texture2D _hitTestTexture;
    private Color[] _hitTestPixels;

    #endregion

    #region 属性

    /// <summary>
    /// 面板颜色
    /// </summary>
    public Color Color { get; set; }

    /// <summary>
    /// 透明度（0-1）
    /// </summary>
    public float Alpha
    {
        get => Color.A / 255f;
        set => Color = Color.White * Math.Clamp(value, 0f, 1f);
    }

    #endregion

    /// <summary>
    /// 初始化九宫格面板
    /// </summary>
    /// <param name="panel9GridTexture">九宫格纹理资源</param>
    /// <param name="cornerSizeTop">顶部圆角大小</param>
    /// <param name="cornerSizeLeft">左侧圆角大小</param>
    /// <param name="cornerSizeRight">右侧圆角大小</param>
    /// <param name="cornerSizeBottom">底部圆角大小</param>
    public LuxUIPanel(
        Asset<Texture2D> panel9GridTexture,
        int cornerSizeTop = 12,
        int cornerSizeLeft = 12,
        int cornerSizeRight = 12,
        int cornerSizeBottom = 12)
    {
        Color = Color.White;
        _panel9GridTexture = panel9GridTexture;
        _cornerTop = cornerSizeTop;
        _cornerLeft = cornerSizeLeft;
        _cornerRight = cornerSizeRight;
        _cornerBottom = cornerSizeBottom;
    }

    public bool UseCenterStretch { get; set; }

    public bool ScaleTextureToFit { get; set; }
    public int HorizontalStretchEndCapPixels { get; set; }
    public bool HitTestTextureAlpha { get; set; }
    public float HitTestRotation { get; set; }
    public Vector2 HitTestPivot { get; set; }

    public override bool ContainsPoint(Vector2 point)
    {
        if (MathF.Abs(HitTestRotation) > 0.0001f)
        {
            Vector2 delta = point - HitTestPivot;
            float cosine = MathF.Cos(HitTestRotation), sine = MathF.Sin(HitTestRotation);
            point = HitTestPivot + new Vector2(delta.X * cosine + delta.Y * sine, -delta.X * sine + delta.Y * cosine);
        }
        if (!base.ContainsPoint(point))
            return false;
        if (!HitTestTextureAlpha || !ScaleTextureToFit || _panel9GridTexture?.IsLoaded != true)
            return true;

        Texture2D texture = _panel9GridTexture.Value;
        if (!ReferenceEquals(texture, _hitTestTexture))
        {
            _hitTestTexture = texture;
            _hitTestPixels = new Color[texture.Width * texture.Height];
            texture.GetData(_hitTestPixels);
        }
        CalculatedStyle bounds = GetDimensions();
        int x = Math.Clamp((int)((point.X - bounds.X) / Math.Max(1f, bounds.Width) * texture.Width), 0, texture.Width - 1);
        if (HorizontalStretchEndCapPixels > 0)
        {
            Rectangle rectangle = bounds.ToRectangle();
            x = HorizontalTextureStretch.Create(texture.Width, texture.Height, rectangle.Width, rectangle.Height,
                HorizontalStretchEndCapPixels).MapSourceX(point.X - rectangle.X);
        }
        int y = Math.Clamp((int)((point.Y - bounds.Y) / Math.Max(1f, bounds.Height) * texture.Height), 0, texture.Height - 1);
        return _hitTestPixels[y * texture.Width + x].A > 0;
    }

    public int CenterStretchPixels { get; set; } = 2;

    public float AssetScale { get; set; } = 1f;

    public int HorizontalEndCapPixels { get; set; }

    public void SetTexture(Asset<Texture2D> texture)
    {
        _panel9GridTexture = texture ?? throw new System.ArgumentNullException(nameof(texture));
    }

    #region 绘制

    protected override void DrawSelf(SpriteBatchX spriteBatch)
    {
        if (_panel9GridTexture == null) return;

        if (ScaleTextureToFit)
        {
            spriteBatch.PushWithSamplerState(SamplerState.PointClamp);
            try
            {
                Texture2D texture = _panel9GridTexture.Value;
                Rectangle destination = GetDimensions().ToRectangle();
                if (HorizontalStretchEndCapPixels <= 0)
                    spriteBatch.Draw(texture, destination, Color);
                else
                    DrawHorizontalStretch(spriteBatch, texture, destination);
            }
            finally
            {
                spriteBatch.Pop();
            }
            return;
        }

        if (UseCenterStretch)
        {
            UIStretchBoxEffect.Draw(spriteBatch.WrappedSpriteBatch, _panel9GridTexture.Value,
                GetDimensions().ToRectangle(), Color, CenterStretchPixels, AssetScale, HorizontalEndCapPixels);
            return;
        }

        DrawPanel(spriteBatch, _panel9GridTexture.Value, Color);
    }

    private void DrawHorizontalStretch(SpriteBatchX spriteBatch, Texture2D texture, Rectangle destination)
    {
        HorizontalTextureStretch slices = HorizontalTextureStretch.Create(texture.Width, texture.Height,
            destination.Width, destination.Height, HorizontalStretchEndCapPixels);
        if (slices.Left > 0)
            spriteBatch.Draw(texture, new Rectangle(destination.X, destination.Y, slices.Left, destination.Height),
                new Rectangle(0, 0, slices.SourceEndCap, texture.Height), Color);
        if (slices.Middle > 0)
            spriteBatch.Draw(texture, new Rectangle(destination.X + slices.Left, destination.Y, slices.Middle, destination.Height),
                new Rectangle(slices.SourceEndCap, 0, slices.SourceMiddle, texture.Height), Color);
        if (slices.Right > 0)
            spriteBatch.Draw(texture, new Rectangle(destination.Right - slices.Right, destination.Y, slices.Right, destination.Height),
                new Rectangle(texture.Width - slices.SourceEndCap, 0, slices.SourceEndCap, texture.Height), Color);
    }

    /// <summary>
    /// 九宫格绘制
    /// </summary>
    private void DrawPanel(SpriteBatchX spriteBatch, Texture2D texture, Color color)
    {
        var dimensions = GetDimensions();
        var pos = new Point((int)dimensions.X, (int)dimensions.Y);
        var bottomRight = new Point(
            pos.X + (int)dimensions.Width - _cornerRight,
            pos.Y + (int)dimensions.Height - _cornerBottom
        );

        var width = bottomRight.X - pos.X - _cornerLeft;
        var height = bottomRight.Y - pos.Y - _cornerTop;

        var texWidth = texture.Width;
        var texHeight = texture.Height;
        var centerWidth = texWidth - _cornerLeft - _cornerRight;
        var centerHeight = texHeight - _cornerTop - _cornerBottom;

        // 四角
        spriteBatch.Draw(texture, new Rectangle(pos.X, pos.Y, _cornerLeft, _cornerTop),
            new Rectangle(0, 0, _cornerLeft, _cornerTop), color);
        spriteBatch.Draw(texture, new Rectangle(bottomRight.X, pos.Y, _cornerRight, _cornerTop),
            new Rectangle(texWidth - _cornerRight, 0, _cornerRight, _cornerTop), color);
        spriteBatch.Draw(texture, new Rectangle(pos.X, bottomRight.Y, _cornerLeft, _cornerBottom),
            new Rectangle(0, texHeight - _cornerBottom, _cornerLeft, _cornerBottom), color);
        spriteBatch.Draw(texture, new Rectangle(bottomRight.X, bottomRight.Y, _cornerRight, _cornerBottom),
            new Rectangle(texWidth - _cornerRight, texHeight - _cornerBottom, _cornerRight, _cornerBottom), color);

        // 四边
        spriteBatch.Draw(texture, new Rectangle(pos.X + _cornerLeft, pos.Y, width, _cornerTop),
            new Rectangle(_cornerLeft, 0, centerWidth, _cornerTop), color);
        spriteBatch.Draw(texture, new Rectangle(pos.X + _cornerLeft, bottomRight.Y, width, _cornerBottom),
            new Rectangle(_cornerLeft, texHeight - _cornerBottom, centerWidth, _cornerBottom), color);
        spriteBatch.Draw(texture, new Rectangle(pos.X, pos.Y + _cornerTop, _cornerLeft, height),
            new Rectangle(0, _cornerTop, _cornerLeft, centerHeight), color);
        spriteBatch.Draw(texture, new Rectangle(bottomRight.X, pos.Y + _cornerTop, _cornerRight, height),
            new Rectangle(texWidth - _cornerRight, _cornerTop, _cornerRight, centerHeight), color);

        // 中心
        spriteBatch.Draw(texture, new Rectangle(pos.X + _cornerLeft, pos.Y + _cornerTop, width, height),
            new Rectangle(_cornerLeft, _cornerTop, centerWidth, centerHeight), color);
    }

    #endregion
}
