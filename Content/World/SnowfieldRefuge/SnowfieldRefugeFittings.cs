using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ObjectData;

namespace Luxcinder.Content.World.SnowfieldRefuge;

internal enum RefugeProp : byte
{
    Pipe0, Pipe1, Pipe2, Pipe3, Pipe4, Pipe5, Pipe6, Pipe7,
    Pipe8, Pipe9, Pipe10, Pipe11, Pipe12, Pipe13, Pipe14, Pipe15,
    Coupling, Rations, Bunk, Badge, Heater, Radiator, Workbench, Hatch, Lamp, Bench, Frost, ChimneyCap, GateHead,
    Flue, FlueHorizontal, FlueTopRight, FlueBottomLeft
}

internal static class SnowfieldRefugeFittings
{
    internal const int FrameSize = 18;
    internal const int StyleWidth = 5;
    internal const int StateHeight = 5;

    internal static readonly Point Switch = new(85, 36);
    private static readonly Point Fireplace = new(68, 37);
    private static readonly Point[] HeatedTorches =
        [new(39, 30), new(59, 32), new(76, 30), new(92, 31), new(66, 49), new(82, 49), new(106, 50)];

    internal static void Place(SnowfieldRefugeLayout site)
    {
        int upper = SnowfieldRefugeLayout.UpperFloor;
        int lower = SnowfieldRefugeLayout.LowerFloor;
        for (int y = site.Entrance - 1; y < upper; y++)
            SetTile(site.World(SnowfieldRefugeLayout.EntryRope, y), TileID.Rope);
        for (int y = upper - 1; y < lower; y++)
            SetTile(site.World(SnowfieldRefugeLayout.LowerRope, y), TileID.Rope);
        for (int y = site.Entrance + 12; y < SnowfieldRefugeLayout.VaultCeiling(SnowfieldRefugeLayout.EntryRope) - 2; y += 12)
            Platforms(30, 31, y);
        for (int step = 0; step < 4; step++)
            Platforms(34 + 3 * step, 36 + 3 * step, 35 - 3 * step);
        for (int y = 23; y <= 35; y++)
            SetTile(site.World(53, y), TileID.Rope);
        Platforms(97, 99, 43);
        Platforms(97, 99, 46);

        int bridgeLeft = site.BridgeLeft;
        int bridgeRight = site.BridgeRight;
        int deck = SnowfieldRefugeLayout.BridgeDeck;
        Platforms(bridgeLeft - 4, bridgeLeft - 3, deck + 3);
        Platforms(bridgeLeft - 2, bridgeLeft - 1, deck + 1);
        Platforms(bridgeLeft, bridgeRight, deck);
        Platforms(bridgeRight + 1, bridgeRight + 2, deck + 1);
        Platforms(bridgeRight + 3, bridgeRight + 4, deck + 3);

        for (int x = 23; x <= 25; x++)
        {
            Point step = site.World(x, site.Entrance - 1 + (25 - x));
            if (!site.BuildEntrySteps)
                break;
            Tile tile = Main.tile[step];
            tile.Slope = SlopeType.SlopeDownLeft;
        }

        // Narrow copper-plated runs remain visible behind furniture and leave the floor clear.
        WallRun(49, 32, 84, 32);
        WallRun(84, 32, 84, 37);
        WallRun(87, 32, 98, 32);
        WallRun(87, 32, 87, 37);
        WallRun(98, 38, 98, 41);
        WallRun(96, 41, 98, 41);
        WallRun(96, 41, 96, 48);
        WallRun(96, 48, 105, 48);
        WallRun(68, 32, 68, 36);
        WallRun(55, SnowfieldRefugeLayout.VaultCeiling(55), 56, 25, WallID.TinPlating);
        WallRun(55, 24, 69, 25, WallID.TinPlating);
        WallRun(68, 25, 69, 31, WallID.TinPlating);

        Furniture(32, upper, ItemID.BorealWoodClock);
        Furniture(36, upper, ItemID.BorealWoodTable);
        Furniture(40, upper, ItemID.BorealWoodChair);
        Furniture(43, upper, ItemID.BorealWoodBookcase);
        Furniture(49, upper, ItemID.BorealWoodBed);
        Furniture(55, upper, ItemID.BorealWoodBed);
        Furniture(68, upper, ItemID.Fireplace);
        Furniture(81, upper, ItemID.BorealWoodWorkBench);
        Furniture(88, upper, ItemID.IronAnvil);
        Furniture(73, lower, ItemID.Keg);
        Furniture(76, lower, ItemID.BorealWoodTable);
        Furniture(80, lower, ItemID.BorealWoodChair, 1);

        Painting(56, 34, ItemID.Holly);

        SetTile(site.World(Switch.X, Switch.Y), TileID.Switches);
        foreach (Point lamp in HeatedTorches)
            Torch(lamp, ItemID.Torch);
        Torch(new Point(33, 38), ItemID.IceTorch);
        Torch(new Point(45, 23), ItemID.IceTorch);
        Torch(new Point(bridgeLeft + 2, deck + 2), ItemID.IceTorch);
        Torch(SnowfieldRefugeLayout.EastLamp, ItemID.IceTorch);
        SetHeat(site.Origin, false);

        Point storage = site.World(69, lower - 1);
        Item chestStyle = new(ItemID.IceChest);
        int chest = WorldGen.PlaceChest(storage.X, storage.Y, (ushort)chestStyle.createTile, style: chestStyle.placeStyle);
        if (chest >= 0)
        {
            Main.chest[chest].item[0].SetDefaults(ItemID.Rope);
            Main.chest[chest].item[0].stack = 30;
            Main.chest[chest].item[1].SetDefaults(ItemID.Torch);
            Main.chest[chest].item[1].stack = 6;
        }

        void Platforms(int left, int right, int y)
        {
            Item platform = new(ItemID.BorealWoodPlatform);
            for (int x = left; x <= right; x++)
            {
                Point p = site.World(x, y);
                SetTile(p, TileID.Platforms);
                Main.tile[p].TileFrameY = (short)(FrameSize * platform.placeStyle);
            }
        }

        void Torch(Point local, int item)
        {
            Point p = site.World(local.X, local.Y);
            Item style = new(item);
            WorldGen.PlaceTile(p.X, p.Y, TileID.Torches, mute: true, style: style.placeStyle);
            Tile torch = Main.tile[p];
            if (item == ItemID.IceTorch && torch.HasTile && torch.TileType == TileID.Torches && torch.TileFrameX >= 66)
                Wiring.ToggleTorch(p.X, p.Y, torch, true);
        }

        void WallRun(int left, int top, int right, int bottom, ushort wall = WallID.CopperPlating)
        {
            for (int x = left; x <= right; x++)
            for (int y = top; y <= bottom; y++)
                if (site.GetCell(x, y) == RefugeCell.Room)
                    Main.tile[site.World(x, y)].WallType = wall;
        }

        void Furniture(int left, int floor, int item, int direction = -1)
        {
            Item style = new(item);
            TileObjectData data = TileObjectData.GetTileData(style.createTile, style.placeStyle);
            Point p = site.World(left + data.Origin.X, floor - data.Height + data.Origin.Y);
            WorldGen.PlaceObject(p.X, p.Y, style.createTile, mute: true, style: style.placeStyle, random: 0, direction: direction);
        }

        void Painting(int left, int top, int item)
        {
            Item style = new(item);
            TileObjectData data = TileObjectData.GetTileData(style.createTile, style.placeStyle);
            Point p = site.World(left + data.Origin.X, top + data.Origin.Y);
            WorldGen.PlaceObject(p.X, p.Y, style.createTile, mute: true, style: style.placeStyle, random: 0);
        }
    }

    internal static void SetHeat(Point origin, bool on)
    {
        foreach (Point lamp in HeatedTorches)
        {
            Point p = origin + lamp;
            Tile tile = Main.tile[p.X, p.Y];
            if (tile.HasTile && tile.TileType == TileID.Torches && (tile.TileFrameX < 66) != on)
                Wiring.ToggleTorch(p.X, p.Y, tile, on);
        }
        Point center = origin + Fireplace;
        Tile hearth = Main.tile[center.X, center.Y];
        if (hearth.HasTile && hearth.TileType == TileID.Fireplace)
            Wiring.ToggleFirePlace(center.X, center.Y, hearth, on, false);
    }

    private static void SetTile(Point p, ushort type)
    {
        Tile tile = Main.tile[p.X, p.Y];
        tile.ClearTile();
        tile.HasTile = true;
        tile.TileType = type;
    }
}
