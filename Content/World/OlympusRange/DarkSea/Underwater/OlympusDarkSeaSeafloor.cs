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
    private const int CoarseSpacing = 29;
    private const int FineSpacing = 6;
    private const int RuinTerraceStart = 153;
    private const int RuinTerraceEnd = 180;

    // Rises above the deep basin floor, in the crossing's 600-column layout coordinates.
    private static readonly (int X, int Rise)[] Relief =
    [
        // Broken western ledges and the submerged ruin's terrace.
        (0, 0), (21, 6), (37, 29), (48, 29), (62, 63), (73, 67), (79, 28), (97, 14),
        (112, 0), (127, 3), (139, 18), (147, 13), (RuinTerraceStart, 22), (RuinTerraceEnd, 22), (192, 16),
        // The main fault scarp, interrupted by a saddle and a second, taller ridge.
        (206, 43), (222, 43), (240, 72), (249, 81), (255, 39), (267, 50), (278, 94), (287, 98),
        (293, 52), (309, 39), (329, 5),
        // A low spur breaks up the wide trench before the eastern shelves.
        (340, 4), (349, 30), (357, 33), (362, 6), (378, 0), (394, 1), (409, 10),
        (421, 40), (434, 43), (443, 67), (453, 67), (462, 84), (470, 46), (485, 18),
        (498, 14), (516, 40), (530, 44), (538, 25), (551, 31), (560, 13), (576, 10), (OlympusDarkSea.OriginalSeaWidth, 0)
    ];

    internal readonly record struct Column(int FloorY, ushort Sediment, int SedimentThickness, int StrataOffset)
    {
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
    internal float? DeepFloorY { get; private set; }

    internal int? FloorYAt(int x)
    {
        int[] floor = _floor;
        x -= OlympusMainWorld.SeaStart;
        return (uint)x < (uint)floor.Length ? floor[x] : null;
    }

    internal void Record(Column[] profile) => SetFloor(Array.ConvertAll(profile, column => column.FloorY));

    internal void RecoverVoyageProfile()
    {
        if (_floor.Length > 0 || !OlympusDarkSea.VoyageActive)
            return;

        var floor = new int[OlympusDarkSea.CurrentSeaWidth];
        for (int x = 0; x < floor.Length; x++)
            floor[x] = ScanFloorY(x + OlympusMainWorld.SeaStart);
        SetFloor(floor);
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

    public override void ClearWorld()
    {
        _floor = [];
        DeepFloorY = null;
    }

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

    private void Restore(int[] floor) => SetFloor(OlympusDarkSea.Active && floor.Length == OlympusDarkSea.CurrentSeaWidth &&
        Array.TrueForAll(floor, y => y >= OlympusDarkSea.WaterY && y < Main.maxTilesY) ? floor : []);

    private void SetFloor(int[] floor)
    {
        _floor = floor;
        // ScanFloorY returns the last world row for columns with no seabed.
        int[] depths = Array.FindAll(floor, y => y < Main.maxTilesY - 1);
        if (depths.Length == 0)
        {
            DeepFloorY = null;
            return;
        }

        // Use the deepest tenth of the profile so coastal shelves and single pits don't set the backdrop depth.
        Array.Sort(depths);
        int count = (depths.Length + 9) / 10;
        int total = 0;
        for (int i = depths.Length - count; i < depths.Length; i++)
            total += depths[i];
        DeepFloorY = total / (float)count;
    }

    internal static Column[] CreateProfile(int seed, int width, int waterY, int height, int deepFloorY)
    {
        var random = new UnifiedRandom(seed ^ 0x53454146);
        float[] coarse = SampleNoise(random, width, CoarseSpacing);
        float[] fine = SampleNoise(random, width, FineSpacing);
        var floors = new int[width];
        var columns = new Column[width];
        deepFloorY = Math.Min(deepFloorY, height - 24);
        float layoutScale = OlympusDarkSea.OriginalSeaWidth / (float)Math.Max(1, width - 1);
        float reliefScale = Math.Min(1f, (deepFloorY - waterY) / 850f);
        int segment = 0;

        for (int x = 0; x < width; x++)
        {
            float layoutX = x * layoutScale;
            while (segment < Relief.Length - 2 && layoutX > Relief[segment + 1].X)
                segment++;

            var (start, startRise) = Relief[segment];
            var (end, endRise) = Relief[segment + 1];
            float rise = MathHelper.SmoothStep(startRise, endRise, (layoutX - start) / (end - start));
            float broadNoise = NoiseAt(coarse, CoarseSpacing, x);
            float fineNoise = NoiseAt(fine, FineSpacing, x);
            float edgeDistance = Math.Min(layoutX, OlympusDarkSea.OriginalSeaWidth - layoutX);
            float terraceDistance = Math.Max(RuinTerraceStart - layoutX, layoutX - RuinTerraceEnd);
            float roughness = MathHelper.SmoothStep(0f, 1f, Math.Min(edgeDistance / 10f, terraceDistance / 6f));
            float relief = rise + (5f * broadNoise + 2.5f * fineNoise) * roughness;
            floors[x] = deepFloorY - Math.Max(0, (int)MathF.Round(relief * reliefScale));
        }

        for (int x = 0; x < width; x++)
        {
            float layoutX = x * layoutScale;
            int grade = Math.Abs(floors[Math.Min(width - 1, x + 3)] - floors[Math.Max(0, x - 3)]);
            bool onRuinTerrace = layoutX is >= RuinTerraceStart and <= RuinTerraceEnd;
            bool rock = grade >= 4 || onRuinTerrace;
            float broadNoise = NoiseAt(coarse, CoarseSpacing, x);
            int thickness = onRuinTerrace ? 1 : rock ? 0 : 5 + (int)MathF.Round(2f * broadNoise);
            int strataOffset = 570 - deepFloorY +
                (int)MathF.Round(8f * MathF.Sin(layoutX * .031f) + 5f * MathF.Sin(layoutX * .073f));
            columns[x] = new Column(floors[x], rock ? TileID.Stone : TileID.Silt, thickness, strataOffset);
        }

        return columns;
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
