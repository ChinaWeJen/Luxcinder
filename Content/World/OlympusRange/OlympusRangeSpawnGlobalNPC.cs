using System.Collections.Generic;
using Luxcinder.Content.NPCs.Enemies.GoldenGuards;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.World.OlympusRange;

public sealed class OlympusRangeSpawnGlobalNPC : GlobalNPC
{
    private const float GuardSpawnWeight = 0.32f;
    private const float MechanicalFlySpawnWeight = 0.24f;
    private const float HolyRelicDomeSpawnWeight = 0.10f;
    private const float TempleSpawnWeightMultiplier = 1.5f;

    private static int _spawnLogCooldown;

    public override void EditSpawnPool(IDictionary<int, float> pool, NPCSpawnInfo spawnInfo)
    {
        bool logThisTime = _spawnLogCooldown <= 0;
        if (logThisTime)
            _spawnLogCooldown = 120;

        if (TryGetOlympusCaveDepthBand(spawnInfo, out OlympusRootCaveDepthBand band))
        {
            if (logThisTime)
                Mod.Logger.Info($"[OlympusSpawn] cave band={band}, poolCount={pool.Count}");
            AddCaveSpawnWeights(pool, band);
            return;
        }

        if (!IsOlympusSurfaceRange(spawnInfo))
        {
            if (logThisTime)
            {
                bool hasRegion = OlympusRangeWorldSystem.TryGetRegion(out int l, out int r);
                bool hasBounds = OlympusRangeWorldSystem.TryGetVerticalBounds(out int p, out int b);
                Mod.Logger.Info($"[OlympusSpawn] outside range (region={hasRegion}[{l}-{r}], bounds={hasBounds}, spawnX={spawnInfo.SpawnTileX}, spawnY={spawnInfo.SpawnTileY}, day={Main.dayTime})");
            }
            return;
        }

        if (IsEventActive())
        {
            if (logThisTime)
                Mod.Logger.Info("[OlympusSpawn] in range but event active, pool untouched");
            return;
        }

        pool.Clear();
        if (logThisTime)
            Mod.Logger.Info($"[OlympusSpawn] surface pool cleared, day={Main.dayTime}");

        if (!Main.dayTime)
        {
            if (logThisTime)
                Mod.Logger.Info("[OlympusSpawn] night, specials skipped");
            return;
        }

        float weightMultiplier = IsTempleSpawn(spawnInfo)
            ? TempleSpawnWeightMultiplier
            : 1f;
        AddSpawnWeight(pool, ModContent.NPCType<Guard>(), GuardSpawnWeight * weightMultiplier);
        AddSpawnWeight(pool, ModContent.NPCType<MechanicalFly>(), MechanicalFlySpawnWeight * weightMultiplier);
        int holyRelicDomeType = ModContent.NPCType<HolyRelicDome>();
        if (NPC.CountNPCS(holyRelicDomeType) == 0)
            AddSpawnWeight(pool, holyRelicDomeType, HolyRelicDomeSpawnWeight * weightMultiplier);
    }

    private static bool IsEventActive()
    {
        return Main.bloodMoon ||
            Main.eclipse ||
            Main.pumpkinMoon ||
            Main.snowMoon ||
            (Main.invasionType != 0 && Main.invasionSize > 0);
    }

    private static void AddCaveSpawnWeights(IDictionary<int, float> pool, OlympusRootCaveDepthBand band)
    {
        switch (band)
        {
            case OlympusRootCaveDepthBand.Upper:
                AddSpawnWeight(pool, NPCID.GreenSlime, 0.28f);
                AddSpawnWeight(pool, NPCID.BlueSlime, 0.18f);
                AddSpawnWeight(pool, NPCID.CaveBat, 0.22f);
                break;

            case OlympusRootCaveDepthBand.Middle:
                AddSpawnWeight(pool, NPCID.CaveBat, 0.42f);
                AddSpawnWeight(pool, NPCID.BlackSlime, 0.22f);
                AddSpawnWeight(pool, NPCID.GiantWormHead, 0.12f);
                break;

            case OlympusRootCaveDepthBand.Deep:
                AddSpawnWeight(pool, NPCID.BlackSlime, 0.38f);
                AddSpawnWeight(pool, NPCID.CaveBat, 0.30f);
                AddSpawnWeight(pool, NPCID.GiantWormHead, 0.20f);
                AddSpawnWeight(pool, NPCID.Skeleton, 0.12f);
                AddSpawnWeight(pool, NPCID.UndeadMiner, 0.06f);
                break;
        }
    }

    private static bool IsOlympusSurfaceRange(NPCSpawnInfo spawnInfo)
    {
        Player player = spawnInfo.Player;
        if (player == null || !player.active || player.dead || player.ZoneDungeon)
            return false;

        int spawnX = spawnInfo.SpawnTileX;
        int spawnY = spawnInfo.SpawnTileY;
        if (!OlympusRangeWorldSystem.TryGetRegion(out int left, out int right) ||
            spawnX < left ||
            spawnX > right)
        {
            return false;
        }

        if (OlympusRangeCaveEcology.IsCaveLocation(spawnX, spawnY - 1))
            return false;

        if (!OlympusRangeWorldSystem.TryGetVerticalBounds(out int peakY, out int rangeBaseY))
            return false;

        return spawnY >= peakY - 24 && spawnY <= rangeBaseY + 36;
    }

    private static bool IsTempleSpawn(NPCSpawnInfo spawnInfo)
    {
        if (!OlympusRangeWorldSystem.TryGetTempleBounds(out int left, out int right, out int top, out int bottom))
            return false;

        const int HorizontalPadding = 50;
        const int VerticalPadding = 60;
        int spawnX = spawnInfo.SpawnTileX;
        int spawnY = spawnInfo.SpawnTileY;
        return spawnX >= left - HorizontalPadding &&
            spawnX <= right + HorizontalPadding &&
            spawnY >= top - VerticalPadding &&
            spawnY <= bottom + VerticalPadding;
    }

    public override void EditSpawnRate(Player player, ref int spawnRate, ref int maxSpawns)
    {
        if (player == null ||
            !OlympusRangeCaveEcology.TryGetDepthBand(
                (int)(player.Center.X / 16f),
                (int)(player.Center.Y / 16f),
                out OlympusRootCaveDepthBand band))
        {
            return;
        }

        spawnRate = (int)(spawnRate * (band == OlympusRootCaveDepthBand.Deep ? 0.82f : 0.90f));
        maxSpawns += band == OlympusRootCaveDepthBand.Deep ? 2 : 1;
    }

    private static bool TryGetOlympusCaveDepthBand(
        NPCSpawnInfo spawnInfo,
        out OlympusRootCaveDepthBand band)
    {
        int spawnX = spawnInfo.SpawnTileX;
        int spawnY = spawnInfo.SpawnTileY;
        if (spawnInfo.Player == null || !spawnInfo.Player.active || spawnInfo.Player.ZoneDungeon)
        {
            band = OlympusRootCaveDepthBand.Upper;
            return false;
        }

        return OlympusRangeCaveEcology.TryGetDepthBand(spawnX, spawnY - 1, out band);
    }

    private static void AddSpawnWeight(IDictionary<int, float> pool, int npcType, float weight)
    {
        pool.TryGetValue(npcType, out float existingWeight);
        pool[npcType] = existingWeight + weight;
    }
}
