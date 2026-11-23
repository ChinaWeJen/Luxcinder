using System;
using Microsoft.Xna.Framework;

namespace Luxcinder.Content.World.SnowfieldRefuge;

internal enum RefugeCell : byte { Keep, OpenSky, Room, Cave, Brick, Slab, Ice, Gate }

internal readonly record struct RefugeCaveMouth(int X, int Floor)
{
    internal bool Found => Floor != 0;
}

internal readonly record struct SnowfieldRefugeLayout(Point Origin, int Entrance, int Chimney,
    RefugeCaveMouth West, RefugeCaveMouth East, bool WetWestShoulder = false, bool BuildEntrySteps = true)
{
    internal const int Width = 140;
    internal const int Height = 60;
    internal const int UpperFloor = 39;
    internal const int LowerFloor = 54;
    internal const int EntryRope = 29;
    internal const int LowerRope = 94;
    internal const int ChimneyX = 55;
    internal const int BridgeDeck = LowerFloor - 5;
    internal const int EastLandingEnd = 121;

    internal static readonly Rectangle Coupling = new(84, 33, 4, 1);
    internal static readonly Rectangle Gate = new(110, 47, 3, 7);
    internal static readonly Point EastLamp = new(119, 49);

    internal bool ShortBridge => WetWestShoulder || West.Floor <= LowerFloor - 5;
    internal int BridgeLeft => ShortBridge ? 49 : 34;
    internal int BridgeRight => ShortBridge ? 58 : 55;

    private int Left => West.X + 1;
    private int Right => East.X;
    internal Rectangle Bounds
    {
        get
        {
            int top = Math.Min(0, Math.Min(Entrance - 1, Chimney - 3));
            return new(Origin.X + Left, Origin.Y + top, Right - Left,
                Math.Max(Height, Math.Max(West.Floor, East.Floor) + 2) - top);
        }
    }

    internal Rectangle World(Rectangle local) => new(Origin.X + local.X, Origin.Y + local.Y, local.Width, local.Height);
    internal Point World(int x, int y) => new(Origin.X + x, Origin.Y + y);

    internal static int VaultCeiling(int x)
    {
        double distance = (x - 62.0) / 39;
        return 37 - (int)Math.Round(28 * Math.Sqrt(Math.Max(0, 1 - distance * distance)));
    }

    private static int GalleryCeiling(int x)
    {
        double distance = (x - 85.0) / 28;
        return LowerFloor - 5 - (int)Math.Round(4 * Math.Sqrt(Math.Max(0, 1 - distance * distance)));
    }

    internal RefugeCell GetCell(int x, int y)
    {
        if (BuildEntrySteps && x is >= 23 and <= 25 && y >= Entrance - 1 + (25 - x) && y <= Entrance + 4)
            return RefugeCell.Slab;
        if (x is >= 26 and < 33 && y >= Entrance - 1 && y < VaultCeiling(x))
        {
            if (x is 26 or 32)
                return RefugeCell.Brick;
            return y < Entrance + 2 ? RefugeCell.OpenSky : RefugeCell.Room;
        }
        if (x is >= 53 and <= 57 && y == Chimney - 3 ||
            x is >= 54 and < 57 && y >= Chimney - 2 && y < VaultCeiling(x))
            return RefugeCell.Brick;

        if (Gate.Contains(x, y))
            return RefugeCell.Gate;

        if (x is >= 46 and <= 52 && y == 23)
            return x is >= 48 and <= 50 ? RefugeCell.Slab : RefugeCell.Brick;
        if (x is 46 or 52 && y == 24)
            return RefugeCell.Brick;
        if (x is >= 87 and <= 89 && y == VaultCeiling(x))
            return RefugeCell.Brick;

        if (x is >= 24 and <= 100 && y >= VaultCeiling(x) && y < UpperFloor)
            return RefugeCell.Room;
        if (x is >= 92 and < 97 && y >= UpperFloor && y < LowerFloor ||
            x is >= 97 and < 100 && y is >= 41 and < 47 ||
            x is >= 60 and < 110 && y >= GalleryCeiling(x) && y < LowerFloor)
            return RefugeCell.Room;

        if (x is >= 22 and <= 102 && y is UpperFloor or UpperFloor + 1)
            return y == UpperFloor ? RefugeCell.Slab : RefugeCell.Brick;
        if (x is >= 22 and < 60 && y is UpperFloor + 2 or UpperFloor + 3)
            return RefugeCell.Ice;
        if (x is >= 60 and <= 112 && y == LowerFloor)
            return RefugeCell.Slab;
        if (x >= Gate.Right && x <= EastLandingEnd && y is >= 43 and < 56)
            return EastLandingAt(x, y);

        if (x < 60 || x >= Gate.Right)
        {
            RefugeCell cave = ApproachAt(x, y);
            if (cave != RefugeCell.Keep)
                return cave;
        }

        if (x is >= 22 and <= 102 && y >= VaultCeiling(Math.Clamp(x, 24, 100)) - 3 && y < 41 ||
            x is >= 90 and < 102 && y is >= 41 and < 45 ||
            x is >= 58 and < 113 && y >= Math.Min(GalleryCeiling(x) - 2, 46) && y < 56)
            return RefugeCell.Brick;

        return RefugeCell.Keep;
    }

    private static RefugeCell EastLandingAt(int x, int y)
    {
        int ceiling = x is >= 117 and <= 119 ? 45 : x == 120 ? 50 : 47;
        if (y >= ceiling && y < LowerFloor)
            return x <= 116 ? RefugeCell.Room : RefugeCell.Cave;
        if (y == LowerFloor && x <= 118)
            return RefugeCell.Slab;
        return RefugeCell.Ice;
    }

    private RefugeCell ApproachAt(int x, int y)
    {
        bool west = x < 60;
        int join = west ? BridgeLeft - 4 : EastLandingEnd;
        int distance = Math.Max(0, west ? join - x : x - join);
        int run = west ? join - Left : Right - join - 1;
        int landing = west ? West.Floor : East.Floor;
        int floor = LowerFloor + (int)Math.Round((landing - LowerFloor) * distance / (double)run);
        if (west)
            floor = Math.Max(UpperFloor + 8 - Math.Max(0, 22 - x), floor);
        bool nearBridge = west && x >= join;
        int height = nearBridge ? 9 : 7 + (distance / 6 % 3);
        int ceiling = floor - height;
        if (west && x >= 22)
        {
            ceiling = Math.Max(UpperFloor + 4, ceiling);
            floor = Math.Max(ceiling + 4, floor);
        }
        if (y >= ceiling && y < floor)
            return RefugeCell.Cave;
        if (nearBridge && y == floor)
            return RefugeCell.Slab;
        return y >= ceiling - 2 && y < floor + 2 ? RefugeCell.Ice : RefugeCell.Keep;
    }
}
