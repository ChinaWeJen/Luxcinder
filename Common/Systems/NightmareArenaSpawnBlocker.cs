using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Common.Systems;

/// <summary>
/// 梦魇建筑（场地）内**禁止原版自然刷怪**：
/// 刷怪池按落点判定，玩家在场地里时再把 maxSpawns 压成 0 做双保险。
/// Boss 自己召唤的实体不走原版刷怪池，不受影响。
/// </summary>
internal sealed class NightmareArenaSpawnBlocker : GlobalNPC
{
    /// <summary>场地外沿再多算几格，避免门框边缘漏刷。</summary>
    private const int MarginTiles = 8;

    public override void EditSpawnPool(IDictionary<int, float> pool, NPCSpawnInfo spawnInfo)
    {
        if (IsInsideArena(spawnInfo.SpawnTileX, spawnInfo.SpawnTileY))
            pool.Clear();
    }

    public override void EditSpawnRate(Player player, ref int spawnRate, ref int maxSpawns)
    {
        if (player is null || !player.active)
            return;

        if (IsInsideArena((int)(player.Center.X / 16f), (int)(player.Center.Y / 16f)))
            maxSpawns = 0;
    }

    internal static bool IsInsideArena(int tileX, int tileY)
    {
        Rectangle bounds = NightmarePlaceCorruptionGen.BuildingBounds;
        if (bounds == Rectangle.Empty)
            return false;

        return tileX >= bounds.Left - MarginTiles && tileX <= bounds.Right + MarginTiles
            && tileY >= bounds.Top - MarginTiles && tileY <= bounds.Bottom + MarginTiles;
    }
}
