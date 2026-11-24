using System;
using System.IO;
using Luxcinder.Core.Physics;
using Microsoft.Xna.Framework;

namespace Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang;

internal enum FangAttackKind : byte { Pounce, Dash, Grab, Kick, SideKick }

/// <summary>Committed root trajectories and connected eight-leg attack poses.</summary>
internal sealed class FangAttack
{
    internal const int PounceWindupTicks = 32, DashWindupTicks = 20, LaunchTicks = 4, DashTicks = 12, AimLockTicks = 12;
    internal const int GrabWindupTicks = 18, GrabCloseTicks = 10, GrabHoldTicks = 54, GrabPullTicks = 14;
    internal const int KickWindupTicks = 14, SideKickWindupTicks = 12, KickTicks = 8, ReplantTicks = 28;
    internal const float DashSpeed = 26f, PounceHeight = 28f;
    internal const int PounceDamageTicks = 8;
    private readonly Vector2[] contacts = new Vector2[FangRig.LegCount];
    private readonly float[] angles = new float[FangRig.LegCount];
    private readonly Vector2[] replantFeet = new Vector2[FangRig.LegCount], gripFeet = new Vector2[2];
    private readonly float[] replantAngles = new float[FangRig.LegCount], gripAngles = new float[2];
    private Vector2 gripStart, gripEnd;
    private bool latched;
    internal byte StrikeMask { get; private set; }
    internal FangAttackKind Kind { get; private set; }
    internal Vector2 Anchor { get; private set; }
    internal float Heading { get; private set; }
    internal float Recoil { get; private set; }
    internal float Distance { get; private set; }
    internal int FlightTicks { get; private set; }
    internal float LandingSpeed { get; private set; }
    internal Vector2 LegAimLocal { get; private set; }
    internal Vector2 Direction => FangRig.Direction(Heading + MathHelper.PiOver2);
    internal bool IsLegAttack => Kind is FangAttackKind.Grab or FangAttackKind.Kick or FangAttackKind.SideKick;
    internal bool IsStrikingLeg(int index) => (StrikeMask & (1 << index)) != 0;
    internal Vector2 ImpactDirection => Kind is FangAttackKind.Kick or FangAttackKind.SideKick
        ? Vector2.Normalize(FangRig.Rotate(LegAimLocal, Heading)) : Direction;
    internal float BurstSpeed => Kind == FangAttackKind.Grab ? 22f : DashSpeed;
    internal int WindupTicks => Kind switch { FangAttackKind.Pounce => PounceWindupTicks, FangAttackKind.Grab => GrabWindupTicks,
        FangAttackKind.Kick => KickWindupTicks, FangAttackKind.SideKick => SideKickWindupTicks, _ => DashWindupTicks };
    private float PushDistance => Kind == FangAttackKind.Pounce ? 24f : 44f;
    private float Braking => Kind == FangAttackKind.Pounce ? 1.1f : 2f;
    private float SlideSpeed => Kind == FangAttackKind.Pounce ? LandingSpeed : BurstSpeed;
    internal int SlideTicks => (int)MathF.Ceiling(SlideSpeed / Braking) + 8;
    internal Vector2 AirStart => Anchor + Direction * (PushDistance - Recoil);
    internal Vector2 Landing => Kind == FangAttackKind.Pounce ? Anchor + Direction * Distance : AirStart + Direction * (BurstSpeed * DashTicks);

    internal static bool Controls(FangEncounterPhase phase)
        => phase is FangEncounterPhase.Windup or FangEncounterPhase.Launch or FangEncounterPhase.Airborne
            or FangEncounterPhase.Dash or FangEncounterPhase.Slide or FangEncounterPhase.GrabClose
            or FangEncounterPhase.GrabHold or FangEncounterPhase.KickStrike or FangEncounterPhase.Replant;
    internal static float Smooth(float t) { t = Math.Clamp(t, 0f, 1f); return t * t * (3f - 2f * t); }

    internal void Begin(FangBodyPose body, FangGait gait, FangAttackKind kind, Vector2 aim)
    {
        Kind = kind; Anchor = body.Center; Heading = body.Rotation;
        latched = false;
        for (int i = 0; i < contacts.Length; i++)
        {
            contacts[i] = gait != null ? gait.Foot(i) : body.Transform(FangRig.Leg(i).Foot);
            angles[i] = gait != null ? gait.TipAngle(i) : body.Rotation + FangRig.Leg(i).TipAngle;
        }
        Vector2 local = FangRig.Rotate(aim - Anchor, -Heading) / body.Scale;
        LegAimLocal = BoundLegAim(local);
        int sideLeg = local.Y > -25f ? 2 : 4;
        if (local.X > 0f) sideLeg++;
        StrikeMask = kind == FangAttackKind.Grab ? (byte)3 : kind == FangAttackKind.Kick ? (byte)192
            : kind == FangAttackKind.SideKick ? (byte)(1 << sideLeg) : (byte)0;
        Recoil = 0f;
        float requested = (kind == FangAttackKind.Pounce ? 22f : kind == FangAttackKind.Dash ? 12f : 0f) * body.Scale;
        for (float amount = 0.25f * body.Scale; amount <= requested; amount += 0.25f * body.Scale)
        {
            FangBodyPose candidate = new(Anchor - Direction * amount, Heading, body.Scale); bool valid = true;
            for (int i = 0; i < contacts.Length; i++) valid &= FangRig.CanReach(candidate, i, contacts[i], angles[i], 0.05f);
            if (!valid) break;
            Recoil = amount;
        }
        SetDistance(Math.Clamp(Vector2.Dot(aim - Anchor, Direction) - FangEncounter.HeadReach(body.Scale) + 20f, 140f * body.Scale, 760f * body.Scale));
    }

    private Vector2 BoundLegAim(Vector2 local) => Kind switch
    {
        FangAttackKind.Kick => new(Math.Clamp(local.X, -160f, 160f), Math.Clamp(local.Y, -340f, -160f)),
        FangAttackKind.SideKick => new(MathF.CopySign(Math.Clamp(MathF.Abs(local.X), 100f, 310f), local.X), Math.Clamp(local.Y, -190f, 175f)),
        _ => new(Math.Clamp(local.X, -95f, 95f), Math.Clamp(local.Y, 195f, 315f))
    };

    internal void TrackLegAim(FangBodyPose root, Vector2 target, Vector2 velocity, int timer)
    {
        if (!IsLegAttack || timer >= WindupTicks - 4) return;
        Vector2 lead = velocity * 6f;
        if (lead.Length() > 48f * root.Scale) lead = Vector2.Normalize(lead) * (48f * root.Scale);
        Vector2 aim = BoundLegAim(FangRig.Rotate(target + lead - root.Center, -root.Rotation) / root.Scale);
        LegAimLocal = PhysicsMotion2D.MoveTowards(LegAimLocal, aim, 5f);
    }

    internal void Latch(FangBodyPose root, Vector2 victim, int closeTimer)
    {
        for (int i = 0; i < 2; i++)
        {
            FangLegPose pose = Leg(root, i, FangEncounterPhase.GrabClose, closeTimer);
            gripFeet[i] = pose.Foot; gripAngles[i] = FangRig.Angle(pose.Foot - pose.Ankle);
        }
        gripStart = FangRig.Rotate(victim - root.Center, -root.Rotation) / root.Scale;
        Vector2 end = root.Transform(new(Math.Clamp(gripStart.X, -36f, 36f), 250f)) - new Vector2(0f, 32f * root.Scale);
        end.Y = Math.Min(end.Y, victim.Y - 28f * root.Scale);
        gripEnd = FangRig.Rotate(end - root.Center, -root.Rotation) / root.Scale;
        latched = true;
    }

    internal void BeginReplant(FangBodyPose root, FangEncounterPhase phase, int timer)
    {
        for (int i = 0; i < 8; i++)
        {
            FangLegPose pose = Leg(root, i, phase, timer);
            replantFeet[i] = pose.Foot; replantAngles[i] = FangRig.Angle(pose.Foot - pose.Ankle);
        }
        Anchor = root.Center;
    }

    internal void TrackLanding(Vector2 target, Vector2 velocity, int timer, float scale)
    {
        if (Kind != FangAttackKind.Pounce) return;
        Vector2 lead = velocity * (WindupTicks - timer + LaunchTicks + FlightTicks);
        float length = lead.Length();
        if (length > 320f * scale) lead *= 320f * scale / length;
        float desired = Math.Clamp(Vector2.Dot(target + lead - Anchor, Direction) - FangEncounter.HeadReach(scale) + 20f, 140f * scale, 760f * scale);
        SetDistance(Distance + Math.Clamp(desired - Distance, -10f * scale, 10f * scale));
    }

    private void SetDistance(float distance)
    {
        Distance = distance; float length = Distance - PushDistance + Recoil;
        FlightTicks = Math.Clamp((int)MathF.Round(length / 22f), 20, 28);
        LandingSpeed = Math.Clamp(length / FlightTicks, 12f, 23f);
    }

    internal Vector2 Position(FangEncounterPhase phase, int timer)
    {
        float t;
        switch (phase)
        {
            case FangEncounterPhase.Windup:
                return Anchor - Direction * (Recoil * Smooth(timer / (float)Math.Max(1, WindupTicks - AimLockTicks)));
            case FangEncounterPhase.Launch:
                t = Math.Clamp(timer / (float)LaunchTicks, 0f, 1f);
                return Anchor + Direction * (-Recoil + PushDistance * t * t);
            case FangEncounterPhase.Airborne:
                t = Math.Clamp(timer / (float)FlightTicks, 0f, 1f); float t2 = t * t, t3 = t2 * t;
                float length = Distance - PushDistance + Recoil;
                float travel = (-2f * t3 + 3f * t2) * length
                    + (t3 - 2f * t2 + t) * FlightTicks * (2f * PushDistance / LaunchTicks)
                    + (t3 - t2) * FlightTicks * LandingSpeed;
                return AirStart + Direction * travel;
            case FangEncounterPhase.Dash: return AirStart + Direction * (BurstSpeed * Math.Clamp(timer, 0, DashTicks));
            case FangEncounterPhase.Slide:
                t = Math.Clamp(timer, 0f, SlideSpeed / Braking);
                return Landing + Direction * (SlideSpeed * t - 0.5f * Braking * t * t);
            default: return Anchor;
        }
    }

    internal Vector2 GripPoint(FangBodyPose root, int timer = 0)
    {
        if (!latched) return root.Transform(LegAimLocal);
        Vector2 point = root.Transform(Vector2.Lerp(gripStart, gripEnd, Smooth(timer / (float)GrabPullTicks)));
        float play = Math.Clamp((timer - GrabPullTicks) / 30f, 0f, 1f);
        float wave = MathF.Sin(play * MathHelper.TwoPi * 2f) * MathF.Sin(play * MathF.PI);
        return point + FangRig.Rotate(new Vector2(wave * 12f, -MathF.Abs(wave) * 5f) * root.Scale, root.Rotation);
    }
    internal float Elevation(FangEncounterPhase phase, int timer)
        => phase == FangEncounterPhase.Airborne ? PounceHeight * Math.Max(0f, MathF.Sin(MathF.PI * Math.Clamp(timer / (float)FlightTicks, 0f, 1f))) : 0f;

    internal float PounceLoad(FangEncounterPhase phase, int timer, int bodyPart)
    {
        if (Kind != FangAttackKind.Pounce || bodyPart == 2) return 0f;
        int lag = bodyPart == 0 ? 4 : 0;
        return phase switch
        {
            FangEncounterPhase.Windup => .65f * Smooth((timer - lag) / 18f),
            FangEncounterPhase.Launch => .65f * (1f - Smooth(timer / (float)LaunchTicks)),
            FangEncounterPhase.Slide => Smooth((timer - lag) / 5f) * (1f - Smooth((timer - lag - 6f) / 13f)),
            _ => 0f
        };
    }

    internal static int PouncePlantTick(int pair) => pair * 2;

    private Vector2 PounceLandingFoot(FangBodyPose root, FangLegDefinition leg, Vector2 free, int tick)
    {
        int plant = PouncePlantTick(leg.Pair);
        float reach = Smooth((tick - plant + 5f) / 5f);
        float release = Smooth((tick - plant - 4f) / 12f);
        Vector2 midpoint = Position(FangEncounterPhase.Slide, plant + 2);
        // Choose a slightly flexed contact at the midpoint of the support window.
        Vector2 local = Vector2.Lerp(leg.Hip, leg.Foot, .87f);
        Vector2 pinned = midpoint + FangRig.Rotate(local * root.Scale, Heading);
        return Vector2.Lerp(free, pinned, reach * (1f - release));
    }

    private static FangLegPose Reach(FangBodyPose root, int index, Vector2 foot, float angle)
    {
        float hipSwing = index < 2 ? 1.15f : FangRig.HipSwingLimit;
        FangLegPose best = FangRig.Solve(root, index, foot, angle, hipSwing);
        float score = Vector2.DistanceSquared(best.Foot, foot) * 100f;
        if (score < 0.01f) return best;
        for (int i = 0; i < 72; i++)
        {
            float candidate = angle + MathHelper.TwoPi * i / 72f;
            FangLegPose pose = FangRig.Solve(root, index, foot, candidate, hipSwing);
            float value = Vector2.DistanceSquared(pose.Foot, foot) * 100f + MathF.Abs(PhysicsMotion2D.WrapAngle(candidate - angle));
            if (value < score) { best = pose; score = value; }
        }
        return best;
    }

    internal FangLegPose Leg(FangBodyPose root, int index, FangEncounterPhase phase, int timer)
    {
        FangLegDefinition leg = FangRig.Leg(index);
        if (phase == FangEncounterPhase.Replant)
        {
            float settle = Smooth(timer / (float)ReplantTicks);
            return Reach(root, index, Vector2.Lerp(replantFeet[index], contacts[index], settle),
                replantAngles[index] + PhysicsMotion2D.WrapAngle(angles[index] - replantAngles[index]) * settle);
        }
        if (IsLegAttack && phase is FangEncounterPhase.Windup or FangEncounterPhase.GrabClose or FangEncounterPhase.GrabHold
            or FangEncounterPhase.KickStrike)
        {
            bool active = IsStrikingLeg(index);
            if (!active) return FangRig.Solve(root, index, contacts[index], angles[index]);
            float side = leg.Right ? 1f : -1f;
            if (phase == FangEncounterPhase.GrabHold)
            {
                Vector2 clasp = GripPoint(root, timer) + FangRig.Rotate(new Vector2(side * (18f - MathF.Sin(timer * 0.28f) * 3f), 0f) * root.Scale, root.Rotation);
                float draw = Smooth(timer / (float)GrabPullTicks);
                return Reach(root, index, Vector2.Lerp(gripFeet[index], clasp, draw),
                    gripAngles[index] + PhysicsMotion2D.WrapAngle(angles[index] - gripAngles[index]) * draw);
            }
            Vector2 ready = Kind == FangAttackKind.Grab ? LegAimLocal + new Vector2(side * 155f, 0f) : new(side * 90f, LegAimLocal.Y + 65f);
            float kickX = LegAimLocal.X * side > 30f ? LegAimLocal.X + side * 8f
                : side * (MathF.Abs(LegAimLocal.X) < 30f && LegAimLocal.Y < -280f ? 8f : 26f);
            Vector2 strike = Kind == FangAttackKind.Grab ? LegAimLocal + new Vector2(side * 18f, 0f) : new(kickX, LegAimLocal.Y - 55f);
            if (Kind == FangAttackKind.SideKick)
            {
                Vector2 outward = Vector2.Normalize(LegAimLocal - leg.Hip);
                ready = LegAimLocal - outward * 65f; strike = LegAimLocal + outward * 65f;
            }
            Vector2 start = contacts[index], target;
            if (phase == FangEncounterPhase.Windup) target = Vector2.Lerp(start, root.Transform(ready), Smooth(timer / (float)(WindupTicks - 2)));
            else if (phase is FangEncounterPhase.GrabClose or FangEncounterPhase.KickStrike)
                target = Vector2.Lerp(root.Transform(ready), root.Transform(strike), Smooth(timer / (float)(Kind == FangAttackKind.Grab ? GrabCloseTicks : KickTicks)));
            else target = root.Transform(strike);
            return Reach(root, index, target, angles[index]);
        }
        Vector2 foot = root.Transform(leg.Foot); float angle = root.Rotation + leg.TipAngle;
        if (phase == FangEncounterPhase.Windup) return FangRig.Solve(root, index, contacts[index], angles[index]);
        if (phase == FangEncounterPhase.Launch)
        {
            Vector2 from = Kind == FangAttackKind.Grab && index < 2 ? GripPoint(root, GrabHoldTicks) + FangRig.Rotate(new Vector2((leg.Right ? 1f : -1f) * 18f, 0f) * root.Scale, root.Rotation) : contacts[index];
            float release = Smooth((timer / (float)LaunchTicks - leg.Pair * 0.07f) / (1f - leg.Pair * 0.07f));
            foot = Vector2.Lerp(from, foot, Kind == FangAttackKind.Grab && index < 2 ? 0f : release);
            angle = angles[index] + PhysicsMotion2D.WrapAngle(angle - angles[index]) * release;
            if (Kind == FangAttackKind.Grab && index < 2) return Reach(root, index, foot, angle);
        }
        float fold = 0f;
        if (phase == FangEncounterPhase.Airborne)
        {
            float t = Math.Clamp(timer / (float)FlightTicks, 0f, 1f);
            fold = Smooth(t / 0.20f) * (1f - Smooth((t - 0.60f - leg.Pair * 0.025f) / (0.30f - leg.Pair * 0.025f)));
        }
        else if (phase == FangEncounterPhase.Dash)
        {
            fold = Smooth(timer / 3f) * 0.45f;
            if (Kind == FangAttackKind.Grab && index < 2)
            {
                float release = Smooth(timer / 8f);
                foot = Vector2.Lerp(GripPoint(root, GrabHoldTicks) + FangRig.Rotate(new Vector2((leg.Right ? 1f : -1f) * 18f, 0f) * root.Scale, root.Rotation), foot, release);
                fold *= release;
                if (timer == 0) return Reach(root, index, foot, angles[index]);
            }
        }
        else if (phase == FangEncounterPhase.Slide && Kind != FangAttackKind.Pounce)
        {
            fold = 0.45f * (1f - Smooth(timer / 8f));
            foot -= Direction * (MathF.Sin(MathF.PI * Math.Clamp(timer / (float)SlideTicks, 0f, 1f)) * (leg.Pair < 2 ? 12f : 7f) * root.Scale);
        }
        if (fold > 0f)
        {
            foot = Vector2.Lerp(foot, root.Transform(leg.Hip + (leg.Foot - leg.Hip) * 0.48f + new Vector2(0f, 18f)), fold);
            angle -= leg.BendSign * fold * 0.35f;
        }
        if (Kind == FangAttackKind.Pounce && phase is FangEncounterPhase.Airborne or FangEncounterPhase.Slide)
            foot = PounceLandingFoot(root, leg, foot, phase == FangEncounterPhase.Airborne ? timer - FlightTicks : timer);
        return Kind == FangAttackKind.Grab && index < 2 ? Reach(root, index, foot, angle) : FangRig.Solve(root, index, foot, angle);
    }

    internal bool CanCapture(FangBodyPose root, Rectangle player, int timer = GrabCloseTicks)
    {
        Vector2 center = new(player.Center.X, player.Center.Y);
        Vector2 delta = FangRig.Rotate(center - root.Center, -root.Rotation) / root.Scale;
        if (MathF.Abs(delta.X) > 200f || delta.Y < 150f || delta.Y > 365f) return false;
        for (int i = 0; i < 2; i++)
        {
            FangLegPose before = Leg(root, i, FangEncounterPhase.GrabClose, Math.Max(0, timer - 1));
            FangLegPose after = Leg(root, i, FangEncounterPhase.GrabClose, timer);
            if (SegmentTouches(before.Foot, after.Foot, player, 25f * root.Scale)
                || SegmentTouches(after.Ankle, after.Foot, player, 18f * root.Scale)
                || SegmentTouches(after.Knee, after.Ankle, player, 14f * root.Scale)) return true;
        }
        return false;
    }

    internal bool KickIntersects(FangBodyPose root, int timer, Rectangle target)
    {
        for (int i = 0; i < 8; i++)
        {
            if (!IsStrikingLeg(i)) continue;
            FangLegPose before = Leg(root, i, FangEncounterPhase.KickStrike, Math.Max(0, timer - 1));
            FangLegPose after = Leg(root, i, FangEncounterPhase.KickStrike, timer);
            if (SegmentTouches(before.Foot, after.Foot, target, 24f * root.Scale)
                || SegmentTouches(before.Ankle, after.Ankle, target, 16f * root.Scale)
                || SegmentTouches(after.Ankle, after.Foot, target, 16f * root.Scale)
                || SegmentTouches(after.Knee, after.Ankle, target, 12f * root.Scale)) return true;
        }
        return false;
    }

    private static bool SegmentTouches(Vector2 from, Vector2 to, Rectangle target, float width)
    {
        float length = Vector2.Distance(from, to);
        FangBodyPose segment = new((from + to) * 0.5f, FangRig.Angle(to - from), 1f);
        // Pad both endpoints as well as the sides; a stationary toe must retain its full contact area.
        return segment.IntersectsRectangle(target, new(Math.Max(1f, length) + width * 2f, width * 2f));
    }

    internal void Release(FangGait gait, FangBodyPose root, FangEncounterPhase phase, int timer)
    {
        for (int i = 0; i < contacts.Length; i++)
        {
            FangLegPose pose = Leg(root, i, phase, timer);
            gait.Adopt(i, pose.Foot, FangRig.Angle(pose.Foot - pose.Ankle));
        }
    }

    internal void Write(BinaryWriter w)
    {
        w.Write((byte)Kind); w.Write(Anchor.X); w.Write(Anchor.Y); w.Write(Heading); w.Write(Recoil); w.Write(Distance); w.Write(FlightTicks); w.Write(LandingSpeed);
        w.Write(LegAimLocal.X); w.Write(LegAimLocal.Y);
        w.Write(StrikeMask); w.Write(latched); w.Write(gripStart.X); w.Write(gripStart.Y); w.Write(gripEnd.X); w.Write(gripEnd.Y);
        for (int i = 0; i < 2; i++) { w.Write(gripFeet[i].X); w.Write(gripFeet[i].Y); w.Write(gripAngles[i]); }
        for (int i = 0; i < 8; i++) { w.Write(replantFeet[i].X); w.Write(replantFeet[i].Y); w.Write(replantAngles[i]); }
        for (int i = 0; i < contacts.Length; i++) { w.Write(contacts[i].X); w.Write(contacts[i].Y); w.Write(angles[i]); }
    }
    internal void Read(BinaryReader r)
    {
        Kind = (FangAttackKind)r.ReadByte(); Anchor = new(r.ReadSingle(), r.ReadSingle()); Heading = r.ReadSingle(); Recoil = r.ReadSingle(); Distance = r.ReadSingle(); FlightTicks = r.ReadInt32(); LandingSpeed = r.ReadSingle();
        LegAimLocal = new(r.ReadSingle(), r.ReadSingle());
        StrikeMask = r.ReadByte(); latched = r.ReadBoolean(); gripStart = new(r.ReadSingle(), r.ReadSingle()); gripEnd = new(r.ReadSingle(), r.ReadSingle());
        for (int i = 0; i < 2; i++)
        {
            gripFeet[i] = new(r.ReadSingle(), r.ReadSingle()); gripAngles[i] = r.ReadSingle();
            if (!PhysicsMotion2D.IsFinite(gripFeet[i]) || !float.IsFinite(gripAngles[i])) throw new InvalidDataException("Invalid Fang grip pose.");
        }
        for (int i = 0; i < 8; i++)
        {
            replantFeet[i] = new(r.ReadSingle(), r.ReadSingle()); replantAngles[i] = r.ReadSingle();
            if (!PhysicsMotion2D.IsFinite(replantFeet[i]) || !float.IsFinite(replantAngles[i])) throw new InvalidDataException("Invalid Fang replant pose.");
        }
        for (int i = 0; i < contacts.Length; i++)
        {
            contacts[i] = new(r.ReadSingle(), r.ReadSingle()); angles[i] = r.ReadSingle();
            if (!PhysicsMotion2D.IsFinite(contacts[i]) || !float.IsFinite(angles[i])) throw new InvalidDataException("Invalid Fang attack contact.");
        }
        if (!Enum.IsDefined(Kind) || !PhysicsMotion2D.IsFinite(Anchor) || !PhysicsMotion2D.IsFinite(LegAimLocal)
            || !PhysicsMotion2D.IsFinite(gripStart) || !PhysicsMotion2D.IsFinite(gripEnd) || !float.IsFinite(Heading)
            || !float.IsFinite(Recoil) || Recoil < 0f || !float.IsFinite(Distance) || Distance < 0f || FlightTicks < 0 || FlightTicks > 28
            || !float.IsFinite(LandingSpeed) || LandingSpeed < 0f) throw new InvalidDataException("Invalid Fang attack snapshot.");
        if (Kind == FangAttackKind.Grab && StrikeMask != 3 || Kind == FangAttackKind.Kick && StrikeMask != 192
            || Kind == FangAttackKind.SideKick && (StrikeMask == 0 || (StrikeMask & ~60) != 0 || (StrikeMask & (StrikeMask - 1)) != 0))
            throw new InvalidDataException("Invalid Fang striking leg selection.");
    }
}
