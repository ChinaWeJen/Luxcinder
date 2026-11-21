using System;
using System.IO;
using Microsoft.Xna.Framework;

namespace Luxcinder.Content.World.FangCrimson.Fear;

/// <summary>Engine-independent pursuit geometry and bounded, deterministic obstacle placement.</summary>
internal static class FangPursuitRules
{
    internal const int WorldWidth = 640, WorldHeight = 2400;
    internal const int ShaftWidth = 43, ShaftLeft = WorldWidth / 2 - ShaftWidth / 2;
    internal const int StartY = 640, GateStartY = 696, GateSpacing = 64;
    internal const int Segments = 4, GateThickness = 3;
    internal const int RecenterY = 1664, RecenterTiles = 960;
    internal const int GateRecoilTicks = 33, TellTicks = 54, ControlImmunityTicks = 180;
    internal const float PlayerFallSpeed = 6f, FastFallSpeed = 8.5f, ChaseSpeed = 5.2f;
    internal static float Axis => ShaftLeft * 16f + ShaftWidth * 8f;
    internal static float SpawnX => GateBounds(0, 1, 0).Center.X;

    internal static Rectangle GateBounds(int sequence, int segment, long shiftPixels)
    {
        if (sequence < 0 || sequence > 1_000_000 || (uint)segment >= Segments)
            throw new ArgumentOutOfRangeException(nameof(sequence));
        long y = GateStartY * 16L + sequence * (long)GateSpacing * 16 - shiftPixels;
        if (y < int.MinValue || y > int.MaxValue) throw new InvalidDataException("Gate outside the physical frame.");
        int first = segment * ShaftWidth / Segments, last = (segment + 1) * ShaftWidth / Segments;
        return new Rectangle((ShaftLeft + first) * 16, (int)y, (last - first) * 16, GateThickness * 16);
    }
    internal static int FirstGate(float physicalY, long shiftPixels)
        => Math.Max(0, (int)(((long)physicalY + shiftPixels - GateStartY * 16L) / (GateSpacing * 16L)));
    internal static int GateLife(int sequence) => sequence % 6 == 4 ? 120 : sequence % 6 == 3 ? 220 : 180;
    internal static bool ReliefRow(int sequence) => sequence % 3 == 2;
    internal static int WeakSegment(int sequence) => (sequence / 3 + sequence % 3) % 2 + 1;
    internal static int GateLife(int sequence, int segment)
        => ReliefRow(sequence) ? 90 : segment == WeakSegment(sequence) ? 140 : segment is 1 or 2 ? 170 : 180;
    internal static bool ControlsMembrane(float mouthY, float gateY) => gateY - mouthY is >= -96 and <= 448;
    internal static bool ValidPosition(Vector2 point) => float.IsFinite(point.X) && float.IsFinite(point.Y);

    internal static bool Blocks(Rectangle gate, float previousBottom, Rectangle player)
        => player.Right > gate.Left && player.Left < gate.Right &&
            previousBottom <= gate.Top + 6f && player.Bottom >= gate.Top && player.Top < gate.Bottom;
}

internal sealed class FangPursuitMotor
{
    internal float Speed { get; private set; }
    internal int RecoilTicks { get; private set; }
    internal int Clock { get; private set; }
    internal void Recoil() => RecoilTicks = Math.Max(RecoilTicks, FangPursuitRules.GateRecoilTicks);
    internal float Tick(float gap, bool frozen)
    {
        Clock = Math.Min(Clock + 1, int.MaxValue - 1);
        bool recoil = RecoilTicks > 0;
        if (recoil) RecoilTicks--;
        float desired = frozen || recoil || gap < 72f ? 0f : gap > 448f ? 7.8f : gap > 320f ? 6.2f : FangPursuitRules.ChaseSpeed;
        Speed = MathHelper.Lerp(Speed, desired, desired < Speed ? .26f : .045f);
        if (Speed < .03f) Speed = 0f;
        return Speed;
    }
    internal void Write(BinaryWriter writer) { writer.Write(Speed); writer.Write(RecoilTicks); writer.Write(Clock); }
    internal void Read(BinaryReader reader)
    {
        float speed = reader.ReadSingle(); int recoil = reader.ReadInt32(), clock = reader.ReadInt32();
        if (!float.IsFinite(speed) || speed < 0 || speed > 7.9f || recoil < 0 || recoil > 120 || clock < 0)
            throw new InvalidDataException("Invalid Fang pursuit motor.");
        Speed = speed; RecoilTicks = recoil; Clock = clock;
    }
}
