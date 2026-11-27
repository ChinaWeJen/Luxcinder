using System;
using System.IO;
using Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang;
using Microsoft.Xna.Framework;

namespace Luxcinder.Content.World.FangCrimson.Fear;

internal enum FangFearPhase : byte { Pursuit, Warning, Closing, Holding, Crushing, Recovery }
internal enum FangFearSkill : byte { None, Capture, Crush }

internal sealed class FangFearEncounter
{
    internal const int CloseTicks = 14, HoldTicks = 18, BlockingTicks = 24;
    private const int CaptureTell = 26, CrushTell = 22, CrushTicks = 22, RecoverTicks = 18;
    internal const float MouthReach = 205f, CrushHalfWidth = 61f;
    private const float CrushDepth = 46f;
    internal FangFearPhase Phase { get; private set; }
    internal FangFearSkill Skill { get; private set; }
    internal int Timer { get; private set; }
    internal int CapturedPlayer { get; private set; } = -1;
    internal uint AttackId { get; private set; }
    internal bool Charging => Phase == FangFearPhase.Holding;
    internal bool CanShift => Phase == FangFearPhase.Pursuit;
    internal int TellDuration => Skill == FangFearSkill.Crush ? CrushTell : CaptureTell;
    internal int WarningTicks => Phase == FangFearPhase.Warning ? TellDuration - Timer : 0;
    internal float Warning => Phase == FangFearPhase.Warning ? Timer / (float)TellDuration : 0;

    private int blockedTicks, cooldown;
    private bool crushHit;
    private Vector2 aim, gripStart;
    private readonly Vector2[] feet = new Vector2[2], recoveryFeet = new Vector2[2];
    private readonly float[] angles = new float[2];

    internal void Reset()
    {
        Enter(FangFearPhase.Pursuit);
        Skill = FangFearSkill.None;
        CapturedPlayer = -1;
        AttackId = 0;
        blockedTicks = cooldown = 0;
        crushHit = false;
    }

    internal void Update(FangBodyPose root, Rectangle target, bool occupying, bool captureAllowed, FangGait gait, bool atEnd)
    {
        Vector2 local = Local(root, new Vector2(target.Center.X, target.Center.Y));
        bool inLane = IsInCrushLane(root, target);
        blockedTicks = occupying && inLane ? Math.Min(BlockingTicks, blockedTicks + 1) : 0;
        Timer++;
        if (cooldown > 0) cooldown--;
        switch (Phase)
        {
            case FangFearPhase.Pursuit:
                if (cooldown > 0) break;
                if (blockedTicks >= BlockingTicks)
                    Begin(root, gait, FangFearSkill.Crush, new Vector2(0, MouthReach));
                else if (captureAllowed && !(occupying && inLane) && Math.Abs(local.X) < 152 &&
                    local.Y >= (atEnd ? 148 : 263) && local.Y <= 389)
                    Begin(root, gait, FangFearSkill.Capture, local);
                break;
            case FangFearPhase.Warning:
                if (Skill == FangFearSkill.Capture && Timer < CaptureTell - 10)
                    aim = ClampAim(local);
                if (Timer >= TellDuration)
                {
                    if (Skill == FangFearSkill.Crush) Enter(FangFearPhase.Crushing);
                    else if (captureAllowed) Enter(FangFearPhase.Closing);
                    else Recover(root);
                }
                break;
            case FangFearPhase.Closing when Timer >= CloseTicks:
            case FangFearPhase.Holding when Timer >= HoldTicks:
            case FangFearPhase.Crushing when Timer >= CrushTicks:
                Recover(root);
                break;
            case FangFearPhase.Recovery when Timer >= RecoverTicks:
                Skill = FangFearSkill.None;
                Enter(FangFearPhase.Pursuit);
                break;
        }
    }

    internal static bool IsInCrushLane(FangBodyPose root, Rectangle player)
    {
        float halfWidth = CrushHalfWidth * root.Scale;
        return player.Right > root.Center.X - halfWidth && player.Left < root.Center.X + halfWidth &&
            player.Bottom > root.Center.Y + 143 * root.Scale && player.Top < root.Center.Y + 384 * root.Scale;
    }

    internal Vector2 AimPoint(FangBodyPose root) => root.Transform(aim);
    internal Vector2 GripPoint(FangBodyPose root)
    {
        Vector2 drawnIn = new(gripStart.X * .80f, MathF.Max(MouthReach - 44, gripStart.Y - 24));
        return root.Transform(Vector2.Lerp(gripStart, drawnIn, Smooth(Timer / 8f)));
    }

    internal void Capture(FangBodyPose root, int player, Vector2 center)
    {
        gripStart = Local(root, center);
        CapturedPlayer = player;
        Enter(FangFearPhase.Holding);
    }

    internal void Recover(FangBodyPose root)
    {
        if (Phase is FangFearPhase.Pursuit or FangFearPhase.Recovery) return;
        for (int i = 0; i < feet.Length; i++)
            recoveryFeet[i] = Local(root, Leg(root, i, Timer).Foot);
        CapturedPlayer = -1;
        blockedTicks = 0;
        cooldown = 36;
        Enter(FangFearPhase.Recovery);
    }

    internal bool CrushHits(FangBodyPose root, Rectangle player)
    {
        if (Phase != FangFearPhase.Crushing || crushHit) return false;
        Vector2 topLeft = root.Center + new Vector2(-CrushHalfWidth, MouthReach - CrushDepth) * root.Scale;
        var sweep = new Rectangle((int)topLeft.X, (int)topLeft.Y,
            (int)(CrushHalfWidth * 2 * root.Scale), (int)(CrushDepth * 2 * root.Scale));
        return sweep.Intersects(player);
    }

    internal void NoteCrushHit() => crushHit = true;
    internal bool AnimatedLeg(int index) => index < feet.Length && Phase != FangFearPhase.Pursuit;

    internal FangLegPose Leg(FangBodyPose root, int index, int timer)
    {
        float side = FangRig.Leg(index).Right ? 1 : -1;
        bool crush = Skill == FangFearSkill.Crush;
        Vector2 ready = crush ? new(side * 85, 139) : aim + new Vector2(side * 122, -28);
        Vector2 contact = crush ? new(side * 35, MouthReach + 12) : aim + new Vector2(side * 18, 0);
        Vector2 foot = Phase switch {
            FangFearPhase.Warning => Vector2.Lerp(feet[index], ready, Smooth(timer / (float)TellDuration)),
            FangFearPhase.Closing => Vector2.Lerp(ready, contact, Smooth(timer / (float)CloseTicks)),
            FangFearPhase.Holding => Local(root, GripPoint(root)) + new Vector2(side * 18, 0),
            FangFearPhase.Crushing => Vector2.Lerp(ready, contact, Smooth(timer / 5f)),
            FangFearPhase.Recovery => Vector2.Lerp(recoveryFeet[index], feet[index], Smooth(timer / (float)RecoverTicks)),
            _ => feet[index]
        };
        Vector2 world = root.Transform(foot);
        float angle = angles[index];
        FangLegPose best = FangRig.Solve(root, index, world, angle, 1.15f);
        float score = Vector2.DistanceSquared(best.Foot, world);
        for (int step = 1; step < 36 && score > .01f; step++)
        {
            FangLegPose candidate = FangRig.Solve(root, index, world, angle + MathHelper.TwoPi * step / 36, 1.15f);
            float distance = Vector2.DistanceSquared(candidate.Foot, world);
            if (distance < score) { best = candidate; score = distance; }
        }
        return best;
    }

    internal bool CanCapture(FangBodyPose root, Rectangle player)
    {
        if (Phase != FangFearPhase.Closing || Timer < 1) return false;
        Vector2 point = Local(root, new Vector2(player.Center.X, player.Center.Y));
        if (Math.Abs(point.X) > 173 || point.Y < 138 || point.Y > 340) return false;
        var contact = player;
        contact.Inflate(23, 23);
        for (int i = 0; i < feet.Length; i++)
        {
            FangLegPose before = Leg(root, i, Timer - 1);
            FangLegPose after = Leg(root, i, Timer);
            if (TouchSegment(before.Foot, after.Foot, contact) || TouchSegment(after.Ankle, after.Foot, contact))
                return true;
        }
        return false;
    }

    private void Begin(FangBodyPose root, FangGait gait, FangFearSkill skill, Vector2 target)
    {
        for (int i = 0; i < feet.Length; i++)
        {
            feet[i] = Local(root, gait.Foot(i));
            angles[i] = gait.TipAngle(i);
        }
        aim = ClampAim(target);
        Skill = skill;
        crushHit = false;
        AttackId++;
        if (AttackId == 0) AttackId++;
        Enter(FangFearPhase.Warning);
    }

    private void Enter(FangFearPhase phase) { Phase = phase; Timer = 0; }
    private static Vector2 ClampAim(Vector2 target) => new(Math.Clamp(target.X, -136, 136), Math.Clamp(target.Y, 148, 303));
    private static Vector2 Local(FangBodyPose root, Vector2 world) => FangRig.Rotate(world - root.Center, -root.Rotation) / root.Scale;
    private static float Smooth(float value) => MathHelper.SmoothStep(0, 1, Math.Clamp(value, 0, 1));

    private static bool TouchSegment(Vector2 from, Vector2 to, Rectangle box)
    {
        Vector2 delta = to - from;
        float low = 0, high = 1;
        for (int axis = 0; axis < 2; axis++)
        {
            float origin = axis == 0 ? from.X : from.Y, direction = axis == 0 ? delta.X : delta.Y;
            float min = axis == 0 ? box.Left : box.Top, max = axis == 0 ? box.Right : box.Bottom;
            if (Math.Abs(direction) < .00001f) { if (origin < min || origin > max) return false; continue; }
            float near = (min - origin) / direction, far = (max - origin) / direction;
            if (near > far) (near, far) = (far, near);
            low = Math.Max(low, near); high = Math.Min(high, far);
            if (low > high) return false;
        }
        return true;
    }

    internal void Write(BinaryWriter writer)
    {
        writer.Write((byte)Phase); writer.Write((byte)Skill); writer.Write(Timer);
        writer.Write(CapturedPlayer); writer.Write(AttackId); writer.Write(blockedTicks); writer.Write(cooldown); writer.Write(crushHit);
        WritePoint(writer, aim); WritePoint(writer, gripStart);
        for (int i = 0; i < feet.Length; i++)
        {
            WritePoint(writer, feet[i]); WritePoint(writer, recoveryFeet[i]); writer.Write(angles[i]);
        }
    }

    internal void Read(BinaryReader reader)
    {
        Phase = (FangFearPhase)reader.ReadByte(); Skill = (FangFearSkill)reader.ReadByte(); Timer = reader.ReadInt32();
        CapturedPlayer = reader.ReadInt32(); AttackId = reader.ReadUInt32(); blockedTicks = reader.ReadInt32();
        cooldown = reader.ReadInt32(); crushHit = reader.ReadBoolean();
        if (Phase > FangFearPhase.Recovery || Skill > FangFearSkill.Crush || Timer < 0 ||
            CapturedPlayer is < -1 or > 254 || (CapturedPlayer >= 0) != Charging ||
            blockedTicks is < 0 or > BlockingTicks || cooldown is < 0 or > 36)
            throw new InvalidDataException("Invalid fear chase snapshot.");
        aim = ReadPoint(reader); gripStart = ReadPoint(reader);
        for (int i = 0; i < feet.Length; i++)
        {
            feet[i] = ReadPoint(reader); recoveryFeet[i] = ReadPoint(reader); angles[i] = reader.ReadSingle();
            if (!float.IsFinite(angles[i])) throw new InvalidDataException("Invalid fear limb angle.");
        }
    }

    private static void WritePoint(BinaryWriter writer, Vector2 point) { writer.Write(point.X); writer.Write(point.Y); }
    private static Vector2 ReadPoint(BinaryReader reader)
    {
        Vector2 point = new(reader.ReadSingle(), reader.ReadSingle());
        if (!FangPursuitRules.ValidPosition(point)) throw new InvalidDataException("Invalid fear limb point.");
        return point;
    }
}
