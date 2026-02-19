#nullable enable
using System;
using Luxcinder.Functions.UISystem.UICore;
using Microsoft.Xna.Framework;

namespace Luxcinder.Functions.UISystem.UINodes.Layout;

/// <summary>
/// 垂直滚动视图：固定大小的 Viewport + 可变高度的 Content。
/// - 滚轮滚动（以 120 为一档）
/// - 自动夹紧滚动范围
/// </summary>
public sealed class LuxUIScrollView : LuxUIContainer
{
    private const float DefaultScrollStepPixelsPerNotch = 22f;

    private readonly LuxUIContainer _viewport;
    private readonly LuxUIContainer _contentHost;
    private float _scrollOffset;

    public float ScrollStepPixelsPerNotch { get; set; } = DefaultScrollStepPixelsPerNotch;
    public float ScrollOffset => _scrollOffset;

    public LuxUIContainer Viewport => _viewport;
    public LuxUIContainer ContentHost => _contentHost;

    public LuxUIScrollView()
    {
        Width.Set(0f, 1f);
        Height.Set(0f, 1f);

        _viewport = new LuxUIContainer { OverflowHidden = true };
        _viewport.Width.Set(0f, 1f);
        _viewport.Height.Set(0f, 1f);
        _viewport.OnScrollWheel += HandleScrollWheel;
        AddChild(_viewport);

        _contentHost = new LuxUIContainer();
        _contentHost.Width.Set(0f, 1f);
        _contentHost.Height.SetAuto(true);
        _viewport.AddChild(_contentHost);
    }

    public void ScrollToTop()
    {
        _scrollOffset = 0f;
        ApplyScroll();
    }

    public override void Update(GameTime gameTime)
    {
        base.Update(gameTime);
        ClampAndApply();
    }

    private void HandleScrollWheel(LuxUIScrollWheelEvent evt, LuxUIContainer listeningElement)
    {
        int notch = evt.ScrollWheelValue / 120;
        if (notch == 0)
            return;

        _scrollOffset -= notch * ScrollStepPixelsPerNotch;
        ClampAndApply();
    }

    private void ClampAndApply()
    {
        float viewportHeight = _viewport.ResolvedInnerHeight;
        float contentHeight = _contentHost.ResolvedOuterHeight;
        float max = Math.Max(0f, contentHeight - viewportHeight);

        _scrollOffset = MathHelper.Clamp(_scrollOffset, 0f, max);
        ApplyScroll();
    }

    private void ApplyScroll()
    {
        _contentHost.Top.Set(-_scrollOffset, 0f);
    }
}

