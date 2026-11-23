using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ObjectData;
using Terraria.WorldBuilding;

namespace Luxcinder.Content.World.SnowfieldRefuge;

internal readonly record struct RefugeApproach(Point Door, Point Mouth, bool Surface)
{
    internal int Left => Math.Min(Door.X, Mouth.X + Math.Sign(Door.X - Mouth.X));
    internal int Right => Math.Max(Door.X, Mouth.X + Math.Sign(Door.X - Mouth.X));

    internal (int Roof, int Floor) Section(int x)
    {
        int distance = Math.Abs(x - Door.X), length = Math.Abs(Mouth.X - Door.X);
        // A flat lip lets a two-tile-wide player step from the untouched cave into a graded passage.
        int gradedLength = Math.Max(1, length - 2);
        double t = Math.Min(distance, gradedLength) / (double)gradedLength;
        double variation = Surface ? 0 : Math.Min(2, length * .055) * Math.Sin(Math.PI * t) * Math.Sin(2 * Math.PI * t);
        int floor = Door.Y + (int)Math.Round((Mouth.Y - Door.Y) * t + variation);
        int height = Surface ? 4 : 6 + (distance / 5 % 3);
        return (floor - height, floor);
    }

    internal Rectangle Bounds
    {
        get
        {
            int top = int.MaxValue, bottom = 0;
            for (int x = Left; x <= Right; x++)
            {
                var (roof, floor) = Section(x);
                top = Math.Min(top, roof - (Surface ? 0 : 1));
                bottom = Math.Max(bottom, floor + 1);
            }
            return new(Left, top, Right - Left + 1, bottom - top + 1);
        }
    }

    internal void Build()
    {
        for (int x = Left; x <= Right; x++)
        {
            var (roof, floor) = Section(x);
            for (int y = roof - (Surface ? 0 : 1); y <= floor + 1; y++)
            {
                Tile tile = Main.tile[x, y];
                tile.ClearEverything();
                if (y < roof || y >= floor)
                {
                    tile.HasTile = true;
                    tile.TileType = Surface && y == floor ? TileID.SnowBlock : TileID.IceBlock;
                }
                if (!Surface)
                    tile.WallType = WallID.IceUnsafe;
            }
        }
    }
}

internal sealed record ThirdThresholdRoom(ThirdThresholdPlan Plan, Point Origin, RefugeApproach Approach)
{
    internal Rectangle World(Rectangle rect) => new(rect.X + Origin.X, rect.Y + Origin.Y, rect.Width, rect.Height);

    internal void Reserve()
    {
        foreach (Rectangle span in Plan.Footprint)
            GenVars.structures.AddProtectedStructure(World(span), 2);
        GenVars.structures.AddProtectedStructure(Approach.Bounds, 2);
    }

    internal void Build(int platformStyle)
    {
        if (Approach.Surface)
        {
            // Remove intersecting pines at the trunk so no treetop hangs above a cut in the roof.
            foreach (var block in Plan.Blocks)
            {
                Point p = Origin + block.Position;
                ClearPine(p.X, p.Y);
            }
            for (int x = Approach.Left; x <= Approach.Right; x++)
            {
                var (roof, floor) = Approach.Section(x);
                for (int y = roof; y <= floor + 1; y++)
                    ClearPine(x, y);
            }
        }
        foreach (var block in Plan.Blocks)
        {
            Tile tile = Main.tile[Origin + block.Position];
            tile.ClearEverything();
            tile.WallType = block.Wall.Type;
            tile.WallColor = block.Wall.Paint;
            if (block.Tile.Type == 0)
                continue;
            tile.HasTile = true;
            tile.TileType = block.Tile.Type;
            tile.TileColor = block.Tile.Paint;
            tile.Slope = block.Tile.Slope;
            if (tile.TileType == TileID.Platforms)
                tile.TileFrameY = (short)(platformStyle * 18);
        }
        Approach.Build();
        Rectangle bounds = Rectangle.Union(World(Plan.Bounds), Approach.Bounds);
        WorldGen.RangeFrame(bounds.Left - 1, bounds.Top - 1, bounds.Right + 1, bounds.Bottom + 1);
    }

    private static void ClearPine(int x, int y)
    {
        Tile t = Main.tile[x, y];
        if (!t.HasTile || t.TileType != TileID.Trees)
            return;
        WorldGen.GetTreeBottom(x, y, out int rootX, out int groundY);
        if (Main.tile[rootX, groundY - 1].HasTile && Main.tile[rootX, groundY - 1].TileType == TileID.Trees)
            WorldGen.KillTile(rootX, groundY - 1, noItem: true);
    }

    internal void Furnish(Mod mod)
    {
        foreach (var fitting in Plan.Furniture)
        {
            var item = new Item(fitting.Item);
            var data = TileObjectData.GetTileData(item.createTile, item.placeStyle);
            Point topLeft = Origin + new Point(fitting.Left, fitting.Floor - data.Height);
            int x = topLeft.X + data.Origin.X, y = topLeft.Y + data.Origin.Y;
            if (item.createTile is TileID.Containers or TileID.Dressers)
            {
                int index = WorldGen.PlaceChest(x, y, (ushort)item.createTile, style: item.placeStyle);
                if (index < 0 && fitting.Item == ItemID.IceChest)
                {
                    // Adjacent blocks on the same plinth also support a chest if another mod changes its anchors.
                    for (int distance = 1; index < 0 && distance <= 4; distance++)
                    {
                        index = WorldGen.PlaceChest(x - distance, y, (ushort)item.createTile, style: item.placeStyle);
                        if (index < 0)
                            index = WorldGen.PlaceChest(x + distance, y, (ushort)item.createTile, style: item.placeStyle);
                    }
                }
                if (index < 0)
                {
                    mod.Logger.Warn($"[SnowfieldRefuge] Cannot place {item.Name} at {topLeft}.");
                    continue;
                }
                if (fitting.Item == ItemID.IceChest)
                {
                    Chest chest = Main.chest[index];
                    chest.name = Language.GetTextValue("Mods.Luxcinder.SnowfieldRefuge.RepairStock");
                    chest.item[0].SetDefaults(ItemID.IceBlock);
                    chest.item[0].stack = 48;
                    chest.item[1].SetDefaults(ItemID.SnowBlock);
                    chest.item[1].stack = 24;
                    chest.item[2].SetDefaults(ItemID.IceBrick);
                    chest.item[2].stack = 16;
                    chest.item[3].SetDefaults(ItemID.SnowBrick);
                    chest.item[3].stack = 8;
                }
            }
            else
            {
                WorldGen.PlaceObject(x, y, item.createTile, mute: true, style: item.placeStyle, random: 0, direction: fitting.Direction);
                Tile placed = Main.tile[topLeft];
                if (!placed.HasTile || placed.TileType != item.createTile)
                    mod.Logger.Warn($"[SnowfieldRefuge] Cannot place {item.Name} at {topLeft}.");
            }
        }

        // Frost collects under exposed natural ice, especially where the last rooms have lost their vault.
        foreach (var block in Plan.Blocks)
        {
            if (block.Tile.Type != TileID.IceBlock || block.Tile.Slope != SlopeType.Solid ||
                (block.Position.X * 7 + block.Position.Y) % (Plan.Landing.Y < 150 ? 11 : 5) != 0)
                continue;
            Point p = Origin + block.Position;
            if (Main.tile[p].HasTile && Main.tile[p].TileType == TileID.IceBlock &&
                !Main.tile[p.X, p.Y + 1].HasTile && !Main.tile[p.X, p.Y + 2].HasTile)
                WorldGen.PlaceTight(p.X, p.Y + 1);
        }
    }
}
