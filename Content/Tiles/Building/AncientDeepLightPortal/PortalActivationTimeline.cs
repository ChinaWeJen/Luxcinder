using System;

namespace Luxcinder.Content.Tiles.Building.AncientDeepLightPortal;

internal static class PortalActivationTimeline
{
    internal const int LiftEnd = 54;
    internal const int CrackStart = 54;
    internal const int ShellStart = 102;
    internal const int ShellEnd = 210;
    internal const int Emergence = 219;
    internal const int DischargeStart = 156;
    internal const int ConductionStart = DischargeStart;
    internal const int ArchitectureTicks = 168;
    internal const int Duration = ConductionStart + ArchitectureTicks;
    internal const int ConductionEnd = Duration - 36;
    internal const int FrameCount = 26;
    internal const int CrossDelayTicks = 60;
    internal const int CrossTriggerTick = Duration + CrossDelayTicks;
    internal const int InitialArrivalTick = 0;
    // The last authored horizontal pulse spans X=10..145 at Y=142.
    internal const float CrossSourceX = 78f, CrossSourceY = 142f;
    internal const float CrossSourceWidth = 1.20f;
    internal const int PointHoldTicks = 8, CrossGrowthTicks = 36;
    internal const int CrossFullTick = PointHoldTicks + CrossGrowthTicks;
    internal const int CrossIntroEndTick = PortalTearTimeline.CrossStart + 32;
    // Aperture-local coordinates measured on the assembled, left-facing artwork.
    internal const float AltarX = 180f, AltarY = 234f;
    internal const float HoverX = 180f, HoverY = 202f;

    internal static float Ease(float t) { t = Math.Clamp(t, 0f, 1f); return t * t * (3f - 2f * t); }
    internal static float Conduction(float tick) => Ease((tick - ConductionStart) / (ConductionEnd - ConductionStart));
    internal static float IdleBlend(float tick) => tick < 0f ? 1f : Ease((tick - Duration) / 180f);
    internal static float ElectricalPulse(float seconds)
        => 0.10f + 0.90f * MathF.Pow(0.5f + 0.5f * MathF.Sin(seconds * 9.4f + MathF.Sin(seconds * 2.7f) * 1.2f), 10f);
    internal static float ElectricalEnvelope(float tick)
        => tick < 0f ? 0.18f : Ease((tick - DischargeStart) / 48f) * (1f - 0.82f * IdleBlend(tick));
    internal static float FieldEnvelope(float tick)
        => tick < 0f ? 0f : Conduction(tick) * (1f - Ease((tick - Duration - 20f) / 124f));
    internal static int Frame(float animationTick) => Math.Clamp((int)(Ease(animationTick / ArchitectureTicks) * FrameCount), 0, FrameCount - 1);
    internal static float ArrivalTick(float activationTick)
        => InitialArrivalTick + Math.Max(0f, activationTick - CrossTriggerTick);
    internal static float ActivationTickFromArrival(float arrivalTick)
        => arrivalTick < 0f ? -1f : CrossTriggerTick + arrivalTick - InitialArrivalTick;
    internal static float CrossJoinProgress(float arrivalTick) => CrossGrowthProgress(arrivalTick);
    internal static float CrossGrowthProgress(float arrivalTick) => Ease((arrivalTick - PointHoldTicks) / CrossGrowthTicks);
    internal static float ShellRelease(float tick, int layer)
        => Ease((tick - ShellStart - layer * 30f) / 48f);
    internal static float Pulse(float tick, float start, float duration)
        => tick < start ? 0f : MathF.Pow(Math.Clamp(1f - (tick - start) / duration, 0f, 1f), 3f);

    internal static (float X, float Y) Position(float tick, float startX, float startY)
    {
        float lift = Ease(tick / LiftEnd);
        float arc = tick >= LiftEnd ? 0f : MathF.Sin(Math.Clamp(tick / LiftEnd, 0f, 1f) * MathF.PI);
        return (startX + (HoverX - startX) * lift,
            startY + (HoverY - startY) * lift - arc * 30f);
    }
}
