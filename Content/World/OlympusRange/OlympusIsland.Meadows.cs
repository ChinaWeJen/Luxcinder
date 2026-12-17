namespace Luxcinder.Content.World.OlympusRange;

public sealed partial class OlympusIsland
{
    private readonly record struct MeadowPool(int Left, int Center, int Right, int Waterline, int Depth)
    {
        internal bool Contains(int x) => x >= Left && x <= Right;

        internal int Floor(int x, int ground)
        {
            float t = x < Center
                ? (x - Left) / (float)(Center - Left)
                : (Right - x) / (float)(Right - Center);
            int bottom = (int)MathF.Round(MathHelper.SmoothStep(Waterline - 8, Waterline + Depth, t));
            return Math.Max(ground, bottom);
        }
    }

    private static readonly MeadowPool WestPool = new(1722, 1761, 1818, 1052, 6);
    private static readonly MeadowPool EastPool = new(4918, 4982, 5044, 1053, 11);

    private static int ShapeMeadowPools(int x, int ground)
    {
        if (WestPool.Contains(x)) return WestPool.Floor(x, ground);
        if (EastPool.Contains(x)) return EastPool.Floor(x, ground);
        return ground;
    }

    private static void GrowBlossomMeadows()
    {
        int seed = Main.ActiveWorldFileData.Seed;
        FillPool(WestPool, seed);
        FillPool(EastPool, seed);

        // Alternate groups with open areas. Each shore has an unobstructed
        // stretch beside the water and another near the foot of the hills.
        PlantGrove(1604, 1681, seed);
        PlantGrove(1700, 1733, seed);
        PlantGrove(1822, 1872, seed);
        PlantGrove(1914, 1960, seed);
        PlantGrove(1982, 2088, seed);
        PlantGrove(2127, 2183, seed);

        PlantGrove(4503, 4593, seed);
        PlantGrove(4666, 4748, seed);
        PlantGrove(4778, 4852, seed);
        PlantGrove(4886, 4932, seed);
        PlantGrove(5032, 5103, seed);
        PlantGrove(5156, 5218, seed);

        ScatterFlowers(WestMeadowStart, 2183, seed);
        ScatterFlowers(4503, 5233, seed);
    }

    private static void FillPool(MeadowPool pool, int seed)
    {
        for (int x = pool.Left; x <= pool.Right; x++)
        {
            int floor = CoastSurface(x, seed);
            for (int y = pool.Waterline; y < floor; y++)
            {
                Tile tile = Main.tile[x, y];
                tile.LiquidType = LiquidID.Water;
                tile.LiquidAmount = byte.MaxValue;
            }

            if (floor <= pool.Waterline) continue;
            Main.tile[x, floor].TileType = TileID.Silt;
            if (floor - pool.Waterline <= 4 && WorldGen.genRand.NextBool(6))
                WorldGen.PlaceLilyPad(x, pool.Waterline);
        }
        WorldGen.RangeFrame(pool.Left - 1, pool.Waterline - 2, pool.Right + 1, pool.Waterline + pool.Depth + 2);
    }

    private static void PlantGrove(int start, int end, int seed)
    {
        for (int x = start; x <= end;)
        {
            int y = CoastSurface(x, seed);
            bool planted = Main.tile[x - 1, y].HasTile && Main.tile[x - 1, y].TileType == TileID.Grass &&
                Main.tile[x, y].HasTile && Main.tile[x, y].TileType == TileID.Grass &&
                Main.tile[x + 1, y].HasTile && Main.tile[x + 1, y].TileType == TileID.Grass &&
                OlympusRangeWorldGen.GrowVanityTree(x, y);
            x += planted ? WorldGen.genRand.Next(9, 16) : 1;
        }
    }

    private static void ScatterFlowers(int start, int end, int seed)
    {
        for (int x = start; x <= end; x++)
        {
            int y = CoastSurface(x, seed);
            Tile surface = Main.tile[x, y];
            Tile air = Main.tile[x, y - 1];
            if (!surface.HasTile || surface.TileType != TileID.Grass || air.HasTile || air.LiquidAmount > 0) continue;
            float patch = MathF.Sin(x * .054f + (seed & 31)) + .52f * MathF.Sin(x * .024f);
            if (patch > -.45f && WorldGen.genRand.NextBool(patch > .45f ? 3 : 8))
                WorldGen.PlaceTile(x, y - 1, WorldGen.genRand.NextBool(4) ? TileID.Plants2 : TileID.Plants, mute: true);
        }
    }
}
