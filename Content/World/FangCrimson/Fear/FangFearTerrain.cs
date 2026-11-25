using System;
using Microsoft.Xna.Framework;

namespace Luxcinder.Content.World.FangCrimson.Fear;

internal enum FangFearTerrainTile : byte { Air, Rib, Flesh }
internal enum FangFearVentPhase : byte { Resting, Warning, Firing }

internal readonly record struct FangFearRib(int Left, int Top, int Width, int Height, FangFearTerrainTile Material)
{
    internal bool Contains(int x, int y)
    {
        int height = y - Top;
        if ((uint)height >= Height) return false;
        int bevel = Math.Max(0, 2 - Math.Min(height, Height - 1 - height));
        int right = Left + Width;
        return x >= Left + (Left == 0 ? 0 : bevel) && x < right - (right == FangPursuitRules.ShaftWidth ? 0 : bevel);
    }
}

internal static class FangFearTerrain
{
    private const int VentCycle = 156, VentWarningAt = 72, VentFiringAt = 116;
    private const int TileSize = 16;
    private const FangFearTerrainTile Rib = FangFearTerrainTile.Rib, Flesh = FangFearTerrainTile.Flesh;

    private sealed record Layout(string Name, Rectangle Vent, FangFearRib[] Ribs);
    private readonly record struct Chamber(Layout Layout, bool Mirror = false, int OpenSegment = -1);

    private static readonly Layout Switchback = new("Switchback", new(28, 20, 10, 16), new FangFearRib[]
    {
        new(0, 12, 31, 7, Rib), new(0, 16, 25, 7, Rib),
        new(12, 39, 31, 8, Flesh), new(14, 43, 29, 8, Flesh)
    });
    private static readonly Layout Fork = new("Fork", new(34, 19, 7, 20), new FangFearRib[]
    {
        new(0, 12, 20, 7, Rib), new(15, 13, 13, 29, Flesh),
        new(0, 35, 8, 8, Rib), new(31, 42, 12, 7, Rib), new(14, 46, 29, 7, Rib)
    });
    private static readonly Layout Sieve = new("Sieve", new(5, 23, 8, 15), new FangFearRib[]
    {
        new(0, 13, 10, 6, Rib), new(15, 12, 28, 6, Flesh), new(18, 13, 12, 6, Flesh),
        new(36, 27, 7, 9, Rib), new(13, 40, 17, 7, Rib),
        new(0, 46, 34, 6, Rib), new(0, 51, 9, 6, Flesh)
    });
    private static readonly Layout Jaw = new("Jaw", new(20, 28, 7, 14), new FangFearRib[]
    {
        new(0, 13, 29, 7, Flesh), new(0, 13, 13, 8, Flesh),
        new(0, 32, 14, 14, Rib), new(28, 32, 15, 14, Rib),
        new(16, 46, 27, 7, Flesh), new(33, 51, 10, 7, Flesh)
    });
    private static readonly Layout Heart = new("Heart", new(17, 30, 9, 16), new FangFearRib[]
    {
        new(0, 16, 5, 8, Flesh), new(7, 16, 11, 7, Flesh),
        new(26, 16, 17, 8, Flesh), new(26, 25, 11, 19, Flesh),
        new(0, 36, 10, 9, Rib), new(15, 46, 28, 7, Rib), new(15, 49, 12, 7, Rib)
    });
    private static readonly Layout Landing = new("Landing", Rectangle.Empty, new FangFearRib[]
    {
        new(0, 15, 14, 7, Flesh), new(0, 19, 8, 11, Flesh),
        new(14, 38, 29, 8, Rib), new(34, 38, 9, 11, Rib)
    });
    private static readonly Layout Entry = new("Entry", Rectangle.Empty, new FangFearRib[]
    {
        // The physical copy above the first membrane shares this layout with the repeating course.
        new(0, 19, 8, 11, Flesh), new(21, 20, 22, 8, Rib),
        new(0, 38, 12, 8, Rib), new(21, 38, 22, 11, Flesh)
    });

    // One full layout period equals the physical shaft translation during recentering.
    private static readonly Chamber[] Chambers =
    {
        new(Switchback), new(Fork, OpenSegment: 0), new(Landing),
        new(Jaw, OpenSegment: 1), new(Fork, true, 3), new(Sieve),
        new(Heart, OpenSegment: 2), new(Switchback, true), new(Landing, true),
        new(Sieve, true, 3), new(Jaw, true), new(Heart, true, 1),
        new(Fork, OpenSegment: 3), new(Switchback, true), new(Entry, OpenSegment: 1)
    };

    internal static int RowTop(int physicalTileY)
        => physicalTileY - Mod(physicalTileY - FangPursuitRules.GateStartY, FangPursuitRules.GateSpacing);

    private static Chamber AtPhysicalRow(int rowTopY)
        => Chambers[Mod((rowTopY - FangPursuitRules.GateStartY) / FangPursuitRules.GateSpacing, Chambers.Length)];

    private static int Mod(int value, int divisor) => (value % divisor + divisor) % divisor;

    internal static string ChamberName(int rowTopY) => AtPhysicalRow(rowTopY).Layout.Name;

    internal static bool HasMembrane(int sequence, int segment)
        => Chambers[sequence % Chambers.Length].OpenSegment != segment;

    internal static FangFearTerrainTile TileAt(int localX, int physicalTileY)
    {
        if ((uint)localX >= FangPursuitRules.ShaftWidth) return Rib;
        int top = RowTop(physicalTileY);
        Chamber chamber = AtPhysicalRow(top);
        int x = chamber.Mirror ? FangPursuitRules.ShaftWidth - 1 - localX : localX;
        foreach (FangFearRib rib in chamber.Layout.Ribs)
            if (rib.Contains(x, physicalTileY - top)) return rib.Material;
        return FangFearTerrainTile.Air;
    }

    internal static Rectangle VentBounds(int rowTopY)
    {
        Chamber chamber = AtPhysicalRow(rowTopY);
        Rectangle vent = chamber.Layout.Vent;
        if (vent.IsEmpty) return vent;
        int x = chamber.Mirror ? FangPursuitRules.ShaftWidth - vent.Right : vent.X;
        return new((FangPursuitRules.ShaftLeft + x) * TileSize, (rowTopY + vent.Y) * TileSize,
            vent.Width * TileSize, vent.Height * TileSize);
    }

    internal static FangFearTerrainTile CourseTileAt(int localX, int tileY)
    {
        if ((uint)localX >= FangPursuitRules.ShaftWidth || tileY >= FangPursuitRules.TerminalFloorY) return Rib;
        if (tileY < FangPursuitRules.TerminalStartY) return TileAt(localX, tileY);

        int height = tileY - FangPursuitRules.TerminalStartY;
        int side = Math.Min(localX, FangPursuitRules.ShaftWidth - 1 - localX);
        if (side < 9 && height is >= 39 and < 43) return Rib;
        if (side < 6 && height is >= 26 and < 30) return Flesh;
        return FangFearTerrainTile.Air;
    }

    internal static Rectangle CourseVentBounds(int rowTopY)
        => rowTopY < FangPursuitRules.TerminalStartY ? VentBounds(rowTopY) : Rectangle.Empty;

    internal static FangFearVentPhase VentPhase(int rowTopY, long shiftPixels, int clock)
    {
        long logicalOffset = rowTopY - FangPursuitRules.GateStartY + shiftPixels / TileSize;
        int phase = Mod(clock % VentCycle + (int)(logicalOffset / FangPursuitRules.GateSpacing % 5) * 29, VentCycle);
        return phase < VentWarningAt ? FangFearVentPhase.Resting : phase < VentFiringAt ? FangFearVentPhase.Warning : FangFearVentPhase.Firing;
    }
}
