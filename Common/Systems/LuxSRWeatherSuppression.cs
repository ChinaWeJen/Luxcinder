using System;
using System.Runtime.CompilerServices;
using Luxcinder.Content.World.OlympusRange;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Common.Systems;

/// <summary>
/// Keeps the shared rain lens out of the sealed Nightmare chamber, and feeds the crossing's own
/// Dark Sea storm into LuxSR as external weather (so the shared storm textures are used there too;
/// the on/off toggle lives in LuxSR config: RainLensDarkSeaEnabled).
/// </summary>
public sealed class LuxSRWeatherSuppression : ModSystem
{
    public override void PostUpdateEverything()
    {
        if (Main.dedServ)
            return;

        Player player = Main.LocalPlayer;
        bool active = !Main.gameMenu && player is { active: true };
        bool suppress = active && NightmarePlaceCorruptionGen.IsPlayerInChamber(player);
        bool darkSea = active && OlympusDarkSea.Local;
        float storm = 0f;
        float wind = 0f;
        if (darkSea)
        {
            float x = player.Center.X;
            storm = OlympusDarkSeaWeather.StormAt(x);
            var weather = player.GetModPlayer<OlympusDarkSeaWeather>().GetRainEvent();
            float downpour = OlympusDarkSeaWeather.DownpourAt(x, weather.Gust);
            wind = .28f + OlympusDarkSea.WindAt(x / 16f) * 1.15f;
            wind += MathF.CopySign(.17f * downpour + weather.Gust * .38f, wind);
            if (OlympusDarkSeaIncidents.Current.TryStormWind(x, out float gale, out float gust))
                wind = MathHelper.Lerp(wind, gale * 2.1f, gust);
        }

        SetWeatherState(suppress, darkSea, storm, wind);
    }

    public override void OnWorldUnload()
    {
        SetWeatherState(false, false, 0f, 0f);
    }

    private static void SetWeatherState(bool suppress, bool darkSea, float storm, float wind)
    {
        if (!ModLoader.HasMod("LuxSR"))
            return;

        SetWeatherStateLuxSR(suppress, darkSea, storm, wind);
    }

    [JITWhenModsEnabled("LuxSR")]
    private static void SetWeatherStateLuxSR(bool suppress, bool darkSea, float storm, float wind)
    {
        LuxSR.Common.Graphics.Post.RainLensEffect.Suppress = suppress;
        LuxSR.Common.Graphics.Post.RainLensEffect.ExternalRegion = darkSea;
        LuxSR.Common.Graphics.Post.RainLensEffect.ExternalRain = storm;
        LuxSR.Common.Graphics.Post.RainLensEffect.ExternalWind = wind;
    }
}
