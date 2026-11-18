using System;

namespace Luxcinder.Functions.AuthoritySkill;

/// <summary>Presentation envelopes derived from the encounter's authoritative phase boundaries.</summary>
internal static class RitualVisualTimeline
{
    internal readonly record struct FailurePose(float Progress, float Wave, float Charge);

    internal static float Smooth(float value)
    {
        float t = Math.Clamp(value, 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    internal static FailurePose SampleFailure(float tick)
    {
        float release = tick - RitualSession.FailureChargeTicks;
        // Radius stays linear so the front still reaches the arena at the damage frame.
        float progress = Math.Clamp(release / (RitualSession.PenaltyTick - RitualSession.FailureChargeTicks), 0f, 1f);
        float fade = 1f - Smooth((tick - RitualSession.PenaltyTick) /
            (RitualSession.FailureTicks - RitualSession.PenaltyTick));
        float wave = Smooth(release / 3f) * fade;
        float charge = Smooth(tick / RitualSession.FailureChargeTicks) * (1f - Smooth(release / 8f));
        return new FailurePose(progress, wave, charge);
    }

    internal static float ReturnBeam(float tick, float duration)
        => Smooth(tick / 3f) * (1f - Smooth((tick - duration + 8f) / 8f));
}
