using Luxcinder.Common.Graphics.Vfx;
using ReLogic.Content;
using Terraria.GameContent;
using Terraria.ModLoader;
using static Luxcinder.Content.World.OlympusRange.OlympusCrossingIncidents;

namespace Luxcinder.Content.World.OlympusRange;

[Autoload(Side = ModSide.Client)]
internal sealed class OlympusCrossingStormSky : ModSystem
{
    private const int ProfileSamples = 65;
    private static readonly Rectangle PixelSource = new(0, 0, 1, 1);
    private readonly Color[] _coverage = new Color[ProfileSamples];
    private Asset<Effect> _sky;
    private Asset<Texture2D> _noise;
    private Texture2D _profile;

    public override void Load()
    {
        _sky = Mod.Assets.Request<Effect>("Assets/Shaders/OlympusStormSky");
        _noise = Mod.Assets.Request<Texture2D>("Assets/Textures/Procedural/PortalVolumeNoise");
    }

    public override void Unload()
    {
        if (_profile is { } profile)
            Main.QueueMainThreadAction(profile.Dispose);
        _profile = null;
    }

    // Called with the world background batch open, before the spout and back water.
    internal void Draw(SpriteBatch batch)
    {
        Player observer = Main.LocalPlayer;
        if (Main.mapFullscreen || !observer.active) return;

        GraphicsDevice device = batch.GraphicsDevice;
        Viewport viewport = device.Viewport;
        if (viewport.Width <= 0 || viewport.Height <= 0) return;

        Matrix view = Main.GameViewMatrix.TransformationMatrix;
        Matrix inverse = Matrix.Invert(view);
        Vector2 camera = Main.screenPosition;
        Vector2 origin = camera + Vector2.Transform(Vector2.Zero, inverse);
        float surfaceY = OlympusCrossingWaterDepth.SurfaceWorldY;
        float waterline = Vector2.Transform(new Vector2(0f, surfaceY - camera.Y), view).Y;
        int split = Math.Clamp((int)MathF.Ceiling(waterline), 0, viewport.Height);
        Rectangle sky = inverse.M22 > 0f
            ? new Rectangle(0, 0, viewport.Width, split)
            : new Rectangle(0, split, viewport.Width, viewport.Height - split);
        if (sky.Height == 0) return;

        var incident = Current;
        float spout = 0f;
        float spoutFlash = 0f;
        if (incident.IsSpout)
        {
            var projection = OlympusWaterspoutFog.Project(incident.SpoutPosition, observer.Center.X);
            spout = Fade(.10f, .82f, projection.Near) * Fade(0f, .85f, incident.SpoutGrowth) *
                incident.SpoutCloudCover;
            if (incident.TryGetSpoutLightning(out var lightning))
                spoutFlash = lightning.Flash * spout * (incident.IsLargeSpout ? 1f : .72f);
        }

        float storm = SampleCoverage(origin.X, viewport.Width * inverse.M11);
        if (Math.Max(storm, spout) <= .003f || !_sky.IsLoaded || !_noise.IsLoaded) return;

        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Effect effect = _sky.Value;
        float rainFlash = observer.GetModPlayer<OlympusCrossingWeather>().GetRainEvent().Flash;
        float flash = Math.Max(rainFlash, spoutFlash) * VfxSystem.Settings.FlashGain;
        effect.Parameters["uSkyArea"].SetValue(new Vector4(sky.X, sky.Y,
            sky.Width * pixel.Width, sky.Height * pixel.Height));
        effect.Parameters["uSkyWorld"].SetValue(new Vector4(origin.X, origin.Y - surfaceY, inverse.M11, inverse.M22));
        effect.Parameters["uSkyWeather"].SetValue(new Vector4(Main.GameUpdateCount / 60f,
            OlympusCrossing.NightAmount(), spout, flash));
        effect.Parameters["uSkyProfile"].SetValue(new Vector2(
            (ProfileSamples - 1f) * pixel.Width / ProfileSamples, .5f / ProfileSamples));
        effect.Parameters["uSkyCoverage"].SetValue(_profile ??= new Texture2D(device, ProfileSamples, 1));
        effect.Parameters["uSkyNoise"].SetValue(_noise.Value);
        effect.CurrentTechnique = effect.Techniques["OlympusStormSky"];

        batch.End();
        Texture priorCoverage = device.Textures[1];
        SamplerState priorCoverageSampler = device.SamplerStates[1];
        Texture priorNoise = device.Textures[2];
        SamplerState priorNoiseSampler = device.SamplerStates[2];
        try
        {
            _profile.SetData(_coverage);
            batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                DepthStencilState.None, RasterizerState.CullNone, effect);
            try { batch.Draw(pixel, sky, PixelSource, Color.White); }
            finally { batch.End(); }
        }
        finally
        {
            device.Textures[1] = priorCoverage;
            device.SamplerStates[1] = priorCoverageSampler;
            device.Textures[2] = priorNoise;
            device.SamplerStates[2] = priorNoiseSampler;
            batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                DepthStencilState.None, Main.Rasterizer, null, view);
        }
    }

    private float SampleCoverage(float left, float width)
    {
        float peak = 0f;
        for (int i = 0; i < _coverage.Length; i++)
        {
            float strength = OlympusCrossingWeather.StormAt(left + width * i / (ProfileSamples - 1f));
            _coverage[i] = new Color(strength, 0f, 0f);
            peak = Math.Max(peak, strength);
        }

        return peak;
    }
}
