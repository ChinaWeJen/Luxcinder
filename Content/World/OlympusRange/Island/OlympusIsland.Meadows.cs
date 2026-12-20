namespace Luxcinder.Content.World.OlympusRange;

public partial class OlympusIsland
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

    private static readonly MeadowPool WestPool = new(LayoutX(1722), LayoutX(1761), LayoutX(1818), 1052, 6);
    private static readonly MeadowPool EastPool = new(LayoutX(4918), LayoutX(4982), LayoutX(5044), 1053, 11);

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
        PlantGrove(LayoutX(1604), LayoutX(1681), seed);
        PlantGrove(LayoutX(1700), LayoutX(1733), seed);
        PlantGrove(LayoutX(1822), LayoutX(1872), seed);
        PlantGrove(LayoutX(1914), LayoutX(1960), seed);
        PlantGrove(LayoutX(1982), LayoutX(2088), seed);
        PlantGrove(LayoutX(2127), LayoutX(2183), seed);

        PlantGrove(LayoutX(4503), LayoutX(4593), seed);
        PlantGrove(LayoutX(4666), LayoutX(4748), seed);
        PlantGrove(LayoutX(4778), LayoutX(4852), seed);
        PlantGrove(LayoutX(4886), LayoutX(4932), seed, willow: true);
        PlantGrove(LayoutX(5032), LayoutX(5103), seed, willow: true);
        PlantGrove(LayoutX(5156), LayoutX(5218), seed);

        ScatterFlowers(WestMeadowStart, LayoutX(2183), seed);
        ScatterFlowers(LayoutX(4503), LayoutX(5233), seed);
        AddMeadowGroundCover(WestMeadowStart, LayoutX(2183), seed);
        AddMeadowGroundCover(LayoutX(4503), LayoutX(5233), seed);
    }

    private static void FillPool(MeadowPool pool, int seed)
    {
        for (int x = pool.Left; x <= pool.Right; x++)
        {
            int floor = CoastSurface(x, seed);
            int worldX = x + CoastOffset;
            for (int y = pool.Waterline; y < floor; y++)
            {
                Tile tile = Main.tile[worldX, y];
                tile.LiquidType = LiquidID.Water;
                tile.LiquidAmount = byte.MaxValue;
            }

            if (floor <= pool.Waterline) continue;
            Main.tile[worldX, floor].TileType = TileID.Silt;
            int depth = floor - pool.Waterline;
            if (pool == WestPool && depth is >= 3 and <= 5 && MathF.Sin(x * .29f) > .4f && x % 4 == 0)
            {
                Main.tile[worldX, floor].TileType = TileID.Grass;
                Point cattail = WorldGen.PlaceCatTail(worldX, pool.Waterline);
                if (cattail.Y < 0) Main.tile[worldX, floor].TileType = TileID.Silt;
                else
                    for (int growth = 0; growth < depth + 3; growth++) WorldGen.GrowCatTail(worldX, cattail.Y);
            }
            else if (depth <= 4 && WorldGen.genRand.NextBool(pool == WestPool ? 5 : 9))
                WorldGen.PlaceLilyPad(worldX, pool.Waterline);
        }
        WorldGen.RangeFrame(pool.Left + CoastOffset - 1, pool.Waterline - 2, pool.Right + CoastOffset + 1, pool.Waterline + pool.Depth + 2);
    }

    private static void PlantGrove(int start, int end, int seed, bool willow = false)
    {
        for (int x = start; x <= end;)
        {
            int y = CoastSurface(x, seed);
            int worldX = x + CoastOffset;
            bool planted = !OlympusIslandExplorationWorld.NearRuin(worldX, y, 8) &&
                Main.tile[worldX - 1, y].HasTile && Main.tile[worldX - 1, y].TileType == TileID.Grass &&
                Main.tile[worldX, y].HasTile && Main.tile[worldX, y].TileType == TileID.Grass &&
                Main.tile[worldX + 1, y].HasTile && Main.tile[worldX + 1, y].TileType == TileID.Grass &&
                OlympusRangeWorldGen.GrowVanityTree(worldX, y, willow && MathF.Sin(x * .19f) > -.55f);
            x += planted ? WorldGen.genRand.Next(9, 16) : 1;
        }
    }

    private static void ScatterFlowers(int start, int end, int seed)
    {
        for (int x = start; x <= end; x++)
        {
            int y = CoastSurface(x, seed);
            int worldX = x + CoastOffset;
            Tile surface = Main.tile[worldX, y];
            Tile air = Main.tile[worldX, y - 1];
            if (!surface.HasTile || surface.TileType != TileID.Grass || air.HasTile || air.LiquidAmount > 0 ||
                OlympusIslandExplorationWorld.NearRuin(worldX, y, 2)) continue;
            float patch = MathF.Sin(x * .054f + (seed & 31)) + .52f * MathF.Sin(x * .024f);
            if (patch > -.45f && WorldGen.genRand.NextBool(patch > .45f ? 3 : 8))
                WorldGen.PlaceTile(worldX, y - 1, WorldGen.genRand.NextBool(4) ? TileID.Plants2 : TileID.Plants, mute: true);
        }
    }

    private static void AddMeadowGroundCover(int left, int right, int seed)
    {
        for (int x = left; x <= right; x += 3)
        {
            int y = CoastSurface(x, seed);
            int wx = x + CoastOffset;
            if (OlympusIslandExplorationWorld.NearRuin(wx, y, 3)) continue;
            Tile floor = Main.tile[wx, y];
            Tile air = Main.tile[wx, y - 1];
            if (!floor.HasTile || floor.TileType != TileID.Grass || air.HasTile || air.LiquidAmount > 0) continue;
            float patch = MathF.Sin(x * .21f + (seed & 63)) + .5f * MathF.Sin(x * .071f);
            if (patch > 1.04f) WorldGen.PlaceTile(wx, y - 1, TileID.SmallPiles, mute: true, style: 0);
            else if (patch < -1.32f) WorldGen.PlaceAlch(wx, y - 1, 0);
        }
    }
}
