using Terraria.ModLoader;

namespace Luxcinder.Content.World.OlympusRange;

public partial class OlympusIsland
{
    internal static bool IsMarineCoast(int worldX, out bool east)
    {
        east = false;
        if (!Present || !(IsCurrentSize || IsPreviousIslandSize)) return false;

        int x = worldX - CoastOffset;
        int west = IsCurrentSize ? WestShore : 1418;
        int eastShore = IsCurrentSize ? EastShore : 5300;
        east = x >= eastShore;
        int harborApproach = (IsCurrentSize ? StoneLandingX : 1290 - PierWestOffset) - 184;
        return east || x < west && (!Connected || x >= harborApproach);
    }

    internal static bool TryEditMarineSpawns(IDictionary<int, float> pool, NPCSpawnInfo spawn)
    {
        int x = spawn.SpawnTileX, floor = spawn.SpawnTileY;
        int depth = floor - SeaLevel;
        if (!spawn.Water || depth < 4 || !IsMarineCoast(x, out bool east) ||
            !OlympusMarineEcology.IsWaterSpawn(x, floor))
            return false;

        pool.Clear();
        if (OlympusMarineEcology.IsPopulated(x, floor, OlympusMarineWildlife.CoastalPopulation)) return true;
        Tile ground = Main.tile[x, floor];
        if (!ground.HasUnactuatedTile || ground.TileType is not (TileID.Coralstone or TileID.Sapphire) &&
            !OlympusDarkSeaSeafloor.IsSeabedMaterial(ground.TileType)) return true;

        if (depth < OlympusMarineEcology.ReefDepth)
        {
            bool sand = TileID.Sets.Conversion.Sand[ground.TileType];
            pool[NPCID.Seahorse] = east || !sand ? .85f : .55f;
            pool[east ? NPCID.Pupfish : NPCID.Goldfish] = east ? .55f : .75f;
            pool[NPCID.SeaTurtle] = Main.dayTime && depth < 58 ? .24f : .08f;
            pool[NPCID.SeaSnail] = sand ? .18f : .42f;
            if (depth < 52 && sand) pool[NPCID.Crab] = east ? .16f : .34f;
        }
        else if (depth < OlympusMarineEcology.SlopeDepth)
        {
            pool[NPCID.PinkJellyfish] = Main.dayTime ? .52f : .80f;
            pool[NPCID.Squid] = east ? .32f : .17f;
            pool[NPCID.SeaSnail] = .24f;
            pool[NPCID.BlueJellyfish] = .28f;
        }
        else
        {
            pool[NPCID.Squid] = .35f;
            pool[NPCID.BlueJellyfish] = .48f;
            if (depth >= 360)
            {
                pool[NPCID.GreenJellyfish] = .33f;
                pool[NPCID.AnglerFish] = east ? .27f : .14f;
            }
        }
        return true;
    }

    internal static bool TryEditExplorationSpawns(IDictionary<int, float> pool, NPCSpawnInfo spawn)
    {
        if (!At(spawn.SpawnTileX * 16f) || !OlympusIslandExplorationWorld.Ready || !WorldGen.InWorld(spawn.SpawnTileX, spawn.SpawnTileY, 3)) return false;
        int worldX = spawn.SpawnTileX;
        int x = worldX - CoastOffset, y = spawn.SpawnTileY;
        Tile tile = Main.tile[worldX, y];
        Tile air = Main.tile[worldX, y - 1];

        if (!spawn.Water && y > 1230 && (air.WallType is WallID.Cave3Unsafe or WallID.Cave4Unsafe) &&
            OlympusEncounters.Classify(worldX, y - 1) == OlympusHabitat.Outside)
        {
            pool.Clear();
            if (tile.HasTile && (OlympusMinorRuins.NaturalRock(tile.TileType) || tile.TileType is TileID.GreenMoss or TileID.BlueMoss) &&
                !OlympusIslandExplorationWorld.NearRuin(worldX, y, 10) && !Populated(worldX, y, 2, NPCID.CaveBat))
                pool[NPCID.CaveBat] = .2f;
            return true;
        }

        bool meadow = IsCurrentSize
            ? x >= WestMeadowStart && x <= LayoutX(2183) || x >= LayoutX(4503) && x <= LayoutX(5233)
            : x is >= 1602 and <= 2183 or >= 4503 and <= 5233;
        if (!meadow || spawn.Water || !tile.HasTile || tile.TileType != TileID.Grass || air.WallType != WallID.None ||
            IsCurrentSize && Math.Abs(y - CoastSurface(x, Main.ActiveWorldFileData.Seed)) > 3) return false;
        pool.Clear();
        if (!Populated(worldX, y, 5, NPCID.Butterfly, NPCID.Bunny, NPCID.Squirrel, NPCID.Firefly))
        {
            if (Main.dayTime)
            {
                pool[NPCID.Butterfly] = 2f;
                pool[NPCID.Bunny] = 1f;
                pool[NPCID.Squirrel] = .65f;
            }
            else pool[NPCID.Firefly] = 1f;
        }
        return true;
    }

    private static bool Populated(int x, int y, int max, params int[] types)
    {
        int count = 0;
        foreach (NPC npc in Main.ActiveNPCs)
        {
            Point tile = npc.Center.ToTileCoordinates();
            if (Math.Abs(tile.X - x) <= 85 && Math.Abs(tile.Y - y) <= 40 && types.Contains(npc.type) && ++count >= max)
                return true;
        }
        return false;
    }
}
