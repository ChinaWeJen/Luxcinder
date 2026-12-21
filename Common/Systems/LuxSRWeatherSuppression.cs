using System.Runtime.CompilerServices;
using Luxcinder.Content.World.OlympusRange;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Common.Systems;

/// <summary>
/// Keeps the shared rain lens out of the sealed Nightmare chamber and the crossing's own storm.
/// </summary>
public sealed class LuxSRWeatherSuppression : ModSystem
{
    public override void PostUpdateEverything()
    {
        if (Main.dedServ)
            return;

        bool suppress = !Main.gameMenu
            && Main.LocalPlayer is { active: true }
            && (OlympusDarkSeaWeather.VanillaRainGain(Main.LocalPlayer.Center.X) <= .005f ||
                NightmarePlaceCorruptionGen.IsPlayerInChamber(Main.LocalPlayer));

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
