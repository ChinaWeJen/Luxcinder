using System;
using Microsoft.Xna.Framework;

namespace Luxcinder.Content.NPCs.Bosses.AquariusMirus;

internal static class AquariusPhaseTimeline
{
    internal const int Arrival = 90;
    internal const int SmokeStart = 108;
    internal const int EmissionEnd = 216;
    internal const int SmokeEnd = 246;
    internal const int TridentLaunch = 288;
    internal const int ReturnStart = TridentLaunch + GloomSeaTridentTimeline.DeployEnd + 12;
    internal const int End = ReturnStart + 90;
    internal static float Smooth(float value) => GloomSeaTridentTimeline.Smooth(value);
    internal static float SmokeFront(float tick) => Math.Clamp((tick - SmokeStart) / 30f, 0f, 1.15f);
    internal static float SmokeTail(float tick) => Math.Clamp((tick - EmissionEnd) / 30f, 0f, 1.15f);
    internal static float RuinSmokeOpacity(float tick) => Smooth((tick - SmokeStart - 30) / 24f)
        * (1f - Smooth((tick - TridentLaunch - GloomSeaTridentTimeline.ImpactTick) / 60f));
    internal static float CameraWeight(float tick) => Smooth(tick / 36f) * (1f - Smooth((tick - ReturnStart) / (End - ReturnStart)));
    internal static Vector2 RuinHover(Vector2 origin, float height) => origin - new Vector2(0f, Math.Max(420f, height + 160f));
}
