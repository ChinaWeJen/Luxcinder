using Luxcinder.Assets.Register;
using Luxcinder.Common.Graphics.Vfx;
using ReLogic.Content;
using Terraria.GameContent;
using Terraria.ModLoader;

namespace Luxcinder.Content.World.OlympusRange;

[Autoload(Side = ModSide.Client)]
internal sealed class OlympusDarkSeaStormSky : ModSystem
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

    // Called with the world background batch open.
    internal void Draw(SpriteBatch batch, bool layered)
    {
        Player observer = Main.LocalPlayer;
        if (Main.mapFullscreen || !observer.active) return;

        Matrix view = Main.GameViewMatrix.TransformationMatrix;
        float horizonDistance = layered ? OlympusLayeredSea.HorizonDistance : 0f;
        var incident = OlympusDarkSeaIncidents.Current;
        bool drawSky = TryPrepare(batch.GraphicsDevice, observer, view, horizonDistance, incident, out Rectangle sky);
        if (!incident.IsSpout)
        {
            if (drawSky) DrawPass(batch, view, sky, layered ? "ProjectedStormSky" : "OlympusStormSky");
            return;
        }

        // Composite the atmospheric tint beneath the funnel and the cloud silhouettes over it.
        if (drawSky) DrawPass(batch, view, sky, layered ? "ProjectedStormAir" : "StormAir");
        ModContent.GetInstance<OlympusDarkSeaIncidentScene>().DrawSpoutBackground(batch, layered);
        if (drawSky) DrawPass(batch, view, sky, layered ? "ProjectedStormClouds" : "StormClouds");
    }

    private bool TryPrepare(GraphicsDevice device, Player observer, Matrix view, float horizonDistance,
        OlympusDarkSeaIncidents incident, out Rectangle sky)
    {
        sky = Rectangle.Empty;
        Viewport viewport = device.Viewport;
        if (viewport.Width <= 0 || viewport.Height <= 0) return false;

        Matrix inverse = Matrix.Invert(view);
        Vector2 camera = Main.screenPosition;
        Vector2 origin = camera + Vector2.Transform(Vector2.Zero, inverse);
        float horizonY = OlympusDarkSeaWaterDepth.SurfaceWorldY - horizonDistance;
        float overlap = horizonDistance > 0f ? 16f : 0f;
        float horizon = Vector2.Transform(new Vector2(0f, horizonY + overlap - camera.Y), view).Y;
        int split = Math.Clamp((int)MathF.Ceiling(horizon), 0, viewport.Height);
        sky = inverse.M22 > 0f
            ? new Rectangle(0, 0, viewport.Width, split)
            : new Rectangle(0, split, viewport.Width, viewport.Height - split);
        if (sky.Height == 0 || !_sky.IsLoaded || !_noise.IsLoaded) return false;

        float spout = OlympusDarkSeaWeather.SpoutCoverAt(observer.Center.X);
        Vector4 spoutCloud = incident.IsSpout
            ? OlympusWaterspoutFog.CloudOverhead(incident, observer.Center.X, horizonDistance > 0f, horizonY)
            : Vector4.Zero;
        float storm = SampleCoverage(origin.X, viewport.Width * inverse.M11);
        if (Math.Max(storm, Math.Abs(spoutCloud.W)) <= .003f) return false;

        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Effect effect = _sky.Value;
        float rainFlash = observer.GetModPlayer<OlympusDarkSeaWeather>().GetRainEvent().Flash;
        float flash = OlympusDarkSeaWeather.LightningFlash(rainFlash * storm, spout);
        effect.Parameters["uSkyArea"].SetValue(new Vector4(sky.X, sky.Y,
            sky.Width * pixel.Width, sky.Height * pixel.Height));
        effect.Parameters["uSkyWorld"].SetValue(new Vector4(origin.X, origin.Y - horizonY, inverse.M11, inverse.M22));
        effect.Parameters["uSkyOverlap"].SetValue(overlap);
        effect.Parameters["uSkyWeather"].SetValue(new Vector4(Main.GameUpdateCount / 60f,
            OlympusDarkSea.NightAmount(), spout, flash));
        float timeOfDay = (float)(Main.time / (Main.dayTime ? Main.dayLength : Main.nightLength));
        float lightDirection = MathHelper.Lerp(-.8f, .8f, MathHelper.Clamp(timeOfDay, 0f, 1f));
        effect.Parameters["uSkyProjection"].SetValue(new Vector4(camera.X + Main.screenWidth * .5f,
            horizonDistance, lightDirection, OlympusRangeSky.Moonlight));
        if (horizonDistance > 0f)
            effect.Parameters["uCloudMass"].SetValue(ProceduralNoises.WavyBlotchNoise);
        effect.Parameters["uSpoutCloud"].SetValue(spoutCloud);
        incident.TryGetSpoutLightning(out var lightning);
        effect.Parameters["uSpoutLightning"].SetValue(new Vector3(lightning.Flash * VfxSystem.Settings.FlashGain,
            lightning.Position, lightning.Shape));
        effect.Parameters["uSkyProfile"].SetValue(new Vector2(
            (ProfileSamples - 1f) * pixel.Width / ProfileSamples, .5f / ProfileSamples));
        effect.Parameters["uSkyCoverage"].SetValue(_profile ??= new Texture2D(device, ProfileSamples, 1));
        effect.Parameters["uSkyNoise"].SetValue(_noise.Value);
        _profile.SetData(_coverage);
        return true;
    }

    private void DrawPass(SpriteBatch batch, Matrix view, Rectangle sky, string technique)
    {
        GraphicsDevice device = batch.GraphicsDevice;
        Effect effect = _sky.Value;
        effect.CurrentTechnique = effect.Techniques[technique];
        batch.End();
        Texture priorCoverage = device.Textures[1];
        SamplerState priorCoverageSampler = device.SamplerStates[1];
        Texture priorNoise = device.Textures[2];
        SamplerState priorNoiseSampler = device.SamplerStates[2];
        Texture priorMass = device.Textures[3];
        SamplerState priorMassSampler = device.SamplerStates[3];
        try
        {
            batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                DepthStencilState.None, RasterizerState.CullNone, effect);
            try { batch.Draw(TextureAssets.MagicPixel.Value, sky, PixelSource, Color.White); }
            finally { batch.End(); }
        }
        finally
        {
            device.Textures[1] = priorCoverage;
            device.SamplerStates[1] = priorCoverageSampler;
            device.Textures[2] = priorNoise;
            device.SamplerStates[2] = priorNoiseSampler;
            device.Textures[3] = priorMass;
            device.SamplerStates[3] = priorMassSampler;
            batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                DepthStencilState.None, Main.Rasterizer, null, view);
        }
    }

    private float SampleCoverage(float left, float width)
    {
        float peak = 0f;
        for (int i = 0; i < _coverage.Length; i++)
        {
            float strength = OlympusDarkSeaWeather.StormAt(left + width * i / (ProfileSamples - 1f));
            _coverage[i] = new Color(strength, 0f, 0f);
            peak = Math.Max(peak, strength);
        }

        return peak;
    }
}
