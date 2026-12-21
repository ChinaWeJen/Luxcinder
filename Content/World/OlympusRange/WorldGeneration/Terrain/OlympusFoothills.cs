using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace Luxcinder.Content.World.OlympusRange;

// These outcrops use the neighbouring biome's stone texture without introducing an infection source.
public abstract class OlympusEdgeRock : ModTile
{
    protected abstract ushort NativeRock { get; }
    protected abstract Color MapColor { get; }
    public override string Texture => $"Terraria/Images/Tiles_{NativeRock}";
    public override void SetStaticDefaults()
    {
        Main.tileSolid[Type] = Main.tileBlockLight[Type] = Main.tileMergeDirt[Type] = true;
        Main.tileMerge[TileID.Stone][Type] = Main.tileMerge[Type][TileID.Stone] = true;
        AddMapEntry(MapColor);
        RegisterItemDrop(ItemID.StoneBlock);
        DustType = DustID.Stone;
    }
}

public sealed class OlympusCrimsonEdgeRock : OlympusEdgeRock
{
    protected override ushort NativeRock => TileID.Crimstone;
    protected override Color MapColor => new(151, 72, 75);
}

public sealed class OlympusCorruptEdgeRock : OlympusEdgeRock
{
    protected override ushort NativeRock => TileID.Ebonstone;
    protected override Color MapColor => new(106, 91, 137);
}

public sealed class OlympusHallowEdgeRock : OlympusEdgeRock
{
    protected override ushort NativeRock => TileID.Pearlstone;
    protected override Color MapColor => new(176, 161, 187);
}

public sealed class OlympusFoothills : ModSystem
{
    internal enum Biome : byte { Forest, Desert, Crimson, Snow, Jungle, Corruption, Hallow }
    internal const int MaxLayers = 7;
    internal sealed class Cell
    {
        internal Point P;
        internal int Cutoff, Depth;
        internal ushort Original, Current;
    }

    // Samples are in the pre-mountain landscape outside this end of the range.
    internal sealed class Edge
    {
        internal readonly List<Point> Samples = new();
        internal readonly Dictionary<Point, Cell> Cells = new();
        internal int? StrataSeed;
        private Biome biome;
        private int strength = -1;

        private static Biome Classify(ushort t)
        {
            if (TileID.Sets.Corrupt[t]) return Biome.Corruption;
            if (TileID.Sets.Crimson[t]) return Biome.Crimson;
            if (TileID.Sets.Hallow[t]) return Biome.Hallow;
            if (t is TileID.SnowBlock or TileID.IceBlock) return Biome.Snow;
            if (t is TileID.JungleGrass or TileID.JunglePlants or TileID.JunglePlants2 or TileID.Mud) return Biome.Jungle;
            if (t is TileID.Sand or TileID.Sandstone or TileID.HardenedSand) return Biome.Desert;
            return Biome.Forest;
        }

        internal (Biome Kind, int Strength) Sample()
        {
            Biome previous = Biome.Forest;
            int run = 0;
            Span<int> counts = stackalloc int[7];
            for (int i = 0; i < Samples.Count; i++)
            {
                Point p = Samples[i];
                counts.Clear();
                if (p.Y != 0)
                    for (int dy = -3; dy <= 10; dy++)
                    {
                        Tile t = Main.tile[p.X, p.Y + dy];
                        if (t.HasTile)
                            counts[(int)Classify(t.TileType)] += dy is >= -1 and <= 1 ? 3 : 1;
                    }
                int best = 0;
                for (int b = 1; b < counts.Length; b++)
                    if (counts[b] >= 4 && (best == 0 || counts[b] > counts[best])) best = b;
                Biome kind = (Biome)best;
                run = kind == previous ? run + 1 : 1;
                previous = kind;
                // Three adjacent samples distinguish a neighbouring biome from a stray block.
                if (kind != Biome.Forest && run == 3)
                    return (kind, Math.Max(0, 100 - (i - 2) * 6));
            }
            return (Biome.Forest, 0);
        }

        private static ushort Surface(Biome kind, int depth, int density, ushort original)
        {
            if (density <= 0) return original;
            return kind switch
            {
                Biome.Snow => depth < 2 || density < 25 ? TileID.SnowBlock : TileID.IceBlock,
                Biome.Jungle => depth == 0 ? TileID.JungleGrass : TileID.Mud,
                Biome.Desert => depth == 0 && density >= 20 ? TileID.Sand : depth < 2 ? TileID.HardenedSand : TileID.Sandstone,
                Biome.Corruption => (ushort)ModContent.TileType<OlympusCorruptEdgeRock>(),
                Biome.Crimson => (ushort)ModContent.TileType<OlympusCrimsonEdgeRock>(),
                Biome.Hallow => (ushort)ModContent.TileType<OlympusHallowEdgeRock>(),
                _ => original
            };
        }

        private ushort Material(Cell cell)
        {
            int density = strength - cell.Cutoff;
            if (density <= 0 || biome == Biome.Forest) return cell.Original;
            if (StrataSeed is not int seed) return Surface(biome, cell.Depth, density, cell.Original);

            int x = cell.P.X, y = cell.P.Y, depth = cell.Depth;
            float phase = (seed & 63) * .1f;
            float pocket = .5f + .5f * MathF.Sin(x * .19f + phase + .9f * MathF.Sin(x * .071f));
            // Bedding crosses successive surface columns at almost the same world height, so lenses emerge on cliff faces.
            float bedding = MathF.Sin((y + x * .10f + 2.4f * MathF.Sin(x * .095f + phase)) * .76f + phase);
            bool seam = depth > 0 && bedding > .56f;
            return biome switch
            {
                Biome.Snow => depth <= (int)(pocket * 2.8f) || density < 12 ? TileID.SnowBlock :
                    seam && depth >= 4 ? TileID.Stone : TileID.IceBlock,
                Biome.Jungle => depth == 0 ? TileID.JungleGrass : seam && depth >= 3 ? TileID.Stone : TileID.Mud,
                Biome.Desert => depth == 0 && density > 12 && pocket > .16f ? TileID.Sand :
                    depth <= 1 || seam ? TileID.HardenedSand : TileID.Sandstone,
                _ => seam && (depth >= 2 || density < 36) ? TileID.Stone : Surface(biome, depth, density, cell.Original)
            };
        }

        internal void Refresh(bool initial)
        {
            var sampled = Sample();
            if (!initial && sampled == (biome, strength)) return;
            (biome, strength) = sampled;
            var updates = !initial && Main.netMode == NetmodeID.Server ? new HashSet<Point>() : null;
            foreach (Cell cell in Cells.Values.ToArray())
            {
                Point p = cell.P;
                Tile tile = Main.tile[p.X, p.Y];
                if (initial) cell.Original = cell.Current = tile.TileType;
                // Never re-claim a mined, painted, actuated or replaced block, or change the support of a placed object.
                if (!tile.HasTile || tile.TileType != cell.Current || tile.TileColor != 0 || tile.HasActuator ||
                    tile.IsTileInvisible || tile.IsTileFullbright || tile.Slope != SlopeType.Solid || tile.IsHalfBlock)
                {
                    Cells.Remove(p);
                    continue;
                }
                ushort next = Material(cell);
                if (next == tile.TileType) continue;
                if (!initial && cell.Depth == 0)
                {
                    Tile above = Main.tile[p.X, p.Y - 1];
                    if (above.HasTile && !Main.tileCut[above.TileType]) { Cells.Remove(p); continue; }
                }
                if (next == TileID.Sand && (!WorldGen.SolidTile(p.X, p.Y + 1) || !WorldGen.SolidTile(p.X, p.Y + 2)))
                    next = TileID.HardenedSand;
                tile.TileType = cell.Current = next;
                WorldGen.TileFrame(p.X, p.Y, resetFrame: true, noBreak: true);
                updates?.Add(new(p.X / 8, p.Y / 8));
            }
            if (updates != null)
                foreach (Point block in updates)
                    NetMessage.SendTileSquare(-1, block.X * 8 - 1, block.Y * 8 - 1, 10, 10);
        }

        internal void Save(TagCompound tag, string prefix)
        {
            if (Cells.Count == 0) return;
            if (StrataSeed is int seed) tag[prefix + "StrataSeed"] = seed;
            tag[prefix + "Samples"] = Samples.SelectMany(p => new[] { p.X, p.Y }).ToArray();
            tag[prefix + "Soil"] = Cells.Values.SelectMany(c => new[] { c.P.X, c.P.Y, c.Depth, c.Cutoff,
                (int)c.Original, TileKey(c.Current) }).ToArray();
        }

        // Mod tile IDs depend on load order. Only the named edge rocks need a non-vanilla representation.
        private static int TileKey(ushort type) => type == ModContent.TileType<OlympusCrimsonEdgeRock>() ? -1 :
            type == ModContent.TileType<OlympusCorruptEdgeRock>() ? -2 : type == ModContent.TileType<OlympusHallowEdgeRock>() ? -3 : type;

        internal static Edge Load(TagCompound tag, string prefix)
        {
            var edge = new Edge();
            if (tag.ContainsKey(prefix + "StrataSeed")) edge.StrataSeed = tag.GetInt(prefix + "StrataSeed");
            int[] probes = tag.GetIntArray(prefix + "Samples"), soil = tag.GetIntArray(prefix + "Soil");
            for (int i = 0; i + 1 < probes.Length; i += 2)
                if ((uint)probes[i] < Main.maxTilesX && (probes[i + 1] == 0 || WorldGen.InWorld(probes[i], probes[i + 1], 14)))
                    edge.Samples.Add(new(probes[i], probes[i + 1]));
            for (int i = 0; i + 5 < soil.Length; i += 6)
            {
                Point p = new(soil[i], soil[i + 1]);
                int type = soil[i + 5] switch
                {
                    -1 => ModContent.TileType<OlympusCrimsonEdgeRock>(), -2 => ModContent.TileType<OlympusCorruptEdgeRock>(),
                    -3 => ModContent.TileType<OlympusHallowEdgeRock>(), _ => soil[i + 5]
                };
                if (WorldGen.InWorld(p.X, p.Y, 5) && soil[i + 2] is >= 0 and < MaxLayers && (uint)type < TileLoader.TileCount &&
                    (uint)soil[i + 4] < TileID.Count)
                    edge.Cells[p] = new() { P = p, Depth = soil[i + 2], Cutoff = soil[i + 3], Original = (ushort)soil[i + 4], Current = (ushort)type };
            }
            return edge;
        }
    }

    private static Edge[] edges;
    private int counter;
    internal static void Attach(Edge[] built) => edges = built;
    internal static void Forget(int x, int y)
    {
        if (edges == null) return;
        Point p = new(x, y);
        foreach (var edge in edges) edge.Cells.Remove(p);
    }
    public override void ClearWorld() { edges = null; counter = 0; }
    public override void SaveWorldData(TagCompound tag)
    {
        if (edges == null) return;
        edges[0].Save(tag, "West");
        edges[1].Save(tag, "East");
    }
    public override void LoadWorldData(TagCompound tag)
    {
        if (tag.ContainsKey("WestSoil") || tag.ContainsKey("EastSoil"))
            edges = new[] { Edge.Load(tag, "West"), Edge.Load(tag, "East") };
    }
    public override void PostUpdateWorld()
    {
        if (edges == null || Main.netMode == NetmodeID.MultiplayerClient || ++counter < 600) return;
        counter = 0;
        foreach (var edge in edges) edge.Refresh(initial: false);
    }
}

public sealed class OlympusFoothillEdits : GlobalTile
{
    public override void KillTile(int i, int j, int type, ref bool fail, ref bool effectOnly, ref bool noItem)
    {
        if (!WorldGen.gen && !fail && !effectOnly) OlympusFoothills.Forget(i, j);
    }

    public override void PlaceInWorld(int i, int j, int type, Item item)
    {
        if (!WorldGen.gen) OlympusFoothills.Forget(i, j);
    }
}
