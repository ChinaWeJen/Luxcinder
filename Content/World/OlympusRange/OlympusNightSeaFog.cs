using Luxcinder.Common.Graphics.Vfx;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;

namespace Luxcinder.Content.World.OlympusRange;

internal sealed class OlympusNightSeaFog(Asset<Effect> effect, Asset<Texture2D> noise)
{
    private const float StormHeight = 432f;
    private const float StormDepth = 54f;
    private const int ProfileSamples = 256;
    private readonly Color[] _stormProfile = new Color[ProfileSamples];
    private Texture2D _profileTexture;
    private int _profileWidth;
    private bool _profileHadTyphoon;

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
        Vector2 camera, Matrix view, float time, float density, float night, float flash)
    {
        if (screen.IsEmpty) return;

        Vector2 waterline = Vector2.Transform(new Vector2(0f, OlympusCrossing.WaterY * 16f) - camera, view);
        float top = waterline.Y - StormHeight * view.M22;
        float bottom = waterline.Y + StormDepth * view.M22;
        int start = Math.Max(screen.Top, (int)MathF.Floor(Math.Min(top, bottom)));
        int end = Math.Min(screen.Bottom, (int)MathF.Ceiling(Math.Max(top, bottom)));
        if (end <= start) return;

        GraphicsDevice device = batch.GraphicsDevice;
        UpdateStormProfile(device);
        Rectangle strip = new(screen.X, start, screen.Width, end - start);
        Effect fog = effect.Value;
        // The 1×1 source is normalized against the full MagicPixel texture (1×1000).
        fog.Parameters["uFogArea"].SetValue(new Vector4(strip.X, strip.Y,
            (float)strip.Width * pixel.Width, (float)strip.Height * pixel.Height));
        fog.Parameters["uFogWorld"].SetValue(new Vector4(waterline.X, waterline.Y, 1f / view.M11, 1f / view.M22));
        fog.Parameters["uFogFrame"].SetValue(new Vector4(time, density, night, StormHeight));
        fog.Parameters["uStormProfile"].SetValue(_profileTexture);
        fog.Parameters["uFogNoise"].SetValue(noise.Value);
        float raySteps = VfxSystem.Settings.Quality switch
        {
            VfxQuality.Low => 5f,
            VfxQuality.Balanced => 7f,
            VfxQuality.Cinematic => 13f,
            _ => 9f
        };
        fog.Parameters["uStormLight"].SetValue(new Vector3(raySteps, flash, StormDepth));
        fog.Parameters["uStormMap"].SetValue(new Vector2((ProfileSamples - 1f) / (ProfileSamples * _profileWidth),
            .5f / ProfileSamples));
        Texture priorTexture = device.Textures[1];
        SamplerState priorSampler = device.SamplerStates[1];
        Texture priorNoise = device.Textures[2];
        SamplerState priorNoiseSampler = device.SamplerStates[2];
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
        }
    }

    private void UpdateStormProfile(GraphicsDevice device)
    {
        int worldWidth = OlympusCrossing.CurrentSeaWidth * 16;
        bool typhoon = OlympusCrossingIncidents.Current.Kind == OlympusCrossingIncidents.Incident.Typhoon;
        if (_profileWidth == worldWidth && !typhoon && !_profileHadTyphoon) return;

        // Sea haze leads the rain front and trails behind it. Sample in world space
        // so the density stays fixed as the camera crosses the front.
        float reach = worldWidth * .045f;
        float step = worldWidth / (ProfileSamples - 1f);
        for (int i = 0; i < _stormProfile.Length; i++)
        {
            float x = i * step;
            float rain = OlympusCrossingWeather.StormAt(x);
            float skirt = Math.Max(OlympusCrossingWeather.StormAt(x - reach), OlympusCrossingWeather.StormAt(x + reach));
            _stormProfile[i] = new Color(Math.Max(rain, skirt * .66f), 0f, 0f);
        }

        _profileTexture ??= new Texture2D(device, ProfileSamples, 1);
        _profileTexture.SetData(_stormProfile);
        _profileWidth = worldWidth;
        _profileHadTyphoon = typhoon;
    }

    internal void Dispose()
    {
        if (_profileTexture is { } texture) Main.QueueMainThreadAction(texture.Dispose);
        _profileTexture = null;
    }
}
