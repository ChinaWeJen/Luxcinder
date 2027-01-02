#nullable enable
using Luxcinder.Configs;
using SubworldLibrary;
using Terraria.GameContent;

namespace Luxcinder.Content.World.OlympusRange;

internal sealed class OlympusLayeredSea
{
    private const int SampleCount = 1024;
    internal const float Reach = 168f;
    private readonly Color[] _samples = new Color[SampleCount];
    private Texture2D? _profile;
    private uint? _renderTick;
    private float _firstX;
    private float _step;
    private int _writtenSamples;
    private float _waterline;
    private Shore _shore;

    internal enum Shore { Crossing, Mountain, Mainland, LampWater }

    internal const float HorizonDistance = 152f;
    private static readonly Rectangle PixelSource = new(0, 0, 1, 1);

    internal static bool Enabled
    {
        get
        {
            OceanSurfaceMode mode =
#if !LUXCINDER_PRODUCTION
                DevelopmentBridge.DarkSeaWorkbench.PreviewOceanSurface ??
#endif
                LuxcinderClientConfig.Instance.OceanSurface;
            return mode == OceanSurfaceMode.Layered25D;
        }
    }

    internal static bool MountainCoast => SubworldSystem.Current is OlympusMountainIsland;

    internal static float OffshoreLift(float lift, float distance)
    {
        // Invert SeaPlane's depth correction in OlympusSeaReflection.fx for a point on the surface.
        const float reach = HorizonDistance - OlympusStormSea.MaxLift;
        float projected = distance;
        for (int i = 0; i < 3; i++)
        {
            float t = Math.Clamp(projected / reach, 0f, 1f);
            float fade = t * t * (3f - 2f * t);
            float slope = 6f * t * (1f - t) / reach;
            projected -= (projected + lift * fade - distance) / (1f + lift * slope);
        }
        return Math.Clamp(lift + projected - distance, 0f, lift);
    }

    // Both background layers use this envelope at the coast. The surface samples it per column.
    internal static float VisualGain(float worldX, Shore shore)
    {
        if (shore == Shore.LampWater) return 0f;
        if (OlympusMainWorld.Active)
        {
            // The connected sea zone starts at SeaStart; keep the mainland ocean and east harbor vanilla.
            float tile = worldX / 16f;
            float coast = OlympusDarkSeaIncidents.Fade(OlympusMainWorld.SeaStart, OlympusMainWorld.SeaStart + 97f, tile);
            float harbor = OlympusDarkSeaIncidents.Fade(OlympusIsland.HarborApproachX, OlympusIsland.PierWestX, worldX);
            return coast * (1f - harbor);
        }
        if (shore == Shore.Crossing)
            return OlympusDarkSea.At(worldX) ? 1f : 0f;

        if (shore == Shore.Mainland)
        {
            float gateX = OlympusMainlandSea.GateX;
            return OlympusDarkSeaIncidents.Fade(gateX - 112f * 16f, gateX - 32f * 16f, worldX);
        }

        return OlympusMountainIsland.OffshoreBackdrop(worldX);
    }

    internal static bool MountainInView(float left) => VisualGain(left, Shore.Mountain) > 0f;

    // The far surface sits behind the hull, tiles and player. Its bottom joins the real waterline.
    internal void DrawBehindHull(SpriteBatch batch, Effect effect, Texture2D noise, float waterline, Shore shore)
    {
        GraphicsDevice device = batch.GraphicsDevice;
        Viewport viewport = device.Viewport;
        Matrix view = Main.GameViewMatrix.TransformationMatrix;
        Matrix inverse = Matrix.Invert(view);
        float surface = Vector2.Transform(new Vector2(0f, waterline - Main.screenPosition.Y), view).Y;
        float far = surface - (HorizonDistance + 8f) * view.M22;
        float near = surface + 20f * view.M22;
        int top = Math.Clamp((int)MathF.Floor(Math.Min(far, near)), 0, viewport.Height);
        int bottom = Math.Clamp((int)MathF.Ceiling(Math.Max(far, near)), 0, viewport.Height);
        if (bottom <= top || viewport.Width <= 0) return;

        Vector2 origin = Main.screenPosition + Vector2.Transform(new Vector2(0f, top), inverse);
        float right = origin.X + viewport.Width * inverse.M11;
        var strip = new Rectangle(0, top, viewport.Width, bottom - top);
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Texture2D profile = Sample(device, Math.Min(origin.X, right), Math.Max(origin.X, right),
            shore, waterline, out Vector4 sampling);
        effect.Parameters["uFarWaterWorld"].SetValue(new Vector4(origin.X, origin.Y - waterline,
            strip.Width * pixel.Width * inverse.M11, strip.Height * pixel.Height * inverse.M22));
        effect.Parameters["uSeaProfile"].SetValue(sampling);
        effect.Parameters["uFarWaterMask"].SetValue(profile);
        effect.Parameters["uFarWaterNoise"].SetValue(noise);

        batch.End();
        EffectTechnique previousTechnique = effect.CurrentTechnique;
        Texture previousMask = device.Textures[1];
        Texture previousNoise = device.Textures[2];
        Texture previousOcclusion = device.Textures[5];
        Texture previousMoon = device.Textures[6];
        SamplerState previousMaskSampler = device.SamplerStates[1];
        SamplerState previousNoiseSampler = device.SamplerStates[2];
        SamplerState previousOcclusionSampler = device.SamplerStates[5];
        SamplerState previousMoonSampler = device.SamplerStates[6];
        try
        {
            effect.CurrentTechnique = effect.Techniques["OlympusFarSea"];
            batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                DepthStencilState.None, RasterizerState.CullNone, effect);
            try { batch.Draw(pixel, strip, PixelSource, Color.White); }
            finally { batch.End(); }
        }
        finally
        {
            effect.CurrentTechnique = previousTechnique;
            device.Textures[1] = previousMask;
            device.SamplerStates[1] = previousMaskSampler;
            device.Textures[2] = previousNoise;
            device.SamplerStates[2] = previousNoiseSampler;
            device.Textures[5] = previousOcclusion;
            device.SamplerStates[5] = previousOcclusionSampler;
            device.Textures[6] = previousMoon;
            device.SamplerStates[6] = previousMoonSampler;
            batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                DepthStencilState.None, Main.Rasterizer, null, view);
        }
    }

    internal Texture2D Sample(GraphicsDevice device, float left, float right, Shore shore, float waterline, out Vector4 parameters)
    {
        float step = MathF.Max(4f, MathF.Ceiling((right - left) / ((SampleCount - 4) * 4f)) * 4f);
        float firstX = MathF.Floor(left / step) * step - step;
        int active = Math.Min(SampleCount, (int)MathF.Ceiling((right - firstX) / step) + 2);
        if (_profile is not { IsDisposed: false })
        {
            _profile = new Texture2D(device, SampleCount, 1, false, SurfaceFormat.Color);
            _renderTick = null;
        }

        if (_renderTick != Main.GameUpdateCount || firstX != _firstX || step != _step || active > _writtenSamples ||
            _waterline != waterline || _shore != shore)
        {
            int waterTileY = (int)MathF.Floor(waterline / 16f);
            Vector3 phases = OlympusStormSea.Phases;

            for (int i = 0; i < active; i++)
            {
                float x = firstX + i * step;
                float gain = VisualGain(x, shore);
                float storm = shore == Shore.Crossing ? OlympusDarkSeaWeather.StormAt(x) : 0f;
                float lift = storm > 0f ? OlympusStormSea.LiftAt(x, phases, storm) : 0f;
                float impulse = OlympusSeaImpactSystem.RiseAt(x, waterline);
                float height = Math.Min(OlympusStormSea.MaxLift, lift + impulse);
                float breaking = storm > 0f ? OlympusStormSea.BreakingAt(x, phases, storm) : 0f;
                if (gain > 0f)
                {
                    bool nativeCoast = OlympusMainWorld.Active ? x < OlympusMainWorld.SeaStart * 16f : shore == Shore.Mainland;
                    bool clear = nativeCoast
                        ? OlympusMainlandSea.WakeSurfaceAt(x, waterline) is float coast && Math.Abs(coast - waterline) <= 8f
                        : OlympusDarkSeaWaterDepth.OpenWater(x, waterline, true, waterTileY);
                    if (!clear) gain = 0f;
                }

                _samples[i] = new Color(height / OlympusStormSea.MaxLift, storm, gain, Math.Max(breaking, impulse * .071f));
            }

            _profile.SetData(0, new Rectangle(0, 0, active, 1), _samples, 0, active);
            _renderTick = Main.GameUpdateCount;
            _firstX = firstX;
            _step = step;
            _writtenSamples = active;
            _waterline = waterline;
            _shore = shore;
        }

        parameters = new Vector4(firstX, 1f / (SampleCount * step), 1f / SampleCount, shore == Shore.Crossing ? 0f : 1f);
        return _profile;
    }

    internal void Reset() => _renderTick = null;

    internal void Dispose()
    {
        if (_profile is { } texture)
            Main.QueueMainThreadAction(texture.Dispose);
        _profile = null;
        Reset();
    }
}
