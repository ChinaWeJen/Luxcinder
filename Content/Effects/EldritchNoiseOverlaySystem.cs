using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Graphics.Effects;
using Terraria.Graphics.Shaders;
using Terraria.ModLoader;
using Luxcinder.Assets.Register;
using Luxcinder.Content.NPCs.Bosses.NightmaresNucleus.Systems;

namespace Luxcinder.Content.Effects;

/// <summary>
/// 低血量「精神污染」屏幕叠层（Filters.Scene）。
/// <list type="bullet">
/// <item>血量 ≤70% 开始出现；越低 uAmount 越大（70%→0% 映射 0→1）；</item>
/// <item>每 0.5 秒（30 tick）换一次图案种子，纹理风格一致但花纹不同；</item>
/// <item>开背包 / 暂停 / 主菜单一律关掉，避免 UI 挂脏。</item>
/// </list>
/// </summary>
public sealed class EldritchNoiseOverlaySystem : ModSystem
{
    private const string FilterKey = "Luxcinder:EldritchNoise";
    private const float HealthThreshold = 0.70f;
    private const int FrameTicks = 30;      // 0.5 秒
    private const int FrameCount = 8;
    private const int GraceTicks = 8;   // 条件闪断时的宽限，避免滤镜一帧熄灭

    private static Asset<Effect> _asset;
    private static int _frameTimer;
    private static int _frameIndex;
    private static float _seed;
    private static float _amount;
    private static bool _ready;
    private static int _graceTicks;

    public override bool IsLoadingEnabled(Mod mod) => !Main.dedServ;

    public override void Load()
    {
        if (Main.dedServ)
            return;

        try
        {
            _asset = ModContent.Request<Effect>("Luxcinder/Assets/Shaders/EldritchScreen",
                AssetRequestMode.ImmediateLoad);
            Filters.Scene[FilterKey] = new Filter(new ScreenShaderData(_asset, "OverlayPass"),
                EffectPriority.Medium);
            Filters.Scene[FilterKey].Load();
            _ready = true;
        }
        catch (Exception ex)
        {
            Mod.Logger.Warn($"[EldritchOverlay] filter unavailable: {ex.Message}");
            _asset = null;
            _ready = false;
        }
    }

    public override void Unload()
    {
        ForceOff();
        _asset = null;
        _ready = false;
        _amount = 0f;
    }

    public override void OnWorldUnload() => ForceOff();

    public override void PostUpdateEverything()
    {
        if (Main.dedServ || !_ready || _asset?.Value is not { IsDisposed: false } effect)
            return;

        if (Main.gameMenu || Main.playerInventory || Main.gamePaused)
        {
            ForceOff();
            return;
        }

        Player player = Main.LocalPlayer;
        if (player is null || !player.active || player.dead || player.ghost)
        {
            ForceOff();
            return;
        }

        // 只在战斗中生效：没有 Boss 就不显示（不然平时残血也会糊满屏）
        // 注意：玩家被别的伤害打中那一帧，原版会在某些流程里短暂改写状态，
        // 直接 ForceOff 会导致滤镜/音效"闪断一帧" ⇒ 给 8 tick 宽限。
        bool inField = AnyBossActive()
            && NightmareFlowerbedSystem.GetFlowerbedDepth(player.Center) > 0.02f;

        if (!inField)
        {
            if (_graceTicks <= 0)
            {
                ForceOff();
                return;
            }

            _graceTicks--;
        }
        else
        {
            _graceTicks = GraceTicks;
        }

        int max = Math.Max(1, player.statLifeMax2);
        float ratio = player.statLife / (float)max;

        // 70% → 0：越往下越强；再乘一个平滑 S 曲线，避免刚过阈值就突然出现
        float t = MathHelper.Clamp((HealthThreshold - ratio) / HealthThreshold, 0f, 1f);
        _amount = MathHelper.SmoothStep(0f, 1f, t) * 0.85f;

        // 0.5 秒换一次图案种子
        if (++_frameTimer >= FrameTicks)
        {
            _frameTimer = 0;
            _frameIndex = (_frameIndex + 1) % FrameCount;
            _seed = _frameIndex * 1.61803f % 7.3f;
        }

        Filter filter = Filters.Scene[FilterKey];
        if (filter is null)
            return;

        if (_amount > 0.004f)
        {
            if (!filter.IsActive())
            {
                filter.Opacity = 1f;
                Filters.Scene.Activate(FilterKey);
            }

            effect.Parameters["uAmount"]?.SetValue(_amount);
            effect.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            effect.Parameters["uSeed"]?.SetValue(_seed);
            effect.Parameters["uScreenRes"]?.SetValue(new Vector2(Main.screenWidth, Main.screenHeight));
            filter.GetShader()?.UseIntensity(_amount);
        }
        else
        {
            ForceOff();
        }
    }

    private static bool AnyBossActive()
    {
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (npc.active && npc.boss && npc.life > 0)
                return true;
        }

        return false;
    }

    private static void ForceOff()
    {
        _amount = 0f;
        if (Filters.Scene[FilterKey] is { } filter)
        {
            filter.Opacity = 0f;
            if (filter.IsActive())
                Filters.Scene.Deactivate(FilterKey);
        }
    }
}
