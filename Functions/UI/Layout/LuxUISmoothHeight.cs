using System;
using Luxcinder.Functions.UI.Core;
using Luxcinder.VFXLibrary.UIsEffect.Animation;
using Microsoft.Xna.Framework;

namespace Luxcinder.Functions.UI.Layout;

/// <summary>
/// 平滑高度容器：根据子元素目标高度做阻尼插值，避免 UI 因内容高度变化产生“跳一下”的观感。
/// <para/>
/// 典型用途：
/// - 文本换段导致换行数变化：让下方选项/按钮的整体位置平滑过渡
/// - 动态列表增删：让面板高度随内容缓动而非瞬切
/// </summary>
public class LuxUISmoothHeight : LuxUIContainer
{
    /// <summary>高度平滑时间（秒）。越小越“跟手”，越大越“柔”。</summary>
    public float SmoothDurationSeconds { get; set; } = 0.12f;

    /// <summary>与目标高度的差小于该阈值时直接吸附（像素）。</summary>
    public float SnapPixels { get; set; } = 0.5f;

    /// <summary>是否把不可见子元素也计入目标高度。</summary>
    public bool IncludeInvisibleChildren { get; set; } = true;

    /// <summary>目标外部高度下限。用于让内容较少时的容器尺寸保持稳定。</summary>
    public float MinimumTargetOuterHeight { get; set; }

    /// <summary>是否在 Update 中自动推进。关闭后由布局所有者调用 <see cref="Advance"/>。</summary>
    public bool UpdateAutomatically { get; set; } = true;

    /// <summary>提交给布局系统的高度是否取整到像素。</summary>
    public bool UseWholePixels { get; set; }

    /// <summary>使用带轻微回弹的弹簧过渡，而不是普通指数阻尼。</summary>
    public bool UseSpring { get; set; }

    public float SpringStrength { get; set; } = 170f;

    public float SpringDamping { get; set; } = 19f;

    private bool _initialized;
    private float _currentOuterHeight;
    private float _velocity;

    public LuxUISmoothHeight()
    {
        // 初始阶段先按 AutoGrow 给出一个合理高度，避免第一帧高度为 0。
        Height.SetAuto(true);
    }

    public void ResetSmoothing()
    {
        _initialized = false;
        _velocity = 0f;
    }

    public override void Update(GameTime gameTime)
    {
        if (UpdateAutomatically)
            Advance((float)gameTime.ElapsedGameTime.TotalSeconds);

        base.Update(gameTime);
    }

    public void Advance(float elapsedSeconds)
    {
        float dt = float.IsFinite(elapsedSeconds) && elapsedSeconds > 0f ? elapsedSeconds : 0f;
        float target = ComputeTargetOuterHeight();

        if (!_initialized)
        {
            _initialized = true;
            _currentOuterHeight = target;
        }
        else
        {
            if (UseSpring)
            {
                UISpringAnimation.Update(ref _currentOuterHeight, ref _velocity, target, dt, SpringStrength, SpringDamping);
                _currentOuterHeight = Math.Max(0f, _currentOuterHeight);
            }
            else
            {
                _currentOuterHeight = SmoothDurationSeconds <= 0f
                    ? target
                    : UIExponentialApproach.Update(_currentOuterHeight, target, 1f / Math.Max(0.0001f, SmoothDurationSeconds), dt);
            }

            if (MathF.Abs(_currentOuterHeight - target) <= SnapPixels && MathF.Abs(_velocity) <= 1f)
            {
                _currentOuterHeight = target;
                _velocity = 0f;
            }
        }

        float layoutHeight = UseWholePixels ? MathF.Round(_currentOuterHeight) : _currentOuterHeight;
        Height.Set(layoutHeight, 0f);
        Height.SetAuto(false);
    }

    private float ComputeTargetOuterHeight()
    {
        float h = 0f;
        for (int i = 0; i < Children.Count; i++)
        {
            var child = Children[i];
            if (!IncludeInvisibleChildren && !child.Visible)
                continue;

            h += child.ResolvedOuterHeight;
        }

        // 与现有布局体系保持一致：OuterHeight 包含自身 padding/margin。
        h += PaddingTop + PaddingBottom + MarginTop + MarginBottom;
        return Math.Max(Math.Max(0f, MinimumTargetOuterHeight), h);
    }

}
