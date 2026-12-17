using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ObjectData;

namespace Luxcinder.Content.World;

/// <summary>Places a sparse Building Studio asset at a mod-selected world origin.</summary>
public static class BuildingBlueprint
{
    /// <summary>Exports loaded content and real style-zero footprints for the editor.</summary>
    public static void ExportMaterials(Mod owner, string sourceRoot)
    {
        var entries = new List<object>();
        foreach (ModTile tile in owner.GetContent<ModTile>())
        {
            var layout = TileObjectData.GetTileData(tile.Type, 0);
            if (layout == null && Main.tileFrameImportant[tile.Type]) continue;
            Add(layout == null ? "tile" : "item", tile.FullName, tile.Texture, layout?.Width ?? 1, layout?.Height ?? 1);
        }
        foreach (ModWall wall in owner.GetContent<ModWall>())
            Add("wall", wall.FullName, wall.Texture, 1, 1);

        using var output = File.Create(Path.Combine(sourceRoot, "building-materials.json"));
        JsonSerializer.Serialize(output, entries, new JsonSerializerOptions { WriteIndented = true });

        void Add(string kind, string key, string texture, int w, int h)
        {
            if (!texture.StartsWith(owner.Name + "/", StringComparison.Ordinal)) return;
            string path = texture[(owner.Name.Length + 1)..] + ".png";
            if (File.Exists(Path.Combine(sourceRoot, path))) entries.Add(new { kind, key, path, w, h });
        }
    }

    // The mod controls capture and placement. The reference file is never read by world generation.
    public static void CapturePreview(string outputPath, Rectangle area, bool mirror = false)
    {
        var tiles = new Dictionary<string,string>();
        var walls = new Dictionary<string,string>();
        var liquids = new Dictionary<string,object[]>();
        var finishes = new Dictionary<string,object[]>();
        for (int y = 0; y < area.Height; y++)
            for (int x = 0; x < area.Width; x++)
            {
                Tile tile = Main.tile[area.X + (mirror ? area.Width - 1 - x : x), area.Y + y];
                string pos = $"{x},{y}";
                if (tile.HasTile && !Main.tileFrameImportant[tile.TileType])
                {
                    tiles[pos] = TileLoader.GetTile(tile.TileType)?.FullName ?? TileID.Search.GetName(tile.TileType);
                    int shape = tile.IsHalfBlock ? 5 : (int)tile.Slope;
                    if (mirror && shape is > 0 and < 5) shape = shape % 2 == 0 ? shape - 1 : shape + 1;
                    if (shape != 0) finishes[pos] = [shape, "-"];
                }
                if (tile.WallType != 0)
                    walls[pos] = WallLoader.GetWall(tile.WallType)?.FullName ?? WallID.Search.GetName(tile.WallType);
                if (tile.LiquidAmount > 0)
                    liquids[pos] = [tile.LiquidType switch
                    {
                        LiquidID.Lava => "Lava", LiquidID.Honey => "Honey", LiquidID.Shimmer => "Shimmer", _ => "Water"
                    }, tile.LiquidAmount];
            }
        using var output = File.Create(outputPath);
        JsonSerializer.Serialize(output, new { version = 1, width = area.Width, height = area.Height, tiles, walls, finishes, liquids });
    }

    public static void Apply(Mod owner, string asset, Point origin, bool mirror = false) =>
        Apply(owner, asset, origin, mirror, strict: false);

    internal static void Apply(Mod owner, string asset, Point origin, bool mirror, Func<Point, bool> preserveBlock) =>
        Apply(owner, asset, origin, mirror, strict: false, preserveBlock);

    internal static void ApplyStrict(Mod owner, string asset, Point origin, bool mirror) =>
        Apply(owner, asset, origin, mirror, strict: true);

    private static void Apply(Mod owner, string asset, Point origin, bool mirror, bool strict, Func<Point, bool> preserveBlock = null)
    {
        using var stream = owner.GetFileStream(asset, newFileStream: true);
        using var json = JsonDocument.Parse(stream);
        var document = json.RootElement;
        int width = document.GetProperty("width").GetInt32(), height = document.GetProperty("height").GetInt32();
        if (document.GetProperty("version").GetInt32() != 1 || width < 1 || height < 1 || (long)width * height > 1_000_000 ||
            !WorldGen.InWorld(origin.X, origin.Y, 1) || !WorldGen.InWorld(origin.X + width - 1, origin.Y + height - 1, 1))
            throw new InvalidDataException($"Invalid building bounds: {asset}");

        bool terrainOnly = document.TryGetProperty("terrainOnly", out var terrain) && terrain.GetBoolean();
        var protectedAreas = new List<Rectangle>();
        if (document.TryGetProperty("protectedAreas", out var areas))
            foreach (var area in areas.EnumerateArray())
            {
                var rect = new Rectangle(area[0].GetInt32(), area[1].GetInt32(), area[2].GetInt32(), area[3].GetInt32());
                if (rect.X < 0 || rect.Y < 0 || rect.Width <= 0 || rect.Height <= 0 ||
                    (long)rect.X + rect.Width > width || (long)rect.Y + rect.Height > height)
                    throw new InvalidDataException("Invalid protected building area.");
                protectedAreas.Add(rect);
            }
        if (terrainOnly && document.TryGetProperty("furniture", out var objectsInTerrain) && objectsInTerrain.GetArrayLength() != 0)
            throw new InvalidDataException("Terrain overlays cannot place furniture.");

        var editCells = new Dictionary<Point, CellEdit>();
        var furniture = new List<Furniture>();
        ReadCells("tiles", (c, v) =>
        {
            c.Block = v.ValueKind == JsonValueKind.Null ? -1 : TileType(v.GetString());
            if (c.Block >= 0 && Main.tileFrameImportant[c.Block.Value])
                throw new InvalidDataException("Use the furniture layer for framed objects.");
        });
        ReadCells("walls", (c, v) => c.Wall = v.ValueKind == JsonValueKind.Null ? 0 : WallType(v.GetString()));
        ReadCells("finishes", (c, v) =>
        {
            c.Shape = v[0].GetInt32();
            if (c.Shape is < -1 or > 5) throw new InvalidDataException("Invalid building slope.");
            string wall = v[1].GetString();
            if (wall != "-") c.Wall = wall == "None" ? 0 : WallType(wall);
        });
        ReadCells("liquids", (c, v) =>
        {
            c.Liquid = v[0].GetString() switch
            {
                "Water" => LiquidID.Water, "Lava" => LiquidID.Lava,
                "Honey" => LiquidID.Honey, "Shimmer" => LiquidID.Shimmer,
                _ => throw new InvalidDataException("Unknown building liquid.")
            };
            c.Amount = v[1].GetByte();
        });
        if (document.TryGetProperty("furniture", out var objects))
            foreach (var value in objects.EnumerateArray())
            {
                string key = value.GetProperty("key").GetString();
                bool modded = key.Contains('/');
                Item item = modded ? null : ContentSamples.ItemsByType[ItemID.Search.GetId(key)];
                int type = modded ? TileType(key) : item.createTile, style = item?.placeStyle ?? 0;
                var data = TileObjectData.GetTileData(type, style) ?? throw new InvalidDataException($"Missing footprint: {key}");
                int x = value.GetProperty("x").GetInt32(), floor = value.GetProperty("y").GetInt32();
                int facing = value.GetProperty("direction").GetInt32();
                if (x < 0 || (long)x + data.Width > width || floor < data.Height || floor > height || facing is not (1 or -1))
                    throw new InvalidDataException($"Invalid furniture bounds: {key}");
                var slots = new List<(int Item, int Stack)>();
                if (value.TryGetProperty("slots", out var stock))
                    foreach (var slot in stock.EnumerateArray())
                        slots.Add(slot.ValueKind == JsonValueKind.Null ? default : (ItemID.Search.GetId(slot[0].GetString()), slot[1].GetInt32()));
                var pool = new List<int>();
                if (value.TryGetProperty("lootPool", out var candidates))
                    foreach (var candidate in candidates.EnumerateArray()) pool.Add(ItemID.Search.GetId(candidate.GetString()));
                bool chest = TileID.Sets.BasicChest[type];
                if ((!chest && (slots.Count != 0 || pool.Count != 0)) || slots.Count > Chest.maxItems)
                    throw new InvalidDataException($"Invalid chest contents: {key}");
                foreach (var (id, stack) in slots)
                    if (id != 0 && (stack < 1 || stack > ContentSamples.ItemsByType[id].maxStack))
                        throw new InvalidDataException($"Invalid stack in {key}");
                furniture.Add(new(x, floor, type, style, facing, data, chest, slots, pool));
            }

        var skipped = new HashSet<Point>();
        foreach (var (point, edit) in editCells)
        {
            Point p = World(point.X, point.Y);
            Tile tile = Main.tile[p.X, p.Y];
            if (terrainOnly && (tile.RedWire || tile.BlueWire || tile.GreenWire || tile.YellowWire || tile.HasActuator ||
                tile.HasTile && Main.tileFrameImportant[tile.TileType] && !Main.tileCut[tile.TileType]))
            {
                // 地形覆盖层（terrainOnly）只改地形；个别保留格里有既有家具/电线时跳过该格，
                // 不再整张蓝图抛异常（否则 SunkenSanctum 这类蓝图会整层缺失）。
                skipped.Add(point);
                continue;
            }
            if (edit.Block is null) continue;
            // 可割植物/草（tileCut）不是受保护构件：TerrainAllows/IsImportant 都放行它们，
            // 这里也必须一致，否则整座废墟会被回滚并刷一条 InvalidDataException。
            if (tile.HasTile && Main.tileFrameImportant[tile.TileType] && !Main.tileCut[tile.TileType])
                throw new InvalidDataException($"Cell {point} contains framed furniture or a mechanism.");
        }
        if (skipped.Count > 0)
            owner.Logger.Warn($"[BuildingBlueprint] {asset}: skipped {skipped.Count} protected cells in terrain overlay.");
        foreach (var (point, edit) in editCells)
        {
            if (skipped.Contains(point)) continue;
            Point p = World(point.X, point.Y);
            Tile tile = Main.tile[p.X, p.Y];
            if (edit.Block is int block && (block >= 0 || preserveBlock?.Invoke(p) != true))
            {
                tile.ClearTile();
                if (block >= 0) { tile.HasTile = true; tile.TileType = (ushort)block; }
            }
            if (edit.Wall is int wall) { tile.WallType = (ushort)wall; tile.WallColor = 0; }
            if (edit.Shape >= 0 && tile.HasTile)
            {
                int slope = edit.Shape == 5 ? 0 : edit.Shape;
                if (mirror && slope > 0) slope = slope % 2 == 0 ? slope - 1 : slope + 1;
                tile.Slope = (SlopeType)slope;
                tile.IsHalfBlock = edit.Shape == 5;
            }
            if (edit.Liquid >= 0) { tile.LiquidType = edit.Liquid; tile.LiquidAmount = edit.Amount; }
        }
        foreach (var (point, edit) in editCells)
        {
            if (skipped.Contains(point)) continue;
            Point p = World(point.X, point.Y);
            if (edit.Block.HasValue || edit.Shape >= 0) WorldGen.SquareTileFrame(p.X, p.Y);
            if (edit.Wall.HasValue) WorldGen.SquareWallFrame(p.X, p.Y);
        }
        foreach (var f in furniture)
        {
            Point p = World(mirror ? f.X + f.Data.Width - 1 : f.X, f.Floor - f.Data.Height);
            if (f.Chest)
            {
                int index = WorldGen.PlaceChest(p.X + f.Data.Origin.X, p.Y + f.Data.Origin.Y, (ushort)f.Type, style:f.Style);
                if (index >= 0)
                {
                    Chest chest = Main.chest[index];
                    for (int slot = 0; slot < f.Slots.Count; slot++)
                    {
                        var (id, stack) = f.Slots[slot];
                        if (id != 0) chest.item[slot] = new Item(id, stack);
                    }
                    if (f.Pool.Count > 0)
                        for (int slot = 0; slot < Chest.maxItems; slot++)
                            if (chest.item[slot].IsAir)
                            {
                                var random = new Terraria.Utilities.UnifiedRandom(unchecked(Main.ActiveWorldFileData.Seed ^ (p.X * 73856093) ^ (p.Y * 19349663)));
                                chest.item[slot] = new Item(f.Pool[random.Next(f.Pool.Count)]);
                                break;
                            }
                }
                else PlacementFailed("chest", p);
            }
            else if (!WorldGen.PlaceObject(p.X + f.Data.Origin.X, p.Y + f.Data.Origin.Y, f.Type,
                         mute:true, style:f.Style, direction:mirror ? -f.Facing : f.Facing))
                PlacementFailed("furniture", p);
        }

        void PlacementFailed(string kind, Point position)
        {
            string message = $"Could not place building {kind} at {position} in {asset}.";
            if (strict) throw new InvalidDataException(message);
            owner.Logger.Warn(message);
        }

        Point World(int x, int y) => new(origin.X + (mirror ? width - 1 - x : x), origin.Y + y);
        void ReadCells(string channel, Action<CellEdit, JsonElement> read)
        {
            if (!document.TryGetProperty(channel, out var values)) return;
            foreach (var record in values.EnumerateObject())
            {
                string[] fields = record.Name.Split(',');
                if (fields.Length != 2 || !int.TryParse(fields[0], out int x) || !int.TryParse(fields[1], out int y) ||
                    (uint)x >= width || (uint)y >= height) throw new InvalidDataException($"Invalid building cell: {record.Name}");
                var point = new Point(x, y);
                if (protectedAreas.Any(area => area.Contains(point)))
                    throw new InvalidDataException($"Cell {point} is protected.");
                if (!editCells.TryGetValue(point, out var edit)) editCells.Add(point, edit = new CellEdit());
                read(edit, record.Value);
            }
        }
    }

    private static int TileType(string id) => id.Contains('/') ? ModContent.Find<ModTile>(id).Type : TileID.Search.GetId(id);
    private static int WallType(string id) => id.Contains('/') ? ModContent.Find<ModWall>(id).Type : WallID.Search.GetId(id);

    private sealed class CellEdit
    {
        internal int? Block, Wall;
        internal int Shape = -1, Liquid = -1;
        internal byte Amount;
    }

    private sealed record Furniture(int X, int Floor, int Type, int Style, int Facing, TileObjectData Data,
        bool Chest, List<(int Item, int Stack)> Slots, List<int> Pool);
}
