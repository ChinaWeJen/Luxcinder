#if !LUXCINDER_PRODUCTION
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ObjectData;

namespace Luxcinder.Content.World.Troy;

internal static class TroyLayout
{
    internal const int MarketFloor = 309, CisternFloor = 370, CourtFloor = 200;
    internal const int WellX = 904, GateX = 1000, GalleryY = 350, LiftX = 1136, LandingY = 286;
    internal const int CourtCentre = 1544;
    internal static readonly Point WestAnchor = new(207, 218), BridgeBell = new(239, 218);
    internal static readonly Point Hatch = new(WellX - 5, MarketFloor - 2);
    internal static readonly Point EastPin = new(GateX + 7, GalleryY - 2);
    internal static readonly Point Counterweight = new(LiftX - 24, 355);
    internal static readonly Point LowerCall = new(LiftX - 3, CisternFloor - 2);
    internal static readonly Point UpperCall = new(LiftX + 7, LandingY - 2);
    internal static readonly Point WestDoor = new(CourtCentre - 18, CourtFloor - 2);
    internal static readonly Point Chalice = new(CourtCentre, CourtFloor - 2);
    internal static readonly Point PrisonDoor = new(CourtCentre + 18, CourtFloor - 2);

    private static readonly Point[] Profile = [
        new(0,232), new(130,220), new(440,220), new(492,241), new(594,257),
        new(725,296), new(770,MarketFloor), new(1073,MarketFloor), new(1124,LandingY),
        new(1160,LandingY), new(1300,245), new(1415,CourtFloor), new(1682,CourtFloor),
        new(1775,220), new(1850,226)];

    internal static void Generate()
    {
        Main.spawnTileX = 214;
        Main.spawnTileY = 220;
        Main.worldSurface = 318;
        Main.rockLayer = 418;
        Main.dungeonX = 95;
        Main.dungeonY = 425;
        for (int x = 0; x < Main.maxTilesX; x++)
        {
            int floor = Surface(x);
            for (int y = floor; y < Main.maxTilesY; y++)
            {
                ushort stone = y == floor ? TileID.MarbleBlock : y < floor + 4 ? TileID.SandstoneBrick : TileID.Stone;
                if (y > floor + 8 && Math.Abs(y - floor - 19 - (int)(6 * Math.Sin(x * .039))) < 2)
                    stone = TileID.Granite;
                Solid(x, y, stone);
            }
        }
        SurfaceArchitecture();
        Cistern();
        Court();
        WorldGen.RangeFrame(166, 137, 1684, MarketFloor + 5);
        WorldGen.RangeFrame(805, 281, 1162, CisternFloor + 3);
        RestoreRoute();
    }

    internal static int Surface(int x)
    {
        for (int i = 1; i < Profile.Length; i++)
        {
            Point a = Profile[i-1], b = Profile[i];
            if (x <= b.X) return a.Y + (b.Y - a.Y) * (x - a.X) / (b.X - a.X);
        }
        return Profile[^1].Y;
    }

    internal static int AvenueDeck(int x) => Surface(x)-Math.Min(14,Math.Min((x-458)/2,(723-x)/2));

    private static void SurfaceArchitecture()
    {
        for (int x = 250; x < 432; x += 30)
        {
            // The bridge deck spans real voids between its load-bearing piers.
            for (int dx = 0; dx < 24; dx++)
            {
                int top = 227 + (int)(7 * Math.Pow((dx - 11.5) / 12, 2));
                for (int y = top; y < 251; y++) Air(x + dx, y);
            }
        }
        Station(WestAnchor);
        Station(BridgeBell);
        // The roof route descends in short drops; the open channel is continuous underneath.
        for (int x = 458; x < 723; x++)
        {
            int floor = Surface(x);
            int deck = AvenueDeck(x);
            if ((x - 458) % 52 < 48 && deck < floor) Solid(x, deck, TileID.Platforms);
            if (x > 535 && (x + 9) % 17 < 11) Solid(x, floor, TileID.GraniteBlock);
        }
        foreach (int x in MarketStalls)
            Furniture(x+3, Surface(x), ItemID.WorkBench);
    }

    internal static readonly int[] MarketStalls = [772, 812, 851, 878, 921, 951, 982];

    private static void Cistern()
    {
        for (int x = 845; x <= 1107; x++)
        {
            double arch = Math.Abs(((x - 845) % 46) - 23) / 23.0;
            int ceiling = 337 + (int)(9 * arch * arch);
            for (int y = ceiling - 2; y < CisternFloor; y++)
            {
                if (y < ceiling) { Solid(x, y, TileID.SandstoneBrick); continue; }
                Air(x,y);
                Wall(x, y, y < ceiling + 2 ? WallID.SmoothSandstone : WallID.GraniteBlock);
            }
            Solid(x, CisternFloor, TileID.StoneSlab);
            if ((x - 845) % 46 < 3) Column(x, CisternFloor, CisternFloor - ceiling, WallID.StoneSlab);
            Wall(x, 362, WallID.CopperPlating);
            Wall(x, 363, WallID.TinPlating);
        }
        Excavation(WellX-3, MarketFloor, 7, CisternFloor-MarketFloor, WallID.StoneSlab);
        for (int y = MarketFloor+1; y < CisternFloor; y++) Solid(WellX-1, y, TileID.Rope);
        for (int y = MarketFloor+8; y < CisternFloor-4; y += 9)
            for (int x = WellX+1; x <= WellX+3; x++) Solid(x, y, TileID.Platforms);

        // The shutter closes the entire lower passage. Its release pin is on the far side,
        // reached by climbing the western service gallery.
        for (int x = 969; x < 1020; x++) Solid(x, GalleryY, TileID.Platforms);
        for (int y = GalleryY-2; y < CisternFloor; y++) Solid(968, y, TileID.Rope);
        for (int x = GateX-1; x <= GateX+1; x++) Solid(x, GalleryY+1, TileID.IronBrick);
        WallBox(GateX+6, GalleryY-4, 4, 4, WallID.CopperPlating);
        for (int y = GalleryY+2; y < CisternFloor; y++) Wall(GateX, y, WallID.IronBrick);
        Furniture(872, CisternFloor, ItemID.Bed);
        Furniture(879, CisternFloor, ItemID.WorkBench);
        Furniture(884, CisternFloor, ItemID.WoodenChair);
        for (int y = GalleryY-5; y < CisternFloor; y += 9) Lamp(WellX+2, y);
        for (int y = MarketFloor+7; y < GalleryY-5; y += 9) Lamp(WellX+2, y);

        Excavation(1107, 342, 43, CisternFloor-342, WallID.StoneSlab);
        Excavation(LiftX-3, LandingY, 10, 342-LandingY, WallID.StoneSlab);
        for (int y = LandingY; y < CisternFloor; y++)
        {
            Wall(LiftX-3, y, WallID.TinPlating);
            Wall(LiftX+6, y, WallID.CopperPlating);
        }
        // A stepped maintenance walkway crosses the idle shaft even before the deck is repaired.
        for (int x = LiftX-10; x < LiftX+14; x++)
        {
            int rise = Math.Min(6, Math.Min(x-(LiftX-10), LiftX+13-x));
            Solid(x, LandingY-rise, TileID.Platforms);
            if (rise == 6) Wall(x, LandingY-rise-1, WallID.WoodenFence);
        }
        WallBox(Counterweight.X-1, 343, 3, 14, WallID.TinPlating);
        for (int x = 1103; x < 1119; x++) Solid(x, Counterweight.Y+2, TileID.Platforms);
        for (int y = Counterweight.Y+1; y < CisternFloor; y++) Solid(1102, y, TileID.Rope);
        foreach (int x in new[] { 1105, 1125, 1148 }) Lamp(x, 362);
        for (int y = LandingY+8; y < 343; y += 12) Lamp(LiftX+3, y);
        Station(Hatch);
        Station(EastPin);
        Station(Counterweight);
        Station(LowerCall);
        Station(UpperCall);
    }

    private static void Court()
    {
        Station(WestDoor); Station(Chalice); Station(PrisonDoor);
    }

    internal static void RestoreRoute()
    {
        // The hatch, east pin and counterweight latch in their own frame. Vanilla
        // saves them with this parent's subworld, even when exiting to the menu.
        bool open = IsSet(Hatch), gate = IsSet(EastPin), lift = IsSet(Counterweight);
        for (int x = WellX-3; x <= WellX+3; x++)
        {
            if (open && x == WellX-1) Solid(x,MarketFloor,TileID.Rope);
            else if (open) Air(x,MarketFloor);
            else Solid(x,MarketFloor,TileID.TinPlating);
        }
        for (int x = GateX-1; x <= GateX+1; x++)
        for (int y = GalleryY+2; y < CisternFloor; y++)
        {
            if (gate) Air(x,y);
            else Solid(x,y,TileID.IronBrick);
        }
        for (int x = LiftX-3; x <= LiftX+6; x++)
        {
            if (lift) Solid(x, LandingY, TileID.Platforms);
            else Air(x, LandingY);
            Solid(x,CisternFloor, lift ? TileID.CopperPlating : TileID.StoneSlab);
        }
        for (int x = LiftX-2; x <= LiftX+4; x++)
        {
            if (lift) Air(x, CisternFloor-1);
            else if (x > LiftX) Solid(x, CisternFloor-1, TileID.TinPlating);
        }
        WorldGen.RangeFrame(WellX-4, MarketFloor-1, WellX+5, MarketFloor+2);
        WorldGen.RangeFrame(GateX-2, GalleryY+1, GateX+3, CisternFloor+1);
        WorldGen.RangeFrame(LiftX-4, LandingY-1, LiftX+8, LandingY+2);
        WorldGen.RangeFrame(LiftX-4, CisternFloor-2, LiftX+8, CisternFloor+1);
    }

    internal static bool IsSet(Point p)
    {
        Tile tile = Main.tile[p.X,p.Y];
        return tile.HasTile && tile.TileType == ModContent.TileType<TroyMechanism>() && tile.TileFrameX == 18;
    }

    private static void Station(Point p)
    {
        Solid(p.X, p.Y, (ushort)ModContent.TileType<TroyMechanism>());
        Main.tile[p.X,p.Y].TileFrameX = 0;
        Main.tile[p.X,p.Y].TileFrameY = 0;
    }

    private static void Column(int x, int floor, int height, ushort wall)
    {
        WallBox(x-1, floor-height, 5, 2, wall);
        WallBox(x, floor-height+2, 3, height-4, wall);
        WallBox(x-1, floor-2, 5, 2, wall);
    }

    private static void Furniture(int left, int floor, int itemType)
    {
        Item item = new(itemType);
        var data = TileObjectData.GetTileData(item.createTile, item.placeStyle);
        WorldGen.PlaceObject(left+data.Origin.X, floor-data.Height+data.Origin.Y, item.createTile, true, item.placeStyle);
    }

    private static void Excavation(int x, int y, int width, int height, ushort wall)
    {
        for (int dx = x; dx < x+width; dx++)
        for (int dy = y; dy < y+height; dy++)
        {
            Air(dx,dy);
            Wall(dx,dy,wall);
        }
    }

    private static void Lamp(int x, int y) => WorldGen.PlaceTile(x, y, TileID.Torches, mute: true);
    private static void WallBox(int x, int y, int width, int height, ushort wall)
    {
        for (int dx = x; dx < x+width; dx++)
        for (int dy = y; dy < y+height; dy++) Wall(dx,dy,wall);
    }
    private static void Wall(int x, int y, ushort type) => Main.tile[x,y].WallType = type;
    private static void Air(int x, int y) => Main.tile[x,y].ClearTile();
    private static void Solid(int x, int y, ushort type)
    {
        Tile tile = Main.tile[x,y];
        tile.ClearTile();
        tile.HasTile = true;
        tile.TileType = type;
    }
}
#endif
