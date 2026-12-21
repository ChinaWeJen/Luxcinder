using Luxcinder.Common.Graphics.Vfx;
using Terraria.ModLoader;

namespace Luxcinder.Content.World.OlympusRange;

// 海面灯光效果：船灯、系泊浮标和其他海上光源共用。
[Autoload(Side = ModSide.Client)]
internal sealed class OlympusSeaSurfaceLighting : ModSystem
{
    internal const float DefaultRadius = 206f;
    private const int RayCount = 32;
    private static readonly Vector3 WarmLight = new(1.31f, .79f, .33f);
    private static readonly Color RainLight = new(255, 196, 127);
    // Keep the same four nearest lights in every weather pass.
    private static readonly Lantern[] Nearby = new Lantern[4];
    private static readonly Vector4[] ShaderLights = new Vector4[Nearby.Length];
    private static readonly Vector3[] ShaderTints = new Vector3[Nearby.Length];
    private static readonly Vector2[] RayDirections = Enumerable.Range(0, RayCount)
        .Select(i => Vector2.UnitX.RotatedBy(MathHelper.TwoPi * i / RayCount)).ToArray();
    private static readonly Color[] RayHits = new Color[(RayCount + 1) * Nearby.Length];
    private static Texture2D _occlusion;
    private static bool _raysReady;
    private static bool _uploadNeeded;
    private static Vector2 _observer;
    private static int _count;

    internal static bool HasLights => _count > 0;

    public override void PreUpdateEntities() => BeginUpdate(Main.LocalPlayer.Center);

    public override void ClearWorld() => BeginUpdate(Vector2.Zero);

    private static void BeginUpdate(Vector2 observer)
    {
        _observer = observer;
        _count = 0;
        _raysReady = false;
    }

    internal static void Add(Vector2 position, float intensity, float radius = DefaultRadius,
        Vector3? tint = null, float? waterline = null)
    {
        if (intensity <= 0f || radius <= 0f) return;

        Vector3 color = tint ?? Vector3.One;
        Lighting.AddLight(position, WarmLight * color * intensity);
        float distance = Vector2.DistanceSquared(position, _observer);
        int index = Math.Min(_count, Nearby.Length - 1);
        if (_count == Nearby.Length && distance >= Nearby[index].Distance) return;
        while (index > 0 && distance < Nearby[index - 1].Distance)
        {
            Nearby[index] = Nearby[index - 1];
            index--;
        }
        Nearby[index] = new Lantern(position, intensity, radius, distance, color, waterline);
        _count = Math.Min(_count + 1, Nearby.Length);
    }

    internal static float? NativeWaterline(Vector2 observer)
    {
        for (int i = 0; i < _count; i++)
        {
            Lantern lamp = Nearby[i];
            if (lamp.Waterline is float line && Math.Abs(lamp.Position.X - observer.X) < Main.screenWidth * .5f + lamp.Radius)
                return line;
        }

        return null;
    }

    internal static void Apply(Effect effect, float? surfaceWorldY = null)
    {
        if (_count > 0)
        {
            TraceOcclusion();
            if (_occlusion == null || _occlusion.IsDisposed)
            {
                _occlusion = new Texture2D(effect.GraphicsDevice, RayCount + 1, Nearby.Length);
                _uploadNeeded = true;
            }
            if (_uploadNeeded)
            {
                _occlusion.SetData(RayHits);
                _uploadNeeded = false;
            }
            effect.Parameters["uSeaLightOcclusion"].SetValue(_occlusion);
        }

        float surface = surfaceWorldY ?? OlympusDarkSeaWaterDepth.SurfaceWorldY;
        for (int i = 0; i < _count; i++)
        {
            Lantern lamp = Nearby[i];
            ShaderLights[i] = new Vector4(lamp.Position.X, lamp.Position.Y - surface, lamp.Intensity, lamp.Radius);
            ShaderTints[i] = lamp.Tint;
        }
        effect.Parameters["uSeaLampCount"].SetValue((float)_count);
        effect.Parameters["uSeaLamps"].SetValue(ShaderLights);
        effect.Parameters["uSeaLampTints"].SetValue(ShaderTints);
    }

    public override void Unload() => Main.QueueMainThreadAction(DisposeOcclusion);

    private static void DisposeOcclusion()
    {
        _occlusion?.Dispose();
        _occlusion = null;
    }

    private static void TraceOcclusion()
    {
        if (_raysReady) return;
        for (int i = 0; i < _count; i++)
        {
            Lantern lamp = Nearby[i];
            int row = i * (RayCount + 1);
            for (int ray = 0; ray < RayCount; ray++)
            {
                Vector2 delta = RayDirections[ray] * lamp.Radius;
                float distance = OlympusDarkSeaRuinPlayerCollision.SweepScene(lamp.Position, Vector2.Zero, delta,
                    platforms: false, out var hit) ? MathHelper.Clamp(hit.Time, 0f, 1f) : 1f;
                RayHits[row + ray] = new Color(distance, 0f, 0f, 1f);
            }
            RayHits[row + RayCount] = RayHits[row];
        }
        _raysReady = true;
        _uploadNeeded = true;
    }

    internal static Color LightSpray(Color color, Vector2 position, float depth, ref float opacity)
    {
        float light = 0f;
        Vector3 tint = Vector3.Zero;
        for (int i = 0; i < _count; i++)
        {
            Lantern lamp = Nearby[i];
            Vector2 offset = position - lamp.Position;
            float distance = offset.LengthSquared() + depth * depth;
            float edge = Math.Max(0f, 1f - distance / (lamp.Radius * lamp.Radius));
            if (edge <= 0f) continue;

            TraceOcclusion();
            float angle = MathF.Atan2(offset.Y, offset.X) / MathHelper.TwoPi;
            float ray = (angle - MathF.Floor(angle)) * RayCount;
            int sample = Math.Min((int)ray, RayCount - 1);
            int index = i * (RayCount + 1) + sample;
            float hit = MathHelper.Lerp(RayHits[index].R, RayHits[index + 1].R, ray - sample) * lamp.Radius / 255f;
            float visible = MathHelper.SmoothStep(1f, .10f, (offset.Length() - hit + 5f) / 18f);
            float contribution = lamp.Intensity * edge * edge * visible / (1f + distance / 5500f);
            light += contribution;
            tint += Vector3.Min(Vector3.One, RainLight.ToVector3() * lamp.Tint) * contribution;
        }

        if (light <= 0f) return color;
        opacity *= 1f + .85f * light;
        return Color.Lerp(color, new Color(tint / light), Math.Min(.88f, light));
    }

    internal static float NightIntensity(float night) => MathHelper.SmoothStep(0f, 1f, night);

    internal static (float Intensity, float Stability) BrightnessAt(float worldX, float night,
        float minimum = 0f, float phaseOffset = 0f)
    {
        if (Main.dedServ) return (NightIntensity(night), 1f);

        float rain = OlympusDarkSea.VanillaRain;
        float crest = 0f;
        if (OlympusDarkSea.At(worldX))
        {
            float storm = OlympusDarkSeaWeather.StormAt(worldX);
            float gust = Main.LocalPlayer.GetModPlayer<OlympusDarkSeaWeather>().GetRainEvent().Gust;
            rain = storm * OlympusDarkSeaWeather.DownpourAt(worldX, gust);
            Vector3 phases = OlympusStormSea.Phases;
            float breaker = Math.Abs(OlympusStormSea.BreakerPushAt(worldX, phases, storm));
            crest = Math.Max(OlympusStormSea.RenderedLiftAt(worldX, phases), breaker * 34f);
        }

        return StormBrightness(night, rain, crest, Main.GameUpdateCount / 60d,
            worldX * .0021f + phaseOffset, minimum, VfxSystem.Settings.FlashGain);
    }

    internal static (float Intensity, float Stability) StormBrightness(float night, float rain, float crest,
        double time, float phase, float minimum, float flashGain)
    {
        float rainLoad = MathHelper.SmoothStep(0f, 1f, (rain - .47f) / .43f);
        float waveLoad = MathHelper.SmoothStep(0f, 1f, (crest - 16f) / 21f);
        float exposure = 1f - (1f - rainLoad) * (1f - waveLoad);
        float stormLight = MathHelper.SmoothStep(0f, .86f, (rain - .34f) / .48f);
        float lit = Math.Max(Math.Max(NightIntensity(night), minimum), Math.Max(stormLight, waveLoad * .68f));
        if (exposure <= 0f) return (lit, 1f);

        // Uneven bursts of dimming with a fast drop and a softer recovery.
        double cycle = (time * 6.7 + phase + .55 * Math.Sin(time * 2.0 + phase * .73)) / Math.Tau;
        float turn = (float)(cycle - Math.Floor(cycle));
        float dip = MathHelper.SmoothStep(0f, 1f, (turn - .20f) / .10f) *
            MathHelper.SmoothStep(1f, 0f, (turn - .32f) / .28f);
        float gust = .46f + .54f * (float)(.5 + .5 * Math.Sin(time * 2.41 + phase * 1.13));
        float tremor = (float)(.5 + .5 * Math.Sin(time * 9.4 + phase * 1.67));
        float stability = 1f - exposure * flashGain * (.035f + .60f * dip * gust + .12f * tremor);
        return (lit * stability, stability);
    }

    // Source PNG stores the RGB light; zero tint alpha makes this pass additive.
    internal static Color GlowColor(float intensity, Color? tint = null)
    {
        Color color = tint ?? Color.White;
        color.A = 0;
        return color * intensity;
    }

    private readonly record struct Lantern(Vector2 Position, float Intensity, float Radius, float Distance, Vector3 Tint,
        float? Waterline);
}
