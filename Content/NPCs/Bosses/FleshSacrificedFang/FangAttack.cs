using System;
using System.IO;
using Luxcinder.Core.Physics;
using Microsoft.Xna.Framework;

namespace Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang;

internal enum FangAttackKind : byte { Pounce, Dash }

/// <summary>A committed root trajectory and attached leg poses, independent of the walking motor.</summary>
internal sealed class FangAttack
{
    internal const int PounceWindupTicks = 36, DashWindupTicks = 20, LaunchTicks = 4, DashTicks = 12, AimLockTicks = 12;
    internal const float DashSpeed = 22f;
    private readonly Vector2[] contacts = new Vector2[FangRig.LegCount];
    private readonly float[] angles = new float[FangRig.LegCount];
    internal FangAttackKind Kind { get; private set; }
    internal Vector2 Anchor { get; private set; }
    internal float Heading { get; private set; }
    internal float Recoil { get; private set; }
    internal float Distance { get; private set; }
    internal int FlightTicks { get; private set; }
    internal float LandingSpeed { get; private set; }
    internal Vector2 Direction => FangRig.Direction(Heading + MathHelper.PiOver2);
    internal int WindupTicks => Kind == FangAttackKind.Pounce ? PounceWindupTicks : DashWindupTicks;
    private float PushDistance => Kind == FangAttackKind.Pounce ? 24f : 44f;
    private float Braking => Kind == FangAttackKind.Pounce ? 0.8f : 1.8f;
    private float SlideSpeed => Kind == FangAttackKind.Pounce ? LandingSpeed : DashSpeed;
    internal int SlideTicks => (int)MathF.Ceiling(SlideSpeed / Braking) + 8;
    internal Vector2 AirStart => Anchor + Direction * (PushDistance - Recoil);
    internal Vector2 Landing => Kind == FangAttackKind.Pounce ? Anchor + Direction * Distance : AirStart + Direction * (DashSpeed * DashTicks);

    internal static bool Controls(FangEncounterPhase phase)
        => phase is FangEncounterPhase.Windup or FangEncounterPhase.Launch or FangEncounterPhase.Airborne
            or FangEncounterPhase.Dash or FangEncounterPhase.Slide;
    internal static float Smooth(float t) { t = Math.Clamp(t, 0f, 1f); return t * t * (3f - 2f * t); }

    internal void Begin(FangBodyPose body, FangGait gait, FangAttackKind kind, Vector2 aim)
    {
        Kind = kind; Anchor = body.Center; Heading = body.Rotation;
        for (int i = 0; i < contacts.Length; i++)
        {
            contacts[i] = gait != null ? gait.Foot(i) : body.Transform(FangRig.Leg(i).Foot);
            angles[i] = gait != null ? gait.TipAngle(i) : body.Rotation + FangRig.Leg(i).TipAngle;
        }
        // Test the entire recoil path against all eight joint limits before committing it.
        Recoil = 0f;
        float requested = (kind == FangAttackKind.Pounce ? 22f : 12f) * body.Scale;
        for (float amount = 0.25f * body.Scale; amount <= requested; amount += 0.25f * body.Scale)
        {
            FangBodyPose candidate = new(Anchor - Direction * amount, Heading, body.Scale);
            bool valid = true;
            for (int i = 0; i < contacts.Length; i++) valid &= FangRig.CanReach(candidate, i, contacts[i], angles[i], 0.05f);
            if (!valid) break;
            Recoil = amount;
        }
        SetDistance(Math.Clamp(Vector2.Dot(aim - Anchor, Direction) - FangEncounter.HeadReach(body.Scale) + 28f, 160f * body.Scale, 660f * body.Scale));
    }

    internal void TrackLanding(Vector2 target, Vector2 velocity, int timer, float scale)
    {
        if (Kind != FangAttackKind.Pounce) return;
        Vector2 lead = velocity * (WindupTicks - timer + FlightTicks);
        float length = lead.Length();
        if (length > 160f * scale) lead *= 160f * scale / length;
        float desired = Math.Clamp(Vector2.Dot(target + lead - Anchor, Direction) - FangEncounter.HeadReach(scale) + 28f,
            160f * scale, 660f * scale);
        SetDistance(Distance + Math.Clamp(desired - Distance, -8f * scale, 8f * scale));
    }

    private void SetDistance(float distance)
    {
        Distance = distance;
        float length = Distance - PushDistance + Recoil;
        FlightTicks = Math.Clamp((int)MathF.Round(length / 16f), 24, 36);
        LandingSpeed = Math.Clamp(length / FlightTicks, 10f, 16f);
    }

    internal Vector2 Position(FangEncounterPhase phase, int timer)
    {
        float t;
        switch (phase)
        {
            case FangEncounterPhase.Windup:
                return Anchor - Direction * (Recoil * Smooth(timer / (float)(WindupTicks - AimLockTicks)));
            case FangEncounterPhase.Launch:
                t = Math.Clamp(timer / (float)LaunchTicks, 0f, 1f);
                return Anchor + Direction * (-Recoil + PushDistance * t * t);
            case FangEncounterPhase.Airborne:
                t = Math.Clamp(timer / (float)FlightTicks, 0f, 1f);
                float t2 = t * t, t3 = t2 * t;
                float length = Distance - PushDistance + Recoil;
                float travel = (-2f * t3 + 3f * t2) * length
                    + (t3 - 2f * t2 + t) * FlightTicks * (2f * PushDistance / LaunchTicks)
                    + (t3 - t2) * FlightTicks * LandingSpeed;
                return AirStart + Direction * travel;
            case FangEncounterPhase.Dash:
                return AirStart + Direction * (DashSpeed * Math.Clamp(timer, 0, DashTicks));
            case FangEncounterPhase.Slide:
                t = Math.Clamp(timer, 0f, SlideSpeed / Braking);
                return Landing + Direction * (SlideSpeed * t - 0.5f * Braking * t * t);
            default: return Anchor;
        }
    }

    internal float Elevation(FangEncounterPhase phase, int timer)
        => phase == FangEncounterPhase.Airborne ? 48f * Math.Max(0f, MathF.Sin(MathF.PI * Math.Clamp(timer / (float)FlightTicks, 0f, 1f))) : 0f;
    internal float VisualScale(FangEncounterPhase phase, int timer) => 1f + Elevation(phase, timer) / 48f * 0.08f;

    internal FangLegPose Leg(FangBodyPose root, int index, FangEncounterPhase phase, int timer)
    {
        FangLegDefinition leg = FangRig.Leg(index);
        Vector2 foot = root.Transform(leg.Foot);
        float angle = root.Rotation + leg.TipAngle;
        if (phase == FangEncounterPhase.Windup) return FangRig.Solve(root, index, contacts[index], angles[index]);
        if (phase == FangEncounterPhase.Launch)
        {
            float release = Smooth((timer / (float)LaunchTicks - leg.Pair * 0.07f) / (1f - leg.Pair * 0.07f));
            foot = Vector2.Lerp(contacts[index], foot, release);
            angle = angles[index] + PhysicsMotion2D.WrapAngle(angle - angles[index]) * release;
        }
        float fold = 0f;
        if (phase == FangEncounterPhase.Airborne)
        {
            float t = Math.Clamp(timer / (float)FlightTicks, 0f, 1f);
            fold = Smooth(t / 0.20f) * (1f - Smooth((t - 0.60f - leg.Pair * 0.025f) / (0.30f - leg.Pair * 0.025f)));
        }
        else if (phase == FangEncounterPhase.Dash) fold = Smooth(timer / 3f) * 0.45f;
        else if (phase == FangEncounterPhase.Slide)
        {
            float contactTime = Math.Max(0f, timer - leg.Pair * 0.75f);
            float landingPulse = contactTime / 3f * MathF.Exp(1f - contactTime / 3f) * (1f - Smooth((timer - 10f) / 8f));
            fold = Kind == FangAttackKind.Dash ? 0.45f * (1f - Smooth(timer / 8f)) : 0.20f * landingPulse;
            // Scraping is intentional here; walking contacts become fixed again only after braking.
            float scrape = MathF.Sin(MathF.PI * Math.Clamp(timer / (float)SlideTicks, 0f, 1f)) * (leg.Pair < 2 ? 12f : 7f);
            foot -= Direction * (scrape * root.Scale);
        }
        if (fold > 0f)
        {
            Vector2 folded = leg.Hip + (leg.Foot - leg.Hip) * 0.48f + new Vector2(0f, 18f);
            foot = Vector2.Lerp(foot, root.Transform(folded), fold);
            angle -= leg.BendSign * fold * 0.35f;
        }
        return FangRig.Solve(root, index, foot, angle);
    }

    internal void Release(FangGait gait, FangBodyPose root, FangEncounterPhase phase, int timer)
    {
        for (int i = 0; i < contacts.Length; i++)
        {
            FangLegPose pose = Leg(root, i, phase, timer);
            gait.Adopt(i, pose.Foot, FangRig.Angle(pose.Foot - pose.Ankle));
        }
    }

    internal void Write(BinaryWriter writer)
    {
        writer.Write((byte)Kind); writer.Write(Anchor.X); writer.Write(Anchor.Y); writer.Write(Heading);
        writer.Write(Recoil); writer.Write(Distance); writer.Write(FlightTicks); writer.Write(LandingSpeed);
        for (int i = 0; i < contacts.Length; i++) { writer.Write(contacts[i].X); writer.Write(contacts[i].Y); writer.Write(angles[i]); }
    }

    internal void Read(BinaryReader reader)
    {
        Kind = (FangAttackKind)reader.ReadByte(); Anchor = new(reader.ReadSingle(), reader.ReadSingle()); Heading = reader.ReadSingle();
        Recoil = reader.ReadSingle(); Distance = reader.ReadSingle(); FlightTicks = reader.ReadInt32(); LandingSpeed = reader.ReadSingle();
        for (int i = 0; i < contacts.Length; i++)
        {
            contacts[i] = new(reader.ReadSingle(), reader.ReadSingle()); angles[i] = reader.ReadSingle();
            if (!PhysicsMotion2D.IsFinite(contacts[i]) || !float.IsFinite(angles[i])) throw new InvalidDataException("Invalid Fang attack contact.");
        }
        if (!Enum.IsDefined(Kind) || !PhysicsMotion2D.IsFinite(Anchor) || !float.IsFinite(Heading)
            || !float.IsFinite(Recoil) || Recoil < 0f || !float.IsFinite(Distance) || Distance < 0f
            || FlightTicks < 0 || FlightTicks > 36 || !float.IsFinite(LandingSpeed) || LandingSpeed < 0f)
            throw new InvalidDataException("Invalid Fang attack snapshot.");
    }
}
