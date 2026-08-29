#nullable enable
using Microsoft.Xna.Framework;
using Terraria;

namespace Luxcinder.Common;

public static class GroundSnapper
{
    public static bool TrySnapToGround(NPC npc, int maxTiles)
    {
        if (npc == null)
            return false;

        if (!TryFindGroundBelow(npc.Center, maxTiles, out Vector2 groundPos))
            return false;

        npc.Bottom = new Vector2(groundPos.X, groundPos.Y);
        return true;
    }

    public static bool TryFindGroundBelow(Vector2 start, int maxTiles, out Vector2 groundPos)
    {
        int tileX = (int)(start.X / 16f);
        int tileY = (int)(start.Y / 16f);
        tileX = Math.Clamp(tileX, 10, Main.maxTilesX - 10);
        int maxY = Math.Min(Main.maxTilesY - 10, tileY + Math.Max(1, maxTiles));
        int minY = Math.Max(10, tileY - maxTiles);

        if (IsGroundTile(tileX, tileY))
        {
            for (int y = tileY; y >= minY; y--)
            {
                if (!IsGroundTile(tileX, y))
                {
                    tileY = y;
                    break;
                }
            }
        }

        for (int y = tileY; y <= maxY; y++)
        {
            if (IsGroundTile(tileX, y))
            {
                float worldX = tileX * 16f + 8f;
                float worldY = y * 16f;
                groundPos = new Vector2(worldX, worldY);
                return true;
            }
        }

        groundPos = Vector2.Zero;
        return false;
    }

    private static bool IsGroundTile(int x, int y)
    {
        Tile tile = Framing.GetTileSafely(x, y);
        if (!tile.HasTile)
            return false;
        int type = tile.TileType;
        return Main.tileSolid[type] || Main.tileSolidTop[type];
    }
}
