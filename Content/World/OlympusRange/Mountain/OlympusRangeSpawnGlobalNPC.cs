using System.Collections.Generic;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.World.OlympusRange;

public sealed class OlympusRangeSpawnGlobalNPC : GlobalNPC
{
    public override void EditSpawnPool(IDictionary<int, float> pool, NPCSpawnInfo spawnInfo)
    {
        if (OlympusEncounters.EventActive || spawnInfo.PlayerInTown || spawnInfo.Player is not { ZoneDungeon: false })
            return;

        int x = spawnInfo.SpawnTileX, floor = spawnInfo.SpawnTileY;
        if (OlympusIsland.TryEditMarineSpawns(pool, spawnInfo) || OlympusIsland.TryEditExplorationSpawns(pool, spawnInfo))
            return;
        OlympusHabitat habitat = OlympusEncounters.Classify(x, floor - 1);
        if (habitat == OlympusHabitat.Outside) return;
        if (habitat == OlympusHabitat.Surface && TryEditSnowfieldSpawns(pool, spawnInfo, x, floor)) return;

        pool.Clear();
        if (habitat != OlympusHabitat.Surface || spawnInfo.Water || Main.tile[x, floor].TileType != TileID.Grass ||
            !OlympusRangeWorldGen.TryGetIslandValleyCenter(out Point center) ||
            !OlympusRangeWorldGen.IsIslandValleyMeadow(center, x, floor)) return;

        int critters = 0;
        foreach (NPC npc in Main.ActiveNPCs)
        {
            Point tile = npc.Center.ToTileCoordinates();
            if (NPCID.Sets.CountsAsCritter[npc.type] && Math.Abs(tile.Y - center.Y) <= 24 &&
                Math.Abs(tile.X - x) <= 90 && ++critters >= 5) return;
        }

        if (Main.dayTime)
        {
            pool[NPCID.Butterfly] = 3f;
            pool[NPCID.Bunny] = 1f;
            pool[NPCID.Squirrel] = 1f;
        }
        else
            pool[NPCID.Firefly] = 1f;
    }

    private static bool TryEditSnowfieldSpawns(IDictionary<int, float> pool, NPCSpawnInfo spawn, int x, int floor)
    {
        Tile ground = Main.tile[x, floor];
        if (spawn.Water || !ground.HasTile || ground.TileType is not (TileID.SnowBlock or TileID.IceBlock) ||
            Main.tile[x, floor - 1].WallType != WallID.None ||
            !OlympusRangeWorldSystem.TryGetVerticalBounds(out int peak, out int baseY)) return false;

        pool.Clear();
        float elevation = (baseY - floor) / (float)Math.Max(1, baseY - peak);
        int nearby = 0;
        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (npc.type is not (NPCID.Penguin or NPCID.IceSlime or NPCID.ZombieEskimo)) continue;
            Point tile = npc.Center.ToTileCoordinates();
            if (Math.Abs(tile.Y - floor) <= 32 && Math.Abs(tile.X - x) <= 80 && ++nearby >= 4) return true;
        }

        if (Main.dayTime)
        {
            if (elevation < .72f) pool[NPCID.Penguin] = 1.4f;
            pool[NPCID.IceSlime] = .30f;
        }
        else
            pool[NPCID.ZombieEskimo] = .48f;
        return true;
    }
}
