using System;

namespace Luxcinder.Content.Tiles.Building.AncientDeepLightPortal;

internal static class PortalCollapseTimeline
{
    internal const double WorldDay = 86400;
    internal const double WarningSeconds = 60;
    internal const int Crack = 24;
    internal const int Burst = 57;
    internal const int WaveTicks = 45;
    internal const int DissolveStart = Burst + 22;
    internal const int DissolveEnd = DissolveStart + 70;
    internal const int End = DissolveEnd + 48;
    internal const float WaveExtent = 850f;

    internal static float Radius(int age) => age < Burst ? -1f :
        WaveExtent * (0.025f + 0.915f * Math.Clamp((age - Burst) / (float)WaveTicks, 0f, 1f));

    internal static float DissolveProgress(int age) =>
        Math.Clamp((age - DissolveStart) / (float)(DissolveEnd - DissolveStart), 0f, 1f);

    internal static float RemainingPower(int age) => 1f - PortalActivationTimeline.Ease(DissolveProgress(age));
}
