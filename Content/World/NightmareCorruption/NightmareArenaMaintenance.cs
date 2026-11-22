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