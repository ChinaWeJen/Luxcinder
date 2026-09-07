#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;

namespace Luxcinder.Content.NPCs.TownNPCs.Rania;

internal static class RaniaSpawnUtil
{
    internal static Vector2 FindReasonableSpawnPosBottomCenter(int baseTileX, int baseTileY, int npcWidth, int npcHeight)
    {
        Vector2 fallback = new Vector2(Main.spawnTileX * 16f + 8f, Main.spawnTileY * 16f - 16f);

        int attempts = 80;
        for (int attempt = 0; attempt < attempts; attempt++)
        {
            int tileX = Utils.Clamp(baseTileX + Main.rand.Next(-10, 11), 10, Main.maxTilesX - 11);
            int tileY = Utils.Clamp(baseTileY - Main.rand.Next(6, 14), 10, Main.maxTilesY - 11);

            int foundSolidY = -1;
            int scanEnd = Math.Min(tileY + 160, Main.maxTilesY - 11);
            for (int yy = tileY; yy <= scanEnd; yy++)
            {
                if (!WorldGen.SolidOrSlopedTile(tileX, yy))
                    continue;
                foundSolidY = yy;
                break;
            }

            if (foundSolidY == -1)
                continue;

            // 鎸夌収 NPC.NewNPC 的习惯：传入的是“底部中心”坐标更稳（兼容原先实现）。
            Vector2 bottomCenter = new Vector2(tileX * 16f + 8f, foundSolidY * 16f - 16f);
            if (Collision.SolidCollision(bottomCenter - new Vector2(npcWidth * 0.5f, npcHeight), npcWidth, npcHeight))
                continue;

            return bottomCenter;
        }

        return fallback;
    }
}
