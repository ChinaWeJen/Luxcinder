using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using ReLogic.Reflection;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.World.SnowfieldRefuge;

// The five pieces share the section drawing's datum. Each warehouse can slide horizontally to meet native ice caves.
internal sealed class ThirdThresholdPlan
{
    private const string Asset = "Content/World/SnowfieldRefuge/ThirdThreshold.plan";
    internal readonly record struct Finish(ushort Type, byte Paint, SlopeType Slope);
    internal readonly record struct Block(Point Position, Finish Tile, Finish Wall);
    internal readonly record struct Fitting(int Item, int Left, int Floor, int Direction);

    internal string Name { get; }
    internal Rectangle Bounds { get; }
    internal Point Landing { get; }
    internal int Outward { get; }
    internal List<Block> Blocks { get; } = [];
    internal List<Rectangle> Footprint { get; } = [];
    internal List<Fitting> Furniture { get; } = [];

    private ThirdThresholdPlan(string[] header)
    {
        Name = header[1];
        Bounds = new(int.Parse(header[2]), int.Parse(header[3]), int.Parse(header[4]), int.Parse(header[5]));
        Landing = new(int.Parse(header[6]), int.Parse(header[7]));
        Outward = int.Parse(header[8]);
    }

    internal static List<ThirdThresholdPlan> Read(Mod mod)
    {
        using var reader = new StreamReader(mod.GetFileStream(Asset, false));
        string line;
        do
            line = reader.ReadLine();
        while (line != null && line.StartsWith('#'));
        Require(line, "[tile palette]");
        var tiles = ReadPalette(reader, TileID.Search, out line);
        Require(line, "[wall palette]");
        var walls = ReadPalette(reader, WallID.Search, out line);
        var rooms = new List<ThirdThresholdPlan>();
        while (line != null)
        {
            string[] header = line.Split(' ');
            if (header.Length != 9 || header[0] != "[room]")
                throw new InvalidDataException(line);
            var room = new ThirdThresholdPlan(header);
            string[] front = room.ReadRows(reader, "[tiles]");
            string[] back = room.ReadRows(reader, "[walls]");
            room.ReadCells(front, back, tiles, walls);
            Require(reader.ReadLine(), "[furniture]");
            while ((line = reader.ReadLine()) != "[end]")
            {
                string[] fields = line?.Split(' ');
                if (fields?.Length != 4)
                    throw new InvalidDataException($"Invalid furniture in {room.Name}.");
                room.Furniture.Add(new(ItemID.Search.GetId(fields[0]), int.Parse(fields[1]), int.Parse(fields[2]), int.Parse(fields[3])));
            }
            rooms.Add(room);
            line = reader.ReadLine();
        }
        return rooms;
    }

    private static Dictionary<char, Finish> ReadPalette(StreamReader reader, IdDictionary ids, out string line)
    {
        var palette = new Dictionary<char, Finish> { ['.'] = default };
        while ((line = reader.ReadLine()) != null && !line.StartsWith('['))
        {
            string[] fields = line.Split(' ');
            SlopeType slope = fields.Length == 3 ? SlopeType.Solid : fields[3] switch
            {
                "0" => SlopeType.Solid,
                "1" => SlopeType.SlopeDownLeft,
                "2" => SlopeType.SlopeDownRight,
                "3" => SlopeType.SlopeUpLeft,
                "4" => SlopeType.SlopeUpRight,
                _ => throw new InvalidDataException(line)
            };
            palette.Add(fields[0][0], new(checked((ushort)ids.GetId(fields[1])),
                fields[2] == "-" ? (byte)0 : checked((byte)PaintID.Search.GetId(fields[2])), slope));
        }
        return palette;
    }

    private string[] ReadRows(StreamReader reader, string section)
    {
        Require(reader.ReadLine(), section);
        var rows = new string[Bounds.Height];
        for (int y = 0; y < rows.Length; y++)
        {
            string row = reader.ReadLine() ?? throw new EndOfStreamException(Asset);
            if (row.Length > Bounds.Width)
                throw new InvalidDataException($"Wide row {y} in {Name}.");
            rows[y] = row.PadRight(Bounds.Width);
        }
        return rows;
    }

    private void ReadCells(string[] front, string[] back, Dictionary<char, Finish> tiles, Dictionary<char, Finish> walls)
    {
        var lastRun = new Dictionary<(int Left, int Width), int>();
        for (int y = 0; y < Bounds.Height; y++)
        {
            int x = 0;
            while (x < Bounds.Width)
            {
                if (front[y][x] == ' ')
                { x++; continue; }
                int start = x;
                while (x < Bounds.Width && front[y][x] != ' ')
                {
                    Blocks.Add(new(new(Bounds.X + x, Bounds.Y + y), tiles[front[y][x]], walls[back[y][x]]));
                    x++;
                }
                var key = (start, x - start);
                if (lastRun.TryGetValue(key, out int index) && Footprint[index].Bottom == Bounds.Y + y)
                {
                    Rectangle longer = Footprint[index];
                    longer.Height++;
                    Footprint[index] = longer;
                }
                else
                {
                    lastRun[key] = Footprint.Count;
                    Footprint.Add(new Rectangle(Bounds.X + start, Bounds.Y + y, x - start, 1));
                }
            }
        }
    }

    private static void Require(string actual, string expected)
    {
        if (actual != expected)
            throw new InvalidDataException($"Expected {expected} in {Asset}.");
    }
}