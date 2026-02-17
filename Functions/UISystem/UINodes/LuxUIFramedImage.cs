using Luxcinder.Core.Renderer;
using Luxcinder.Functions.UISystem.UICore;
using ReLogic.Content;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria.UI;

namespace Luxcinder.Functions.UISystem.UINodes;

/// <summary>
/// 帧动画图片组件，支持多帧纹理自动播放
/// </summary>
public class LuxUIFramedImage : LuxUIContainer
{
    #region 字段

    private Asset<Texture2D> _texture;
    private int _frames;
    private int _frameTime;
    private int _currentFrame = 0;
    private int _frameCounter = 0;

    #endregion

    #region 属性

    /// <summary>
    /// 图片缩放比例
    /// </summary>
    public float ImageScale { get; set; }

    /// <summary>
    /// 图片颜色
    /// </summary>
    public Color Color { get; set; } = Color.White;

    /// <summary>
    /// 归一化原点坐标
    /// </summary>
    public Vector2 NormalizedOrigin { get; set; }

    /// <summary>
    /// 总帧数
    /// </summary>
    public int Frames
    {
        get => _frames;
        set
        {
            if (value <= 0)
                return;

            _frames = value;
            if (_frames > 0)
                _currentFrame %= _frames;
        }
    }

    /// <summary>
    /// 每帧持续时间（帧数）
    /// </summary>
    public int FrameTime
    {
        get => _frameTime;
        set
        {
            if (value > 0) _frameTime = value;
        }
    }

    #endregion

    public override bool ContainsPoint(Vector2 point)
    {
        if (!Visible)
            return false;

        if (_texture == null || _frames <= 0)
            return base.ContainsPoint(point);

        var texture2D = _texture.Value;
        var srcRect = texture2D.Frame(1, _frames, 0, _currentFrame);
        Vector2 frameSize = new Vector2(srcRect.Width, srcRect.Height);

        float scale = ImageScale;
        if (scale <= 0.0001f)
            scale = 0.0001f;

        var dimensions = GetDimensions();
        Vector2 position = dimensions.Position() + new Vector2(dimensions.Width, dimensions.Height) * NormalizedOrigin;
        Vector2 origin = frameSize * NormalizedOrigin;

        float x = position.X - origin.X * scale;
        float y = position.Y - origin.Y * scale;
        float w = frameSize.X * scale;
        float h = frameSize.Y * scale;

        return point.X >= x && point.Y >= y && point.X <= x + w && point.Y <= y + h;
    }

    /// <summary>
    /// 初始化帧动画图片
    /// </summary>
    /// <param name="texture">纹理资源</param>
    /// <param name="frames">总帧数</param>
    /// <param name="frameTime">每帧持续时间（帧数）</param>
    public LuxUIFramedImage(Asset<Texture2D> texture, int frames, int frameTime)
    {
        SetImage(texture);
        NormalizedOrigin = Vector2.One;
        ImageScale = 1f;
        Frames = frames;
        FrameTime = frameTime;
    }

    /// <summary>
    /// 设置图片纹理
    /// </summary>
    public void SetImage(Asset<Texture2D> texture)
    {
        if (ReferenceEquals(_texture, texture))
            return;

        _texture = texture;
        ResetAnimation();
    }

    public void ResetAnimation()
    {
        _currentFrame = 0;
        _frameCounter = 0;
    }

    #region 尺寸解析

    protected override float ResolveWidth(CalculatedStyle topMostDimensions)
    {
        if (_texture == null) return base.ResolveWidth(topMostDimensions);
        return _texture.Value.Frame(1, _frames, 0, _currentFrame).Width;
    }

    protected override float ResolveHeight(CalculatedStyle topMostDimensions)
    {
        if (_texture == null) return base.ResolveHeight(topMostDimensions);
        return _texture.Value.Frame(1, _frames, 0, _currentFrame).Height;
    }

    #endregion

    #region 更新

    public override void Update(GameTime gameTime)
    {
        if (_frameTime > 0)
        {
            _frameCounter++;
            if (_frameCounter >= _frameTime)
            {
                _frameCounter = 0;
                _currentFrame = (_currentFrame + 1) % _frames;
            }
        }
        base.Update(gameTime);
    }

    #endregion

    #region 绘制

    protected override void DrawSelf(SpriteBatchX spriteBatch)
    {
        if (_texture == null) return;

        var texture2D = _texture.Value;
        var dimensions = GetDimensions();
        var srcRect = texture2D.Frame(1, _frames, 0, _currentFrame);
        var frameSize = new Vector2(srcRect.Width, srcRect.Height);
        var position = dimensions.Position() + new Vector2(dimensions.Width, dimensions.Height) * NormalizedOrigin;

        spriteBatch.Draw(texture2D, position, srcRect, Color, 0f, frameSize * NormalizedOrigin, ImageScale,
            SpriteEffects.None, 0f);
    }

    #endregion
}
