using System;
using System.Collections.Generic;
using System.IO;
using ReLogic.Reflection;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.World.ShimmerSluice;

internal sealed class ShimmerSluicePlan(int width, int height)
{
    internal const int Left = 8;
    internal const int Top = 5;
    internal int Right => Left + width - 1;
    internal int Bottom => Top + height - 1;
    private const string Asset = "Content/World/ShimmerSluice/CrescentWheelHall.plan";

    internal readonly record struct Material(ushort Id, byte Paint);
    internal readonly record struct Cell(Material Tile, Material Wall, char Shape);
    internal readonly record struct Column(int Top, int Bottom);
    internal Dictionary<Point, BuildingCellFinish> Finishes { get; private set; }
    private readonly Cell[,] _cells = new Cell[width, height];
    private readonly Column[] _columns = new Column[width];
    internal Cell At(int x, int y) => _cells[x - Left, y - Top];
    internal Column Span(int x) => _columns[x - Left];

    internal static ShimmerSluicePlan Read(Mod mod)
    {
        using var reader = new StreamReader(mod.GetFileStream(Asset, false));
        string line;
        do line = reader.ReadLine(); while (line != null && line.StartsWith('#'));
        string[] dims = line?.Split(' ') ?? [];
        if (dims.Length != 4 || dims[0] != Left.ToString() || dims[1] != Top.ToString() ||
            !int.TryParse(dims[2], out int width) || !int.TryParse(dims[3], out int height) ||
            width < 132 || height < 63 || (long)width * height > 1000000 || reader.ReadLine() != "[tile palette]")
            throw new InvalidDataException($"Invalid dimensions or tile palette in {Asset}.");

        var tiles = ReadPalette(reader, TileID.Search, "[wall palette]");
        var walls = ReadPalette(reader, WallID.Search, "[tiles]");
        var plan = new ShimmerSluicePlan(width, height) { Finishes = BuildingCellFinish.Read(mod, Asset, "wheel") };
        string[] foreground = plan.ReadRows(reader);
        if (reader.ReadLine() != "[walls]") throw new InvalidDataException($"Missing wall rows in {Asset}.");
        string[] background = plan.ReadRows(reader);
        for (int x = 0; x < width; x++)
        {
            int top = height, bottom = -1;
            for (int y = 0; y < height; y++)
            {
                char shape = foreground[y][x], wall = background[y][x];
                if ((shape == ' ') != (wall == ' ')) throw new InvalidDataException($"Mismatched footprint at {x}, {y}.");
                if (shape == ' ') continue;
                if (bottom >= 0 && bottom != y - 1) throw new InvalidDataException($"Noncontiguous footprint at {x}, {y}.");
                top = Math.Min(top, y);
                bottom = y;
                plan._cells[x, y] = new(tiles[shape], walls[wall], shape);
            }
            if (bottom < top) throw new InvalidDataException($"Empty column {x} in {Asset}.");
            plan._columns[x] = new(top + Top, bottom + Top);
        }
        return plan;
    }

    private static Dictionary<char, Material> ReadPalette(StreamReader reader, IdDictionary ids, string nextSection)
    {
        var result = new Dictionary<char, Material> { ['.'] = default };
        while (reader.ReadLine() is { } line)
        {
            if (line == nextSection) return result;
            string[] fields = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (fields.Length is < 2 or > 3 || fields[0].Length != 1)
                throw new InvalidDataException($"Invalid palette entry in {Asset}: {line}");
            result.Add(fields[0][0], new(checked((ushort)ids.GetId(fields[1])),
                fields.Length == 3 ? checked((byte)PaintID.Search.GetId(fields[2])) : (byte)0));
        }
        throw new InvalidDataException($"Missing section {nextSection} in {Asset}.");
    }

    private string[] ReadRows(StreamReader reader)
    {
        var rows = new string[height];
        for (int i = 0; i < height; i++)
        {
            string line = reader.ReadLine() ?? throw new EndOfStreamException(Asset);
            if (line.Length > width) throw new InvalidDataException($"Row {i} is too wide in {Asset}.");
            rows[i] = line.PadRight(width);
        }
        return rows;
    }
}
