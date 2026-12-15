using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Graphics;
using Terraria.ModLoader;
using Luxcinder.Common.Systems;
using Luxcinder.Configs;
using Luxcinder.Content.NPCs.Bosses.NightmaresNucleus;

namespace Luxcinder.Content.Effects;

/// <summary>
/// 二阶段场地镜头：镜头缩放到能装下整座场地再略放大一点，并以场地中央为主、随玩家距离轻微偏移；
/// Boss 死亡 / 进入死亡演出后自动恢复。
/// <para>
/// 参考 Infernum 的无尽虚空（Ceaseless Void）：
/// <list type="bullet">
/// <item><c>CeaselessDimensionDrawSystem.ModifyTransformMatrix</c>：把 <c>GameViewMatrix.Zoom</c> 拉向屏幕尺寸 / 场地尺寸；</item>
/// <item><c>CeaselessVoidBehaviorOverride</c>：焦点 = <c>Lerp(本体中心, 玩家, GetLerpValue(420, 2700, 加权距离))</c>，不是死锁；</item>
/// <item><c>CameraEffectsPlayer.ModifyScreenPosition</c>：把画面焦点插值到目标点；</item>
/// <item><c>PostUpdateEverything</c>：推进 / 回退插值（Boss 不在时逐帧回落）。</item>
/// </list>
/// 本实现对应的锚点是场地中央：玩家靠近中心时镜头几乎不动，跑远时按权重略微跟随，且视野始终不越出场地。
/// 视角锁定由 <see cref="ScreenShakeSystem"/> 在加抖动之前调用 <see cref="ApplyScreenLock"/>（与觉醒演出同款排程，
/// 避免锁定把屏幕抖动吃掉）。只对「站在场地内的本地玩家」生效：每个客户端各自判断自己的玩家。
/// </para>
/// </summary>
public sealed class NightmaresNucleusArenaCameraSystem : ModSystem
{
    /// <summary>进入锁定的插值速度（每 tick；约 33 tick 拉满，与 Infernum 的 0.03 一致）。</summary>
    private const float BlendRisePerTick = 0.03f;

    /// <summary>退出锁定的回落速度（每 tick）。</summary>
    private const float BlendFallPerTick = 0.08f;

    /// <summary>缩放下限，避免小窗口下把世界缩成看不清的芝麻。</summary>
    private const float MinZoom = 0.35f;

    /// <summary>在「整座场地刚好装满屏幕」的基础上放大多少（1.2 = 放大 20%，留出一点跟随玩家的余量）。</summary>
    private const float ZoomInFactor = 1.2f;

    /// <summary>跟随权重：玩家离场地中心近于此距离时镜头不动；远于 <see cref="FollowFarDistance"/> 时全权重跟随（再被场地边界钳制）。</summary>
    private const float FollowNearDistance = 420f;
    private const float FollowFarDistance = 2700f;

    /// <summary>跟随的纵向加权（Infernum 的 1.8：上下跑动比左右更容易带动镜头）。</summary>
    private const float FollowVerticalWeight = 1.8f;

    /// <summary>每 tick 向目标镜头中心靠拢的比例。</summary>
    private const float FollowLerp = 0.06f;

    private static float _blend;
    private static Vector2 _cameraCenter;

    public override bool IsLoadingEnabled(Mod mod) => !Main.dedServ;

    public override void OnWorldUnload()
    {
        _blend = 0f;
        _cameraCenter = Vector2.Zero;
    }

    public override void Unload()
    {
        _blend = 0f;
        _cameraCenter = Vector2.Zero;
    }

    public override void PostUpdateEverything()
    {
        if (Main.dedServ || Main.gameMenu)
            return;

        bool locked = ShouldLock;
        if (_blend <= 0f)
            _cameraCenter = ArenaCenter;

        float target = locked ? 1f : 0f;
        _blend = MathHelper.Clamp(
            _blend + (target > _blend ? BlendRisePerTick : -BlendFallPerTick),
            0f, 1f);

        if (locked)
        {
            Vector2 desired = ComputeFollowCenter();
            _cameraCenter = Vector2.Lerp(_cameraCenter, desired, FollowLerp);
        }
    }

    /// <summary>
    /// 目标镜头中心：以场地中央为锚，按玩家离中心的距离给一个跟随权重（Infernum 的 420→2700 曲线），
    /// 最后钳进「视野不越出场地」的可移动余量内。
    /// </summary>
    private static Vector2 ComputeFollowCenter()
    {
        Vector2 center = ArenaCenter;
        Player player = Main.LocalPlayer;
        if (player is not { active: true })
            return center;

        Vector2 offset = player.Center - center;
        float distance = (offset * new Vector2(1f, FollowVerticalWeight)).Length();
        float weight = MathHelper.SmoothStep(0f, 1f, MathHelper.Clamp(
            (distance - FollowNearDistance) / (FollowFarDistance - FollowNearDistance), 0f, 1f));

        Vector2 desired = center + offset * weight;

        Rectangle bounds = NightmarePlaceCorruptionGen.BuildingBounds;
        float zoom = TargetZoom();
        Vector2 visible = new(Math.Max(Main.screenWidth, 1) / Math.Max(zoom, 0.01f), Math.Max(Main.screenHeight, 1) / Math.Max(zoom, 0.01f));
        Vector2 arenaSize = new(bounds.Width * 16f, bounds.Height * 16f);
        Vector2 slack = Vector2.Max((arenaSize - visible) * 0.5f, Vector2.Zero);

        Vector2 delta = desired - center;
        delta.X = MathHelper.Clamp(delta.X, -slack.X, slack.X);
        delta.Y = MathHelper.Clamp(delta.Y, -slack.Y, slack.Y);
        return center + delta;
    }

    /// <summary>由 <see cref="ScreenShakeSystem.ModifyScreenPosition"/> 调用：把画面中心钉到场地中央（随玩家轻微偏移）。</summary>
    public static void ApplyScreenLock()
    {
        if (_blend <= 0.001f || Main.dedServ || Main.gameMenu)
            return;

        float eased = SmootherStep(_blend);
        Vector2 ideal = _cameraCenter - new Vector2(Main.screenWidth, Main.screenHeight) * 0.5f;
        Main.screenPosition = Vector2.Lerp(Main.screenPosition, ideal, eased);
    }

    public override void ModifyTransformMatrix(ref SpriteViewMatrix transform)
    {
        if (_blend <= 0.001f || Main.dedServ || Main.gameMenu)
            return;

        // 每帧 GameViewMatrix.Zoom 会先被原版重设为玩家缩放，这里按插值覆盖成「整座场地 + 少量放大」的目标缩放。
        float ideal = MathHelper.Lerp(1f, TargetZoom(), SmootherStep(_blend));
        transform.Zoom = new Vector2(ideal);
    }

    /// <summary>目标缩放：整座场地刚好装进当前分辨率后再放大 <see cref="ZoomInFactor"/> 倍，上限 1、下限 <see cref="MinZoom"/>。</summary>
    private static float TargetZoom()
    {
        Rectangle bounds = NightmarePlaceCorruptionGen.BuildingBounds;
        if (bounds.Width <= 0 || bounds.Height <= 0)
            return 1f;

        float arenaWidth = bounds.Width * 16f;
        float arenaHeight = bounds.Height * 16f;
        float fit = MathF.Min(Main.screenWidth / arenaWidth, Main.screenHeight / arenaHeight);
        return MathHelper.Clamp(fit * ZoomInFactor, MinZoom, 1f);
    }

    /// <summary>场地中心（世界像素坐标）。</summary>
    private static Vector2 ArenaCenter
    {
        get
        {
            Rectangle bounds = NightmarePlaceCorruptionGen.BuildingBounds;
            return new Vector2(bounds.X + bounds.Width * 0.5f, bounds.Y + bounds.Height * 0.5f) * 16f;
        }
    }

    /// <summary>本地玩家在场地内、场上存在二阶段 Boss，且不在死亡演出中。</summary>
    private static bool ShouldLock
    {
        get
        {
            if (!LuxcinderClientConfig.Instance.NightmareArenaCameraLock)
                return false;
            if (NightmarePlaceCorruptionGen.BuildingBounds == Rectangle.Empty)
                return false;

            Player player = Main.LocalPlayer;
            if (player is not { active: true } || player.dead || player.ghost)
                return false;
            if (!NightmarePlaceCorruptionGen.IsInsideArena(player.Center))
                return false;

            foreach (NPC npc in Main.ActiveNPCs)
            {
                if (npc.ModNPC is NightmaresNucleus nucleus && nucleus.IsSecondPhaseCombat)
                    return true;
            }

            return false;
        }
    }

    private static float SmootherStep(float value)
    {
        value = MathHelper.Clamp(value, 0f, 1f);
        return value * value * value * (value * (value * 6f - 15f) + 10f);
    }
}
