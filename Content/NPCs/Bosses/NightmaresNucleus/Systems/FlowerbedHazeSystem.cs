using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Graphics.Effects;
using Terraria.Graphics.Shaders;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.NightmaresNucleus.Systems;

/// <summary>
/// 花丛紫雾滤镜 —— **逻辑照 Calamity Fables 的 Crabulon 精神错乱滤镜**（只借逻辑，视觉还是我们自己的
/// <c>FlowerbedHaze.fx</c>）：
/// <list type="bullet">
/// <item>用一个**静态 Opacity**，每帧按固定步长爬升/回落（进 0.08、出 0.03），而不是直接跳变</item>
/// <item>滤镜的 <c>UseOpacity</c> 由自定义 <see cref="ScreenShaderData"/> 每帧读取该值，
///       所以**激活那一帧 opacity≈0**，不会"突然黑一下"</item>
/// <item>只有 opacity 越过阈值才 Activate/Deactivate，避免在边界反复开关（就是黑闪的另一半原因）</item>
/// </list>
/// </summary>
public sealed class FlowerbedHazeSystem : ModSystem
{
    /// <summary>总开关：false = 完全不注册/不驱动这个滤镜（排查黑屏时先停掉）。</summary>
    private const bool Enabled = true;

    private const string FilterKey = "Luxcinder:FlowerbedHaze";
    private const float FadeInStep = 0.08f;
    private const float FadeOutStep = 0.03f;
    private const float ActivateThreshold = 0.05f;
    private const float DeactivateThreshold = 0.015f;

    /// <summary>滤镜不透明度（0~1），由本系统每帧推进，shader 侧只读。</summary>
    internal static float Opacity;

    private static Asset<Effect> _asset;
    private static int _suppressFrames;   // 激活后头 2 帧强制不可见（避开抓屏空帧）
    private static bool _ready;

    public override bool IsLoadingEnabled(Mod mod) => Enabled && !Main.dedServ;

    public override void Load()
    {
        if (Main.dedServ)
            return;

        try
        {
            _asset = ModContent.Request<Effect>("Luxcinder/Assets/Shaders/FlowerbedHaze",
                AssetRequestMode.ImmediateLoad);
            Filters.Scene[FilterKey] = new Filter(new ScreenShaderData(_asset, "HazePass"),
                EffectPriority.Medium);
            Filters.Scene[FilterKey].Load();   // Fables 同款：注册后立刻 Load()
            Main.OnPostDraw += HandlePostDraw;
            _ready = true;
        }
        catch (System.Exception ex)
        {
            Mod.Logger.Warn($"[FlowerbedHaze] filter unavailable: {ex.Message}");
            _asset = null;
        }
    }

    public override void Unload()
    {
        Main.OnPostDraw -= HandlePostDraw;
        _asset = null;
        _ready = false;
        Opacity = 0f;
    }

    public override void OnWorldUnload()
    {
        // 退出世界时滤镜可能还停在"已激活"状态，且 filter.Opacity 保留着旧值；
        // 不彻底关掉的话，主菜单/下一个世界会残留一层紫雾。
        ForceOff();
    }

    public override void PostUpdateEverything()
    {
        if (!Enabled || Main.dedServ)
        {
            Opacity = 0f;
            return;
        }

        if (!_ready || _asset?.Value is not { IsDisposed: false } fx)
            return;

        // 主菜单：同样彻底关掉（原因同上）
        if (Main.gameMenu)
        {
            ForceOff();
            return;
        }

        // 开背包 / 暂停：滤镜一律关掉，否则 UI 上会挂着一层紫雾
        if (Main.playerInventory || Main.gamePaused)
        {
            ForceOff();
            return;
        }

        Player player = Main.LocalPlayer;

        // 只有本体在场才可能进"花丛"；本体一死/脱战，花丛缓存也会被清空，
        // 这里提前判一次可以保证不会拿旧矩形继续维持紫雾。
        bool bossPresent = HasBoss();
        float depth = bossPresent && player is { active: true, dead: false }
            ? NightmareFlowerbedSystem.GetFlowerbedDepth(player.Center)
            : 0f;

        bool shouldBeActive = bossPresent && depth > 0.02f;

        // 固定步长爬升/回落（Fables 的写法），不做 Lerp 追值
        Opacity = shouldBeActive
            ? System.Math.Min(1f, Opacity + FadeInStep)
            : System.Math.Max(0f, Opacity - FadeOutStep);

        Filter filter = Filters.Scene[FilterKey];

        // 关键：滤镜**常驻开关只跟本体存在与否**挂钩。
        // 进出花丛只改 uAmount —— 不再 Activate/Deactivate，就不会有激活那一帧的黑屏。
        if (bossPresent && !filter.IsActive())
        {
            // 激活瞬间 GameEffect.Opacity 必须是 0（Filter.Activate 会把它推成 UseGlobalOpacity）
            Opacity = 0f;
            filter.Opacity = 0f;
            Filters.Scene.Activate(FilterKey);
        }
        else if (!bossPresent && Opacity <= 0.001f && filter.IsActive())
        {
            Filters.Scene.Deactivate(FilterKey);
        }

        // 参数每帧都写好，保证"激活那一帧"用到的就是当前值
        // Filter.IsInUse() 的判定是：!Active 时看 Opacity > 0 —— 所以滤镜没激活时必须把
        // Opacity 归 0，否则它会被当成"仍在使用"，每帧多跑一趟全屏抓屏，
        // 开/关背包、暂停时还会黑一帧。
        if (!filter.IsActive())
        {
            filter.Opacity = 0f;
            return;
        }

        // 强度走 tML 的 GameEffect.Opacity（Filter.Update 会 UseGlobalOpacity 推进去），
        // shader 里再和 uOpacity 相乘 ⇒ 激活帧天然为 0。
        filter.Opacity = Opacity;
        fx.Parameters["uAmount"]?.SetValue(1f);
        fx.Parameters["uTexelSize"]?.SetValue(new Vector2(1f / Main.screenWidth, 1f / Main.screenHeight));
        fx.Parameters["uScreenRes"]?.SetValue(new Vector2(Main.screenWidth, Main.screenHeight));
        fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
        fx.Parameters["uTint"]?.SetValue(new Vector3(0.52f, 0.26f, 1.0f));
        fx.Parameters["uTintStrength"]?.SetValue(0.35f + 0.45f * Opacity);
        fx.Parameters["uVignette"]?.SetValue(0.25f + 0.55f * Opacity);
        fx.Parameters["uEdgeWash"]?.SetValue(0.10f);
        fx.Parameters["uNoiseAmount"]?.SetValue(0.02f);
    }
    /// <summary>
    /// 暂停（含 Win 键失焦）、背包、主菜单：<c>Main.Update</c> 在 <c>DoUpdate</c> 之前就 return 了，
    /// <see cref="PostUpdateEverything"/> 根本不会跑，所以必须在绘制阶段再兜一次，
    /// 否则冻结那一帧的紫雾会一直挂在屏幕上。
    /// 用 <see cref="Main.OnPostDraw"/>（每帧 DoDraw 之后必调，且已在滤镜 EndCapture 之后，
    /// 不受 UI 隐藏 / 地图全屏影响）。
    /// </summary>
    private static void HandlePostDraw(GameTime gameTime)
    {
        if (Main.dedServ || !Enabled)
            return;

        if (Main.gameMenu || Main.gamePaused || Main.playerInventory || !Main.hasFocus)
            ForceOff();
    }

    /// <summary>彻底关掉滤镜：强度归零 + 取消激活 + 参数归零（菜单/暂停/退世界）。</summary>
    private static void ForceOff()
    {
        Opacity = 0f;
        if (Filters.Scene[FilterKey] is not { } filter)
            return;

        filter.Opacity = 0f;
        if (filter.IsActive())
            Filters.Scene.Deactivate(FilterKey);
    }

    private static bool HasBoss()
    {
        int type = ModContent.NPCType<NightmaresNucleus>();
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (npc.active && npc.type == type)
                return true;
        }

        return false;
    }
}

/// <summary>每帧把 <see cref="FlowerbedHazeSystem.Opacity"/> 喂给 UseOpacity（Fables 同款做法）。</summary>
public sealed class FlowerbedHazeShaderData : ScreenShaderData
{
    public FlowerbedHazeShaderData(Asset<Effect> shader, string passName) : base(shader, passName)
    {
    }

    public override void Update(GameTime gameTime)
    {
        UseOpacity(FlowerbedHazeSystem.Opacity);
    }
}
