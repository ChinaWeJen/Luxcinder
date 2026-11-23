using System;

namespace Luxcinder.Content.NPCs.TownNPCs.Rania;

internal enum RaniaArrivalPhase : byte { None, Airborne, Impact, Grounded, Rising, Settling, Finished }

/// <summary>Presentation timing shared by the NPC, camera and optional pose assets.</summary>
internal static class RaniaArrivalTimeline
{
    internal const int FlightTimeout = 210;
    internal const int ImpactTicks = 8;
    internal const int GroundedTicks = 42;
    internal const int RisingTicks = 108;
    internal const int SettlingTicks = 18;
    internal const int RecoveryTicks = ImpactTicks + GroundedTicks + RisingTicks + SettlingTicks;
    internal const float LyingRotation = -MathF.PI / 2f;
    internal const int LandingLookaheadTicks = 14;
    internal const float EjectionStartRotation = -0.31415927f;
    private const float EjectionAngularSpeed = 0.38f;
    private const float AirborneCruiseAngularSpeed = 0.20f;
    private const float TurnAccelerationTicks = 12f;

    internal static float LandingProgress(int elapsed, int duration)
    {
        float t = Math.Clamp(elapsed / (float)Math.Max(1, duration), 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    internal static float LandingRotation(float start, int elapsed, int duration)
    {
        float t = Math.Clamp(elapsed / (float)Math.Max(1, duration), 0f, 1f);
        // Continue the same turn toward the next face-down orientation, then brake.
        float target = LyingRotation + MathF.Floor((start - LyingRotation) / MathF.Tau) * MathF.Tau;
        float tangent = Math.Clamp(-0.3f * duration, (target - start) * 3f, 0f);
        return (2f * t * t * t - 3f * t * t + 1f) * start
            + (t * t * t - 2f * t * t + t) * tangent
            + (-2f * t * t * t + 3f * t * t) * target;
    }

    internal static bool IsActive(RaniaArrivalPhase phase)
        => phase is >= RaniaArrivalPhase.Airborne and <= RaniaArrivalPhase.Settling;

    internal static int Duration(RaniaArrivalPhase phase) => phase switch
    {
        RaniaArrivalPhase.Impact => ImpactTicks,
        RaniaArrivalPhase.Grounded => GroundedTicks,
        RaniaArrivalPhase.Rising => RisingTicks,
        RaniaArrivalPhase.Settling => SettlingTicks,
        _ => int.MaxValue
    };

    internal static RaniaArrivalPhase Next(RaniaArrivalPhase phase) => phase switch
    {
        RaniaArrivalPhase.Impact => RaniaArrivalPhase.Grounded,
        RaniaArrivalPhase.Grounded => RaniaArrivalPhase.Rising,
        RaniaArrivalPhase.Rising => RaniaArrivalPhase.Settling,
        RaniaArrivalPhase.Settling => RaniaArrivalPhase.Finished,
        _ => phase
    };

    internal static float AirborneRotation(int ticks)
    {
        float fastTicks = Math.Clamp(ticks, 0, 60);
        // Accumulated angle, never wrapped/interpolated through a full turn.
        float slowdown = (EjectionAngularSpeed - AirborneCruiseAngularSpeed) / 120f;
        return EjectionStartRotation - (EjectionAngularSpeed - slowdown * fastTicks) * fastTicks
            - Math.Max(0, ticks - 60) * AirborneCruiseAngularSpeed;
    }

    internal static float PortalApproachRotation(float remainingTicks, float duration)
    {
        float remaining = Math.Clamp(remainingTicks, 0f, duration);
        float turnProgress = Math.Clamp(remaining / TurnAccelerationTicks, 0f, 1f);
        float launchTurn = EjectionAngularSpeed * TurnAccelerationTicks * turnProgress *
            (1f - turnProgress * 0.5f);
        float t = remaining / duration;
        float driftTurn = MathF.Tau * 0.28f * t * t * (3f - 2f * t);
        return EjectionStartRotation + driftTurn + launchTurn;
    }

    internal static float RiseProgress(int ticks)
    {
        float t = Math.Clamp(ticks / (float)RisingTicks, 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    internal static float GroundRotation(RaniaArrivalPhase phase, int ticks)
        => phase is RaniaArrivalPhase.Impact or RaniaArrivalPhase.Grounded ? LyingRotation
            : phase == RaniaArrivalPhase.Rising ? LyingRotation * (1f - RiseProgress(ticks)) : 0f;

    internal static int PoseSlot(RaniaArrivalPhase phase, int ticks) => phase switch
    {
        RaniaArrivalPhase.Impact or RaniaArrivalPhase.Grounded => 0,
        RaniaArrivalPhase.Rising => Math.Clamp((int)(Math.Clamp(ticks / (float)RisingTicks, 0f, 1f) * 7f), 0, 6),
        RaniaArrivalPhase.Settling => 7,
        _ => -1
    };

    internal static float RotatedHalfHeight(float width, float height, float rotation)
        => (MathF.Abs(MathF.Sin(rotation)) * width + MathF.Abs(MathF.Cos(rotation)) * height) * 0.5f;
}
