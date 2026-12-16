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
        OlympusHabitat habitat = OlympusEncounters.Classify(x, floor - 1);
        if (habitat == OlympusHabitat.Outside) return;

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
}
