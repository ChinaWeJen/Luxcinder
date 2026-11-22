using System;

namespace Luxcinder.Functions.Features.BossIntroductions;

/// <summary>Shared presentation clock; all timings are seconds at the profile's playback rate.</summary>
internal static class BossIntroTimeline
{
    internal const float Duration = 4.2f;
    internal const float FormationStart = 1.30f;
    internal const float FormationEnd = 1.94f;
    internal const float ConfirmTime = 1.92f;
    internal const float ClearStart = 1.94f;
    internal const float ClearEnd = 2.94f;
    internal const float EraseStart = 3.40f;
    internal const float EraseEnd = 4.08f;

    // Time and distance are deliberately independent: settle before each turn, then accelerate.
    private static readonly float[] RightTimes = [.06f, .20f, .32f, .44f, .66f];
    private static readonly float[] RightDistances = [0, .38f, .53f, .575f, 1];
    private static readonly float[] LeftTimes = [.72f, .85f, 1.01f, 1.13f, 1.30f, 1.78f];
    private static readonly float[] LeftDistances = [0, .12f, .42f, .64f, .83f, 1];

    internal static float PathHead(float time, bool left)
    {
        float[] times = left ? LeftTimes : RightTimes, distances = left ? LeftDistances : RightDistances;
        if (time <= times[0]) return 0;
        if (time >= times[^1]) return 1;
        int segment = 0;
        while (segment < times.Length - 2 && time > times[segment + 1]) segment++;
        float Delta(int i) => (distances[i + 1] - distances[i]) / (times[i + 1] - times[i]);
        float Slope(int i) => i == 0 ? Delta(0) : i == times.Length - 1 ? Delta(i - 1)
            : 2f / (1f / Delta(i - 1) + 1f / Delta(i));
        float span = times[segment + 1] - times[segment], t = (time - times[segment]) / span;
        float t2 = t * t, t3 = t2 * t;
        return (2 * t3 - 3 * t2 + 1) * distances[segment] + (t3 - 2 * t2 + t) * span * Slope(segment)
            + (-2 * t3 + 3 * t2) * distances[segment + 1] + (t3 - t2) * span * Slope(segment + 1);
    }

    internal static Microsoft.Xna.Framework.Vector4 Heads(float time, bool left)
        => new(PathHead(time, left), PathHead(time - .065f, left), PathHead(time - .12f, left),
            Smooth(left ? .99f : .27f, left ? 1.08f : .34f, time)
            * (1-Smooth(left ? 1.14f : .40f, left ? 1.27f : .51f, time)));

    internal static float Smooth(float start, float end, float value)
    {
        float t = Math.Clamp((value - start) / (end - start), 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    internal static float TextOpacity(float time)
        => (.66f * Smooth(FormationStart, 1.72f, time) + .10f * Smooth(1.72f, 1.86f, time)
            + .24f * Smooth(1.86f, FormationEnd, time)) * (1f - Smooth(4.12f, Duration, time));

    private static float IntegratedRamp(float time, float start, float end)
    {
        float span = end - start, t = Math.Clamp((time - start) / span, 0f, 1f);
        return span * (t * t * t - .5f * t * t * t * t) + Math.Max(0, time - end);
    }

    internal static Microsoft.Xna.Framework.Vector4 Presence(float time, bool reduced)
    {
        float compression = Smooth(1.68f, 1.84f, time) * (1-Smooth(1.94f, 2.16f, time));
        float release = Smooth(1.94f, 2.14f, time);
        float pulse = Smooth(1.86f, ConfirmTime, time) * (1-Smooth(ConfirmTime, 2.08f, time));
        float flow = time - .82f * (IntegratedRamp(time, 1.66f, 1.72f) - IntegratedRamp(time, 1.86f, 1.92f))
            + 1.35f * (IntegratedRamp(time, 1.92f, 1.98f) - IntegratedRamp(time, 2.12f, 2.20f));
        return new(compression * (reduced ? .55f : 1), release, pulse * (reduced ? .36f : 1), flow * (reduced ? .28f : 1));
    }

    internal static float ClearProgress(float time)
        => -.065f + 1.145f * MathF.Pow(Math.Clamp((time - ClearStart) / (ClearEnd - ClearStart), 0f, 1f), .78f);

    internal static int LifetimeTicks(float rate) => (int)MathF.Ceiling(Duration * 60f / rate);

    internal static BossIntroTextState TextState(float time, bool reducedFlashes)
    {
        float emergence = Presence(time, reducedFlashes).Z * .65f;
        return new(TextOpacity(time), emergence,
            Math.Clamp((time - EraseStart) / (EraseEnd - EraseStart), 0f, 1f),
            Smooth(1.20f, 1.48f, time) * (1f - Smooth(1.96f, 2.40f, time)));
    }
}

internal readonly record struct BossIntroTextState(float Formation, float Highlight, float Erase, float Mist);

/// <summary>Monotonic authoritative snapshots prevent repeated NPC sync from restarting an entrance.</summary>
internal struct BossIntroClock
{
    internal uint Token { get; private set; }
    internal int ElapsedTicks { get; private set; }

    internal bool Apply(uint token, int elapsed)
    {
        if (token == 0 || elapsed < 0 || elapsed > ushort.MaxValue)
            return false;
        bool changed = Token != token;
        ElapsedTicks = changed ? elapsed : Math.Max(ElapsedTicks, elapsed);
        Token = token;
        return changed;
    }

    internal void Advance(int lifetime)
    {
        if (Token != 0 && ElapsedTicks < lifetime)
            ElapsedTicks++;
    }

    internal void Reset() { Token = 0; ElapsedTicks = 0; }
}
