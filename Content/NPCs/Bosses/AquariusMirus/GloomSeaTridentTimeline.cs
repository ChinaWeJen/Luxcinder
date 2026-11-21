using System;
using Microsoft.Xna.Framework;

namespace Luxcinder.Content.NPCs.Bosses.AquariusMirus;

internal enum TridentState { Emerging, Following, Charging, Dashing, Embedded, Sweeping, Returning, FallingRemnant, PlantedRemnant, TideReturn, TripleCast }

// World-space motion is shared by the server, clients, drawing and collision.
internal static class GloomSeaTridentTimeline
{
    internal const float Length = 302f;
    internal const int RiseEnd = 108;
    internal const int JamEnd = 144;
    internal const int RetreatEnd = 168;
    internal const int ImpactTick = 188;
    internal const int BreakEnd = 216;
    internal const int DeployEnd = 270;
    internal const int FollowTicks = 60;
    internal const int RecoveryTicks = 36;
    internal const int ChargeTicks = 54;
    internal const int AimLockTick = 36;
    internal const int DashLimit = 60;
    internal const int InsertionTicks = 12;
    internal const int EmbeddedHoldEnd = InsertionTicks + 120;
    internal const int PulloutStart = EmbeddedHoldEnd + 12;
    internal const int EmbeddedTicks = PulloutStart + 18;
    internal const int AirRecallTicks = 30;
    internal const float BurialDepth = Length * .3f;
    internal const int SlamLiftEnd = 24;
    internal const int SlamSpinEnd = 72;
    internal const int SlamTiltEnd = 86;
    internal const int SlamImpactTick = 110;
    internal const int SweepTicks = 138;
    internal const float HeavyPivotOffset = 70f;
    internal const float TipOffset = 143f;
    internal const float SlamTilt = MathF.PI * 2f / 3f;
    internal const int ReturnLimit = 180;
    internal const float DashSpeed = 26f;
    internal static Vector2 FormationOffset => new(210f, -160f);

    internal static bool BlocksRitual(TridentState state, float clock, bool comboUsed)
        => !IsRemnant(state) && (state != TridentState.Following || comboUsed && clock < RecoveryTicks);

    internal static bool IsRemnant(TridentState state) => state is TridentState.FallingRemnant or TridentState.PlantedRemnant;

    internal static float EmbeddedDepth(float tick)
        => BurialDepth * Smooth(tick / InsertionTicks)
            * (1f - Smooth((tick - PulloutStart) / (EmbeddedTicks - PulloutStart)));

    internal static bool CanBeginCombo(TridentState state, float clock, bool comboUsed)
        => state == TridentState.Following && !comboUsed && clock >= FollowTicks;

    internal static float Smooth(float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    internal static Vector2 Emergence(float tick, Vector2 ground, Vector2 formation)
    {
        Vector2 buried = ground + new Vector2(0f, Length * .5f);
        Vector2 jammed = buried - new Vector2(0f, Length * .8f);
        if (tick <= 0) return buried;
        if (tick < RiseEnd) return Vector2.Lerp(buried, jammed, Smooth(tick / RiseEnd));
        if (tick < JamEnd)
            return jammed + new Vector2(MathF.Sin((tick - RiseEnd) * 1.7f) * 1.8f
                * MathF.Sin(Math.Clamp((tick - RiseEnd) / (JamEnd - RiseEnd), 0f, 1f) * MathF.PI), 0f);
        Vector2 withdrawn = jammed + new Vector2(0f, 42f);
        if (tick < RetreatEnd) return Vector2.Lerp(jammed, withdrawn, Smooth((tick - JamEnd) / (RetreatEnd - JamEnd)));
        Vector2 impact = withdrawn - new Vector2(0f, 60f);
        if (tick < ImpactTick)
        {
            float t = (tick - RetreatEnd) / (ImpactTick - RetreatEnd);
            return Vector2.Lerp(withdrawn, impact, t * t * t);
        }
        Vector2 freed = ground - new Vector2(0f, Length * .5f + 70f);
        if (tick < BreakEnd)
        {
            float t = Math.Clamp((tick - ImpactTick) / (BreakEnd - ImpactTick), 0f, 1f);
            return Vector2.Lerp(impact, freed, 1f - (1f - t) * (1f - t));
        }
        return Vector2.Lerp(freed, formation, Smooth((tick - BreakEnd) / (DeployEnd - BreakEnd)));
    }

    internal static bool SweepCanDamage(float tick) => tick >= SlamTiltEnd && tick <= SlamImpactTick + 6;

    internal static float SlamRotation(float tick, float startRotation, float side)
    {
        if (tick < SlamLiftEnd)
            return MathHelper.WrapAngle(startRotation) * (1f - Smooth(tick / SlamLiftEnd));
        float twoTurns = side * MathF.PI * 4f;
        if (tick < SlamSpinEnd)
            return twoTurns * Smooth((tick - SlamLiftEnd) / (SlamSpinEnd - SlamLiftEnd));
        return twoTurns + side * SlamTilt * Smooth((tick - SlamSpinEnd) / (SlamTiltEnd - SlamSpinEnd));
    }

    internal static Vector2 SlamPosition(float tick, Vector2 start, Vector2 groundTarget, float startRotation, float side)
    {
        Vector2 startPivot = start + Direction(startRotation) * HeavyPivotOffset;
        Vector2 readyPivot = groundTarget + new Vector2(-side * 220f, -360f);
        Vector2 impactPivot = groundTarget - Direction(side * SlamTilt) * (TipOffset - HeavyPivotOffset);
        Vector2 pivot;
        if (tick < SlamLiftEnd)
            pivot = Vector2.Lerp(startPivot, readyPivot, Smooth(tick / SlamLiftEnd));
        else if (tick < SlamTiltEnd)
            pivot = readyPivot;
        else if (tick < SlamImpactTick)
        {
            float t = (tick - SlamTiltEnd) / (SlamImpactTick - SlamTiltEnd);
            // An accelerating fall gives the heavy head momentum; the shaft trails behind it.
            pivot = Vector2.Lerp(readyPivot, impactPivot, t * t);
        }
        else
        {
            float recoil = MathF.Sin(Math.Clamp((tick - SlamImpactTick) / 18f, 0f, 1f) * MathF.PI) * 12f;
            pivot = impactPivot - new Vector2(0f, recoil);
        }
        return pivot - Direction(SlamRotation(tick, startRotation, side)) * HeavyPivotOffset;
    }

    internal static Vector2 Direction(float rotation) => new(MathF.Sin(rotation), -MathF.Cos(rotation));
    internal static int CompanionLife(int ownerLifeMax) => Math.Max(1, ownerLifeMax / 2);
    internal static bool ShouldSummon(int life, int lifeMax, bool summoned)
        => !summoned && life > 0 && lifeMax > 0 && (long)life * 100 <= (long)lifeMax * 60;
}
