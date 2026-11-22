using System;
using System.IO;
using Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang;
using Microsoft.Xna.Framework;

namespace Luxcinder.Content.World.FangCrimson.Fear;

internal enum FangFearPhase : byte { Pursuit, Warning, Striking, Closing, Holding, Recovery, Recoil }
internal enum FangFearSkill : byte { None, Thrust, Needle, Capture }

/// <summary>Independent fear combat director, committed aim and physical limb attacks.</summary>
internal sealed class FangFearEncounter
{
    internal const int CloseTicks = 10, HoldTicks = 32, HurtTick = 12, PullTicks = 14, RecoverTicks = 36;
    internal const int ThrustTellTicks = 48, NeedleTellTicks = 54;
    internal const float MouthReach = 205f;
    internal FangFearPhase Phase { get; private set; }
    internal FangFearSkill Skill { get; private set; }
    internal int Timer { get; private set; }
    internal int Cooldown { get; private set; }
    internal int CapturedPlayer { get; private set; } = -1;
    internal uint AttackId { get; private set; }
    internal int ActiveLeg { get; private set; }
    internal int GateBreaks { get; private set; }
    internal int Interruptions { get; private set; }
    internal bool ShootSilk { get; private set; }
    internal bool Released { get; private set; }
    internal bool Finished { get; private set; }
    internal bool Hurt => Phase == FangFearPhase.Holding && Timer == HurtTick;
    internal bool Busy => Phase != FangFearPhase.Pursuit;
    internal bool CanShift => Phase == FangFearPhase.Pursuit;
    internal bool AimLocked => Phase != FangFearPhase.Warning || Timer >= TellDuration - 18;
    internal int TellDuration => Skill == FangFearSkill.Thrust ? ThrustTellTicks : Skill == FangFearSkill.Needle ? NeedleTellTicks : FangPursuitRules.TellTicks;
    internal int WarningTicks => Phase == FangFearPhase.Warning ? Math.Max(0, TellDuration - Timer) : 0;
    internal Vector2 AimPoint => aimWorld;
    internal float Warning => Phase == FangFearPhase.Warning ? Timer / (float)TellDuration : 0;
    internal float MotionScale => Phase switch {
        FangFearPhase.Pursuit => 1,
        FangFearPhase.Warning when Skill == FangFearSkill.Needle => .8f,
        FangFearPhase.Warning when Skill == FangFearSkill.Thrust && !AimLocked => .25f,
        FangFearPhase.Recovery when Skill == FangFearSkill.Needle => 1,
        FangFearPhase.Recovery => Math.Clamp((Timer - 10) / 26f, 0, 1) * .65f,
        _ => 0
    };
    private int age, stillTicks, thrustCooldown, needleCooldown, captureCooldown, breachGrace, urgency, lastThrustRow = -99, lastNeedleRow = -99;
    private bool strikeHit, pendingRecoil;
    private Vector2 aimWorld, gripStart;
    private readonly Vector2[] feet = new Vector2[8], recoveryFeet = new Vector2[8];
    private readonly float[] angles = new float[8];

    internal void Reset()
    {
        Phase = FangFearPhase.Pursuit; Skill = FangFearSkill.None;
        Timer = Cooldown = age = stillTicks = thrustCooldown = needleCooldown = captureCooldown = breachGrace = 0;
        CapturedPlayer = -1; AttackId = 0; ActiveLeg = GateBreaks = Interruptions = 0;
        ShootSilk = Released = Finished = strikeHit = pendingRecoil = false;
        lastThrustRow = lastNeedleRow = -99;
    }
    internal void Update(FangBodyPose root, Vector2 target, bool captureAllowed, FangGait gait,
        bool atGate = false, int row = -1, float verticalSpeed = 0, float healthRatio = .3f)
    {
        ShootSilk = Released = Finished = false;
        urgency = healthRatio < .08f ? 2 : healthRatio < .18f ? 1 : 0;
        age = Math.Min(age + 1, 2_000_000); Timer = Math.Min(Timer + 1, 2_000_000);
        if (Cooldown > 0) Cooldown--; if (thrustCooldown > 0) thrustCooldown--;
        if (needleCooldown > 0) needleCooldown--; if (captureCooldown > 0) captureCooldown--; if (breachGrace > 0) breachGrace--;
        stillTicks = atGate || Math.Abs(verticalSpeed) < 1.2f ? Math.Min(stillTicks + 1, 600) : Math.Max(0, stillTicks - 3);
        if (Phase == FangFearPhase.Pursuit)
        {
            if (age < 90 || Cooldown > 0 || breachGrace > 0) return;
            Vector2 delta = target - root.Center;
            float gap = delta.Y - MouthReach * root.Scale;
            bool reachable = gap < 140 && gap > -40 && Math.Abs(delta.X) < 185 * root.Scale;
            if (captureAllowed && age > 240 && stillTicks >= 90 && captureCooldown == 0 && reachable)
                Begin(root, target, gait, FangFearSkill.Capture);
            else if (atGate && stillTicks >= 22 && thrustCooldown == 0 && row != lastThrustRow && reachable && !FangPursuitRules.ReliefRow(Math.Max(0, row)))
            { lastThrustRow = row; Begin(root, target, gait, FangFearSkill.Thrust); }
            else if (age > 150 && needleCooldown == 0 && (row != lastNeedleRow || stillTicks > 180) && gap < 600 &&
                (gap > 120 && !atGate || Math.Abs(delta.X) > 180 && gap > -40 && (!atGate || stillTicks > 24)) &&
                (Math.Abs(delta.X) > 180 || row > 0 && !FangPursuitRules.ReliefRow(row)))
            { lastNeedleRow = row; Begin(root, target, gait, FangFearSkill.Needle); }
            return;
        }
        if (Phase == FangFearPhase.Warning)
        {
            if (!AimLocked) aimWorld = Aim(root, target, Skill);
            if (Timer < TellDuration) return;
            if (Skill == FangFearSkill.Capture)
            {
                if (!captureAllowed) { Recover(root); return; }
                Enter(FangFearPhase.Closing);
            }
            else if (Skill == FangFearSkill.Thrust) Enter(FangFearPhase.Striking);
            else { ShootSilk = true; Recover(root); }
        }
        else if (Phase == FangFearPhase.Striking && Timer >= 10 || Phase == FangFearPhase.Closing && Timer >= CloseTicks ||
            Phase == FangFearPhase.Holding && Timer >= HoldTicks) Recover(root);
        else if (Phase is FangFearPhase.Recovery or FangFearPhase.Recoil && Timer >= (Phase == FangFearPhase.Recoil ? FangPursuitRules.GateRecoilTicks : Skill == FangFearSkill.Needle ? 24 : RecoverTicks))
        {
            if (pendingRecoil) { pendingRecoil = false; Enter(FangFearPhase.Recoil); return; }
            Cooldown = Math.Max(Cooldown, 24); Finished = true; Enter(FangFearPhase.Pursuit);
        }
    }
    private void Begin(FangBodyPose root, Vector2 target, FangGait gait, FangFearSkill skill)
    {
        SaveContacts(gait); Skill = skill; aimWorld = Aim(root, target, skill);
        ActiveLeg = target.X < root.Center.X ? 0 : 1; strikeHit = false;
        AttackId++; if (AttackId == 0) AttackId++;
        if (skill == FangFearSkill.Thrust) thrustCooldown = 120 - urgency * 15;
        if (skill == FangFearSkill.Needle) needleCooldown = 180 - urgency * 24;
        if (skill == FangFearSkill.Capture) captureCooldown = 480;
        Enter(FangFearPhase.Warning);
    }
    private void SaveContacts(FangGait gait)
    { for (int i = 0; i < 8; i++) { feet[i] = gait.Foot(i); angles[i] = gait.TipAngle(i); } }
    private void Enter(FangFearPhase phase) { Phase = phase; Timer = 0; }
    private static float Smooth(float value) { value = Math.Clamp(value, 0, 1); return value * value * (3 - 2 * value); }
    private static Vector2 Local(FangBodyPose root, Vector2 world) => FangRig.Rotate(world - root.Center, -root.Rotation) / root.Scale;
    private static Vector2 Aim(FangBodyPose root, Vector2 target, FangFearSkill skill)
    {
        if (skill == FangFearSkill.Needle) return target;
        Vector2 local = Local(root, target);
        return root.Transform(new Vector2(Math.Clamp(local.X, -170, 170), Math.Clamp(local.Y, 195, 325)));
    }
    internal Vector2 GripPoint(FangBodyPose root)
        => root.Transform(Vector2.Lerp(gripStart, new Vector2(Math.Clamp(gripStart.X, -85, 85), 225), Smooth(Timer / (float)PullTicks)));
    internal void Capture(FangBodyPose root, int player, Vector2 center)
    {
        if (Phase != FangFearPhase.Closing) return;
        gripStart = Local(root, center); CapturedPlayer = player; Enter(FangFearPhase.Holding);
    }
    internal void Recover(FangBodyPose root)
    {
        if (Phase is FangFearPhase.Recovery or FangFearPhase.Recoil or FangFearPhase.Pursuit) return;
        for (int i = 0; i < 8; i++) recoveryFeet[i] = Leg(root, i, Timer).Foot;
        Released = CapturedPlayer >= 0; CapturedPlayer = -1;
        if (pendingRecoil) { pendingRecoil = false; Enter(FangFearPhase.Recoil); }
        else Enter(FangFearPhase.Recovery);
    }
    internal bool Breach(FangBodyPose root, FangGait gait, bool connected = true)
    {
        GateBreaks++;
        // A distant opening must not repeatedly stun a pursuer that is still catching up.
        if (!connected) return false;
        breachGrace = 66;
        if (Phase is FangFearPhase.Striking or FangFearPhase.Closing or FangFearPhase.Holding)
        { pendingRecoil = true; return false; }
        bool interrupted = Phase == FangFearPhase.Warning && Skill is FangFearSkill.Thrust or FangFearSkill.Capture;
        if (interrupted) Interruptions++;
        if (Phase == FangFearPhase.Pursuit) { SaveContacts(gait); Skill = FangFearSkill.None; }
        for (int i = 0; i < 8; i++) recoveryFeet[i] = Leg(root, i, Timer).Foot;
        Enter(FangFearPhase.Recoil); return interrupted;
    }
    internal bool AnimatedLeg(int index)
        => Busy && (Phase == FangFearPhase.Recoil ? index < 2 : Skill == FangFearSkill.Thrust ? index == ActiveLeg : Skill == FangFearSkill.Capture && index < 2);
    internal Vector2 RestFoot(int index) => feet[index];
    internal float RestAngle(int index) => angles[index];
    internal FangLegPose Leg(FangBodyPose root, int index, int timer)
    {
        FangLegDefinition definition = FangRig.Leg(index);
        float side = definition.Right ? 1 : -1;
        Vector2 foot = feet[index];
        if (Phase is FangFearPhase.Recovery or FangFearPhase.Recoil)
        {
            float t = Smooth(timer / (float)(Phase == FangFearPhase.Recoil ? FangPursuitRules.GateRecoilTicks : RecoverTicks));
            foot = Vector2.Lerp(recoveryFeet[index], feet[index], t);
            if (Phase == FangFearPhase.Recoil && index < 2) foot.Y -= MathF.Sin(t * MathF.PI) * 22;
        }
        else if (AnimatedLeg(index))
        {
            Vector2 ready = aimWorld + new Vector2(side * (Skill == FangFearSkill.Thrust ? 85 : 150), Skill == FangFearSkill.Thrust ? -75 : -15) * root.Scale;
            Vector2 strike = aimWorld + new Vector2(Skill == FangFearSkill.Thrust ? 0 : side * 18, Skill == FangFearSkill.Thrust ? 16 : 0) * root.Scale;
            foot = Phase switch {
                FangFearPhase.Warning => Vector2.Lerp(feet[index], ready, Smooth(timer / (float)TellDuration)),
                FangFearPhase.Striking => Vector2.Lerp(ready, strike, Smooth(timer / 10f)),
                FangFearPhase.Closing => Vector2.Lerp(ready, strike, Smooth(timer / (float)CloseTicks)),
                FangFearPhase.Holding => GripPoint(root) + new Vector2(side * (18 - MathF.Sin(timer * .28f) * 3), 0) * root.Scale,
                _ => foot
            };
        }
        float angle = angles[index];
        FangLegPose best = FangRig.Solve(root, index, foot, angle, index < 2 ? 1.15f : FangRig.HipSwingLimit);
        float score = Vector2.DistanceSquared(best.Foot, foot);
        if (index < 2 && score > .01f)
            for (int i = 1; i < 36; i++)
            {
                FangLegPose candidate = FangRig.Solve(root, index, foot, angle + MathHelper.TwoPi * i / 36, 1.15f);
                float distance = Vector2.DistanceSquared(candidate.Foot, foot);
                if (distance < score) { best = candidate; score = distance; }
            }
        return best;
    }
    internal bool CanCapture(FangBodyPose root, Rectangle player)
    {
        Vector2 point = Local(root, new Vector2(player.Center.X, player.Center.Y));
        if (Phase != FangFearPhase.Closing || Timer < 1 || Math.Abs(point.X) > 200 || point.Y < 150 || point.Y > 365) return false;
        for (int i = 0; i < 2; i++) if (LegTouches(root, i, player, 23)) return true;
        return false;
    }
    internal bool ThrustHits(FangBodyPose root, Rectangle player)
        => Phase == FangFearPhase.Striking && Timer > 0 && !strikeHit && LegTouches(root, ActiveLeg, player, 15);
    internal void NoteThrustHit() => strikeHit = true;
    private bool LegTouches(FangBodyPose root, int index, Rectangle player, float radius)
    {
        FangLegPose before = Leg(root, index, Math.Max(0, Timer - 1)), after = Leg(root, index, Timer);
        return Touches(before.Foot, after.Foot, player, radius * root.Scale) || Touches(after.Ankle, after.Foot, player, radius * .7f * root.Scale);
    }
    private static bool Touches(Vector2 from, Vector2 to, Rectangle box, float radius)
    {
        Vector2 min = new(box.Left - radius, box.Top - radius), max = new(box.Right + radius, box.Bottom + radius);
        Vector2 delta = to - from; float low = 0, high = 1;
        for (int axis = 0; axis < 2; axis++)
        {
            float start = axis == 0 ? from.X : from.Y, direction = axis == 0 ? delta.X : delta.Y;
            float a = axis == 0 ? min.X : min.Y, b = axis == 0 ? max.X : max.Y;
            if (Math.Abs(direction) < .00001f) { if (start < a || start > b) return false; continue; }
            float near = (a - start) / direction, far = (b - start) / direction;
            if (near > far) (near, far) = (far, near);
            low = Math.Max(low, near); high = Math.Min(high, far); if (low > high) return false;
        }
        return true;
    }
    internal void Write(BinaryWriter writer)
    {
        writer.Write((byte)Phase); writer.Write((byte)Skill); writer.Write(Timer); writer.Write(Cooldown); writer.Write(CapturedPlayer); writer.Write(AttackId); writer.Write(ActiveLeg);
        writer.Write(age); writer.Write(stillTicks); writer.Write(thrustCooldown); writer.Write(needleCooldown); writer.Write(captureCooldown); writer.Write(breachGrace); writer.Write(urgency);
        writer.Write(lastThrustRow); writer.Write(lastNeedleRow); writer.Write(GateBreaks); writer.Write(Interruptions); writer.Write(strikeHit); writer.Write(pendingRecoil);
        Point(writer, aimWorld); Point(writer, gripStart);
        for (int i = 0; i < 8; i++) { Point(writer, feet[i]); Point(writer, recoveryFeet[i]); writer.Write(angles[i]); }
    }
    internal void Read(BinaryReader reader)
    {
        Phase = (FangFearPhase)reader.ReadByte(); Skill = (FangFearSkill)reader.ReadByte(); Timer = reader.ReadInt32(); Cooldown = reader.ReadInt32();
        CapturedPlayer = reader.ReadInt32(); AttackId = reader.ReadUInt32(); ActiveLeg = reader.ReadInt32();
        age = reader.ReadInt32(); stillTicks = reader.ReadInt32(); thrustCooldown = reader.ReadInt32(); needleCooldown = reader.ReadInt32();
        captureCooldown = reader.ReadInt32(); breachGrace = reader.ReadInt32(); urgency = reader.ReadInt32(); lastThrustRow = reader.ReadInt32(); lastNeedleRow = reader.ReadInt32();
        GateBreaks = reader.ReadInt32(); Interruptions = reader.ReadInt32(); strikeHit = reader.ReadBoolean(); pendingRecoil = reader.ReadBoolean();
        if (Phase > FangFearPhase.Recoil || Skill > FangFearSkill.Capture || Timer < 0 || Timer > 2_000_000 ||
            CapturedPlayer < -1 || CapturedPlayer > 254 || CapturedPlayer >= 0 && Phase != FangFearPhase.Holding || ActiveLeg is < 0 or > 1 ||
            age is < 0 or > 2_000_000 || stillTicks is < 0 or > 600 || GateBreaks < 0 || Interruptions < 0 ||
            Cooldown is < 0 or > 1800 || thrustCooldown is < 0 or > 1800 || needleCooldown is < 0 or > 1800 ||
            captureCooldown is < 0 or > 1800 || breachGrace is < 0 or > 1800 || urgency is < 0 or > 2) throw new InvalidDataException("Invalid fear skill snapshot.");
        aimWorld = Point(reader); gripStart = Point(reader);
        for (int i = 0; i < 8; i++)
        {
            feet[i] = Point(reader); recoveryFeet[i] = Point(reader); angles[i] = reader.ReadSingle();
            if (!float.IsFinite(angles[i])) throw new InvalidDataException("Invalid fear limb angle.");
        }
        ShootSilk = Released = Finished = false;
    }
    private static void Point(BinaryWriter writer, Vector2 value) { writer.Write(value.X); writer.Write(value.Y); }
    private static Vector2 Point(BinaryReader reader)
    {
        Vector2 point = new(reader.ReadSingle(), reader.ReadSingle());
        if (!FangPursuitRules.ValidPosition(point) || Math.Abs(point.X) > 1_000_000 || Math.Abs(point.Y) > 1_000_000)
            throw new InvalidDataException("Invalid fear limb point.");
        return point;
    }
}
