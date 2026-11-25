using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;
using Terraria.DataStructures;
using Terraria.ModLoader;
using Terraria.Utilities;
using Terraria.WorldBuilding;

namespace Luxcinder.Content.World;

internal static class CustomRuinWorldGen
{
    private const string Manifest = "Content/World/CustomRuins.json";
    private const int Padding = 3;
    private const int CandidateLimit = 256;

    internal static void Build(Mod mod, int seed)
    {
        if (!mod.FileExists(Manifest)) return;
        using var stream = mod.GetFileStream(Manifest);
        using var manifest = JsonDocument.Parse(stream);
        if (manifest.RootElement.GetProperty("version").GetInt32() != 1)
            throw new InvalidDataException("Unsupported custom ruin manifest version.");
        foreach (var entry in manifest.RootElement.GetProperty("ruins").EnumerateObject().OrderBy(entry => entry.Name, StringComparer.Ordinal))
        {
            try
            {
                if (entry.Value.GetProperty("enabled").GetBoolean()) BuildRuin(mod, seed, entry.Name, entry.Value);
            }
            catch (Exception ex)
            {
                mod.Logger.Warn($"[CustomRuins] Skipped {entry.Name} for seed {seed}.", ex);
            }
        }
    }

    private static void BuildRuin(Mod mod, int seed, string id, JsonElement rule)
    {
        if (!Regex.IsMatch(id, @"\Abuilding/[A-Za-z][A-Za-z0-9_-]*\z", RegexOptions.CultureInvariant))
            throw new InvalidDataException("Invalid ruin ID.");
        string asset = $"Content/Buildings/{id["building/".Length..]}.luxbuilding";
        using var stream = mod.GetFileStream(asset, newFileStream: true);
        using var blueprint = JsonDocument.Parse(stream);
        var doc = blueprint.RootElement;
        int width = doc.GetProperty("width").GetInt32(), height = doc.GetProperty("height").GetInt32();
        if (width < 1 || height < 1 || (long)width * height > 1_000_000 ||
            doc.TryGetProperty("overlay", out var overlay) && overlay.GetBoolean())
            throw new InvalidDataException("Invalid standalone ruin blueprint.");
        if (!new[] { "tiles", "walls", "finishes", "liquids", "furniture" }.Any(key =>
                doc.TryGetProperty(key, out var channel) && (channel.ValueKind == JsonValueKind.Object
                    ? channel.EnumerateObject().Any() : channel.GetArrayLength() > 0)))
            throw new InvalidDataException("The ruin blueprint is empty.");

        string mode = Choice("mode", "region", "preferred", "fixed");
        bool surface = Choice("terrain", "surface", "underground") == "surface";
        string depth = Choice("depth", "underground", "cavern");
        string mirrorMode = Choice("mirror", "normal", "mirrored", "random");
        int count = Number("count", 1, 12), spacing = Number("spacing", 0, 2000);
        int radius = Number("radius", 0, 250);
        int x = Scale(Number("x", 0, 100), Main.maxTilesX), y = Scale(Number("y", 0, 100), Main.maxTilesY);
        int left = Scale(Number("left", 0, 100), Main.maxTilesX), right = Scale(Number("right", 0, 100), Main.maxTilesX);
        if (left > right || mode == "fixed" && count != 1) throw new InvalidDataException("Invalid ruin placement range or count.");
        int top = (int)(depth == "cavern" ? Main.rockLayer : Main.worldSurface) + 1;
        int bottom = depth == "cavern" ? Main.UnderworldLayer - 16 : (int)Main.rockLayer;
        var random = new UnifiedRandom(id.Aggregate(seed, (hash, c) => unchecked(hash * 31 + c)));
        var placed = new List<Point>();
        var rejected = new Dictionary<string, int>();
        var important = new HashSet<Point>(TileEntity.ByPosition.Keys.Select(p => new Point(p.X, p.Y)));
        foreach (var chest in Main.chest)
            if (chest != null) important.Add(new(chest.x, chest.y));
        foreach (var sign in Main.sign)
            if (sign != null) important.Add(new(sign.x, sign.y));

        var seen = new HashSet<Point>();
        foreach (Point target in Candidates())
        {
            int? floor = surface ? FinalStructurePlacement.SurfaceAt(target.X) : target.Y;
            if (floor == null) { Reject("no surface"); continue; }
            Point anchor = new(target.X, floor.Value);
            if (!seen.Add(anchor)) continue;
            var area = new Rectangle(anchor.X - width / 2, anchor.Y - height, width, height);
            var padded = area;
            padded.Inflate(Padding, Padding);
            if (!WorldGen.InWorld(padded.Left, padded.Top, 1) || !WorldGen.InWorld(padded.Right - 1, padded.Bottom - 1, 1) ||
                !surface && (area.Top < top || area.Bottom > bottom))
            { Reject("outside world or depth range"); continue; }
            if (placed.Any(p => DistanceSquared(p, anchor) < (long)spacing * spacing))
            { Reject("minimum spacing"); continue; }
            var spawn = new Rectangle(Main.spawnTileX - 65, 0, 131, Main.spawnTileY + 55);
            if (padded.Intersects(spawn) || padded.Intersects(GenVars.UndergroundDesertLocation) ||
                important.Any(p => padded.Contains(p)) || !FinalStructurePlacement.AreUnreserved([area], Padding))
            { Reject("protected structure"); continue; }
            if (!TerrainAllows(area, surface))
            { Reject("terrain or protected tiles"); continue; }

            bool mirror = mirrorMode == "mirrored" || mirrorMode == "random" && random.Next(2) == 0;
            if (!FinalStructurePlacement.TryBuild(mod, id, [area], () =>
                BuildingBlueprint.ApplyStrict(mod, asset, area.Location, mirror)))
            { Reject("placement rolled back"); continue; }
            GenVars.structures.AddProtectedStructure(area, Padding);
            placed.Add(anchor);
            mod.Logger.Info($"[CustomRuins] {id} seed={seed} origin={area.Location} anchor={anchor} mirror={mirror}");
            if (placed.Count == count) break;
        }
        string reasons = string.Join(", ", rejected.OrderByDescending(p => p.Value).Select(p => $"{p.Key}={p.Value}"));
        mod.Logger.Info($"[CustomRuins] {id} seed={seed} placed={placed.Count}/{count}; {reasons}");

        IEnumerable<Point> Candidates()
        {
            if (mode == "fixed")
            {
                // Search integer offsets by distance, including the exact anchor.
                return Enumerable.Range(-radius, radius * 2 + 1)
                    .SelectMany(dx => Enumerable.Range(surface ? 0 : -radius, surface ? 1 : radius * 2 + 1)
                        .Select(dy => new Point(x + dx, y + dy)))
                    .Where(p => p.X >= 1 && p.X < Main.maxTilesX - 1 && DistanceSquared(p, new(x, y)) <= (long)radius * radius)
                    .OrderBy(p => DistanceSquared(p, new(x, y))).Take(CandidateLimit);
            }
            int firstX = Math.Max(1, left), lastX = Math.Min(Main.maxTilesX - 2, right);
            int firstY = surface ? 0 : top + height, lastY = surface ? 0 : bottom;
            if (firstX > lastX || firstY > lastY) return [];
            var points = new HashSet<Point>();
            var ordered = new List<Point>();
            void Add(Point p) { if (points.Add(p)) ordered.Add(p); }
            var preferred = new Point(Math.Clamp(x, firstX, lastX), surface ? 0 : Math.Clamp(y, firstY, lastY));
            if (mode == "preferred") Add(preferred);
            for (int i = 0; i < CandidateLimit; i++)
                Add(new(random.Next(firstX, lastX + 1), random.Next(firstY, lastY + 1)));
            return mode == "preferred" ? ordered.OrderBy(p => DistanceSquared(p, preferred)) : ordered;
        }

        void Reject(string reason) => rejected[reason] = rejected.GetValueOrDefault(reason) + 1;
        int Number(string key, int min, int max)
        {
            int value = rule.GetProperty(key).GetInt32();
            if (value < min || value > max) throw new InvalidDataException($"Invalid {key}.");
            return value;
        }
        string Choice(string key, params string[] choices)
        {
            string value = rule.GetProperty(key).GetString();
            if (!choices.Contains(value)) throw new InvalidDataException($"Invalid {key}.");
            return value;
        }
    }

    private static bool TerrainAllows(Rectangle area, bool surface)
    {
        var padded = area;
        padded.Inflate(Padding, Padding);
        for (int x = padded.Left; x < padded.Right; x++)
        for (int y = padded.Top; y < padded.Bottom; y++)
        {
            Tile tile = Main.tile[x, y];
            if (FinalStructurePlacement.IsImportant(tile) || tile.RedWire ||
                tile.HasTile && Main.tileFrameImportant[tile.TileType] && !Main.tileCut[tile.TileType])
                return false;
            if (surface && area.Contains(x, y) && (WorldGen.SolidTile(x, y) || tile.LiquidAmount != 0))
                return false;
        }
        if (surface)
            for (int x = area.Left; x < area.Right; x++)
                if (!WorldGen.SolidTile(x, area.Bottom)) return false;
        return true;
    }

    private static int Scale(int percent, int size) => (int)Math.Round(percent / 100d * (size - 1));
    private static long DistanceSquared(Point a, Point b) =>
        (long)(a.X - b.X) * (a.X - b.X) + (long)(a.Y - b.Y) * (a.Y - b.Y);
}
