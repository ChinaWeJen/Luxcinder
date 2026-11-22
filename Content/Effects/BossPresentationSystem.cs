using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.Graphics.Effects;
using Terraria.Graphics.Shaders;
using Terraria.ModLoader;

namespace Luxcinder.Content.Effects;

/// <summary>
/// 通用「演出层」：全屏闪光 / 暗角 / 停帧。
/// 只影响本机客户端观感，不改战斗逻辑（停帧只冻结被点名的 NPC）。
/// 用法：
/// <code>
/// BossPresentationSystem.Flash(new Color(235, 210, 255), ticks: 6, startAlpha: 0.55f);
/// BossPresentationSystem.Vignette(0.45f, ticks: 90);
/// BossPresentationSystem.HitStop(npc, ticks: 5);
/// </code>
/// </summary>
public sealed class BossPresentationSystem : ModSystem
{
    private static Color _flashColor = Color.White;
    private static float _flashStartAlpha;
    private static int _flashTicks;
    private static int _flashRemaining;

    private static float _vignetteStrength;
    private static int _vignetteTicks;
    private static int _vignetteRemaining;

    private static Texture2D _vignetteTexture;
    private static Texture2D _pixel;

    // 屏幕模糊（Terraria Filter 链）
    private const string BlurFilterKey = "Luxcinder:ScreenBlur";
    private static Asset<Effect> _blurAsset;
    private static Filter _blurFilter;
    private static float _blurIntensity;
    private static float _blurMaxOpacity = 1f;
    private static bool _blurHold;
    private static int _blurTicks;
    private static int _blurRemaining;

    // whoAmI → 停帧结束的 Main.GameUpdateCount
    private static readonly Dictionary<int, uint> FrozenUntil = new();

    public override bool IsLoadingEnabled(Mod mod) => !Main.dedServ;

    public override void Load()
    {
        if (Main.dedServ)
            return;

        _blurAsset = ModContent.Request<Effect>("Luxcinder/Assets/Shaders/ScreenBlur", AssetRequestMode.ImmediateLoad);
        _blurFilter = new Filter(new ScreenShaderData(_blurAsset, "ScreenBlurPass"), EffectPriority.VeryHigh);
        Filters.Scene[BlurFilterKey] = _blurFilter;
    }

    // ── 公共 API ────────────────────────────────────────────────

    /// <summary>全屏闪光（AlphaBlend）。ticks 内从 startAlpha 线性淡到 0。</summary>
    public static void Flash(Color color, int ticks, float startAlpha = 0.55f)
    {
        if (Main.dedServ || ticks <= 0)
            return;

        _flashColor = color;
        _flashStartAlpha = MathHelper.Clamp(startAlpha, 0f, 1f);
        _flashTicks = ticks;
        _flashRemaining = ticks;
    }

    /// <summary>屏幕暗角。ticks 内从 strength 淡到 0。</summary>
    public static void Vignette(float strength, int ticks)
    {
        if (Main.dedServ || ticks <= 0)
            return;

        _vignetteStrength = MathHelper.Clamp(strength, 0f, 1f);
        _vignetteTicks = ticks;
        _vignetteRemaining = ticks;
    }

    /// <summary>屏幕模糊（Terraria Filter 链，16-tap）。intensity 为像素半径，ticks 内呈 0→1→0 包络。</summary>
    public static void Blur(float intensity, int ticks, float maxOpacity = 1f, bool hold = false)
    {
        if (Main.dedServ || ticks <= 0 || intensity <= 0f)
            return;

        _blurIntensity = MathHelper.Clamp(intensity, 0.5f, 24f);
        _blurTicks = ticks;
        _blurRemaining = ticks;
        _blurMaxOpacity = MathHelper.Clamp(maxOpacity, 0f, 1f);
        _blurHold = hold;

        if (Filters.Scene[BlurFilterKey] is null)
            return;

        Filters.Scene.Activate(BlurFilterKey);
    }

    /// <summary>停帧：让指定 NPC 的 AI 暂停 ticks 帧（玩家照常行动/输出）。</summary>
    public static void HitStop(NPC npc, int ticks)
    {
        if (Main.dedServ || npc is null || !npc.active || ticks <= 0)
            return;

        uint until = Main.GameUpdateCount + (uint)ticks;
        if (FrozenUntil.TryGetValue(npc.whoAmI, out uint existing) && existing > until)
            until = existing;
        FrozenUntil[npc.whoAmI] = until;
    }

    /// <summary>该 NPC 是否处于停帧中（AI 里查到就早退）。</summary>
    public static bool IsFrozen(NPC npc)
    {
        if (npc is null || FrozenUntil.Count == 0)
            return false;

        if (!FrozenUntil.TryGetValue(npc.whoAmI, out uint until))
            return false;

        if (Main.GameUpdateCount >= until)
        {
            FrozenUntil.Remove(npc.whoAmI);
            return false;
        }

        return true;
    }

    // ── 生命周期 ────────────────────────────────────────────────

    public override void OnWorldUnload()
    {
        ClearAll();
    }

    public override void Unload()
    {
        ClearAll();
        // 注意：Unload 在后台线程执行，不能 Dispose GPU 纹理（FNA3D 会抛 ThreadStateException 并导致卸载失败）。
        // 256×256 的小纹理直接交给 GC/设备重置处理即可。
        _vignetteTexture = null;
        _pixel = null;
        _blurFilter = null;
        _blurAsset = null;
    }

    public static void ClearAll()
    {
        _flashRemaining = 0;
        _flashTicks = 0;
        _vignetteRemaining = 0;
        _vignetteTicks = 0;
        _vignetteStrength = 0f;
        _blurRemaining = 0;
        _blurTicks = 0;
        _blurIntensity = 0f;
        _blurHold = false;
        FrozenUntil.Clear();

        if (!Main.dedServ && Filters.Scene[BlurFilterKey] is not null)
            Filters.Scene.Deactivate(BlurFilterKey);
    }

    public override void PostUpdateEverything()
    {
        EnsureTextures();

        if (_flashRemaining > 0)
            _flashRemaining--;
        if (_vignetteRemaining > 0)
            _vignetteRemaining--;

        UpdateBlur();
    }

    private static void UpdateBlur()
    {
        if (_blurRemaining <= 0)
            return;

        float progress = 1f - _blurRemaining / (float)_blurTicks;
        float alpha;
        if (_blurHold)
        {
            // 淡入 12% → 保持 → 末尾 18% 淡出
            float fadeIn = MathHelper.Clamp(progress / 0.12f, 0f, 1f);
            float fadeOut = MathHelper.Clamp((1f - progress) / 0.18f, 0f, 1f);
            alpha = MathF.Min(fadeIn, fadeOut) * _blurMaxOpacity;
        }
        else
        {
            alpha = MathF.Sin(progress * MathF.PI) * _blurMaxOpacity;
        }

        if (_blurFilter is not null)
        {
            ScreenShaderData shader = _blurFilter.GetShader();
            shader?.UseIntensity(_blurIntensity);
            shader?.UseOpacity(alpha);
        }

        _blurRemaining--;
        if (_blurRemaining <= 0 && Filters.Scene[BlurFilterKey] is not null)
            Filters.Scene.Deactivate(BlurFilterKey);
    }

    // ── 绘制（世界层之后、UI 之前） ─────────────────────────────

    public override void PostDrawTiles()
    {
        bool drawFlash = _flashRemaining > 0 && _flashTicks > 0;
        bool drawVignette = _vignetteRemaining > 0 && _vignetteTicks > 0
            && _vignetteTexture is { IsDisposed: false };
        if (!drawFlash && !drawVignette)
            return;

        if (_pixel is null || _pixel.IsDisposed)
            return;

        SpriteBatch sb = Main.spriteBatch;
        // PostDrawTiles 时 SpriteBatch 处于 End 状态（参考 NightmareFlowerbedSystem），
        // 直接 Begin 自绘，不需要先 End；结束后也不再恢复 Begin。
        sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
            DepthStencilState.None, Main.Rasterizer, null, Matrix.Identity);

        var fullscreen = new Rectangle(0, 0, Main.screenWidth, Main.screenHeight);

        if (drawFlash)
        {
            float t = _flashRemaining / (float)_flashTicks;
            Color color = _flashColor * (_flashStartAlpha * t);
            sb.Draw(_pixel, fullscreen, null, color);
        }

        if (drawVignette)
        {
            float t = _vignetteRemaining / (float)_vignetteTicks;
            sb.Draw(_vignetteTexture, fullscreen, null, Color.White * (_vignetteStrength * t));
        }

        sb.End();
    }

    /// <summary>在非绘制阶段创建资源（避免 SpriteBatch 打开时 SetData）。</summary>
    private static void EnsureTextures()
    {
        if (_pixel is null || _pixel.IsDisposed)
            _pixel = TextureAssets.MagicPixel.Value;

        if (_vignetteTexture is { IsDisposed: false })
            return;

        if (Main.instance?.GraphicsDevice is not { } gd)
            return;

        const int size = 256;
        var data = new Color[size * size];
        const float half = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++)
        {
            float ny = (y - half) / half;
            for (int x = 0; x < size; x++)
            {
                float nx = (x - half) / half;
                float r = MathF.Sqrt(nx * nx + ny * ny);
                float a = MathHelper.SmoothStep(0f, 1f, MathHelper.Clamp((r - 0.52f) / 0.48f, 0f, 1f));
                data[y * size + x] = new Color(0f, 0f, 0f, a);
            }
        }

        _vignetteTexture = new Texture2D(gd, size, size);
        _vignetteTexture.SetData(data);
    }
}
