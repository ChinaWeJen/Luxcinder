using System.IO;
using Luxcinder.Content.Vehicles.Boats;
using Luxcinder.Core.Physics;
using Luxcinder.Functions.Networking;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ModLoader;

namespace Luxcinder.Content.World.OlympusRange;

internal sealed partial class OlympusDarkSeaIncidents
{
    internal float StrengthAt(float worldX, float ordinary) =>
        Kind == Incident.Typhoon ? ordinary * (1f - .90f * TyphoonEyeAt(worldX)) : ordinary;

    internal float DownpourAt(float worldX, float ordinary)
    {
        if (Kind == Incident.Typhoon)
            return MathHelper.Lerp(ordinary, 1f, TyphoonIntensity * (1f - TyphoonEyeAt(worldX)));
        if (!IsSpout) return ordinary;
        float rain = Math.Max(IsLargeSpout ? .91f : .76f, LocalSpoutRain(worldX));
        return MathHelper.Lerp(ordinary, Math.Max(ordinary, rain), SpoutStormIntensity);
    }

    internal float RainIntensity => Kind == Incident.Typhoon ? TyphoonIntensity :
        IsSpout ? SpoutStormIntensity * (IsLargeSpout ? .91f : .76f) : 0f;

    private float SpoutStormIntensity => Fade(0f, 3.2f, Seconds) *
        (1f - Fade(SpoutDuration, SpoutDuration + SpoutRecoverySeconds, Seconds));

    private float LocalSpoutRain(float worldX)
    {
        float distance = Math.Abs(worldX - SpoutPosition.X);
        float rain = SpoutCloudCover * (1f - Fade(.70f, .91f, SpoutPhase));
        return rain * (1f - Fade(.19f, .86f, SpoutPosition.Offshore)) * (1f - Fade(300f, 1700f, distance));
    }

    private float TyphoonIntensity => Fade(0f, 4f, Seconds) * (1f - Fade(21f, TyphoonSeconds, Seconds));

    internal Vector2 TyphoonEye => Kind == Incident.Typhoon
        ? new(_origin, Fade(9.5f, 10.5f, Seconds) * (1f - Fade(14.5f, 15.5f, Seconds)))
        : Vector2.Zero;

    private float TyphoonEyeAt(float worldX) => TyphoonEye.Y *
        (1f - Fade(TyphoonEyeRange.X, TyphoonEyeRange.Y, Math.Abs(worldX - _origin)));

    internal bool TryStormWind(float worldX, out float wind, out float gust)
    {
        wind = gust = 0f;
        if (Kind != Incident.Typhoon) return false;
        float intensity = TyphoonIntensity * StrengthAt(worldX, OlympusDarkSea.StormCoverageAt(worldX / 16f));
        if (intensity <= .001f) return false;
        float before = 1f - Fade(9f, 10.5f, Seconds);
        float after = Fade(14.5f, 16.3f, Seconds);
        float acrossEye = 2f * Fade(-TyphoonEyeRange.Y, TyphoonEyeRange.Y, (worldX - _origin) * _direction) - 1f;
        wind = _direction * (after - before + (1f - before - after) * acrossEye) * intensity;
        gust = intensity;
        return true;
    }

    internal bool TryWave(int slot, out float x, out float intensity, out bool breaking, out int wind)
    {
        x = intensity = 0f;
        breaking = false;
        wind = 0;
        if (Kind != Incident.Typhoon || (uint)slot >= Strikes.Length) return false;
        float time = (_age - Strikes[slot]) / 60f;
        if (time < -1.3f || time > 1.3f) return false;
        wind = slot < 2 ? -_direction : _direction;
        float offset = slot switch { 0 => -200f, 1 => 660f, 2 => 1640f, _ => 2290f };
        float anchor = _origin + _direction * offset;
        x = anchor + wind * 212f * time;
        int tileX = (int)(x / 16f);
        float layout = OlympusDarkSea.ToLayoutX(tileX);
        if (layout is < 143f or > 457f)
            return false;
        int top = OlympusDarkSea.WaterY - 1;
        if (WorldGen.SolidTile(tileX, top))
        {
            var motion = OlympusDarkSeaRuinMotion.Near(new Point(tileX, top), 0, 0);
            if (motion == null || !motion.Body.IsDebris || !motion.Body.OwnsBlock(tileX, top, Main.tile[tileX, top]))
                return false;
        }
        breaking = time >= 0f;
        intensity = breaking ? 1f - Fade(.8f, 1.3f, time) : Fade(-1.3f, -.91f, time);
        return true;
    }

    internal Vector2 DebrisWaveAt(float worldX)
    {
        if (Kind != Incident.Typhoon)
            return Vector2.Zero;

        Vector2 wave = Vector2.Zero;
        for (int slot = 0; slot < Strikes.Length; slot++)
        {
            if (!TryWave(slot, out float x, out float intensity, out bool breaking, out int wind))
                continue;
            float distance = (worldX - x) * wind;
            float crest = intensity * (1f - Fade(0f, distance < 0f ? 84f : 66f, Math.Abs(distance)));
            wave.X += crest * (breaking ? 16f : 22f);
            if (breaking)
                wave.Y += wind * crest;
        }
        return wave;
    }

    internal float SpoutX => SpoutPosition.X;

    internal WaterspoutPosition SpoutPosition { get; private set; }

    internal void ApplyTyphoonWaves(BoatDriver boat, Player rider, bool airborne, ref uint lastIncident, ref int waveMask)
    {
        if (_serial != lastIncident)
        {
            lastIncident = _serial;
            waveMask = 0;
        }

        if (Kind != Incident.Typhoon || airborne) return;
        for (int slot = 0; slot < Strikes.Length; slot++)
        {
            if ((waveMask & 1 << slot) != 0 ||
                !TryWave(slot, out float x, out _, out bool crest, out int wind) || !crest ||
                Math.Abs(rider.Center.X - x) >= 66f)
                continue;
            waveMask |= 1 << slot;
            bool eased = Math.Abs(rider.velocity.X) <= 2.7f;
            if (!eased) boat.ApplyDrag(.59f);
            boat.ApplyForce(wind * (eased ? .55f : 2.6f));
            int heading = Math.Abs(rider.velocity.X) > .2f ? Math.Sign(rider.velocity.X) : wind;
            OlympusBoatAudio.PlayImpact(new Vector2(x, Surface), heading,
                eased ? .32f : .79f, true, eased ? 2.5f : 5f);
        }
    }
}
