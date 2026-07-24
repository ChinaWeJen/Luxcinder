using System.Collections.Generic;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.World.OlympusRange;

public sealed class OlympusRangeSpawnGlobalNPC : GlobalNPC
{
    private const float GreenSlimeBonusWeight = 0.45f;
    public override void EditSpawnPool(IDictionary<int, float> pool, NPCSpawnInfo spawnInfo)
    {
        if (!IsOlympusCaveSpawn(spawnInfo))
            return;

        pool.TryGetValue(NPCID.GreenSlime, out float existingWeight);
        pool[NPCID.GreenSlime] = existingWeight + GreenSlimeBonusWeight;
    }

    private static bool IsOlympusCaveSpawn(NPCSpawnInfo spawnInfo)
    {
        int spawnX = spawnInfo.SpawnTileX;
        int spawnY = spawnInfo.SpawnTileY;
        if (spawnInfo.Player == null || !spawnInfo.Player.active || spawnInfo.Player.ZoneDungeon)
            return false;

        return OlympusRangeCaveEcology.IsCaveLocation(spawnX, spawnY - 1);
    }
}
