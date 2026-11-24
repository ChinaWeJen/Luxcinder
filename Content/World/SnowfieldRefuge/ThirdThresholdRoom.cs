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
        Point mouth = Approach.Mouth;
        OlympusRange.OlympusRangeWorldGen.RegisterExclusion(new(mouth.X - 6, mouth.Y - 8, 13, 12), "Snowfield Refuge entrance");
        foreach (Rectangle span in Plan.Footprint)
            Protect(World(span));
        Protect(Approach.Bounds);

        static void Protect(Rectangle area)
        {
            GenVars.structures.AddProtectedStructure(area, 2);
            area.Inflate(2, 2);
            OlympusRange.OlympusRangeWorldGen.RegisterExclusion(area, "Snowfield Refuge");
        }
    }

    internal void Build(int platformStyle)
    {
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
        foreach (var (cell, finish) in Plan.Finishes)
            finish.Apply(Main.tile[Origin + Plan.Bounds.Location + cell]);
        Approach.Build();
        foreach (Rectangle span in Plan.Footprint.Select(World).Append(Approach.Bounds))
            WorldGen.RangeFrame(span.Left - 1, span.Top - 1, span.Right, span.Bottom);
    }

    internal void Furnish(Mod mod, List<Chest> containers)
    {
        foreach (var fitting in Plan.Furniture)
        {
            if (fitting.Item < 0)
            {
                BuildingModFurniture.Place(fitting.Item, Origin + new Point(fitting.Left, fitting.Floor), fitting.Direction);
                continue;
            }
            var item = new Item(fitting.Item);
            var data = TileObjectData.GetTileData(item.createTile, item.placeStyle);
            Point topLeft = Origin + new Point(fitting.Left, fitting.Floor - data.Height);
            int x = topLeft.X + data.Origin.X, y = topLeft.Y + data.Origin.Y;
            if (fitting.IsContainer)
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
                Chest chest = Main.chest[index];
                containers.Add(chest);
                if (fitting.StockName != null)
                {
                    if (fitting.StockName != "-") chest.name = Language.GetTextValue($"Mods.Luxcinder.SnowfieldRefuge.{fitting.StockName}");
                    BuildingChest.Fill(chest, fitting.Stock);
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
