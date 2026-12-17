#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Common.Graphics;

/// <summary>
/// 世界空间静态层缓存：把「只随光照/内容缓慢变化」的世界绘制缓存成一张 RT，
/// 每帧只画一次整图，而不是重放成百上千个 SpriteBatch.Draw。
/// 从 LuxSR 复制到本体，确保禁用 LuxSR 时本体仍可独立加载/运行。
/// </summary>
public sealed class StaticWorldLayer
{
    /// <summary>全局开关（A/B 与出问题时一键回退）。</summary>
    public static bool Enabled { get; set; } = true;

    /// <summary>默认最大刷新间隔（秒）：光照/内容没变时最多这么久重画一次。</summary>
    public static float DefaultMaxAgeSeconds { get; set; } = 0.5f;

    /// <summary>RT 单边上限，防止误传巨大的世界矩形把显存吃光。</summary>
    public const int MaxSize = 4096;

    private readonly Rectangle _worldRect;
    private readonly float _pixelScale;
    private RenderTarget2D? _target;
    private SpriteBatch? _batch;
    private int _stateKey;
    private double _lastRefreshTime = double.NegativeInfinity;
    private bool _hasContent;
    private bool _loggedFailure;

    /// <param name="worldRect">缓存覆盖的世界像素矩形（固定不动，不是跟随相机的窗口）。</param>
    /// <param name="pixelScale">1 texel 对应多少世界像素的倒数（1 = 1:1）。</param>
    public StaticWorldLayer(Rectangle worldRect, float pixelScale = 1f)
    {
        _worldRect = worldRect;
        _pixelScale = Math.Clamp(pixelScale, 0.25f, 4f);
    }

    public Rectangle WorldRect => _worldRect;

    /// <summary>已经至少成功渲染过一次。</summary>
    public bool HasContent => _hasContent && _target is { IsDisposed: false };

    /// <summary>强制下一帧重画（内容/布局变化时调用）。</summary>
    public void Invalidate() => _hasContent = false;

    /// <summary>
    /// 按需刷新缓存。返回缓存当前是否可用。
    /// </summary>
    public bool Prepare(GraphicsDevice device, int stateKey, Action<SpriteBatch> drawWorld,
        float maxAgeSeconds = -1f)
    {
        if (!Enabled || Main.dedServ || Main.gameMenu || Main.gamePaused || Main.playerInventory
            || Main.instance is null)
        {
            return HasContent;
        }

        float interval = maxAgeSeconds >= 0f ? maxAgeSeconds : DefaultMaxAgeSeconds;
        double now = Environment.TickCount64 * 0.001;
        bool stale = !HasContent || _stateKey != stateKey || now - _lastRefreshTime >= interval;
        if (!stale)
            return HasContent;

        EnsureTarget(device);

        RenderTargetBinding[] savedTargets = device.GetRenderTargets();
        Viewport savedViewport = device.Viewport;
        Rectangle savedScissor = device.ScissorRectangle;
        bool ok = false;
        try
        {
            device.SetRenderTarget(_target);
            device.Clear(Color.Transparent);

            _batch ??= new SpriteBatch(device);
            Matrix transform =
                Matrix.CreateScale(_pixelScale) *
                Matrix.CreateTranslation(-_worldRect.X * _pixelScale, -_worldRect.Y * _pixelScale, 0f);

            _batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
                DepthStencilState.None, RasterizerState.CullNone, null, transform);
            drawWorld(_batch);
            _batch.End();
            ok = true;
        }
        catch (Exception e)
        {
            if (!_loggedFailure)
            {
                _loggedFailure = true;
                ModLoader.GetMod("Luxcinder")?.Logger.Warn(
                    $"[Luxcinder] StaticWorldLayer render failed ({_worldRect}): {e}");
            }

            try
            {
                _batch?.End();
            }
            catch (InvalidOperationException)
            {
                // Begin 没成功时 End 会抛；这里只负责收尾。
            }
        }
        finally
        {
            device.SetRenderTargets(savedTargets);
            device.Viewport = savedViewport;
            device.ScissorRectangle = savedScissor;
        }

        if (ok)
        {
            _stateKey = stateKey;
            _lastRefreshTime = now;
            _hasContent = true;
        }

        return HasContent;
    }

    /// <summary>
    /// 把缓存整图按世界坐标画出来（自己 <c>Begin/End</c>；调用前不能有正在进行的 SpriteBatch）。
    /// </summary>
    public void Draw(SamplerState? sampler = null)
    {
        if (!HasContent || Main.instance is null)
            return;

        SpriteBatch batch = _batch ??= new SpriteBatch(Main.instance.GraphicsDevice);
        Vector2 position = _worldRect.TopLeft() - Main.screenPosition;
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, sampler ?? SamplerState.PointClamp,
            DepthStencilState.None, RasterizerState.CullNone, null, Main.GameViewMatrix.TransformationMatrix);
        batch.Draw(_target, position, null, Color.White, 0f, Vector2.Zero,
            1f / _pixelScale, SpriteEffects.None, 0f);
        batch.End();
    }

    /// <summary>丢弃引用（不 Dispose，卸载路径保持项目纪律）。</summary>
    public void Release()
    {
        _batch = null;
        _target = null;
        _hasContent = false;
    }

    private void EnsureTarget(GraphicsDevice device)
    {
        int width = Math.Clamp((int)MathF.Ceiling(_worldRect.Width * _pixelScale), 1, MaxSize);
        int height = Math.Clamp((int)MathF.Ceiling(_worldRect.Height * _pixelScale), 1, MaxSize);

        if (_target is { IsDisposed: false } && _target.Width == width && _target.Height == height)
            return;

        _target?.Dispose();
        _target = new RenderTarget2D(device, width, height, false, SurfaceFormat.Color,
            DepthFormat.None, 0, RenderTargetUsage.DiscardContents);
    }
}
