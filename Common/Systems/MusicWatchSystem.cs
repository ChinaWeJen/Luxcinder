#nullable enable
using System;
using System.Reflection;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Common.Systems;

/// <summary>
/// 临时诊断：原版 <c>Main.UpdateAudio()</c> 的 catch 会静默吞掉异常，累计 100 次就把
/// <c>Main.musicVolume</c> 归零（见 Main.cs:11575-11582）。这里把异常打出来，
/// 并记录音量突降时的曲目信息，用于定位是哪首音乐在抛错。
/// </summary>
public sealed class MusicWatchSystem : ModSystem
{
    private delegate void orig_UpdateAudio(Main self);
    private delegate void Hook_UpdateAudio(orig_UpdateAudio orig, Main self);

    private static double _lastThrowLog;
    private static double _lastDropLog;
    private static float _prevVolume = 1f;

    public override void OnModLoad()
    {
        if (Main.dedServ)
            return;

        try
        {
            MethodInfo? target = typeof(Main).GetMethod(
                "UpdateAudio", BindingFlags.Instance | BindingFlags.NonPublic);
            if (target is null)
            {
                Mod.Logger.Warn("[MusicWatch] Main.UpdateAudio not found.");
                return;
            }

            MonoModHooks.Add(target, new Hook_UpdateAudio(HookAudio));
            Mod.Logger.Info("[MusicWatch] hooked Main.UpdateAudio.");
        }
        catch (Exception e)
        {
            Mod.Logger.Warn($"[MusicWatch] hook failed: {e.Message}");
        }
    }

    private static void HookAudio(orig_UpdateAudio orig, Main self)
    {
        try
        {
            orig(self);
        }
        catch (Exception e)
        {
            double now = Main.GameUpdateCount;
            if (now - _lastThrowLog > 120d)
            {
                _lastThrowLog = now;
                ModLoader.GetMod("Luxcinder")?.Logger.Error(
                    $"[MusicWatch] UpdateAudio threw (curMusic={Main.curMusic}, newMusic={Main.newMusic}, " +
                    $"musicVolume={Main.musicVolume:0.00}): {e}");
            }

            throw;
        }
    }

    public override void PostUpdateEverything()
    {
        if (Main.dedServ || Main.gameMenu)
            return;

        float volume = Main.musicVolume;
        if (volume < _prevVolume - 0.05f)
        {
            double now = Main.GameUpdateCount;
            if (now - _lastDropLog > 120d)
            {
                _lastDropLog = now;
                int cur = Main.curMusic;
                float fade = cur > 0 && cur < Main.musicFade.Length ? Main.musicFade[cur] : -1f;
                ModLoader.GetMod("Luxcinder")?.Logger.Warn(
                    $"[MusicWatch] musicVolume {_prevVolume:0.00} -> {volume:0.00} | " +
                    $"curMusic={cur} newMusic={Main.newMusic} fade={fade:0.00} " +
                    $"curSlot={Describe(cur)}");
            }
        }

        _prevVolume = volume;
    }

    /// <summary>把音乐槽位翻成可读名字（原版曲目直接查 MusicID，mod 曲目只给槽号）。</summary>
    private static string Describe(int slot)
    {
        if (slot <= 0)
            return "<none>";

        if (slot < MusicID.Count)
            return "vanilla:" + (MusicID.Search.GetName(slot) ?? slot.ToString());

        return "modSlot:" + slot;
    }
}
