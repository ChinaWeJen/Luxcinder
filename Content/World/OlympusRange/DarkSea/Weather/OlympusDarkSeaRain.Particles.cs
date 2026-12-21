using Luxcinder.Common.Graphics.Vfx;
using MonoMod.Cil;
using ReLogic.Content;
using Terraria.GameContent;
using Terraria.Graphics.Effects;
using Terraria.ModLoader;

namespace Luxcinder.Content.World.OlympusRange;

internal sealed partial class OlympusDarkSeaRain
{
    private readonly record struct RainView(float Downpour, float Wind, float Flash, Vector3 Phases);

    private bool PrepareRain(Vector2 topLeft, Vector2 bottomRight, OlympusDarkSeaWeather.RainEvent weather,
        bool layered, out RainView rain)
    {
        var incident = OlympusDarkSeaIncidents.Current;
        float peak = OlympusDarkSeaWeather.StormAt(Math.Clamp(OlympusMainWorld.SeaStart * 16f + OlympusDarkSea.CurrentSeaWidth * 8f, topLeft.X, bottomRight.X));
        if (incident.IsSpout)
            peak = Math.Max(peak, OlympusDarkSeaWeather.StormAt(Math.Clamp(incident.SpoutPosition.X, topLeft.X, bottomRight.X)));
        if (layered && peak <= .001f)
        {
            // The center of the camera can be inside the eye with rain still visible on either side.
            peak = Math.Max(OlympusDarkSeaWeather.StormAt(topLeft.X), OlympusDarkSeaWeather.StormAt(bottomRight.X));
        }
        if (peak <= .001f)
        {
            if (_seeded) ResetParticles();
            rain = default;
            return false;
        }

        if (_layeredRain != layered) ResetParticles();
        _layeredRain = layered;
        float observerX = Main.LocalPlayer.Center.X;
        float downpour = OlympusDarkSeaWeather.DownpourAt(observerX, weather.Gust);
        float wind = .28f + OlympusDarkSea.WindAt(observerX / 16f) * 1.15f;
        wind += MathF.CopySign(.17f * downpour + weather.Gust * .38f, wind);
        if (incident.TryStormWind(observerX, out float gale, out float gust))
            wind = MathHelper.Lerp(wind, gale * 2.1f, gust);
        rain = new RainView(downpour, wind, weather.Flash * OlympusDarkSeaWeather.StormAt(observerX) *
            VfxSystem.Settings.FlashGain, OlympusStormSea.Phases);
        UpdateRain(topLeft, bottomRight, wind, downpour, rain.Phases);
        return true;
    }

    private void ResetParticles()
    {
        _seeded = false;
        _lightningActive = false;
        _nextImpact = 0;
        Array.Clear(_impacts);
        foreach (RainLayer layer in _layers)
            layer.Count = 0;
    }

    private void UpdateRain(Vector2 topLeft, Vector2 bottomRight, float targetWind, float downpour,
        Vector3 wavePhases)
    {
        ulong tick = Main.GameUpdateCount;
        if (_seeded && tick == _lastTick) return;
        if (_seeded && tick - _lastTick > 30) ResetParticles();
        float elapsed = _seeded ? Math.Min(tick - _lastTick, 3ul) : 0f;
        _lastTick = tick;
        _wind = _seeded ? MathHelper.Lerp(_wind, targetWind, 1f - MathF.Pow(.95f, elapsed)) : targetWind;
        _seconds += elapsed / 60f;
        _drift = MathHelper.WrapAngle(_drift + _wind * elapsed * .0024f);

        for (int i = 0; i < _impacts.Length; i++)
            _impacts[i].Remaining = Math.Max(0f, _impacts[i].Remaining - elapsed);

        float left = topLeft.X - SpawnMargin;
        float right = bottomRight.X + SpawnMargin;
        float visibleBottom = bottomRight.Y + SpawnMargin;
        float spawnFloor = SeaSurface - OlympusStormSea.MaxLift;
        foreach (RainLayer layer in _layers)
        {
            bool offshore = _layeredRain && layer == _layers[0];
            float shallowest = offshore ? -.83f * OlympusLayeredSea.HorizonDistance : layer.ShallowestContact;
            float deepest = offshore ? 0f : layer.DeepestContact;
            float top = Math.Min(SeaSurface + Math.Min(0f, shallowest), topLeft.Y) - SpawnMargin;
            float bottom = Math.Min(SeaSurface + deepest, visibleBottom);
            float airArea = (right - left) * (Math.Min(SeaSurface + Math.Min(0f, deepest), visibleBottom) - top);
            int count = Math.Min(layer.Drops.Length,
                (int)MathF.Ceiling(airArea / layer.AreaPerDrop * (1f + downpour * .49f)));
            for (int i = 0; i < count; i++)
            {
                ref Drop drop = ref layer.Drops[i];
                if (i >= layer.Count || drop.Tip.X < left || drop.Tip.X > right || drop.Tip.Y < top || drop.Tip.Y > bottom)
                    drop = NewDrop(left, right, top, Math.Min(bottom, spawnFloor + Math.Min(0f, shallowest)), shallowest, deepest);
                if (elapsed == 0f) continue;

                Vector2 velocity = Velocity(layer, drop);
                if (drop.Landed)
                {
                    // Let the falling streak reach the contact point before recycling it.
                    float approach = velocity.X / velocity.Y * Math.Min(160f, bottom - top);
                    drop = NewDrop(left - approach, right - approach, top, top + velocity.Y * elapsed, shallowest, deepest);
                    continue;
                }

                Vector2 next = drop.Tip + velocity * elapsed;
                if (next.Y >= spawnFloor + drop.SurfaceDepth &&
                    TryHitSurface(drop.Tip, next, drop.SurfaceDepth, wavePhases, out Vector2 contact))
                {
                    drop.Tip = contact;
                    drop.Landed = true;
                    if (drop.ImpactRoll < layer.ImpactChance * (1f + downpour * .20f))
                    {
                        float rain = DropDensity(contact.X, drop.Threshold, downpour);
                        if (rain > .10f)
                            AddImpact(contact.X, drop.SurfaceDepth, rain, drop.Variation, wavePhases);
                    }
                }
                else if (next.Y >= bottom || (next.Y >= SeaSurface + Math.Min(0f, drop.SurfaceDepth) &&
                    !OpenWaterAtDepth(next.X, drop.SurfaceDepth)))
                    drop.Landed = true;
                else
                    drop.Tip = next;
            }
            layer.Count = count;
        }
        _seeded = true;
    }

    private Drop NewDrop(float left, float right, float top, float bottom, float shallowest, float deepest) => new()
    {
        Tip = new(MathHelper.Lerp(left, right, _random.NextSingle()), MathHelper.Lerp(top, bottom, _random.NextSingle())),
        Variation = _random.NextSingle(),
        Threshold = _random.NextSingle(),
        SurfaceDepth = MathHelper.Lerp(shallowest, deepest, _random.NextSingle()),
        ImpactRoll = _random.NextSingle(),
    };

    private static float SurfaceY(float worldX, float depth, Vector3 wavePhases) => SeaSurface + depth -
        (depth < 0f ? OlympusLayeredSea.OffshoreLift(OlympusStormSea.LiftAt(worldX, wavePhases), -depth) :
            OlympusStormSea.ProjectedLift(worldX, depth, wavePhases));

    private static bool OpenWaterAtDepth(float worldX, float depth) =>
        OlympusDarkSeaWaterDepth.OpenWater(worldX, SeaSurface + Math.Max(0f, depth), ignoreFloatingBuildings: depth < 0f);

    private static bool TryHitSurface(Vector2 start, Vector2 end, float depth,
        Vector3 wavePhases, out Vector2 contact)
    {
        float endGap = end.Y - SurfaceY(end.X, depth, wavePhases);
        contact = end;
        if (endGap < 0f) return false;

        // Refine the crossing along the streak, sampling the wave at the new X each time.
        float startGap = start.Y - SurfaceY(start.X, depth, wavePhases);
        for (int i = 0; i < 3; i++)
        {
            float fraction = startGap < 0f ? -startGap / (endGap - startGap) : 0f;
            Vector2 point = Vector2.Lerp(start, end, fraction);
            contact = new Vector2(point.X, SurfaceY(point.X, depth, wavePhases));
            float gap = point.Y - contact.Y;
            if (Math.Abs(gap) <= .15f || startGap >= 0f) break;
            if (gap < 0f)
            {
                start = point;
                startGap = gap;
            }
            else
            {
                end = point;
                endGap = gap;
            }
        }
        return OpenWaterAtDepth(contact.X, depth);
    }

    private Vector2 Velocity(RainLayer layer, Drop drop)
    {
        float fall = layer.Speed * (.83f + drop.Variation * .34f);
        float eddy = MathF.Sin(drop.Tip.X * .0052f + drop.Tip.Y * .0028f - _drift - _seconds * 1.25f) * .25f;
        return new Vector2(fall * (_wind * .68f + eddy + (drop.Variation - .5f) * .19f), fall);
    }

    private float DropDensity(float worldX, float threshold, float downpour)
    {
        float storm = OlympusDarkSeaWeather.StormAt(worldX);
        float sheet = .79f + .21f * MathF.Sin(worldX * .0097f - _seconds * 1.8f * _wind);
        float density = storm * (1.19f + downpour * .34f) * sheet;
        return storm * (.79f + sheet * .25f) *
            MathHelper.SmoothStep(0f, 1f, (density - threshold * .92f) * 3.4f);
    }

    private void AddImpact(float worldX, float depth, float density, float variation, Vector3 wavePhases)
    {
        float duration = 13f + variation * 9f;
        _impacts[_nextImpact] = new Impact
        {
            X = worldX,
            Depth = depth,
            Drift = OlympusStormSea.SurfaceFlowAt(worldX, wavePhases) / 60f * .45f,
            Duration = duration,
            Remaining = duration,
            Strength = density,
            Variation = variation,
        };
        _nextImpact = (_nextImpact + 1) % _impacts.Length;
    }

    private sealed class RainLayer(int capacity, float areaPerDrop, float speed, float length, float width,
        float opacity, Color color, float shallowestContact, float deepestContact, float impactChance)
    {
        internal readonly Drop[] Drops = new Drop[capacity];
        internal readonly float AreaPerDrop = areaPerDrop;
        internal readonly float Speed = speed;
        internal readonly float Length = length;
        internal readonly float Width = width;
        internal readonly float Opacity = opacity;
        internal readonly Color Color = color;
        internal readonly float ShallowestContact = shallowestContact;
        internal readonly float DeepestContact = deepestContact;
        internal readonly float ImpactChance = impactChance;
        internal int Count;
    }

    private struct Drop
    {
        internal Vector2 Tip;
        internal float Variation;
        internal float Threshold;
        internal float SurfaceDepth;
        internal float ImpactRoll;
        internal bool Landed;
    }

    private struct Impact
    {
        internal float X;
        internal float Depth;
        internal float Drift;
        internal float Duration;
        internal float Remaining;
        internal float Strength;
        internal float Variation;
    }
}
