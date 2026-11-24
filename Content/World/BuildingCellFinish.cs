using System.IO;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.World;

// Local coordinates in the editable rectangle. -1 leaves a channel to its original generator.
internal readonly record struct BuildingCellFinish(int Shape, int Wall, int Liquid = -1, byte Amount = 0, int Block = -1)
{
    internal static Dictionary<Point, BuildingCellFinish> Read(Mod mod, string asset, string section)
    {
        var cells = new Dictionary<Point, BuildingCellFinish>();
        using var reader = new StreamReader(mod.GetFileStream(asset, newFileStream: true));
        while (reader.ReadLine() is { } row && row.StartsWith('#'))
        {
            if (row.StartsWith("#liquid ", StringComparison.Ordinal) || row.StartsWith("#tile ", StringComparison.Ordinal))
            {
                var parts = row.Split(' ');
                if (parts[1] != section) continue;
                Point point = new(int.Parse(parts[2]), int.Parse(parts[3]));
                var previous = cells.TryGetValue(point, out var existing) ? existing : new BuildingCellFinish(-1, -1);
                cells[point] = parts[0] == "#tile"
                    ? previous with { Block = ResolveTile(parts[4]) }
                    : previous with { Liquid = ParseLiquid(parts[4]), Amount = byte.Parse(parts[5]) };
                continue;
            }
            if (!row.StartsWith("#finish ", StringComparison.Ordinal)) continue;
            var f = row.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (f.Length != 6) throw new InvalidDataException(row);
            if (f[1] != section) continue;
            int shape = int.Parse(f[4]);
            int wall = f[5] switch { "-" => -1, "None" => WallID.None, _ => f[5].Contains('/') ? ModContent.Find<ModWall>(f[5]).Type : WallID.Search.GetId(f[5]) };
            if (shape is < -1 or > 5 || (wall < 0 && f[5] != "-")) throw new InvalidDataException(row);
            Point position = new(int.Parse(f[2]), int.Parse(f[3]));
            cells[position] = cells.TryGetValue(position, out var edit)
                ? edit with { Shape = shape, Wall = wall } : new(shape, wall);
        }
        return cells;
    }

    private static int ResolveTile(string name) => ModContent.Find<ModTile>(name).Type;

    private static int ParseLiquid(string name) => name switch
    {
        "Water" => LiquidID.Water, "Lava" => LiquidID.Lava,
        "Honey" => LiquidID.Honey, "Shimmer" => LiquidID.Shimmer,
        _ => throw new InvalidDataException($"Unknown building liquid: {name}")
    };

    internal void Apply(Tile tile, bool mirror = false)
    {
        if (Block >= 0)
        {
            tile.ClearTile();
            tile.HasTile = true;
            tile.TileType = (ushort)Block;
        }
        if (Liquid >= 0)
        {
            tile.LiquidType = Liquid;
            tile.LiquidAmount = Amount;
        }
        if (Wall >= 0) { tile.WallType = (ushort)Wall; tile.WallColor = 0; }
        if (Shape < 0 || !tile.HasTile) return;
        int slope = Shape == 5 ? 0 : Shape;
        if (mirror && slope > 0) slope = slope % 2 == 0 ? slope-1 : slope+1;
        tile.IsHalfBlock = Shape == 5;
        tile.Slope = (SlopeType)slope;
    }
}
