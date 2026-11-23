using System;
using System.IO;
using Luxcinder.Core.Physics;
using Microsoft.Xna.Framework;

namespace Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang;

internal readonly struct FangThreat
{
    internal readonly Vector2 Position, Velocity, HalfSize;
    internal readonly float Weight;
    internal FangThreat(Vector2 position, Vector2 velocity, Vector2 size, float weight)
        => (Position, Velocity, HalfSize, Weight) = (position, velocity, size * 0.5f, weight);
}

/// <summary>Observable motion, finite attack opportunities and committed short lateral routes.</summary>
internal sealed class FangTactics
{
    internal const int HeavyInterval = 120, PounceCooldown = 300, DashCooldown = 240, GrabCooldown = 240, KickCooldown = 150, SideKickCooldown = 105;
    private readonly int[] cooldown = new int[5];
    private readonly FangThreat[] threats = new FangThreat[24];
    private int threatCount, routeTicks, side = 1, heavyWait, motionTicks, legWait, orbitPressure;
    private Vector2 previousVelocity, filteredVelocity;
    private float instability;
    internal int Clock { get; private set; }
    internal int IdleTicks { get; private set; }
    internal int Side => side;
    internal float Stability => 1f / (1f + instability * 3f);
    internal Vector2 MeasuredVelocity => filteredVelocity;
    internal int RearPressure { get; private set; }
    private int injuryTicks;

    internal void Reset()
    {
        Array.Clear(cooldown); threatCount = routeTicks = heavyWait = motionTicks = Clock = IdleTicks = RearPressure = injuryTicks = legWait = orbitPressure = 0;
        side = 1; previousVelocity = filteredVelocity = Vector2.Zero; instability = 0f;
    }

    internal void TargetChanged() { motionTicks = 0; previousVelocity = filteredVelocity = Vector2.Zero; instability = 0f; RearPressure = orbitPressure = 0; }
    internal void ClearThreats() => threatCount = 0;
    internal void AddThreat(FangThreat threat)
    {
        if (threatCount < threats.Length && PhysicsMotion2D.IsFinite(threat.Position) && PhysicsMotion2D.IsFinite(threat.Velocity))
            threats[threatCount++] = threat;
    }
    internal void NoteInjury() => injuryTicks = 30;

    internal bool Update(FangBodyPose body, Vector2? target, Vector2 velocity, bool attacking, bool chooseRoute)
    {
        Clock = Math.Min(Clock + 1, int.MaxValue - 1); IdleTicks = Math.Min(IdleTicks + 1, 60000);
        for (int i = 0; i < cooldown.Length; i++) cooldown[i] = Math.Max(0, cooldown[i] - 1);
        heavyWait = Math.Max(0, heavyWait - 1); injuryTicks = Math.Max(0, injuryTicks - 1);
        legWait = Math.Max(0, legWait - 1);
        if (target.HasValue)
        {
            if (motionTicks == 0) filteredVelocity = velocity;
            instability += ((velocity - previousVelocity).Length() - instability) * 0.12f;
            filteredVelocity = Vector2.Lerp(filteredVelocity, velocity, 0.45f);
            previousVelocity = velocity; motionTicks++;
            Vector2 local = FangRig.Rotate(target.Value - body.Center, -body.Rotation) / body.Scale;
            Vector2 localVelocity = FangRig.Rotate(velocity, -body.Rotation) / body.Scale;
            float tangentSpeed = MathF.Abs(FangRig.Cross(local, localVelocity)) / Math.Max(1f, local.Length());
            bool rear = local.Y < -140f && local.Y > -375f && MathF.Abs(local.X) < 200f;
            RearPressure = rear && (attacking || injuryTicks > 0 || threatCount > 0) ? Math.Min(RearPressure + 1, 60) : 0;
            bool closeSide = MathF.Abs(local.X) > 90f && MathF.Abs(local.X) < 355f && local.Y > -200f && local.Y < 180f;
            orbitPressure = closeSide && (tangentSpeed > 1.1f || attacking || injuryTicks > 0)
                ? Math.Min(orbitPressure + 1, 60) : Math.Max(0, orbitPressure - 2);
        }
        if (!chooseRoute || !target.HasValue) return false;
        AdvanceRoute();
        if (routeTicks > 0) return false;
        Vector2 toward = target.Value - body.Center;
        if (toward.LengthSquared() < 1f) return false;
        toward.Normalize();
        Vector2 tangent = new(toward.Y, -toward.X);
        float left = Danger(body.Center - tangent * 72f, 18f), right = Danger(body.Center + tangent * 72f, 18f);
        // Hold a useful side long enough for a visible lateral gait; quiet routes alternate deliberately.
        int next = MathF.Abs(left - right) > 0.10f ? (left < right ? -1 : 1) : -side;
        side = next; routeTicks = 42 + Clock % 19;
        return true;
    }

    internal void AdvanceRoute() => routeTicks = Math.Max(0, routeTicks - 1);

    private float Danger(Vector2 point, float horizon)
    {
        float value = 0f;
        for (int i = 0; i < threatCount; i++)
        {
            FangThreat threat = threats[i]; Vector2 offset = point - threat.Position;
            float v2 = threat.Velocity.LengthSquared();
            float time = v2 > 0.1f ? Math.Clamp(Vector2.Dot(offset, threat.Velocity) / v2, 0f, horizon) : 0f;
            Vector2 separation = point - threat.Position - threat.Velocity * time;
            float x = separation.X / (100f + threat.HalfSize.X), y = separation.Y / (150f + threat.HalfSize.Y);
            value += Math.Max(0f, 1f - (x * x + y * y) * 0.25f) * threat.Weight;
        }
        return value;
    }

    internal Vector2 Aim(FangBodyPose body, Vector2 target, FangAttackKind kind)
    {
        float gap = Vector2.Distance(body.Center, target) - FangEncounter.HeadReach(body.Scale);
        float horizon = kind == FangAttackKind.Pounce ? FangAttack.PounceWindupTicks + FangAttack.LaunchTicks + Math.Clamp(gap / 20f, 20f, 28f)
            : FangAttack.DashWindupTicks + FangAttack.LaunchTicks + Math.Clamp(gap / FangAttack.DashSpeed, 0f, FangAttack.DashTicks);
        Vector2 lead = filteredVelocity * horizon;
        float length = lead.Length(), maximum = 320f * body.Scale;
        if (length > maximum) lead *= maximum / length;
        return target + lead;
    }

    internal FangAttackKind? Choose(FangBodyPose body, Vector2 target, bool grabAllowed = true)
    {
        Vector2 local = FangRig.Rotate(target - body.Center, -body.Rotation) / body.Scale;
        if (legWait == 0 && grabAllowed && cooldown[(int)FangAttackKind.Grab] == 0 && local.Y >= 165f && local.Y <= 350f && MathF.Abs(local.X) < 180f)
            return FangAttackKind.Grab;
        float rearReach = local.X * local.X / (190f * 190f) + (local.Y + 230f) * (local.Y + 230f) / (130f * 130f);
        if (legWait == 0 && cooldown[(int)FangAttackKind.Kick] == 0 && RearPressure >= 4 && local.Y < -160f && local.Y > -350f && rearReach < 1f)
            return FangAttackKind.Kick;
        if (legWait == 0 && cooldown[(int)FangAttackKind.SideKick] == 0 && orbitPressure >= 4
            && MathF.Abs(local.X) > 100f && MathF.Abs(local.X) < 340f && local.Y > -190f && local.Y < 175f)
            return FangAttackKind.SideKick;
        if (heavyWait > 0 || motionTicks < 12 || Stability < 0.50f && IdleTicks < 180) return null;
        float gap = Vector2.Distance(body.Center, target) - FangEncounter.HeadReach(body.Scale);
        if (cooldown[(int)FangAttackKind.Dash] == 0 && gap > 75f && gap < 260f)
        {
            Vector2 predicted = FangRig.Rotate(Aim(body, target, FangAttackKind.Dash) - body.Center, -body.Rotation);
            if (predicted.Y > 220f && MathF.Abs(predicted.X) < 45f * body.Scale) return FangAttackKind.Dash;
        }
        if (cooldown[(int)FangAttackKind.Pounce] == 0 && gap >= 240f && gap <= FangEncounter.PounceGap * body.Scale)
        {
            Vector2 predicted = Aim(body, target, FangAttackKind.Pounce) - body.Center;
            float error = MathF.Abs(PhysicsMotion2D.WrapAngle(FangRig.Angle(predicted) - MathHelper.PiOver2 - body.Rotation));
            if (error < 0.08f) return FangAttackKind.Pounce;
        }
        return null;
    }

    internal void Used(FangAttackKind kind)
    {
        cooldown[(int)kind] = kind switch { FangAttackKind.Pounce => PounceCooldown, FangAttackKind.Dash => DashCooldown,
            FangAttackKind.Grab => GrabCooldown, FangAttackKind.SideKick => SideKickCooldown, _ => KickCooldown };
        if (kind is FangAttackKind.Grab or FangAttackKind.Kick or FangAttackKind.SideKick) legWait = 75;
        heavyWait = HeavyInterval; IdleTicks = 0;
    }

    internal Vector2 Move(FangBodyPose body, Vector2 target, float goal, float maximumSpeed)
    {
        Vector2 offset = target - body.Center; float distance = offset.Length();
        if (distance < 1f) return FangRig.Direction(body.Rotation) * (side * 3f);
        Vector2 toward = offset / distance, tangent = new(toward.Y, -toward.X);
        float remaining = distance - FangEncounter.HeadReach(body.Scale) - goal;
        float radial = Math.Clamp(remaining * 0.045f, -3.5f, maximumSpeed);
        // Let the current step brake into its supports before choosing the next side.
        float lateral = Math.Clamp(1f - MathF.Abs(remaining) / 600f, 0.25f, 1f) * 3.5f
            * FangAttack.Smooth((routeTicks - 5f) / 14f);
        Vector2 requested = toward * radial + tangent * (side * lateral);
        return requested.Length() > maximumSpeed ? Vector2.Normalize(requested) * maximumSpeed : requested;
    }

    internal void Write(BinaryWriter w)
    {
        w.Write(Clock); w.Write(IdleTicks); w.Write(side); w.Write(routeTicks); w.Write(heavyWait); w.Write(motionTicks);
        w.Write(previousVelocity.X); w.Write(previousVelocity.Y); w.Write(filteredVelocity.X); w.Write(filteredVelocity.Y);
        w.Write(instability); w.Write(RearPressure); w.Write(injuryTicks);
        w.Write(legWait); w.Write(orbitPressure);
        foreach (int value in cooldown) w.Write(value);
    }
    internal void Read(BinaryReader r)
    {
        Clock = r.ReadInt32(); IdleTicks = r.ReadInt32(); side = r.ReadInt32(); routeTicks = r.ReadInt32(); heavyWait = r.ReadInt32(); motionTicks = r.ReadInt32();
        previousVelocity = new(r.ReadSingle(), r.ReadSingle()); filteredVelocity = new(r.ReadSingle(), r.ReadSingle());
        instability = r.ReadSingle(); RearPressure = r.ReadInt32(); injuryTicks = r.ReadInt32();
        legWait = r.ReadInt32(); orbitPressure = r.ReadInt32();
        for (int i = 0; i < cooldown.Length; i++) { cooldown[i] = r.ReadInt32(); if (cooldown[i] < 0 || cooldown[i] > 600) throw new InvalidDataException("Invalid Fang cooldown."); }
        if (side is not (-1 or 1) || Clock < 0 || IdleTicks < 0 || heavyWait < 0 || legWait < 0 || legWait > 75
            || orbitPressure < 0 || orbitPressure > 60 || !PhysicsMotion2D.IsFinite(filteredVelocity)
            || !PhysicsMotion2D.IsFinite(previousVelocity) || !float.IsFinite(instability)) throw new InvalidDataException("Invalid Fang tactics snapshot.");
    }
}
