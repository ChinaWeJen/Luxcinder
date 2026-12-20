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
    private float SpoutDuration => IsLargeSpout ? LargeSpoutSeconds : SmallSpoutSeconds;
    private float SpoutPhase => Math.Clamp(Seconds / SpoutDuration, 0f, 1f);
    private static (float Left, float Right) SpoutBounds =>
        (OlympusDarkSea.FromLayoutX(144f) * 16f, OlympusDarkSea.FromLayoutX(456f) * 16f);

    private void UpdateSpoutPosition()
    {
        float phase = SpoutPhase;
        float time = Seconds;
        float firstTurn = SpoutRandom(2);
        float secondTurn = SpoutRandom(3);
        float heading = SpoutRandom(1) < .5f ? -1f : 1f;
        float sweep = (IsLargeSpout ? 940f : 660f) * MathHelper.Lerp(.78f, 1.12f, secondTurn);
        float drift = (SpoutRandom(4) - .5f) * (IsLargeSpout ? 880f : 600f);
        float firstDrift = SpoutEase(0f, .30f + .12f * firstTurn, phase);
        float reverseDrift = SpoutEase(.23f + .12f * firstTurn, .72f + .13f * secondTurn, phase);
        float offset = heading * sweep * (firstDrift - 1.55f * reverseDrift) + drift * phase;

        float arrival = (IsLargeSpout ? 10f : 7f) + 2f * SpoutRandom(5);
        float turnOff = MathHelper.Lerp(.57f, .65f, SpoutRandom(6));
        float reach = SpoutEase(.6f, arrival, time) * (1f - SpoutEase(turnOff, .85f, phase));
        float offshore = MathHelper.Lerp(.96f, MathHelper.Lerp(.53f, .72f, SpoutRandom(7)), reach);

        if (_spoutApproachesLane)
        {
            offshore = .96f * (1f - reach);
            float period = (IsLargeSpout ? 17f : 13f) * MathHelper.Lerp(.93f, 1.09f, SpoutRandom(8));
            float amplitude = (IsLargeSpout ? 305f : 220f) * MathHelper.Lerp(.86f, 1.14f, SpoutRandom(9));
            float sway = amplitude * MathF.Sin((time - arrival) * MathHelper.TwoPi / period);
            // Settle toward the oncoming boat, then keep sweeping across that stretch of water.
            float laneOffset = Direction * (-amplitude * .80f + sway);
            offset = MathHelper.Lerp(offset, laneOffset, reach);
        }

        var (left, right) = SpoutBounds;
        float anchor = Math.Clamp(_origin, left, right);
        float room = offset < 0f ? anchor - left : right - anchor;
        float x = room > 0f ? anchor + offset * room / (room + Math.Abs(offset)) : anchor;

#if !LUXCINDER_PRODUCTION
        const float tick = 1f / 60f;
        _naturalSpoutVelocity = _age == 0 ? Vector2.Zero :
            new Vector2(x - SpoutPosition.X, offshore - SpoutPosition.Offshore) / tick;
        if (_developmentSpoutTargetX.HasValue || _developmentSpoutTargetOffshore.HasValue)
        {
            Vector2 target = new(_developmentSpoutTargetX ?? x, _developmentSpoutTargetOffshore ?? offshore);
            Vector2 approach = _developmentSpoutMotion.Update(target, tick);
            if (_developmentSpoutTargetX.HasValue) x = Math.Clamp(approach.X, left, right);
            if (_developmentSpoutTargetOffshore.HasValue) offshore = Math.Clamp(approach.Y, 0f, 1f);
        }
#endif
        SpoutPosition = new WaterspoutPosition(x, offshore);
    }

    // Zero speed and acceleration at both ends of the approach and retreat.
    private static float SpoutEase(float from, float to, float value)
    {
        float t = Math.Clamp((value - from) / (to - from), 0f, 1f);
        return t * t * t * (t * (6f * t - 15f) + 10f);
    }

    private float SpoutRandom(uint channel)
    {
        uint bits = unchecked(_spoutSeed + 0x9e3779b9u * channel);
        bits = unchecked((bits ^ (bits >> 16)) * 0x7feb352du);
        bits = unchecked((bits ^ (bits >> 15)) * 0x846ca68bu);
        return ((bits ^ (bits >> 16)) & 0x00ffffffu) / 16777215f;
    }

    internal readonly record struct WaterspoutPosition(float X, float Offshore)
    {
        internal bool InLane => Offshore <= LaneDepth;
        internal float LanePressure => 1f - Fade(.14f, LaneDepth, Offshore);
    }

    internal float SpoutGrowth => SpoutEase(.45f, IsLargeSpout ? 8f : 5.5f, Seconds);
    internal float SpoutBreakup => SpoutEase(.79f, .99f, SpoutPhase);
    internal float SpoutCloudCover => SpoutEase(.10f, IsLargeSpout ? 3.4f : 2.8f, Seconds) *
        (1f - SpoutEase(.74f, .99f, SpoutPhase));
    internal bool SpoutActive => Seconds >= (IsLargeSpout ? 6f : 4f) && SpoutPhase < .82f;

    internal readonly record struct SpoutLightning(int Strike, int Age, float Flash, float Position, float Shape);

    internal bool TryGetSpoutLightning(out SpoutLightning lightning)
    {
        lightning = default;
        if (Kind is not (Incident.SmallSpout or Incident.LargeSpout) || SpoutBreakup > .76f) return false;

        int elapsed = _age - (IsLargeSpout ? 101 : 94);
        if (elapsed < 0) return false;
        int period = IsLargeSpout ? 151 : 204;
        int strike = elapsed / period;
        uint channel = (uint)strike * 3u + 10u;
        int age = elapsed % period - (int)(SpoutRandom(channel) * 22f);
        if (age is < 0 or >= 53) return false;

        float rebound = Fade(8f, 9f, age) * (1f - Fade(10f, 18f, age));
        float flash = (1f - Fade(0f, 7f, age)) * .87f + rebound * .58f + (1f - Fade(0f, 26f, age)) * .13f;
        lightning = new SpoutLightning(strike, age, flash, SpoutRandom(channel + 1u), SpoutRandom(channel + 2u));
        return true;
    }

    internal bool TryGetActiveSpout(out WaterspoutPosition spout)
    {
        if (Kind is Incident.SmallSpout or Incident.LargeSpout && SpoutActive)
        {
            spout = SpoutPosition;
            return spout.InLane;
        }
        spout = default;
        return false;
    }

    internal Vector3 DebrisSpoutForce(float x)
    {
        if (!TryGetActiveSpout(out var spout)) return Vector3.Zero;

        float dx = x - spout.X;
        float distance = Math.Abs(dx);
        float radius = IsLargeSpout ? LargeOuter : SmallOuter;
        float core = IsLargeSpout ? LargeCore : SmallCore;
        float pressure = (1f - Fade(core, radius, distance)) * spout.LanePressure;
        if (pressure <= .001f) return Vector3.Zero;

        // The inflow draws loose wreckage inward. Bursts at the foot throw it back out.
        float burst = Fade(.12f, .91f, MathF.Sin(Seconds * 2.15f + distance * .022f));
        float side = Math.Clamp(dx / 24f, -1f, 1f);
        float escape = (1f - Fade(core, radius * .62f, distance)) * burst;
        float lateral = MathHelper.Lerp(-side * 980f, side * 2280f, escape);
        return new Vector3(lateral, -escape * 1750f, side * (escape * 130f - 18f)) *
            (pressure * (IsLargeSpout ? 1f : .48f));
    }
}
