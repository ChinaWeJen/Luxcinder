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

    private static void SurfaceArchitecture()
    {
        Portal(207, 220, 21, WallID.MarbleBlock, WallID.CopperPlating);
        WallBox(206, 215, 3, 5, WallID.SandstoneBrick);
        BellFrame();
        for (int x = 250; x < 432; x += 30)
        {
            // The bridge deck spans real voids between its load-bearing piers.
            for (int dx = 0; dx < 24; dx++)
            {
                int top = 227 + (int)(7 * Math.Pow((dx - 11.5) / 12, 2));
                for (int y = top; y < 251; y++) Air(x + dx, y);
            }
            WallBox(x-2, 217, 3, 3, WallID.SandstoneBrick);
            Lamp(x-1, 217);
        }
        Station(WestAnchor);
        Station(BridgeBell);
        for (int x = 448; x < 715; x += 24)
        {
            int y = Surface(x);
            Column(x, y, x % 5 == 0 ? 8 : 16, WallID.MarbleBlock);
        }
        // The roof route descends in short drops; the open channel is continuous underneath.
        for (int x = 458; x < 723; x++)
        {
            int clearance = Math.Min(14, Math.Min((x - 458) / 2, (723 - x) / 2));
            int floor = Surface(x);
            if ((x - 458) % 52 < 48 && clearance > 0) Solid(x, floor - clearance, TileID.Platforms);
            if (x > 535 && (x + 9) % 17 < 11) Solid(x, floor, TileID.GraniteBlock);
        }
        foreach (int x in new[] { 772, 812, 851, 878, 921, 951, 982 })
        {
            int y = Surface(x);
            int tint = x % 3;
            WallBox(x, y-7, 1, 7, WallID.Planked);
            WallBox(x+11, y-7, 1, 7, WallID.Planked);
            for (int dx = -1; dx <= 12; dx++)
            {
                int roof = y - 7 - Math.Min(dx + 1, 12 - dx) / 3;
                WallBox(x+dx, roof, 1, 2, tint == 0 ? WallID.BlueDungeonSlab : WallID.RedBrick);
            }
            Furniture(x+3, y, ItemID.WorkBench);
        }
        // The inspection chimney and its copper riser repeat the refugee shelter's profile.
        WallBox(WellX-10, MarketFloor-5, 3, 5, WallID.GrayBrick);
        WallBox(WellX-11, MarketFloor-6, 5, 2, WallID.StoneSlab);
        WallBox(WellX+4, MarketFloor-5, 4, 5, WallID.SandstoneBrick);
        WallBox(WellX+4, MarketFloor-5, 1, 5, WallID.CopperPlating);
        for (int x = 1165; x < 1404; x += 34)
        {
            int y = Surface(x);
            Column(x, y, 11 + (x % 4) * 2, WallID.SmoothSandstone);
            WallBox(x, y-5, 2, 1, WallID.GoldBrick);
        }
    }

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
        WallBox(WellX-4, MarketFloor-3, 1, 5, WallID.CopperPlating);
        WallBox(WellX+3, MarketFloor-3, 1, 3, WallID.CopperPlating);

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
        foreach (int x in new[] { 858, 884, 913, 940, 967, 993, 1016, 1040, 1066, 1091 })
        {
            WallBox(x-1, 351, 3, 6, WallID.CopperPlating);
            Lamp(x, 354);
        }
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
        for (int x = WellX-6; x <= WellX+6; x++) Wall(x, MarketFloor-1, WallID.TinPlating);
        Station(Hatch);
        Station(EastPin);
        Station(Counterweight);
        Station(LowerCall);
        Station(UpperCall);
    }

    private static void Court()
    {
        for (int x = 1430; x < 1667; x += 39) Column(x, CourtFloor, 36, WallID.MarbleBlock);
        for (int x = CourtCentre-31; x <= CourtCentre+31; x++)
        {
            double ratio = (x - CourtCentre) / 32.0;
            int roof = (int)(CourtFloor - 40 - 19 * Math.Sqrt(1 - ratio * ratio));
            if (x - CourtCentre is < 8 or > 13) WallBox(x,roof,1,3,WallID.GoldBrick);
        }
        Portal(WestDoor.X, CourtFloor, 14, WallID.MarbleBlock, WallID.CopperPlating);
        Portal(PrisonDoor.X, CourtFloor, 14, WallID.GraniteBlock, WallID.BlueDungeonSlab);
        for (int x = PrisonDoor.X-2; x <= PrisonDoor.X+2; x += 2)
            WallBox(x, CourtFloor-9, 1, 5, WallID.TinPlating);
        for (int x = WestDoor.X; x <= PrisonDoor.X; x++)
            Wall(x, CourtFloor-1, x < CourtCentre ? WallID.TinPlating : WallID.GoldBrick);
        WallBox(CourtCentre-2, CourtFloor-2, 5, 2, WallID.CopperPlating);
        WallBox(CourtCentre-2, CourtFloor-5, 5, 1, WallID.GoldBrick);
        WallBox(CourtCentre, CourtFloor-4, 1, 3, WallID.GoldBrick);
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

    private static void BellFrame()
    {
        int x = BridgeBell.X, floor = 220;
        WallBox(x-2, floor-8, 1, 8, WallID.Planked);
        WallBox(x+2, floor-8, 1, 8, WallID.Planked);
        WallBox(x-3, floor-9, 7, 2, WallID.SandstoneBrick);
        WallBox(x, floor-7, 1, 2, WallID.TinPlating);
        WallBox(x-1, floor-5, 3, 2, WallID.CopperPlating);
        WallBox(x-2, floor-3, 5, 1, WallID.CopperPlating);
    }

    private static void Column(int x, int floor, int height, ushort wall)
    {
        WallBox(x-1, floor-height, 5, 2, wall);
        WallBox(x, floor-height+2, 3, height-4, wall);
        WallBox(x-1, floor-2, 5, 2, wall);
    }

    private static void Portal(int x, int floor, int height, ushort stone, ushort trim)
    {
        for (int side = -1; side <= 1; side += 2) Column(x+side*6-1, floor, height-4, stone);
        for (int dx = -7; dx <= 7; dx++)
        {
            int roof = floor-height+dx*dx/13;
            WallBox(x+dx, roof, 1, 2, trim);
        }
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
