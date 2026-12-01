using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ModLoader;

namespace Luxcinder.Common.Systems;

/// <summary>
/// 梦魇核心音效预热：Boss 召唤那一刻的几十毫秒卡顿，主要来自第一次播放 ogg 的解码/加载。
/// 在世界加载后立刻用 <b>0 音量、非循环</b> 的副本把这些音效播一遍，把开销挪到加载阶段。
/// </summary>
internal sealed class NightmareAudioWarmupSystem : ModSystem
{
    private const string Root = "Luxcinder/Assets/Sounds/Boss/NightmaresNucleus/";

    private static readonly string[] WarmupSounds =
    {
        "NightmareAmbience",
        "LaserLoop",
        "LaserFire",
        "NucleusRoar",
        "NightmareCoreBorn",
        "NightmareCoreDie",
        "NightmareCoreHurt",
        "NightmareCoreShoot",
        "NucleusHit",
        "1",
        "2",
        "3"
    };

    private bool _done;

    public override void OnWorldLoad() => _done = false;

    public override void PostUpdateEverything()
    {
        if (_done || Main.dedServ || Main.gameMenu)
            return;

        _done = true;
        Warmup();
    }

    private static void Warmup()
    {
        var cache = new List<SoundStyle>(WarmupSounds.Length);
        for (int i = 0; i < WarmupSounds.Length; i++)
        {
            // 关键：副本不带 IsLooped，避免预热实例一直循环播放
            var style = new SoundStyle(Root + WarmupSounds[i])
            {
                Volume = 0f,
                MaxInstances = 1,
                SoundLimitBehavior = SoundLimitBehavior.ReplaceOldest
            };

            cache.Add(style);
            SoundEngine.PlaySound(style, Main.LocalPlayer?.Center ?? Vector2.Zero);
        }

        cache.Clear();

        ModLoader.GetMod("Luxcinder").Logger.Info(
            $"[Warmup] preloaded {WarmupSounds.Length} boss sounds");
    }
}
