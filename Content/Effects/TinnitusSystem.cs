using System;
using Microsoft.Xna.Framework;
using Terraria;
using ReLogic.Utilities;
using Terraria.Audio;
using Terraria.ModLoader;
using Luxcinder.Content.NPCs.Bosses.NightmaresNucleus;
using Luxcinder.Content.NPCs.Bosses.NightmaresNucleus.Systems;

namespace Luxcinder.Content.Effects;

/// <summary>
/// 花丛耳鸣：站在花丛里且血量 ≤70% 时播放 <c>tinnitus_starts</c>；
/// 播到 17 秒处改为循环 <c>tinnitus_loop</c>（由 starts 的 16~17 秒切出来的 1.07s 段），
/// 直到玩家离开花丛 / 血量回上去，再放 <c>tinnitus_ends</c>。
/// </summary>
public sealed class TinnitusSystem : ModSystem
{
    private static readonly SoundStyle Starts = new("Luxcinder/Assets/Sounds/Boss/NightmaresNucleus/tinnitus_starts")
    {
        Volume = 0.55f,
        MaxInstances = 1,
        SoundLimitBehavior = SoundLimitBehavior.ReplaceOldest
    };

    private static readonly SoundStyle Loop = new("Luxcinder/Assets/Sounds/Boss/NightmaresNucleus/tinnitus_loop")
    {
        Volume = 0.55f,
        IsLooped = true,
        MaxInstances = 1,
        SoundLimitBehavior = SoundLimitBehavior.ReplaceOldest
    };

    private static readonly SoundStyle Ends = new("Luxcinder/Assets/Sounds/Boss/NightmaresNucleus/tinnitus_ends")
    {
        Volume = 0.55f,
        MaxInstances = 1,
        SoundLimitBehavior = SoundLimitBehavior.ReplaceOldest
    };

    private const float HealthThreshold = 0.70f;
    private const int LoopStartTicks = 17 * 60;   // starts 播到 17 秒换成循环段

    private static int _activeTicks;
    private static SlotId _loopSlot;
    private static bool _looping;
    private static bool _wasActive;

    public override void PostUpdateEverything()
    {
        if (Main.dedServ)
            return;

        bool inMenu = Main.gameMenu || Main.playerInventory || Main.gamePaused;
        Player player = Main.LocalPlayer;

        bool active = !inMenu
            && player is { active: true, dead: false, ghost: false }
            && player.statLife <= player.statLifeMax2 * HealthThreshold
            && AnyBossActive()
            && NightmareFlowerbedSystem.GetFlowerbedDepth(player.Center) > 0.02f;

        if (active)
        {
            if (!_wasActive)
            {
                // 刚进状态：从头播
                _activeTicks = 0;
                _looping = false;
                SoundEngine.PlaySound(Starts, player.Center);
            }

            _activeTicks++;

            if (!_looping && _activeTicks >= LoopStartTicks)
            {
                _looping = true;
                _loopSlot = SoundEngine.PlaySound(Loop, player.Center);
            }
        }
        else if (_wasActive)
        {
            // 退出状态：停循环 + 放收尾音（音量按血量：70% = 默认最小，越低越响）
            StopLoop();
            if (!inMenu)
            {
                int max = Math.Max(1, player.statLifeMax2);
                float ratio = player.statLife / (float)max;
                float danger = MathHelper.Clamp((HealthThreshold - ratio) / HealthThreshold, 0f, 1f);
                float volume = MathHelper.Lerp(Ends.Volume, 0.95f, danger);
                SoundEngine.PlaySound(Ends with { Volume = volume }, player.Center);
            }
            _activeTicks = 0;
        }
        else
        {
            StopLoop();
            _activeTicks = 0;
        }

        _wasActive = active;
    }

    private static void StopLoop()
    {
        if (!_looping)
            return;

        _looping = false;
        try
        {
            if (SoundEngine.TryGetActiveSound(_loopSlot, out ActiveSound sound))
                sound?.Stop();
        }
        catch
        {
            // 声音句柄可能已失效，忽略
        }
    }

    public override void OnWorldUnload()
    {
        StopLoop();
        _activeTicks = 0;
        _wasActive = false;
    }

    public override void Unload()
    {
        StopLoop();
        _activeTicks = 0;
        _wasActive = false;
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
