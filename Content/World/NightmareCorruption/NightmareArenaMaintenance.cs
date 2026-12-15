using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace Luxcinder.Content.World.NightmareCorruption;

internal static class NightmareArenaMaintenance
{
    internal static bool IsEntrance(Point point, Rectangle chamber, Rectangle structure, bool mirrored)
    {
        int x = mirrored ? chamber.Right - 1 - point.X : point.X - chamber.Left;
        return structure.Contains(point) && x >= -50 && x < 18 && point.Y < chamber.Top + 37;
    }

    // The temporary reservation mask is LihzahrdBrick|ShadowPaint. Vanilla passes that run
    // between reservation and finalization (Pots/Piles/etc.) recognize 226 and can leave
    // Lihzahrd-styled remnants in preserved adjacent air cells. Remove them when finalizing.
    internal static int RemoveLihzahrdRemnants(Rectangle area)
    {
        int removed = 0;
        for (int y = area.Top; y < area.Bottom; y++)
            for (int x = area.Left; x < area.Right; x++)
            {
                if (!WorldGen.InWorld(x, y, 1))
                    continue;
                Tile tile = Main.tile[x, y];
                if (!tile.HasTile)
                    continue;
                if (tile.TileType == TileID.LihzahrdBrick)
                {
                    WorldGen.KillTile(x, y, false, false, true);
                    WorldGen.SquareTileFrame(x, y, true);
                    removed++;
                }
                else if (tile.TileType == TileID.Pots && IsLihzahrdPot(tile))
                {
                    RemoveLihzahrdPot(tile, x, y);
                    removed++;
                }
            }
        return removed;
    }

    private static bool IsLihzahrdPot(Tile tile)
    {
        // PlacePot writes style * 36 + 0/18 into frameY; styles 28..30 are the Lihzahrd set.
        int style = tile.TileFrameY / 36;
        return style is 28 or 29 or 30;
    }

    private static void RemoveLihzahrdPot(Tile tile, int x, int y)
    {
        int left = x - (tile.TileFrameX % 36 >= 18 ? 1 : 0);
        int top = y - (tile.TileFrameY % 36 >= 18 ? 1 : 0);
        for (int dx = 0; dx < 2; dx++)
            for (int dy = 0; dy < 2; dy++)
            {
                int px = left + dx;
                int py = top + dy;
                if (!WorldGen.InWorld(px, py, 1))
                    continue;
                Tile part = Main.tile[px, py];
                if (part.HasTile && part.TileType == TileID.Pots)
                {
                    WorldGen.KillTile(px, py, false, false, true);
                    WorldGen.SquareTileFrame(px, py, true);
                }
            }
    }

    internal static int RemoveGeneratedEntrancePlatforms(Rectangle chamber, Rectangle structure, bool mirrored)
    {
        int removed = 0;
        for (int y = structure.Top; y < chamber.Top + 37; y++)
            for (int x = structure.Left; x < structure.Right; x++)
            {
                if (!WorldGen.InWorld(x, y, 1) || !IsEntrance(new Point(x, y), chamber, structure, mirrored))
                    continue;
                Tile tile = Main.tile[x, y];
                // Only the old generator's Ebonwood/deep-purple signature; leave unrelated furniture intact.
                if (!tile.HasTile || tile.TileType != TileID.Platforms || tile.TileFrameY / 18 != 3 || tile.TileColor != PaintID.DeepPurplePaint)
                    continue;
                WorldGen.KillTile(x, y, false, false, true);
                WorldGen.SquareTileFrame(x, y, true);
                removed++;
            }
        return removed;
    }
}