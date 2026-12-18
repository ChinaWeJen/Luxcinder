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
        float heading = SpoutRandom(1) < .5f ? -1f : 1f;
        float firstTurn = SpoutRandom(2);
        float secondTurn = SpoutRandom(3);
        float sweep = (IsLargeSpout ? 1180f : 820f) * MathHelper.Lerp(.73f, 1.16f, secondTurn);
        float drift = (SpoutRandom(4) - .5f) * (IsLargeSpout ? 920f : 650f);
        float onshore = SpoutRandom(5);
        float strongerPass = .95f * onshore * onshore;
        float weakerPass = MathHelper.Lerp(.16f, .46f, SpoutRandom(9));
        bool peaksEarly = SpoutRandom(6) < .55f;
        float earlyPeak = MathHelper.Lerp(.25f, .38f, SpoutRandom(7));
        float latePeak = MathHelper.Lerp(.55f, .72f, SpoutRandom(8));
        float betweenPasses = (earlyPeak + latePeak) * .5f;
        float earlyReach = peaksEarly ? strongerPass : weakerPass;
        float lateReach = peaksEarly ? weakerPass : strongerPass;
        float offset = DriftAt(phase);

        // A rare second onshore current can bring the funnel back to the same waters.
        if (IsLargeSpout && onshore > .92f && SpoutRandom(0) < .30f)
        {
            earlyReach = strongerPass;
            lateReach = strongerPass * MathHelper.Lerp(.66f, 1f, SpoutRandom(64));
            float returnBlend = Fade(betweenPasses - .055f, latePeak - .045f, phase) *
                (1f - Fade(latePeak + .055f, .90f, phase));
            float returnCenter = DriftAt(earlyPeak) + MathHelper.Lerp(-960f, 960f, SpoutRandom(65));
            float returnDrift = returnCenter - heading * sweep * (phase - latePeak) * 7f;
            offset = MathHelper.Lerp(offset, returnDrift, returnBlend);
        }

        var (left, right) = SpoutBounds;
        float anchor = Math.Clamp(_origin, left, right);
        float room = offset < 0f ? anchor - left : right - anchor;
        float x = room > 0f ? anchor + offset * room / (room + Math.Abs(offset)) : anchor;

        float earlyPass = Fade(.025f, earlyPeak, phase) * (1f - Fade(earlyPeak + .03f, betweenPasses, phase));
        float latePass = Fade(betweenPasses, latePeak, phase) * (1f - Fade(latePeak + .035f, .88f, phase));
        float offshore = .96f - earlyReach * earlyPass - lateReach * latePass;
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

        float DriftAt(float time)
        {
            float firstDrift = Fade(0f, .24f + .15f * firstTurn, time);
            float reverseDrift = Fade(.18f + .14f * firstTurn, .65f + .15f * secondTurn, time);
            float finalDrift = Fade(.56f + .12f * secondTurn, 1f, time);
            return heading * sweep * (firstDrift - (1.2f + .45f * secondTurn) * reverseDrift +
                (.52f + .49f * firstTurn) * finalDrift) + drift * time;
        }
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
    }

    internal float SpoutGrowth => IsLargeSpout ? Fade(.48f, 6.2f, Seconds) : Fade(.38f, 4.25f, Seconds);
    internal float SpoutBreakup => Fade(.82f, .99f, SpoutPhase);
    internal float SpoutCloudCover => Fade(.10f, IsLargeSpout ? 2.35f : 1.95f, Seconds) * (1f - Fade(.74f, .99f, SpoutPhase));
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
}
