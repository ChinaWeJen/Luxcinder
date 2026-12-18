namespace Luxcinder.Content.World.OlympusRange;

internal static class OlympusBoatLanterns
{
    private const float Reach = 206f;
    private const int RayCount = 32;
    private static readonly Vector3 WarmLight = new(1.31f, .79f, .33f);
    private static readonly Color RainLight = new(255, 196, 127);
    // Keep the same four nearest lights in every weather pass.
    private static readonly Lantern[] Nearby = new Lantern[4];
    private static readonly Vector4[] ShaderLights = new Vector4[Nearby.Length];
    private static readonly Vector2[] RayDirections = Enumerable.Range(0, RayCount)
        .Select(i => Vector2.UnitX.RotatedBy(MathHelper.TwoPi * i / RayCount)).ToArray();
    private static readonly Color[] RayHits = new Color[(RayCount + 1) * Nearby.Length];
    private static Texture2D _occlusion;
    private static bool _raysReady;
    private static bool _uploadNeeded;
    private static Vector2 _observer;
    private static int _count;

    internal static bool HasLights => _count > 0;

    internal static void BeginUpdate(Vector2 observer)
    {
        _observer = observer;
        _count = 0;
        _raysReady = false;
    }

    internal static void Add(Vector2 position, float intensity, float scale)
    {
        if (intensity <= 0f) return;

        Lighting.AddLight(position, WarmLight * intensity);
        float radius = Reach * scale;
        float distance = Vector2.DistanceSquared(position, _observer);
        int index = Math.Min(_count, Nearby.Length - 1);
        if (_count == Nearby.Length && distance >= Nearby[index].Distance) return;
        while (index > 0 && distance < Nearby[index - 1].Distance)
        {
            Nearby[index] = Nearby[index - 1];
            index--;
        }
        Nearby[index] = new Lantern(position, intensity, radius, distance);
        _count = Math.Min(_count + 1, Nearby.Length);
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
            effect.Parameters["uBoatOcclusion"].SetValue(_occlusion);
        }

        float surface = surfaceWorldY ?? OlympusDarkSeaWaterDepth.SurfaceWorldY;
        for (int i = 0; i < _count; i++)
        {
            Lantern lamp = Nearby[i];
            ShaderLights[i] = new Vector4(lamp.Position.X, lamp.Position.Y - surface, lamp.Intensity, lamp.Radius);
        }
        effect.Parameters["uBoatLanternCount"].SetValue((float)_count);
        effect.Parameters["uBoatLanterns"].SetValue(ShaderLights);
    }

    internal static void Unload()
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
            light += lamp.Intensity * edge * edge * visible / (1f + distance / 5500f);
        }

        opacity *= 1f + .85f * light;
        return Color.Lerp(color, RainLight, Math.Min(.88f, light));
    }

    private readonly record struct Lantern(Vector2 Position, float Intensity, float Radius, float Distance);
}
