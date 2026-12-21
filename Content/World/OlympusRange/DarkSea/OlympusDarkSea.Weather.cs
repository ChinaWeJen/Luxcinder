using Microsoft.Xna.Framework;
using SubworldLibrary;
using Terraria;
using Terraria.GameContent.Generation;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.WorldBuilding;

namespace Luxcinder.Content.World.OlympusRange;

public sealed partial class OlympusDarkSea
{
    // SubworldLibrary keeps !-prefixed values across transfers within the same voyage.
    private const string MainlandRainKey = "!Luxcinder:MainlandRaining";

    internal static float VanillaRain => Main.raining ? Math.Clamp(Main.maxRaining, 0f, 1f) : 0f;

    internal static float StormIntensity
    {
        get
        {
#if !LUXCINDER_PRODUCTION
            if (DevelopmentBridge.DarkSeaWorkbench.Previewing)
                return DevelopmentBridge.DarkSeaWorkbench.BuildingWeather ? 0f : 1f;
#endif
            return Math.Max(VanillaRain, OlympusDarkSeaIncidents.Current.RainIntensity);
        }
    }

    internal static float StormStrengthAt(float x) => StormCoverageAt(x) * StormIntensity;

    internal static float StormCoverageAt(float x)
    {
        float layoutX = ToLayoutX(x);
        Vector4 range = CurrentStormLayoutRange;
        return OlympusDarkSeaIncidents.Fade(range.X, range.Y, layoutX) *
            (1f - OlympusDarkSeaIncidents.Fade(range.Z, range.W, layoutX));
    }

    private static Vector4 CurrentStormLayoutRange =>
#if !LUXCINDER_PRODUCTION
        DevelopmentBridge.DarkSeaWorkbench.CalmWeather ? CalmPreviewStormLayoutRange :
#endif
        OlympusVoyageSea.Active ? VoyageStormLayoutRange :
        OlympusIsland.Connected ? ConnectedStormLayoutRange : StormLayoutRange;

    private static Vector4 VoyageStormLayoutRange
    {
        get
        {
            const int gateClearance = 6;
            const float eastFadeWidth =
                (OlympusVoyageSea.PreviousEastGateTileX - gateClearance) * (float)OriginalSeaWidth / PreviousVoyageWidth - 500f;
            float eastEnd = ToLayoutX(OlympusVoyageSea.EastGateTileX - gateClearance);
            return new Vector4(52f, 96f, eastEnd - eastFadeWidth, eastEnd);
        }
    }

    internal static Vector4 StormWorldRange => CurrentStormLayoutRange * (CurrentWidthScale * 16f) + new Vector4(OlympusMainWorld.SeaStart * 16f);

    internal static float WindAt(float x) => Math.Clamp(
        Main.windSpeedCurrent * .72f + MathF.Sin(ToLayoutX(x) * .016f + Main.GlobalTimeWrappedHourly * .23f) * .27f,
        -1f, 1f);

    internal static float NightAmount()
    {
        if (!Main.dayTime) return 1f;

        const double twilight = 5400;
        float morning = MathHelper.SmoothStep(1f, 0f, (float)(Main.time / twilight));
        float evening = MathHelper.SmoothStep(0f, 1f,
            (float)((Main.time - (Main.dayLength - twilight)) / twilight));
        return Math.Max(morning, evening);
    }

    public override void CopyMainWorldData()
    {
        SubworldSystem.CopyWorldData(CrossingClockKey, Main.time + (Main.dayTime ? 0d : Main.dayLength));
        SubworldSystem.CopyWorldData(CrossingMoonKey, Main.moonPhase);
        SubworldSystem.CopyWorldData(CrossingSeedKey, Main.ActiveWorldFileData.Seed);
        SubworldSystem.CopyWorldData(MainlandRainKey, (byte)(Main.raining ? 1 : 0));
        CopyVoyageWeather();
    }

    internal static void CopyVoyageWeather() =>
        SubworldSystem.CopyWorldData(VoyageWeatherKey, CaptureVoyageWeather());

    internal static TagCompound CaptureVoyageWeather() => new()
    {
            ["Raining"] = (byte)(Main.raining ? 1 : 0),
            ["RainTime"] = Main.rainTime,
            ["RainIntensity"] = Main.maxRaining,
            ["CloudAlpha"] = Main.cloudAlpha,
            ["CloudBackground"] = Main.cloudBGActive,
            ["CloudBackgroundAlpha"] = Main.cloudBGAlpha,
            ["CloudCount"] = Main.numClouds,
            ["CloudTargetCount"] = Main.numCloudsTemp,
            ["WeatherCounter"] = Main.weatherCounter,
            ["Wind"] = Main.windSpeedCurrent,
            ["WindTarget"] = Main.windSpeedTarget,
            ["WindCounter"] = Main.windCounter
    };

    public override void ReadCopiedMainWorldData()
    {
        if (Active && Main.netMode != NetmodeID.MultiplayerClient)
            OlympusDarkSeaIncidents.Current.MainlandRaining = SubworldSystem.ReadCopiedWorldData<byte>(MainlandRainKey) != 0;
        if (Active || SubworldSystem.Current is OlympusMountainIsland) RestoreVoyageWeather();
    }

    internal static void RestoreVoyageWeather() =>
        RestoreVoyageWeather(SubworldSystem.ReadCopiedWorldData<TagCompound>(VoyageWeatherKey));

    internal static void RestoreVoyageWeather(TagCompound weather)
    {
        if (weather == null || !weather.ContainsKey("Raining")) return;

        Main.raining = weather.GetByte("Raining") != 0;
        Main.rainTime = weather.GetDouble("RainTime");
        Main.maxRaining = weather.GetFloat("RainIntensity");
        Main.cloudAlpha = weather.GetFloat("CloudAlpha");
        Main.cloudBGActive = weather.GetFloat("CloudBackground");
        Main.cloudBGAlpha = weather.GetFloat("CloudBackgroundAlpha");
        Main.numClouds = weather.GetInt("CloudCount");
        Main.numCloudsTemp = weather.GetInt("CloudTargetCount");
        Main.weatherCounter = weather.GetInt("WeatherCounter");
        Main.windSpeedCurrent = weather.GetFloat("Wind");
        Main.windSpeedTarget = weather.GetFloat("WindTarget");
        Main.windCounter = weather.GetInt("WindCounter");
    }

    private static void InitializeSeaConditions()
    {
        double clock = SubworldSystem.ReadCopiedWorldData<double>(CrossingClockKey);
        Main.dayTime = clock < Main.dayLength;
        Main.time = Main.dayTime ? clock : clock - Main.dayLength;
        Main.moonPhase = SubworldSystem.ReadCopiedWorldData<int>(CrossingMoonKey);
    }
}
