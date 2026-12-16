using System.Runtime.CompilerServices;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Common.Systems;

/// <summary>
/// 梦魇核心场地是封闭房间：下雨时不该有镜头雨滴/雨雾。
/// 这里把「玩家是否在核心场地内」同步给 LuxSR 的 <c>RainLensEffect.Suppress</c>。
/// </summary>
public sealed class LuxSRWeatherSuppression : ModSystem
{
    public override void PostUpdateEverything()
    {
        if (Main.dedServ)
            return;

        bool suppress = !Main.gameMenu
            && Main.LocalPlayer is { active: true }
            && NightmarePlaceCorruptionGen.IsPlayerInChamber(Main.LocalPlayer);

        SetRainSuppressed(suppress);
    }

    public override void OnWorldUnload()
    {
        SetRainSuppressed(false);
    }

    private static void SetRainSuppressed(bool value)
    {
        if (!ModLoader.HasMod("LuxSR"))
            return;

        SetRainSuppressedLuxSR(value);
    }

    [JITWhenModsEnabled("LuxSR")]
    private static void SetRainSuppressedLuxSR(bool value)
        => LuxSR.Common.Graphics.Post.RainLensEffect.Suppress = value;
}
