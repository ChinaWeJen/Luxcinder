using Terraria.WorldBuilding;

namespace Luxcinder.Content.World.OlympusRange;

public sealed partial class OlympusIsland
{
    private readonly record struct CavernSection(int X, int Y, int Radius);

    private static void GenerateKarst()
    {
        int seed = Main.ActiveWorldFileData.Seed;
        int westEntry = CompressMountainFeatureX(2157);
        int eastEntry = CompressMountainFeatureX(4569);
        Carve([
            new(westEntry, CoastSurface(westEntry, seed) - 4, ScaleCavernRadius(5)),
            Section(2164, 1152, 8), Section(2121, 1212, 16), Section(2179, 1278, 11),
            Section(2230, 1347, 43), Section(2355, 1404, 66), Section(2445, 1482, 22),
            Section(2412, 1569, 38), Section(2322, 1665, 90), Section(2198, 1737, 55),
            Section(2240, 1818, 17), Section(2364, 1896, 39), Section(2495, 1941, 106),
            Section(2600, 2007, 63), Section(2580, 2082, 21), Section(2492, 2145, 49),
            Section(2390, 2211, 83), Section(2335, 2280, 20), Section(2348, 2310, 0)
        ], WallID.CaveUnsafe, seed);
        Carve([
            new(eastEntry, CoastSurface(eastEntry, seed) - 5, ScaleCavernRadius(5)),
            Section(4574, 1164, 9), Section(4636, 1230, 14), Section(4605, 1314, 27),
            Section(4512, 1383, 62), Section(4374, 1440, 93), Section(4315, 1524, 24),
            Section(4385, 1632, 51), Section(4525, 1692, 91), Section(4585, 1770, 41),
            Section(4544, 1848, 17), Section(4414, 1923, 47), Section(4254, 1986, 124),
            Section(4164, 2058, 77), Section(4230, 2140, 19), Section(4414, 2220, 74),
            Section(4477, 2270, 51), Section(4440, 2320, 0)
        ], WallID.Cave2Unsafe, seed + 67);
    }

    private static CavernSection Section(int x, int y, int radius) =>
        new(CompressMountainFeatureX(x), y, ScaleCavernRadius(radius));

    private static int ScaleCavernRadius(int radius) => (int)Math.Round(radius * MountainFlankWidthScale);

    private static void Carve(CavernSection[] sections, ushort wall, int seed)
    {
        int firstY = sections[0].Y;
        for (int i = 1; i < sections.Length; i++)
        {
            CavernSection from = sections[i - 1], to = sections[i];
            for (int y = from.Y; y < to.Y; y++)
            {
                float t = (y - from.Y) / (float)(to.Y - from.Y);
                float radius = MathHelper.SmoothStep(from.Radius, to.Radius, t);
                float roughness = Math.Clamp((y - firstY - 55f) / 130f, 0f, 1f);
                int center = (int)MathF.Round(MathHelper.SmoothStep(from.X, to.X, t) +
                    roughness * (9f * MathF.Sin(y * .033f + (seed & 63)) + 4f * MathF.Sin(y * .086f)));
                float fault = roughness * (9f * MathF.Sin(y * .044f) + 3f * MathF.Sin(y * .123f));
                int left = center - (int)Math.Max(1f, radius + fault);
                int right = center + (int)Math.Max(1f, radius - .7f * fault);
                Rectangle strip = new(left, y, right - left + 1, 1);
                if (!GenVars.structures.CanPlace(strip)) continue;

                for (int x = left; x <= right; x++)
                {
                    Tile tile = Main.tile[x, y];
                    bool wasSolid = tile.HasTile;
                    tile.ClearTile();
                    if (wasSolid || y > firstY + 16)
                        tile.WallType = wall;
                }
            }
        }
    }
}
