#nullable enable

using Luxcinder.Common.Graphics.Vfx;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ModLoader;
using Terraria.UI;

namespace Luxcinder.Content.World.OlympusRange;
internal sealed partial class OlympusMountainCloudSystem : ModSystem
{
    private const int ProfileStep = 12;
    private const float MinimumElevation = .40f;
    private const float MaximumElevation = 1.035f;
    private const float LowerFeather = .095f;
    private const float UpperFeather = .026f;
    private const float AtmosphereFloor = .28f;
    private const float AtmosphereCeiling = 1.16f;
    private const float SightFadeDistance = 124f;
    private const int TerrainPadding = 16;
    private const int TerrainRefreshTicks = 8;
    private enum CloudPass { Background, Terrain, Screen }

    private readonly record struct Range(int Start, int End, int Peak, int Sea, int MountainStart, int MountainEnd)
    {
        internal int Width => End - Start;
        internal int Relief => Sea - Peak;
        internal float EdgeWidth => Math.Min(.36f, 260f / Width);
    }

    private readonly record struct CloudView(Vector4 X, Vector4 Elevation);

    private Asset<Effect>? _clouds;
    private Texture2D? _screenPixel;
    private Texture2D? _surfaceProfile;
    private Texture2D? _tileSurface;
    private Color[]? _cloudBounds;
    private Range? _profileRange;
    private Color[]? _tileHeights;
    private Rectangle _tileSurfaceBounds;
    private uint _tileSurfaceTick;
    private float _weatherTime;
    private float _windTravel;
    private float _windSpeed;
    private float _gust;
    private float _lightWindExposure;
    private float _windShelter;
    private readonly OlympusWindWeather _lightWindWeather = new(new Random());
    private readonly OlympusScreenWind _screenWind = new();
    private readonly OlympusLightSnow _lightSnow = new();
    private readonly OlympusBlizzardWeather _blizzard = new();
    private readonly OlympusMountainAudio _audio = new();
    internal float BlizzardStrength => _blizzard.Strength;
    private float ScreenWindExposure => MathHelper.Lerp(_lightWindExposure, 1f, BlizzardStrength);
    private float ScreenWindSpeed => MathHelper.Lerp(_windSpeed, _blizzard.Wind, BlizzardStrength);
    private float ScreenGust => MathHelper.Lerp(_gust, 1f, BlizzardStrength * .82f);

    public override void Load()
    {
        if (Main.dedServ)
            return;

        _clouds = Mod.Assets.Request<Effect>("Assets/Shaders/OlympusMountainClouds");
    }

    public override void ClearWorld()
    {
        ReleaseSurfaceProfile();
        Texture2D? tileSurface = _tileSurface;
        _tileSurface = null;
        if (tileSurface != null)
            Main.QueueMainThreadAction(tileSurface.Dispose);
        _tileSurfaceBounds = Rectangle.Empty;
        _tileHeights = null;
        _cloudBounds = null;
        _profileRange = null;
        _weatherTime = _windTravel = _windSpeed = _gust = _windShelter = _lightWindExposure = 0f;
        _lightWindWeather.Reset();
        _screenWind.Reset();
        _lightSnow.Reset();
        _blizzard.Reset();
        _audio.Reset();
    }

    public override void Unload()
    {
        ClearWorld();
        ReleaseScreenPixel();
        _clouds = null;
    }

    private void ReleaseScreenPixel()
    {
        Texture2D? pixel = _screenPixel;
        _screenPixel = null;
        if (pixel != null)
            Main.QueueMainThreadAction(pixel.Dispose);
    }

    private void ReleaseSurfaceProfile()
    {
        Texture2D? profile = _surfaceProfile;
        _surfaceProfile = null;
        if (profile != null)
            Main.QueueMainThreadAction(profile.Dispose);
    }

    public override void PostUpdateEverything()
    {
        if (Main.dedServ)
            return;
        if (Main.gameMenu || Main.LocalPlayer is not { active: true } player || !TryGetRange(out Range range))
        {
            _windShelter = _lightWindExposure = 0f;
            _lightSnow.Reset();
            _blizzard.Reset();
            _audio.Reset();
            return;
        }

        Point tile = player.Center.ToTileCoordinates();
        float elevation = (range.Sea - tile.Y) / (float)range.Relief;
        // Integrating the signed wind keeps banks continuous through a change of direction.
        _weatherTime += 1f / 60f;
        float swell = .56f + MathF.Sin(_weatherTime * .33f) * .26f +
            MathF.Sin(_weatherTime * .91f + 1.8f) * .15f + MathF.Sin(_weatherTime * 1.74f) * .08f;
        _gust = MathHelper.SmoothStep(0f, 1f, swell + Math.Abs(Main.windSpeedCurrent) * .21f + Main.cloudAlpha * .14f);
        _windSpeed = MathHelper.Lerp(_windSpeed, (.26f + Main.windSpeedCurrent * .88f) * (.64f + _gust * .88f), .045f);
        _windTravel += _windSpeed / 60f;

        float mountainEdge = Math.Min(tile.X - range.MountainStart, range.MountainEnd - tile.X);
        float ridge = MathHelper.SmoothStep(0f, 1f, (elevation - .38f) / .34f) *
            (1f - MathHelper.SmoothStep(0f, 1f, (elevation - 1.05f) / .14f)) *
            MathHelper.SmoothStep(0f, 1f, mountainEdge / 82f);
        float sky = !player.dead && mountainEdge > 0f && elevation is > .18f and < 1.19f
            ? GetSkyExposure(tile) : 0f;
        float exposure = player.wet ? 0f : sky * ridge;
        _windShelter = MathHelper.Lerp(_windShelter, exposure, exposure > _windShelter ? .035f : .055f);
        float snowLine = MathHelper.SmoothStep(0f, 1f, (elevation - .48f) / .31f);
        float clouds = Math.Clamp(Main.cloudAlpha, 0f, 1f);
        float precipitation = Main.raining ? Main.maxRaining : 0f;
        float prevailingWind = Main.windSpeedCurrent;
#if !LUXCINDER_PRODUCTION
        if (DevelopmentBridge.MountainWorkbench.Weather is { } preview)
            (precipitation, prevailingWind) = preview;
#endif
        _blizzard.Update(precipitation, prevailingWind, _windShelter * snowLine);
        _lightWindExposure = _windShelter * _lightWindWeather.Update(night: !Main.dayTime);
        float storm = BlizzardStrength;
        _screenWind.Update(ScreenWindSpeed, ScreenGust, _weatherTime, ScreenWindExposure);

        float snow = exposure * snowLine * MathHelper.Lerp(.74f, 1f, clouds);
        _lightSnow.Update(Math.Max(snow, storm), ScreenWindSpeed * ScreenWindExposure, Main.screenPosition,
            new Vector2(Main.screenWidth, Main.screenHeight), _weatherTime, storm);
        _audio.Update(player, tile, range.MountainStart, range.MountainEnd, sky, _lightWindExposure,
            _gust, _windSpeed, storm, _blizzard.Wind);
    }

    public override void OnWorldUnload() => _audio.Reset();

    internal float GetCloudStrength(Player player)
    {
        if (player.dead || !TryGetRange(out Range range))
            return 0f;

        Vector2 center = player.Center / 16f;
        float x = (center.X - range.Start) / range.Width;
        float elevation = (range.Sea - center.Y) / range.Relief;
        if (x <= 0f || x >= 1f || elevation <= MinimumElevation || elevation >= MaximumElevation)
            return 0f;

        Color[] profile = GetCloudBounds(range);
        float index = x * (profile.Length - 1);
        int left = Math.Min((int)index, profile.Length - 2);
        float fraction = index - left;
        float bottom = MathHelper.Lerp(profile[left].R, profile[left + 1].R, fraction) * MaximumElevation / 255f;
        float top = MathHelper.Lerp(profile[left].G, profile[left + 1].G, fraction) * MaximumElevation / 255f;
        float entering = MathHelper.SmoothStep(0f, 1f, (elevation - bottom) / LowerFeather);
        float leaving = MathHelper.SmoothStep(0f, 1f, (top - elevation) / UpperFeather);
        float edge = MathHelper.SmoothStep(0f, 1f, Math.Min(x, 1f - x) / range.EdgeWidth);
        float exposure = 1f;
        for (int offset = -4; offset <= 4; offset += 4)
        {
            bool blocked = false;
            for (int y = center.ToPoint().Y - 2; y >= Math.Max(10, (int)center.Y - 28); y -= 2)
            {
                if (!WorldGen.SolidTile((int)center.X + offset, y))
                    continue;
                blocked = true;
                break;
            }

            if (blocked)
                exposure -= 1f / 3f;
        }

        return entering * leaving * edge * MathHelper.SmoothStep(0f, 1f, exposure * 1.5f);
    }

    private static float GetSkyExposure(Point tile)
    {
        int blocked = 0;
        for (int offset = -6; offset <= 6; offset += 3)
        {
            for (int y = tile.Y - 2; y >= Math.Max(10, tile.Y - 42); y--)
            {
                if (!WorldGen.SolidTile(tile.X + offset, y))
                    continue;
                blocked++;
                break;
            }
        }

        // A slope leaves room for banks to pass. Roofs with housing walls give extra shelter.
        float exposure = 1f - MathHelper.SmoothStep(0f, 1f, (blocked - 1f) / 4f);
        if (blocked >= 2 && Main.wallHouse[Framing.GetTileSafely(tile.X, tile.Y).WallType])
            exposure *= .18f;
        return exposure;
    }
}
