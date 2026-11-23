using System;

namespace Luxcinder.Content.Tiles.Building.AncientDeepLightPortal;

// Timing and liquid seeds; the shared distance field is evaluated on the GPU.
internal static class PortalTearTimeline
{
    internal const int NeedleStart = 20;
    internal const int CrossStart = 68;
    internal const int PunctureStart = 112;
    internal const int TearBurst = 188;
    internal const int SpreadStart = 264;
    internal const int LiquidStart = 158;
    internal const int EdgeSoftenStart = TearBurst;
    internal const int CrossFadeEnd = 246;
    internal const int FillEnd = 570;
    internal const int CharacterPreview = 276;
    internal const int CharacterVisible = 300;
    internal const int Ejection = 660;

    internal static float Ease(float value)
    {
        value = Math.Clamp(value, 0f, 1f);
        return value * value * (3f - 2f * value);
    }

    internal static float Reveal(float tick)
    {
        if (tick < PunctureStart) return 0f;
        if (tick < SpreadStart)
            return 0.48f * Ease((tick - PunctureStart) / (SpreadStart - PunctureStart));
        return 0.48f + 0.52f * Ease((tick - SpreadStart) / (FillEnd - SpreadStart));
    }

    internal static float EdgeSoftness(float tick)
        => Ease((tick - EdgeSoftenStart) / (CrossFadeEnd - EdgeSoftenStart));

    internal static float AxisStrength(float tick)
        => 1f - Ease((tick - TearBurst) / (CrossFadeEnd - TearBurst));

    internal static float Formation(float tick)
        => tick < 0f ? 1f : Ease((tick - PunctureStart) / 180f);

    internal static float SteadyStrength(float tick)
        => tick < 0f ? 1f : Ease((tick - FillEnd) / 180f);

    // Terraria's daytime clock runs 0..54000 and resets to zero at sunset.
    // Both ends meet at 0.5; deep night and midday have zero-rate plateaus.
    internal static float NightFactor(bool dayTime, double time)
        => dayTime
            ? 0.5f * (1f - Ease((float)(time / 5400.0))) +
                0.5f * Ease((float)((time - 48600.0) / 5400.0))
            : 0.5f + 0.5f * Ease((float)(time / 3600.0)) *
                (1f - Ease((float)((time - 28800.0) / 3600.0)));

    // Cut / liquid fusion / full opening / ejection. One source of timing for
    // world light, material, mist and glow; idle/reloaded portals have no burst.
    internal static (float Cut, float Fusion, float Opened, float Ejection) LightBeats(float tick)
        => tick < 0f ? (0f, 0f, 0f, 0f) : (
            Impulse(tick, PunctureStart, 0.35f, 34f),
            SoftPulse(tick, SpreadStart, 14f, 110f),
            SoftPulse(tick, FillEnd, 18f, 100f),
            Impulse(tick, Ejection, 1f, 42f));

    private static float SoftPulse(float tick, float start, float attack, float duration)
        => Ease((tick - start) / attack) * (1f - Ease((tick - start - attack) / (duration - attack)));

    internal static float Impulse(float tick, float start, float strength, float duration)
    {
        float elapsed = tick - start;
        return elapsed >= 0f && elapsed < duration
            ? strength * MathF.Pow(1f - elapsed / duration, 3f) : 0f;
    }

    internal static float Shake(float tick) => Math.Max(
        Impulse(tick, PunctureStart, 3f, 22f), Math.Max(
        Impulse(tick, TearBurst, 9f, 42f),
        Impulse(tick, Ejection, 15f, 44f)));
}

// Positions are in the portal plane, before the artwork's 28-degree projection.
// Stable centers and monotonically growing radii keep exposed characters visible.
// Different starts/sizes leave transient pockets between coalescing liquid lobes.
internal readonly record struct PortalLiquidLobe(float X, float Y, float Size, int Start, int Duration)
{
    internal float Radius(float tick, float planeWidth)
        => planeWidth * (-0.025f + (Size + 0.025f) * PortalTearTimeline.Ease((tick - Start) / Duration)
            + 0.29f * PortalTearTimeline.Ease((tick - 415f) / (PortalTearTimeline.FillEnd - 415f)));
}

internal static class PortalLiquidAperture
{
    internal const int LobeCount = 28; // Matches uDrops in AncientPortalTear.fx.
    internal static ReadOnlySpan<PortalLiquidLobe> Lobes => Seeds;

    private static readonly PortalLiquidLobe[] Seeds =
    {
        new(-0.08f, -0.20f, 0.19f, 158, 80), new( 0.08f,  0.13f, 0.20f, 168, 88),
        new(-0.23f,  0.02f, 0.17f, 180, 82), new( 0.26f, -0.03f, 0.16f, 190, 86),
        new( 0.12f, -0.32f, 0.17f, 201, 96), new(-0.13f,  0.34f, 0.20f, 213, 98),
        new(-0.26f, -0.25f, 0.18f, 230, 110), new( 0.25f,  0.27f, 0.20f, 246, 114),
        new(-0.30f,  0.24f, 0.18f, 259, 128), new( 0.27f, -0.27f, 0.18f, 273, 132),
        new(-0.03f, -0.41f, 0.18f, 284, 118), new( 0.01f,  0.42f, 0.19f, 298, 125),
        new(-0.39f, -0.11f, 0.16f, 278, 116), new( 0.40f,  0.12f, 0.17f, 305, 119),
        new(-0.18f, -0.43f, 0.14f, 316, 117), new( 0.31f,  0.41f, 0.16f, 330, 125),
        new(-0.40f,  0.38f, 0.15f, 343, 122), new( 0.37f, -0.40f, 0.15f, 351, 131),
        new(-0.39f, -0.36f, 0.17f, 360, 130), new( 0.42f, -0.12f, 0.14f, 366, 119),
        new(-0.41f,  0.10f, 0.13f, 320, 136), new( 0.15f,  0.47f, 0.13f, 373, 122),
        new(-0.20f,  0.49f, 0.16f, 384, 118), new( 0.18f, -0.49f, 0.14f, 394, 126),
        new(-0.48f, -0.23f, 0.11f, 390, 125), new( 0.48f,  0.31f, 0.12f, 401, 120),
        new(-0.47f,  0.48f, 0.14f, 411, 120), new( 0.46f, -0.48f, 0.14f, 420, 120),
    };
}
