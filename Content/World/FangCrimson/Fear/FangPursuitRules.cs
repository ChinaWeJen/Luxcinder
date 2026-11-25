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
    internal const int ControlImmunityTicks = 180;
    internal const int ChaseChambers = 11, TerminalStartY = GateStartY + ChaseChambers * GateSpacing;
    internal const int TerminalFloorY = TerminalStartY + 57;
    internal const int StartingGap = 80 * 16;
    internal const float CrawlSpeed = 4.2f, ChargeSpeed = 12f;
    internal const float PlayerFallSpeed = 6f, FastFallSpeed = 8.5f;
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
    internal static bool ValidPosition(Vector2 point) => float.IsFinite(point.X) && float.IsFinite(point.Y);
    internal static float TerminalBossY(long shiftPixels) => (TerminalStartY + 42) * 16 - shiftPixels;
    internal static float DescentSpeed(float y, long shiftPixels, bool charging) =>
        Math.Clamp(TerminalBossY(shiftPixels) - y, 0, charging ? ChargeSpeed : CrawlSpeed);

    internal static bool Blocks(Rectangle gate, float previousBottom, Rectangle player)
        => player.Right > gate.Left && player.Left < gate.Right &&
            previousBottom <= gate.Top + 6f && player.Bottom >= gate.Top && player.Top < gate.Bottom;
}
