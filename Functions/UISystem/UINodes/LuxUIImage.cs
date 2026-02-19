using Luxcinder.Core.Renderer;
using Luxcinder.Functions.UISystem.UICore;
using ReLogic.Content;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria.UI;

namespace Luxcinder.Functions.UISystem.UINodes;

/// <summary>
/// UI图片组件，支持缩放、旋转、横向渐显等效果
/// </summary>
public class LuxUIImage : LuxUIContainer
{
    private Asset<Texture2D> _texture;

    #region 属性

    /// <summary>
    /// 图片缩放比例
    /// </summary>
    public float ImageScale { get; set; }

    /// <summary>
    /// 图片旋转角度（弧度）
    /// </summary>
    public float Rotation { get; set; }

    /// <summary>
    /// 是否拉伸填充到容器尺寸
    /// </summary>
    public bool ScaleToFit { get; set; }

    /// <summary>
    /// 是否根据纹理尺寸自动调整大小
    /// </summary>
    public bool AllowResizingDimensions { get; set; }

    /// <summary>
    /// 图片颜色（支持透明度）
    /// </summary>
    public Color Color { get; set; } = Color.White;

    /// <summary>
    /// 归一化原点坐标（0,0为左上角，0.5,0.5为中心，1,1为右下角）
    /// </summary>
    public Vector2 NormalizedOrigin { get; set; }

    /// <summary>
    /// 是否移除绘制位置的小数部分（用于避免子像素渲染模糊）
    /// </summary>
    public bool RemoveFloatingPointsFromDrawPosition { get; set; }

    /// <summary>
    /// 横向渐显进度（0-1），0=完全隐藏，1=完全显示
    /// 用于实现从左到右的渐显效果
    /// </summary>
    public float HorizontalRevealProgress { get; set; } = 1f;

    /// <summary>
    /// 横向渐显边缘虚化宽度（像素），0=无虚化，值越大虚化越宽
    /// </summary>
    public float HorizontalRevealBlurWidth { get; set; } = 20f;

    /// <summary>
    /// 纹理采样器覆盖：
    /// - null：保持 UI 系统默认采样器（当前为 AnisotropicClamp，会让像素贴图被“糊化”）。
    /// - SamplerState.PointClamp：像素风图像保持清晰，避免缩放时线性滤波带来的糊边。
    /// </summary>
    public SamplerState SamplerStateOverride { get; set; }

    #endregion

    public override bool ContainsPoint(Vector2 point)
    {
        if (!Visible)
            return false;

        if (_texture == null)
            return base.ContainsPoint(point);

        // 有旋转时不做精确命中（绝大多数 UI 按钮不旋转）；保持旧行为避免误判。
        if (Rotation != 0f)
            return base.ContainsPoint(point);

        // ScaleToFit 直接画在 GetDimensions() 上，命中区域天然一致。
        if (ScaleToFit)
            return base.ContainsPoint(point);

        var dimensions = GetDimensions();
        var texture2D = _texture.Value;

        float scale = ImageScale;
        if (scale <= 0.0001f)
            scale = 0.0001f;

        Vector2 origin = texture2D.Size() * NormalizedOrigin;
        Vector2 position = dimensions.Position() + new Vector2(dimensions.Width, dimensions.Height) * NormalizedOrigin;
        if (RemoveFloatingPointsFromDrawPosition)
            position = position.Floor();

        float x = position.X - origin.X * scale;
        float y = position.Y - origin.Y * scale;
        float w = texture2D.Width * scale;
        float h = texture2D.Height * scale;

        float reveal = MathHelper.Clamp(HorizontalRevealProgress, 0f, 1f);
        w *= reveal;

        return point.X >= x && point.Y >= y && point.X <= x + w && point.Y <= y + h;
    }

    /// <summary>
    /// 初始化图片组件
    /// </summary>
    /// <param name="texture">纹理资源</param>
    public LuxUIImage(Asset<Texture2D> texture)
    {
        SetImage(texture);
        NormalizedOrigin = Vector2.One;
        AllowResizingDimensions = true;
        ScaleToFit = false;
        ImageScale = 1f;
        Rotation = 0f;
        RemoveFloatingPointsFromDrawPosition = false;
    }

    /// <summary>
    /// 设置图片纹理
    /// </summary>
    public void SetImage(Asset<Texture2D> texture)
    {
        _texture = texture;
    }

    #region 尺寸解析

    protected override float ResolveWidth(CalculatedStyle topMostDimensions)
    {
        return AllowResizingDimensions ? _texture.Value.Width : base.ResolveWidth(topMostDimensions);
    }

    protected override float ResolveHeight(CalculatedStyle topMostDimensions)
    {
        return AllowResizingDimensions ? _texture.Value.Height : base.ResolveHeight(topMostDimensions);
    }

    #endregion

    #region 绘制

    protected override void DrawSelf(SpriteBatchX spriteBatch)
    {
        if (_texture == null) return;

        bool pushed = false;
        if (SamplerStateOverride != null && !ReferenceEquals(spriteBatch.CurrentState.SamplerState, SamplerStateOverride))
        {
            spriteBatch.PushWithSamplerState(SamplerStateOverride);
            pushed = true;
        }

        try
        {
            var texture2D = _texture.Value;
            var dimensions = GetDimensions();
            var reveal = MathHelper.Clamp(HorizontalRevealProgress, 0f, 1f);

            if (ScaleToFit)
            {
                DrawScaleToFit(spriteBatch, texture2D, dimensions, reveal);
            }
            else
            {
                DrawWithTransform(spriteBatch, texture2D, dimensions, reveal);
            }
        }
        finally
        {
            if (pushed)
                spriteBatch.Pop();
        }
    }

    /// <summary>
    /// 拉伸填充模式绘制
    /// </summary>
    private void DrawScaleToFit(SpriteBatchX spriteBatch, Texture2D texture, CalculatedStyle dimensions, float reveal)
    {
        if (reveal < 1f && HorizontalRevealBlurWidth > 0f)
        {
            DrawWithBlurEdge(spriteBatch, texture, dimensions.ToRectangle(), Color, reveal);
        }
        else if (reveal < 1f)
        {
            var destRect = dimensions.ToRectangle();
            var srcRect = new Rectangle(0, 0, (int)(texture.Width * reveal), texture.Height);
            destRect.Width = (int)(destRect.Width * reveal);
            spriteBatch.Draw(texture, destRect, srcRect, Color);
        }
        else
        {
            spriteBatch.Draw(texture, dimensions.ToRectangle(), Color);
        }
    }

    /// <summary>
    /// 带变换模式绘制（缩放、旋转）
    /// </summary>
    private void DrawWithTransform(SpriteBatchX spriteBatch, Texture2D texture, CalculatedStyle dimensions, float reveal)
    {
        var position = dimensions.Position() + new Vector2(dimensions.Width, dimensions.Height) * NormalizedOrigin;
        if (RemoveFloatingPointsFromDrawPosition)
            position = position.Floor();

        if (reveal < 1f)
        {
            DrawPartialWithTransform(spriteBatch, texture, position, reveal);
        }
        else
        {
            spriteBatch.Draw(texture, position, null, Color, Rotation,
                texture.Size() * NormalizedOrigin, ImageScale, SpriteEffects.None, 0f);
        }
    }

    /// <summary>
    /// 绘制部分纹理（带变换）
    /// </summary>
    private void DrawPartialWithTransform(SpriteBatchX spriteBatch, Texture2D texture, Vector2 position, float reveal)
    {
        var origin = texture.Size() * NormalizedOrigin;
        var scaledSize = texture.Size() * ImageScale;
        var srcRect = new Rectangle(0, 0, (int)(texture.Width * reveal), texture.Height);

        var drawPos = position;
        if (NormalizedOrigin.X > 0f)
        {
            drawPos.X -= scaledSize.X * (1f - reveal) * NormalizedOrigin.X;
        }

        spriteBatch.Draw(texture, drawPos, srcRect, Color, Rotation, origin, ImageScale, SpriteEffects.None, 0f);
    }

    #endregion

    #region 虚化边缘绘制

    /// <summary>
    /// 绘制带虚化边缘的纹理（ScaleToFit模式）
    /// </summary>
    private void DrawWithBlurEdge(SpriteBatchX spriteBatch, Texture2D texture, Rectangle destRect, Color color, float revealProgress)
    {
        const int blurSteps = 5;
        var blurWidthPixels = HorizontalRevealBlurWidth;
        var blurWidthNormalized = blurWidthPixels / texture.Width;
        var visibleWidth = texture.Width * revealProgress;

        if (visibleWidth <= blurWidthPixels)
        {
            // 完全在虚化范围内
            var alpha = visibleWidth / blurWidthPixels;
            var srcRect = new Rectangle(0, 0, (int)visibleWidth, texture.Height);
            var partialDest = destRect;
            partialDest.Width = (int)(destRect.Width * revealProgress);
            spriteBatch.Draw(texture, partialDest, srcRect, color * alpha);
        }
        else
        {
            // 绘制不透明部分
            var solidWidth = visibleWidth - blurWidthPixels;
            var solidProgress = solidWidth / texture.Width;

            if (solidWidth > 0)
            {
                var solidSrcRect = new Rectangle(0, 0, (int)solidWidth, texture.Height);
                var solidDestRect = destRect;
                solidDestRect.Width = (int)(destRect.Width * solidProgress);
                spriteBatch.Draw(texture, solidDestRect, solidSrcRect, color);
            }

            // 绘制虚化过渡部分
            var blurStepWidth = blurWidthPixels / blurSteps;
            var blurStepProgress = blurStepWidth / texture.Width;

            for (int i = 0; i < blurSteps; i++)
            {
                var alpha = 1f - ((float)i / blurSteps);
                var stepProgress = solidProgress + (i + 0.5f) * blurStepProgress;

                var blurSrcRect = new Rectangle(
                    (int)(solidWidth + i * blurStepWidth),
                    0,
                    (int)blurStepWidth + 1,
                    texture.Height
                );
                var blurDestRect = new Rectangle(
                    (int)(destRect.X + destRect.Width * (solidProgress + i * blurStepProgress)),
                    destRect.Y,
                    (int)(destRect.Width * blurStepProgress) + 1,
                    destRect.Height
                );

                spriteBatch.Draw(texture, blurDestRect, blurSrcRect, color * alpha);
            }
        }
    }

    #endregion
}
