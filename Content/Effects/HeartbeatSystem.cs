using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ModLoader;
using Luxcinder.Content.NPCs.Bosses.NightmaresNucleus;
using Luxcinder.Content.NPCs.Bosses.NightmaresNucleus.Systems;

namespace Luxcinder.Content.Effects;

/// <summary>
/// 花丛里的「心跳」：站在花丛里且血量 ≤50% 时开始播放，
/// 血量越低 ⇒ 间隔越短、音量越大、音调略高（像心脏越跳越急）。
/// </summary>
public sealed class HeartbeatSystem : ModSystem
{
    private static readonly SoundStyle Heartbeat = new("Luxcinder/Assets/Sounds/Boss/NightmaresNucleus/heartbeat")
    {
        Volume = 0.6f,
        PitchVariance = 0.04f,
        MaxInstances = 2,
        SoundLimitBehavior = SoundLimitBehavior.ReplaceOldest
    };

    private const float HealthThreshold = 0.50f;
    private const int SlowIntervalTicks = 52;   // 50% 血量时
    private const int FastIntervalTicks = 20;   // 濒死时
    private const float MinVolume = 0.35f;
    private const float MaxVolume = 0.95f;

    private static int _timer;
    private static int _graceTicks;

    public override void PostUpdateEverything()
    {
        if (Main.dedServ || Main.gameMenu || Main.playerInventory || Main.gamePaused)
        {
            _timer = 0;
            return;
        }

        Player player = Main.LocalPlayer;
        if (player is null || !player.active || player.dead || player.ghost)
        {
            _timer = 0;
            return;
        }

        int max = Math.Max(1, player.statLifeMax2);
        float ratio = player.statLife / (float)max;
        if (ratio > HealthThreshold)
        {
            _timer = 0;
            return;
        }

        // 必须站在花丛里（与紫雾 / 低血叠层同一判据），且本体在场
        // 被打中那一帧可能读到 0 深度，给 8 tick 宽限避免心跳断拍
        if (!AnyBossActive() || NightmareFlowerbedSystem.GetFlowerbedDepth(player.Center) <= 0.02f)
        {
            if (_graceTicks > 0)
                _graceTicks--;
            else
            {
                _timer = 0;
                return;
            }
        }
        else
        {
            _graceTicks = 8;
        }

        // 0 = 正好 50%，1 = 濒死
        float danger = MathHelper.Clamp((HealthThreshold - ratio) / HealthThreshold, 0f, 1f);
        int interval = (int)MathHelper.Lerp(SlowIntervalTicks, FastIntervalTicks, danger * danger);
        float volume = MathHelper.Lerp(MinVolume, MaxVolume, danger);
        float pitch = MathHelper.Lerp(-0.12f, 0.16f, danger);

        if (++_timer < interval)
            return;

        _timer = 0;
        SoundEngine.PlaySound(Heartbeat with { Volume = volume, Pitch = pitch }, player.Center);
    }

    private static bool AnyBossActive()
    {
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (npc.active && npc.type == ModContent.NPCType<NightmaresNucleus>() && npc.life > 0)
                return true;
        }

        return false;
    }
}
