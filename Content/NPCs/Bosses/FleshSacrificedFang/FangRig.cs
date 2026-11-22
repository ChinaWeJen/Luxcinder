using System;
using Luxcinder.Core.Physics;
using Microsoft.Xna.Framework;

namespace Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang;

/// <summary>Four fanned pairs of three-segment legs on a shared 2x art grid. The head faces local +Y.</summary>
internal static class FangRig
{
    // Authored 2x pixels already match the player's pixel grid; draw every PNG at native size.
    internal const float WorldScale = 1f;
    internal const int PairCount = 4;
    internal const int SideCount = 2;
    internal const int LegCount = PairCount * SideCount;
    internal const int MinimumSupport = LegCount / 2;
    internal const float MinimumKneeFlex = 0.25f;
    internal const float MaximumKneeFlex = 2.4f;
    internal const float HipSwingLimit = 0.85f;
    internal const float AnkleSwingLimit = 0.65f;
    internal static Vector2 BodySize => FangSkin.BodySize;

    private static readonly FangLegDefinition[] legs =
    {
        new(0, false, new(-40f, 20f), 2.90f, 1.95f, 1.80f),
        new(0, true,  new(-40f, 20f), 2.90f, 1.95f, 1.80f),
        new(1, false, new(-46f, 4f), 3.50f, 2.85f, 2.15f),
        new(1, true,  new(-46f, 4f), 3.50f, 2.85f, 2.15f),
        new(2, false, new(-46f, -12f), 4.10f, 3.25f, 3.50f),
        new(2, true,  new(-46f, -12f), 4.10f, 3.25f, 3.50f),
        new(3, false, new(-40f, -28f), 4.35f, 4.95f, 3.95f),
        new(3, true,  new(-40f, -28f), 4.35f, 4.95f, 3.95f),
    };

    // Shared by the in-game renderer and offline exports so body/root occlusion has one definition.
    internal static readonly FangDrawPart[] DrawOrder = BuildDrawOrder();

    private static FangDrawPart[] BuildDrawOrder()
    {
        var order = new System.Collections.Generic.List<FangDrawPart>();
        for (int pair = PairCount - 1; pair >= 0; pair--)
            for (int segment = pair >= PairCount / 2 ? FangSkin.SegmentCount - 1 : 0; segment >= 0; segment--)
                for (int side = 0; side < SideCount; side++)
                    order.Add(new(pair * SideCount + side, segment));
        order.Add(new(-1, -1));
        for (int pair = PairCount / 2 - 1; pair >= 0; pair--)
            for (int segment = 1; segment < FangSkin.SegmentCount; segment++)
                for (int side = 0; side < SideCount; side++)
                    order.Add(new(pair * SideCount + side, segment));
        return order.ToArray();
    }

    internal static float AnkleReach(float kneeFlex)
    {
        float upper = FangSkin.Segment(0).Length, lower = FangSkin.Segment(1).Length;
        return MathF.Sqrt(upper * upper + lower * lower + 2f * upper * lower * MathF.Cos(kneeFlex));
    }

    internal static FangLegDefinition Leg(int index) => legs[index];
    internal static Vector2 Direction(float angle) => new(MathF.Cos(angle), MathF.Sin(angle));
    internal static float Angle(Vector2 value) => MathF.Atan2(value.Y, value.X);
    internal static Vector2 Rotate(Vector2 value, float angle)
    {
        float c = MathF.Cos(angle), s = MathF.Sin(angle);
        return new(value.X * c - value.Y * s, value.X * s + value.Y * c);
    }
    internal static float Cross(Vector2 a, Vector2 b) => a.X * b.Y - a.Y * b.X;

    /// <summary>Constrains the tip heading, solves two bones to the ankle and returns all four reachable joints.</summary>
    internal static FangLegPose Solve(FangBodyPose body, int index, Vector2 target, float tipAngle, float hipSwing = HipSwingLimit)
    {
        FangLegDefinition leg = Leg(index);
        Vector2 hip = body.Transform(leg.Hip);
        if (!float.IsFinite(tipAngle))
            tipAngle = body.Rotation + leg.TipAngle;
        if (!PhysicsMotion2D.IsFinite(target))
            target = body.Transform(leg.Foot);
        Vector2 tip = Direction(tipAngle) * (leg.TipLength * body.Scale);
        Vector2 delta = target - tip - hip;
        float distance = delta.Length();
        Vector2 direction = distance > 0.0001f && float.IsFinite(distance)
            ? delta / distance : Vector2.Normalize(Rotate(leg.Ankle - leg.Hip, body.Rotation));
        float upper = leg.UpperLength * body.Scale, lower = leg.LowerLength * body.Scale;
        float reach = Math.Clamp(float.IsFinite(distance) ? distance : upper + lower,
            AnkleReach(MaximumKneeFlex) * body.Scale, AnkleReach(MinimumKneeFlex) * body.Scale);
        Vector2 ankle = hip + direction * reach;
        float along = (upper * upper - lower * lower + reach * reach) / (2f * reach);
        float height = MathF.Sqrt(Math.Max(0f, upper * upper - along * along));
        Vector2 knee = hip + direction * along + new Vector2(-direction.Y, direction.X) * (height * leg.BendSign);
        float hipAngle = Angle(knee - hip);
        float bindHip = body.Rotation + leg.UpperAngle;
        hipAngle = bindHip + Math.Clamp(PhysicsMotion2D.WrapAngle(hipAngle - bindHip), -hipSwing, hipSwing);
        float lowerAngle = hipAngle - leg.BendSign * MathF.Acos(Math.Clamp(
            (reach * reach - upper * upper - lower * lower) / (2f * upper * lower), -1f, 1f));
        knee = hip + Direction(hipAngle) * upper;
        ankle = knee + Direction(lowerAngle) * lower;
        float ankleFlex = PhysicsMotion2D.WrapAngle(tipAngle - lowerAngle);
        float bindFlex = leg.AnkleFlex;
        ankleFlex = bindFlex + Math.Clamp(PhysicsMotion2D.WrapAngle(ankleFlex - bindFlex), -AnkleSwingLimit, AnkleSwingLimit);
        tip = Direction(lowerAngle + ankleFlex) * (leg.TipLength * body.Scale);
        return new(hip, knee, ankle, ankle + tip);
    }

    internal static bool CanReach(FangBodyPose body, int index, Vector2 foot, float tipAngle, float reserve = 0f)
    {
        FangLegDefinition leg = Leg(index);
        Vector2 ankle = foot - Direction(tipAngle) * (leg.TipLength * body.Scale);
        float reach = Vector2.Distance(body.Transform(leg.Hip), ankle);
        if (!float.IsFinite(reach)
            || reach < AnkleReach(MaximumKneeFlex) * body.Scale + reserve - 0.005f
            || reach > AnkleReach(MinimumKneeFlex) * body.Scale - reserve + 0.005f)
            return false;
        FangLegPose solved = Solve(body, index, foot, tipAngle);
        return Vector2.DistanceSquared(solved.Foot, foot) < 0.001f
            && MathF.Abs(PhysicsMotion2D.WrapAngle(Angle(solved.Foot - solved.Ankle) - tipAngle)) < 0.0001f;
    }
}

internal readonly struct FangLegDefinition
{
    internal readonly int Pair;
    internal readonly bool Right;
    internal readonly Vector2 Hip;
    internal readonly Vector2 Knee;
    internal readonly Vector2 Ankle;
    internal readonly Vector2 Foot;
    internal readonly float TipAngle;
    internal readonly float UpperAngle;
    internal readonly float AnkleFlex;
    internal readonly float BendSign;
    internal float UpperLength => FangSkin.Segment(0).Length;
    internal float LowerLength => FangSkin.Segment(1).Length;
    internal float TipLength => FangSkin.Segment(2).Length;
    internal int Group => (Pair + (Right ? 1 : 0)) & 1;

    internal FangLegDefinition(int pair, bool right, Vector2 hip, float upperAngle, float lowerAngle, float tipAngle)
    {
        Pair = pair;
        Right = right;
        float sign = right ? -1f : 1f;
        Hip = new(hip.X * sign, hip.Y);
        Vector2 upper = FangRig.Direction(upperAngle) * FangSkin.Segment(0).Length;
        Vector2 lower = FangRig.Direction(lowerAngle) * FangSkin.Segment(1).Length;
        Vector2 tip = FangRig.Direction(tipAngle) * FangSkin.Segment(2).Length;
        upper.X *= sign;
        lower.X *= sign;
        tip.X *= sign;
        Knee = Hip + upper;
        Ankle = Knee + lower;
        Foot = Ankle + tip;
        TipAngle = FangRig.Angle(tip);
        UpperAngle = FangRig.Angle(upper);
        AnkleFlex = PhysicsMotion2D.WrapAngle(TipAngle - FangRig.Angle(lower));
        BendSign = MathF.Sign(FangRig.Cross(Ankle - Hip, Knee - Hip));
    }
}

internal readonly struct FangDrawPart
{
    internal readonly int Leg;
    internal readonly int Segment;
    internal bool IsBody => Leg < 0;
    internal FangDrawPart(int leg, int segment) => (Leg, Segment) = (leg, segment);
}

internal readonly struct FangLegPose
{
    internal readonly Vector2 Hip;
    internal readonly Vector2 Knee;
    internal readonly Vector2 Ankle;
    internal readonly Vector2 Foot;
    internal FangLegPose(Vector2 hip, Vector2 knee, Vector2 ankle, Vector2 foot)
        => (Hip, Knee, Ankle, Foot) = (hip, knee, ankle, foot);
    internal Vector2 Joint(int index) => index switch { 0 => Hip, 1 => Knee, 2 => Ankle, _ => Foot };
    internal float SegmentRotation(int segment, bool right)
        => FangRig.Angle(Joint(segment + 1) - Joint(segment)) - FangRig.Angle(FangSkin.Segment(segment).MirroredAxis(right));
}

internal readonly struct FangBodyPose
{
    internal readonly Vector2 Center;
    internal readonly float Rotation;
    internal readonly float Scale;
    internal FangBodyPose(Vector2 center, float rotation, float scale) => (Center, Rotation, Scale) = (center, rotation, scale);
    internal Vector2 Transform(Vector2 local) => Center + FangRig.Rotate(local * Scale, Rotation);
    internal Vector2 BoundsSize
        => BoundsFor(FangRig.BodySize);

    internal Vector2 BoundsFor(Vector2 size)
    {
        float c = MathF.Abs(MathF.Cos(Rotation)), s = MathF.Abs(MathF.Sin(Rotation));
        return new Vector2(c * size.X + s * size.Y, s * size.X + c * size.Y) * Scale;
    }

    // SAT between the rotated body rectangle and an axis-aligned attack/player rectangle.
    internal bool IntersectsBody(Rectangle other)
        => IntersectsRectangle(other, FangRig.BodySize);

    internal bool IntersectsRectangle(Rectangle other, Vector2 size)
    {
        Vector2 halfBody = size * (Scale * 0.5f);
        Vector2 halfOther = new(other.Width * 0.5f, other.Height * 0.5f);
        Vector2 delta = new Vector2(other.X + halfOther.X, other.Y + halfOther.Y) - Center;
        float c = MathF.Cos(Rotation), s = MathF.Sin(Rotation);
        float ac = MathF.Abs(c), ass = MathF.Abs(s);
        return MathF.Abs(delta.X) <= halfOther.X + ac * halfBody.X + ass * halfBody.Y
            && MathF.Abs(delta.Y) <= halfOther.Y + ass * halfBody.X + ac * halfBody.Y
            && MathF.Abs(delta.X * c + delta.Y * s) <= halfBody.X + ac * halfOther.X + ass * halfOther.Y
            && MathF.Abs(-delta.X * s + delta.Y * c) <= halfBody.Y + ass * halfOther.X + ac * halfOther.Y;
    }

    /// <summary>Continuous SAT for a translating oriented rectangle against a player's axis-aligned box.</summary>
    internal bool IntersectsSweptRectangle(Rectangle other, Vector2 size, Vector2 displacement)
    {
        Vector2 half = size * (Scale * 0.5f), playerHalf = new(other.Width * 0.5f, other.Height * 0.5f);
        Vector2 delta = new Vector2(other.X + playerHalf.X, other.Y + playerHalf.Y) - Center + displacement;
        Vector2 x = FangRig.Direction(Rotation), y = new(-x.Y, x.X);
        float first = 0f, last = 1f;
        return SweepAxis(Vector2.UnitX, half.X * MathF.Abs(x.X) + half.Y * MathF.Abs(y.X) + playerHalf.X, delta, displacement, ref first, ref last)
            && SweepAxis(Vector2.UnitY, half.X * MathF.Abs(x.Y) + half.Y * MathF.Abs(y.Y) + playerHalf.Y, delta, displacement, ref first, ref last)
            && SweepAxis(x, half.X + playerHalf.X * MathF.Abs(x.X) + playerHalf.Y * MathF.Abs(x.Y), delta, displacement, ref first, ref last)
            && SweepAxis(y, half.Y + playerHalf.X * MathF.Abs(y.X) + playerHalf.Y * MathF.Abs(y.Y), delta, displacement, ref first, ref last);
    }

    private static bool SweepAxis(Vector2 axis, float radius, Vector2 delta, Vector2 travel, ref float first, ref float last)
    {
        float center = Vector2.Dot(delta, axis), speed = Vector2.Dot(travel, axis);
        if (MathF.Abs(speed) < 0.000001f) return MathF.Abs(center) <= radius;
        float enter = (center - radius) / speed, exit = (center + radius) / speed;
        if (enter > exit) (enter, exit) = (exit, enter);
        first = Math.Max(first, enter); last = Math.Min(last, exit);
        return first <= last;
    }
}
