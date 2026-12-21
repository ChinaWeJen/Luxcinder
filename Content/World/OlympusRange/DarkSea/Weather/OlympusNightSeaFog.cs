using Luxcinder.Common.Graphics.Vfx;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Graphics.Shaders;
using Terraria.ModLoader;

namespace Luxcinder.Content.World.OlympusRange;

internal sealed class OlympusNightSeaFog(Asset<Effect> effect, Asset<Texture2D> noise)
{
    private const float StormHeight = 432f;
    private const float StormDepth = 96f;
    private const int ProfileSamples = 512;
    private readonly Color[] _stormProfile = new Color[ProfileSamples];
    private Texture2D _profileTexture;
    private int _profileWidth;
    private Vector4 _profileStormRange;
    private float _profilePreviewRain;
    private uint? _profileTick;
    private float _windTravel;

    internal ScreenShaderData CreateScreenShader() => new FogShader(effect, noise, this);

    internal static float AtPlayer(float tileX) => Math.Max(Density(Main.moonPhase, Main.dayTime, Main.time),
        OlympusDarkSeaWeather.CoastalFog(tileX)) * OlympusDarkSea.WaterBlend(tileX * 16f);

    internal static float Density(int phase, bool day, double time)
    {
        // Terraria advances the moon phase at dawn. Keep the previous night's
        // weather selection until its fog has cleared.
        int nightPhase = (phase + (day ? 7 : 0)) & 7;
        if (nightPhase is not (0 or 3 or 5)) return 0f;

        float strength = nightPhase switch { 0 => 1f, 3 => .79f, _ => .68f };
        return strength * (day
            ? .64f * MathHelper.SmoothStep(1f, 0f, (float)(time / 7200d))
            : MathHelper.SmoothStep(0f, 1f, (float)(time / 8400d)) *
              MathHelper.SmoothStep(1f, .64f, (float)((time - 25200d) / (Main.nightLength - 25200d))));
    }

    internal void Draw(SpriteBatch batch, Texture2D pixel, Rectangle screen,
        Vector2 camera, Matrix view, float time, float density, float night, float flash, bool behindPlayers = false)
    {
        if (screen.IsEmpty) return;

        Vector2 waterline = Vector2.Transform(new Vector2(0f, OlympusDarkSeaWaterDepth.SurfaceWorldY) - camera, view);
        float top = waterline.Y - StormHeight * view.M22;
        float bottom = waterline.Y + StormDepth * view.M22;
        int start = Math.Max(screen.Top, (int)MathF.Floor(Math.Min(top, bottom)));
        int end = Math.Min(screen.Bottom, (int)MathF.Ceiling(Math.Max(top, bottom)));
        if (end <= start) return;

        GraphicsDevice device = batch.GraphicsDevice;
        Rectangle strip = new(screen.X, start, screen.Width, end - start);
        Effect fog = effect.Value;
        fog.CurrentTechnique = fog.Techniques[behindPlayers ? "OlympusDistantSeaFog" : "OlympusNightSeaFog"];
        Configure(fog, device, waterline, view, time, density, night, flash);
        // The 1×1 source is normalized against the full MagicPixel texture (1×1000).
        fog.Parameters["uFogArea"].SetValue(new Vector4(strip.X, strip.Y,
            (float)strip.Width * pixel.Width, (float)strip.Height * pixel.Height));
        Texture priorTexture = device.Textures[1];
        SamplerState priorSampler = device.SamplerStates[1];
        Texture priorNoise = device.Textures[2];
        SamplerState priorNoiseSampler = device.SamplerStates[2];
        Texture priorOcclusion = device.Textures[5];
        SamplerState priorOcclusionSampler = device.SamplerStates[5];
        try
        {
            batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                DepthStencilState.None, RasterizerState.CullNone, fog);
            try { batch.Draw(pixel, strip, new Rectangle(0, 0, 1, 1), Color.White); }
            finally { batch.End(); }
        }
        finally
        {
            device.Textures[1] = priorTexture;
            device.SamplerStates[1] = priorSampler;
            device.Textures[2] = priorNoise;
            device.SamplerStates[2] = priorNoiseSampler;
            device.Textures[5] = priorOcclusion;
            device.SamplerStates[5] = priorOcclusionSampler;
        }
    }

    private void Configure(Effect fog, GraphicsDevice device, Vector2 waterline, Matrix view, float time,
        float density, float night, float flash)
    {
        UpdateStormProfile(device);
        fog.Parameters["uFogWorld"].SetValue(new Vector4(waterline.X, waterline.Y, 1f / view.M11, 1f / view.M22));
        fog.Parameters["uFogFrame"].SetValue(new Vector4(time, density, night, StormHeight));
        fog.Parameters["uStormProfile"].SetValue(_profileTexture);
        fog.Parameters["uFogNoise"].SetValue(noise.Value);
        OlympusSeaSurfaceLighting.Apply(fog);
        float raySteps = VfxSystem.Settings.Quality switch
        {
            VfxQuality.Low => 5f,
            VfxQuality.Balanced => 7f,
            VfxQuality.Cinematic => 13f,
            _ => 9f
        };
        fog.Parameters["uStormLight"].SetValue(new Vector3(raySteps, flash, StormDepth));
        float depth = Main.LocalPlayer.Center.Y - OlympusDarkSeaWaterDepth.SurfaceWorldY;
        float surfaceVisibility = 1f - OlympusDarkSeaIncidents.Fade(12f, 82f, depth);
        float horizon = ModContent.GetInstance<OlympusSeaReflectionSystem>().DrawsLayeredCrossing
            ? OlympusLayeredSea.HorizonDistance : 0f;
        fog.Parameters["uFogMotion"].SetValue(new Vector4(_windTravel, surfaceVisibility, OlympusStormSea.SurfaceOrbitRadius, horizon));
        fog.Parameters["uStormMap"].SetValue(new Vector2((ProfileSamples - 1f) / (ProfileSamples * _profileWidth),
            (.5f - OlympusMainWorld.SeaStart * 16f * (ProfileSamples - 1f) / _profileWidth) / ProfileSamples));
    }

    internal static bool InView(Matrix view, Vector2 camera, int screenHeight)
    {
        float y = Vector2.Transform(new Vector2(0f, OlympusDarkSeaWaterDepth.SurfaceWorldY) - camera, view).Y;
        return y - StormHeight * view.M22 < screenHeight && y + StormDepth * view.M22 > 0f;
    }

    private sealed class FogShader(Asset<Effect> effect, Asset<Texture2D> noise, OlympusNightSeaFog owner)
        : ScreenShaderData(effect, "Composite")
    {
        public override void Apply()
        {
            // Terraria composites scene filters before applying the player's gravity direction.
            Matrix view = Main.GameViewMatrix.ZoomMatrix;
            Vector2 waterline = Vector2.Transform(
                new Vector2(0f, OlympusDarkSeaWaterDepth.SurfaceWorldY) - Main.screenPosition, view);
            Player player = Main.LocalPlayer;
            bool active = OlympusDarkSea.Local && !Main.gameMenu && !Main.mapFullscreen && player.active;
            float density = active ? AtPlayer(player.Center.X / 16f) : 0f;
            float flash = active ? player.GetModPlayer<OlympusDarkSeaWeather>().GetRainEvent().Flash *
                VfxSystem.Settings.FlashGain : 0f;
            Shader.CurrentTechnique = Shader.Techniques["OlympusSeaFogComposite"];
            // uFogWorld inverts the zoom itself. Its input is in full capture pixels.
            Shader.Parameters["uFogSceneSize"].SetValue(new Vector2(Main.screenWidth, Main.screenHeight));
            owner.Configure(Shader, Main.instance.GraphicsDevice, waterline, view, Main.GameUpdateCount / 60f,
                density, OlympusDarkSea.NightAmount(), flash);
            if (!active)
                Shader.Parameters["uFogFrame"].SetValue(Vector4.Zero);
            UseImage(owner._profileTexture, 0, SamplerState.LinearClamp);
            UseImage(noise.Value, 1, SamplerState.LinearWrap);
            base.Apply();
        }
    }

    private void UpdateStormProfile(GraphicsDevice device)
    {
        int worldWidth = OlympusDarkSea.CurrentSeaWidth * 16;
        Vector4 stormRange = OlympusDarkSea.StormWorldRange;
        float previewRain = OlympusDarkSeaWeather.PreviewRain;
        uint tick = Main.GameUpdateCount;
        if (_profileTick == tick && _profileWidth == worldWidth && _profileStormRange == stormRange &&
            _profilePreviewRain == previewRain) return;

        float observerX = Main.LocalPlayer.Center.X;
        var incident = OlympusDarkSeaIncidents.Current;
        float wind = .32f + OlympusDarkSea.WindAt(observerX / 16f);
        if (incident.TryStormWind(observerX, out float gale, out float gust))
            wind = MathHelper.Lerp(wind, gale * 1.6f, gust);
        float elapsed = _profileTick is uint previous ? Math.Min(3u, unchecked(tick - previous)) / 60f : 0f;
        _windTravel += wind * 30f * elapsed;

        // Sea haze extends past the rain front. Store the water's horizontal
        // orbital displacement alongside it, so the wave can advect the mist.
        float reach = worldWidth * .045f;
        float step = worldWidth / (ProfileSamples - 1f);
        Vector3 phases = OlympusStormSea.Phases;
        for (int i = 0; i < _stormProfile.Length; i++)
        {
            float x = OlympusMainWorld.SeaStart * 16f + i * step;
            float rain = OlympusDarkSeaWeather.StormAt(x);
            float skirt = Math.Max(OlympusDarkSeaWeather.StormAt(x - reach), OlympusDarkSeaWeather.StormAt(x + reach));
            float offset = rain * OlympusStormSea.SurfaceWaveOffsetAt(x, phases);
            _stormProfile[i] = new Color(Math.Max(rain, skirt * .66f),
                .5f + .5f * offset / OlympusStormSea.SurfaceOrbitRadius, 0f);
        }

        _profileTexture ??= new Texture2D(device, ProfileSamples, 1);
        _profileTexture.SetData(_stormProfile);
        _profileWidth = worldWidth;
        _profileStormRange = stormRange;
        _profilePreviewRain = previewRain;
        _profileTick = tick;
    }

    internal void Reset()
    {
        _profileTick = null;
        _windTravel = 0f;
    }

    internal void Dispose()
    {
        if (_profileTexture is { } texture) Main.QueueMainThreadAction(texture.Dispose);
        _profileTexture = null;
    }
}
