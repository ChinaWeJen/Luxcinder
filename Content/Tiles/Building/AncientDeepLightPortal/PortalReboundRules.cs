using System;

namespace Luxcinder.Content.Tiles.Building.AncientDeepLightPortal;

internal static class PortalReboundRules
{
    internal const int HoldTicks = 34;
    internal const int DrivenFlightTicks = 18;
    internal const int VisualTicks = 66;
    internal const int FallProtectionTicks = 360;
    internal const float RearmDistance = 6f * 16f;
    internal const float LaunchX = -23.5f;
    internal const float LaunchY = -9.5f;

    internal static bool CrossesCore(float previousX, float previousY, float x, float y,
        float halfWidth, float halfHeight, float centerX, float centerY)
        => TryGetContact(previousX, previousY, x, y, halfWidth, halfHeight, centerX, centerY, out _);

    internal static bool TryGetContact(float previousX, float previousY, float x, float y,
        float halfWidth, float halfHeight, float centerX, float centerY, out (float X, float Y) contact)
    {
        contact = default;
        float dx = x - previousX, dy = y - previousY;
        // Walking/running approaches count. Teleports, spawning inside, and reverse crossings do not.
        if (dx <= .05f || dx * dx + dy * dy > 64f * 64f) return false;
        float gate = centerX - 16f;
        if (previousX + halfWidth > gate || x + halfWidth < gate) return false;
        float t = Math.Clamp((gate - halfWidth - previousX) / dx, 0f, 1f);
        float hitY = previousY + dy * t;
        if (hitY + halfHeight <= centerY - 102f || hitY - halfHeight >= centerY + 130f) return false;
        contact = (gate, hitY);
        return true;
    }

    internal static float Charge(float tick)
    {
        float t = Math.Clamp(tick / HoldTicks, 0f, 1f);
        return t * t * (3f - 2f * t);
    }
}
