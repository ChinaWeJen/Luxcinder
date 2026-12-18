using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.Utilities;

namespace Luxcinder.Content.World.OlympusRange;

[LegacyName("OlympusCrossingSeafloor")]
internal sealed class OlympusDarkSeaSeafloor : ModSystem
{
    private const string FloorKey = "CrossingSeafloor";
    private const int ProfileWidth = 1053;
    private const int CoarseSpacing = 29;
    private const int FineSpacing = 6;

    // Horizontal positions are measured from the west edge, depths from the waterline.
    private static readonly (int X, int Depth)[] Profile =
    [
        (0, 181), (58, 182), (98, 193), (153, 210), (191, 230),
        (223, 255), (276, 260), (316, 263), (357, 266),
        (371, 287), (399, 286), (413, 307), (427, 308), (439, 331), (448, 333),
        (455, 383), (463, 407), (475, 417), (493, 424), (507, 421),
        (527, 429), (548, 434), (578, 436), (607, 432), (628, 423),
        (641, 410), (651, 383), (675, 384), (691, 360), (725, 357),
        (737, 334), (753, 327), (781, 325), (793, 299), (817, 295),
        (845, 274), (875, 264), (900, 251), (916, 232), (928, 232),
        (947, 222), (987, 205), (1021, 197), (ProfileWidth, 189)
    ];

    private static readonly (int X, int Radius, int Height)[] TalusMounds =
    [
        (470, 9, 7), (482, 6, 5), (497, 10, 4),
        (635, 13, 7), (659, 11, 5), (696, 9, 4), (746, 8, 4), (819, 8, 4)
    ];

    internal readonly record struct Column(int FloorY, ushort Sediment, int SedimentThickness, int StrataOffset,
        int UndercutTop, int UndercutBottom)
    {
        internal bool IsSolidAt(int y) => y >= FloorY && (y < UndercutTop || y >= UndercutBottom);

        internal ushort TileAt(int y)
        {
            int depth = y - FloorY;
            if (depth < SedimentThickness)
                return Sediment;
            if (depth < SedimentThickness + 8 && Sediment == TileID.Silt)
                return TileID.Mud;
            if (depth < SedimentThickness + 8 && Sediment == TileID.Sand)
                return TileID.Sandstone;
            int layerY = y + StrataOffset;
            if (layerY is >= 504 and <= 507 or >= 528 and <= 534 or >= 554 and <= 558)
                return TileID.Granite;
            return TileID.Stone;
        }
    }

    private int[] _floor = [];

    internal int? FloorYAt(int x)
    {
        int[] floor = _floor;
        return (uint)x < (uint)floor.Length ? floor[x] : null;
    }

    internal void Record(Column[] profile) => _floor = Array.ConvertAll(profile, column => column.FloorY);

    internal void RecoverVoyageProfile()
    {
        if (_floor.Length > 0 || !OlympusDarkSea.VoyageActive)
            return;

        var floor = new int[OlympusDarkSea.CurrentSeaWidth];
        for (int x = 0; x < floor.Length; x++)
            floor[x] = ScanFloorY(x);
        _floor = floor;
    }

    internal static int ScanFloorY(int x)
    {
        for (int y = OlympusDarkSea.WaterY; y < Main.maxTilesY; y++)
        {
            Tile tile = Main.tile[x, y];
            if (tile.HasUnactuatedTile && IsSeabedMaterial(tile.TileType))
                return y;
        }

        return Main.maxTilesY - 1;
    }

    internal static bool IsSeabedMaterial(ushort type) =>
        type is TileID.Stone or TileID.Granite or TileID.Silt or TileID.Mud or TileID.Sand or TileID.HardenedSand or TileID.Sandstone;

    public override void ClearWorld() => _floor = [];

    public override void OnWorldUnload() => ClearWorld();

    public override void SaveWorldData(TagCompound tag)
    {
        int[] floor = _floor;
        if (OlympusDarkSea.Active && floor.Length > 0)
            tag[FloorKey] = floor;
    }

    public override void LoadWorldData(TagCompound tag) => Restore(tag.GetIntArray(FloorKey));

    public override void NetSend(BinaryWriter writer)
    {
        int[] floor = _floor;
        writer.Write((ushort)floor.Length);
        foreach (int y in floor)
            writer.Write((ushort)y);
    }

    public override void NetReceive(BinaryReader reader)
    {
        var floor = new int[reader.ReadUInt16()];
        for (int x = 0; x < floor.Length; x++)
            floor[x] = reader.ReadUInt16();
        Restore(floor);
    }

    private void Restore(int[] floor) => _floor = OlympusDarkSea.Active && floor.Length == OlympusDarkSea.CurrentSeaWidth &&
        Array.TrueForAll(floor, y => y >= OlympusDarkSea.WaterY && y < Main.maxTilesY) ? floor : [];

    internal static Column[] CreateProfile(int seed, int width, int waterY, int height, ReadOnlySpan<int> seepSites)
    {
        var random = new UnifiedRandom(seed ^ 0x53454146);
        float[] coarse = SampleNoise(random, width, CoarseSpacing);
        float[] fine = SampleNoise(random, width, FineSpacing);
        var columns = new Column[width];
        int segment = 0;

        for (int x = 0; x < width; x++)
        {
            float profileX = x * (ProfileWidth / (float)width);
            while (profileX > Profile[segment + 1].X)
                segment++;

            var (start, startDepth) = Profile[segment];
            var (end, endDepth) = Profile[segment + 1];
            float slope = (endDepth - startDepth) / (float)(end - start);
            float broadNoise = NoiseAt(coarse, CoarseSpacing, x);
            float fineNoise = NoiseAt(fine, FineSpacing, x);

            // Keep the submerged ruin's three candidate footprints on a quiet sediment bench.
            bool onRuinShelf = profileX is >= 223f and <= 357f;
            float roughness = onRuinShelf ? .28f : 1f;
            float relief = (4.0f * broadNoise + 1.6f * fineNoise) * roughness;
            float rockRise = RockRiseAt(x, profileX, seepSites);
            int depth = (int)MathF.Round(startDepth + (profileX - start) * slope + relief - rockRise);
            int floorY = waterY + Math.Min(depth, height - waterY - 24);
            var (undercutTop, undercutBottom) = CliffUndercut(profileX, waterY);
            if (floorY >= undercutTop && floorY < undercutBottom)
                floorY = undercutBottom;
            bool exposed = !onRuinShelf && (Math.Abs(slope) > .85f || rockRise >= 1.5f);
            ushort sediment = exposed ? TileID.Stone : depth >= 225 ? TileID.Silt : TileID.Sand;
            int thickness = exposed ? 0 : 4 + (int)MathF.Round(2f * broadNoise);
            int strataOffset = OlympusDarkSea.LegacyWaterY - waterY +
                (int)MathF.Round((profileX - 450f) * .072f + MathF.Sin(profileX * .015f) * 8f);
            columns[x] = new Column(floorY, sediment, thickness, strataOffset, undercutTop, undercutBottom);
        }

        return columns;
    }

    private static (int Top, int Bottom) CliffUndercut(float x, int waterY)
    {
        if (x is <= 442f or >= 466f)
            return (0, 0);

        // The opening widens toward the canyon, where the natural floor is below it.
        float opening = (x - 442f) / 12f;
        int top = waterY + (int)MathF.Round(MathHelper.SmoothStep(372f, 350f, opening));
        int bottom = waterY + (int)MathF.Round(MathHelper.SmoothStep(372f, 397f, opening));
        return (top, bottom);
    }

    private static float RockRiseAt(int x, float profileX, ReadOnlySpan<int> seepSites)
    {
        float rise = 0f;
        foreach (var (center, radius, height) in TalusMounds)
        {
            float offset = profileX - center;
            float distance = Math.Abs(offset) / (offset < 0f ? radius * .65f : radius);
            rise = Math.Max(rise, MathHelper.SmoothStep(height, 0f, distance));
        }

        foreach (int site in seepSites)
            rise = Math.Max(rise, MathHelper.SmoothStep(4f, 0f, Math.Abs(x - site) / 8f));
        return rise;
    }

    private static float[] SampleNoise(UnifiedRandom random, int width, int spacing)
    {
        var samples = new float[(width - 1) / spacing + 2];
        for (int i = 0; i < samples.Length; i++)
            samples[i] = random.NextFloat() * 2f - 1f;
        return samples;
    }

    private static float NoiseAt(float[] samples, int spacing, int x)
    {
        int index = x / spacing;
        return MathHelper.SmoothStep(samples[index], samples[index + 1], (x % spacing) / (float)spacing);
    }
}
