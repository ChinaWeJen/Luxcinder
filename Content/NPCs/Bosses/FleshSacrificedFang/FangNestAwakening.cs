using System;
using System.IO;
using Luxcinder.Core.Physics;
using Microsoft.Xna.Framework;

namespace Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang;

/// <summary>Authored paired unfolding hands its exact contacts to the normal reach-limited gait.</summary>
internal sealed class FangNestAwakening
{
    internal const int PulseTicks = 24, UnfoldTicks = 96, MinimumTicks = 156, MaximumTicks = 420;
    private readonly Vector2[] folded = new Vector2[FangRig.LegCount];
    private readonly float[] angles = new float[FangRig.LegCount];
    internal bool Initialized { get; private set; }
    internal int Timer { get; private set; }
    internal Vector2 Origin { get; private set; }
    internal Vector2 Destination { get; private set; }
    internal float Heading { get; private set; }
    internal bool Unfolding => Timer <= UnfoldTicks;

    internal void Clear() { Initialized = false; Timer = 0; }
    internal void Begin(FangBodyPose root, FangGait gait, Vector2 destination, Vector2 target)
    {
        Initialized = true; Timer = 0; Origin = root.Center; Destination = destination;
        Heading = PhysicsMotion2D.WrapAngle(FangRig.Angle(target - root.Center) - MathHelper.PiOver2);
        for (int i = 0; i < folded.Length; i++) { folded[i] = gait.Foot(i); angles[i] = gait.TipAngle(i); }
    }
    internal void Advance() => Timer = Math.Min(MaximumTicks, Timer + 1);
    internal void StopTranslation(Vector2 center) => Destination = center;
    internal Vector2 UnfoldCenter => Origin - new Vector2(0f, 6f * Smooth((Timer - PulseTicks) / 72f));
    internal float PairProgress(int index) => Math.Clamp((Timer - PulseTicks - FangRig.Leg(index).Pair * 18f) / 18f, 0f, 1f);

    internal void Unfold(FangBodyPose root, FangGait gait)
    {
        for (int i = 0; i < folded.Length; i++)
        {
            float progress = PairProgress(i), t = Smooth(progress);
            if (progress <= 0f) { gait.Adopt(i, folded[i], angles[i]); continue; }
            FangLegDefinition leg = FangRig.Leg(i);
            // A shared final thorax pose makes each pair's landing stationary after touchdown.
            FangBodyPose landing = new(Origin - new Vector2(0f, 6f), root.Rotation, root.Scale);
            Vector2 destination = landing.Transform(leg.Foot);
            float lift = MathF.Sin(progress * MathF.PI); lift *= lift;
            Vector2 inward = root.Transform(leg.Hip) - Vector2.Lerp(folded[i], destination, t);
            if (inward.LengthSquared() > .001f) inward.Normalize();
            Vector2 foot = Vector2.Lerp(folded[i], destination, t) + inward * (18f * root.Scale * lift);
            float angle = angles[i] + PhysicsMotion2D.WrapAngle(landing.Rotation + leg.TipAngle - angles[i]) * t - leg.BendSign * .18f * lift;
            FangLegPose solved = FangRig.Solve(root, i, foot, angle);
            gait.Adopt(i, solved.Foot, FangRig.Angle(solved.Foot - solved.Ankle));
        }
    }

    private static float Smooth(float x) { x = Math.Clamp(x, 0f, 1f); return x * x * (3f - 2f * x); }
    internal void Write(BinaryWriter writer)
    {
        writer.Write(Initialized); if (!Initialized) return;
        writer.Write((ushort)Timer); writer.Write(Origin.X); writer.Write(Origin.Y);
        writer.Write(Destination.X); writer.Write(Destination.Y); writer.Write(Heading);
        for (int i = 0; i < folded.Length; i++) { writer.Write(folded[i].X); writer.Write(folded[i].Y); writer.Write(angles[i]); }
    }
    internal void Read(BinaryReader reader)
    {
        Clear(); if (!reader.ReadBoolean()) return;
        Timer = reader.ReadUInt16(); Origin = new(reader.ReadSingle(), reader.ReadSingle());
        Destination = new(reader.ReadSingle(), reader.ReadSingle()); Heading = reader.ReadSingle();
        if (Timer > MaximumTicks || !PhysicsMotion2D.IsFinite(Origin) || !PhysicsMotion2D.IsFinite(Destination)
            || !float.IsFinite(Heading) || Vector2.DistanceSquared(Origin, Destination) > 160f * 160f)
            throw new InvalidDataException("Invalid Fang nest awakening snapshot.");
        for (int i = 0; i < folded.Length; i++)
        {
            folded[i] = new(reader.ReadSingle(), reader.ReadSingle()); angles[i] = reader.ReadSingle();
            if (!PhysicsMotion2D.IsFinite(folded[i]) || !float.IsFinite(angles[i]) || Vector2.DistanceSquared(folded[i], Origin) > 800f * 800f)
                throw new InvalidDataException("Invalid Fang nest contact snapshot.");
        }
        Initialized = true;
    }
}
