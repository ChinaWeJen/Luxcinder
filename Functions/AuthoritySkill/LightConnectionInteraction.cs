using System;

namespace Luxcinder.Functions.AuthoritySkill;

internal static class LightConnectionInteraction
{
    internal const float PillarPadding = 44f;

    // Keep the beam attached to the cursor until a captured press is released.
    internal static bool UpdateDrag(ref bool dragging, bool wasDown, bool down, bool overSource)
    {
        if (down && !wasDown && overSource) dragging = true;
        if (!dragging || down || !wasDown) return false;
        dragging = false;
        return true;
    }

    // Input is in the pillar's unrotated local space. The rounded rectangle covers the whole body.
    internal static float DistanceSquared(float x, float y, float halfWidth, float halfHeight)
    {
        float dx = Math.Max(0f, Math.Abs(x) - halfWidth);
        float dy = Math.Max(0f, Math.Abs(y) - halfHeight);
        return dx * dx + dy * dy;
    }

    internal static bool HitsPillar(float x, float y, float halfWidth, float halfHeight, float padding)
        => DistanceSquared(x, y, halfWidth, halfHeight) <= padding * padding;

    internal readonly record struct Stroke(float Tail, float Head, float Beam);

    internal static Stroke SampleStroke(float tick)
    {
        if (tick < RitualSession.TravelTicks)
            return new Stroke(0f, Smooth(tick / RitualSession.TravelTicks), 1f);
        float collapse = (tick - RitualSession.TravelTicks) / RitualSession.CollapseTicks;
        if (collapse < 1f) return new Stroke(Smooth(collapse), 1f, 1f);
        return new Stroke(1f, 1f, 0f);
    }

    private static float Smooth(float value)
    {
        float t = Math.Clamp(value, 0f, 1f);
        return t * t * (3f - 2f * t);
    }
}
