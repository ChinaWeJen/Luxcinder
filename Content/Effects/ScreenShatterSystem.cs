using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Audio;
using Terraria.Graphics.Effects;
using Terraria.Graphics.Shaders;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Effects;

/// <summary>
/// 全屏「碎屏」：Voronoi 碎片 + 裂纹辉光，走 tML 的 Filter 后处理（<c>ScreenShatter.fx</c>）。
/// <para>
/// 做法：Filter 直接拿到当前屏幕纹理（s0），shader 按细胞切碎、每片沿焦点方向漂移 + 自旋、
/// 片缝压暗并叠辉光；<c>uOpacity</c> 归零时退化成原画面，所以不需要 RenderTarget 抓屏，
/// 也不会在绘制阶段切渲染目标。
/// </para>
/// <para>用法：<c>ScreenShatterSystem.Shatter(世界坐标);</c>（只在本机客户端生效）</para>
/// </summary>
public sealed class ScreenShatterSystem : ModSystem
{
    private const string FilterKey = "Luxcinder:ScreenShatter";

    private static readonly Color DefaultGlowColor = new(226, 208, 255);

    private static Asset<Effect> _asset;
    private static Filter _filter;

    private static int _ticks;
    private static int _remaining;
    private static float _strength;
    private static Vector2 _focusUv = new(0.5f, 0.5f);

    /// <summary>是否正在碎屏（只对本机客户端有意义）。</summary>
    public static bool IsActive => _remaining > 0;

    public override bool IsLoadingEnabled(Mod mod) => !Main.dedServ;

    public override void Load()
    {
        if (Main.dedServ)
            return;

        _asset = ModContent.Request<Effect>("Luxcinder/Assets/Shaders/ScreenShatter", AssetRequestMode.ImmediateLoad);
        _filter = new Filter(new ScreenShaderData(_asset, "ScreenShatterPass"), EffectPriority.VeryHigh);
        Filters.Scene[FilterKey] = _filter;
    }

    public override void Unload()
    {
        // Unload 可能在后台线程执行：这里只丢引用，不碰 GPU 资源。
        _filter = null;
        _asset = null;
        _remaining = 0;
    }

    public override void OnWorldUnload()
    {
        Clear();
    }

    /// <summary>
    /// 触发碎屏。<paramref name="worldFocus"/> 是裂纹焦点（通常取 Boss / 受击点世界坐标）。
    /// </summary>
    /// <param name="strength">碎片分离强度（0.6~1.6 比较合适）。</param>
    /// <param name="ticks">持续帧数（40~48 左右）。</param>
    /// <param name="shakePower">同时震屏强度；填 0 表示不震。</param>
    /// <param name="playSound">是否播玻璃碎裂音效。</param>
    public static void Shatter(Vector2 worldFocus, float strength = 1f, int ticks = 42,
        float shakePower = 7f, bool playSound = true)
    {
        if (Main.dedServ || ticks <= 0 || strength <= 0f)
            return;

        _strength = MathHelper.Clamp(strength, 0.2f, 2f);
        _ticks = ticks;
        _remaining = ticks;

        Vector2 screen = worldFocus - Main.screenPosition;
        Vector2 size = new(Math.Max(Main.screenWidth, 1), Math.Max(Main.screenHeight, 1));
        _focusUv = Vector2.Clamp(screen / size, Vector2.Zero, Vector2.One);

        if (Filters.Scene[FilterKey] is not null)
            Filters.Scene.Activate(FilterKey);

        if (playSound)
            SoundEngine.PlaySound(SoundID.Shatter with { Volume = 1.05f, Pitch = -0.18f }, worldFocus);

        if (shakePower > 0f)
            ScreenShakeSystem.ShakeAt(worldFocus, shakePower, 1600f);
    }

    /// <summary>以屏幕中心为焦点碎屏（没有明确世界坐标时用）。</summary>
    public static void ShatterScreen(float strength = 1f, int ticks = 42, float shakePower = 0f, bool playSound = true)
    {
        Vector2 center = Main.screenPosition + new Vector2(Main.screenWidth, Main.screenHeight) * 0.5f;
        Shatter(center, strength, ticks, shakePower, playSound);
    }

    /// <summary>立刻停止并让屏幕恢复。</summary>
    public static void Clear()
    {
        _remaining = 0;
        _ticks = 0;

        if (!Main.dedServ && Filters.Scene[FilterKey] is not null)
            Filters.Scene.Deactivate(FilterKey);
    }

    public override void PostUpdateEverything()
    {
        if (_remaining <= 0)
            return;

        float progress = 1f - _remaining / (float)_ticks;   // 0 → 1
        float ease = 1f - MathF.Pow(1f - progress, 3f);     // 碎片先快后慢地散开
        float separation = _strength * (0.10f + 0.95f * ease);
        float fade = progress < 0.42f
            ? 1f
            : 1f - MathHelper.SmoothStep(0f, 1f, (progress - 0.42f) / 0.58f);

        if (_filter?.GetShader() is { } shader)
        {
            shader.UseIntensity(separation);
            shader.UseOpacity(MathHelper.Clamp(fade, 0f, 1f));
            shader.UseProgress(progress);
            shader.UseColor(DefaultGlowColor);
            shader.Shader.Parameters["uFocus"]?.SetValue(_focusUv);
        }

        _remaining--;
        if (_remaining <= 0 && Filters.Scene[FilterKey] is not null)
            Filters.Scene.Deactivate(FilterKey);
    }
}
