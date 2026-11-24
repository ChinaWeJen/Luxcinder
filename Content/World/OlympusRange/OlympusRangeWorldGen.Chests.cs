using Terraria;
using Terraria.ID;
using Luxcinder.Content.World.FangCrimson;

namespace Luxcinder.Content.World.OlympusRange;

public static partial class OlympusRangeWorldGen
{
    private static bool IsLooseVanillaChest(Chest chest, Rectangle area)
    {
        if (!WorldGen.InWorld(chest.x, chest.y, 5) || !string.IsNullOrEmpty(chest.name)) return false;
        Tile top = Main.tile[chest.x, chest.y];
        if (!top.HasTile || top.TileType != TileID.Containers || top.TileFrameY != 0 || top.TileFrameX < 0 || top.TileFrameX % 36 != 0)
            return false;
        int style = top.TileFrameX / 36;
        if (style >= Chest.chestItemSpawn.Length || Chest.chestItemSpawn[style] is not
            (ItemID.Chest or ItemID.GoldChest or ItemID.WaterChest or ItemID.IceChest or ItemID.IvyChest)) return false;
        // Locked and unlocked gold chests drop the same item. Only its normal placement style may move.
        if (ContentSamples.ItemsByType[Chest.chestItemSpawn[style]].placeStyle != style) return false;
        for (int x = area.Left; x < area.Right; x++)
            for (int y = area.Top; y < area.Bottom; y++)
            {
                Tile t = Main.tile[x, y];
                int wall = t.WallType;
                if (wall >= WallID.Count || Main.wallHouse[wall] || Main.wallDungeon[wall] ||
                    wall is WallID.LivingWoodUnsafe or WallID.LihzahrdBrickUnsafe or WallID.SandstoneBrick or WallID.HiveUnsafe ||
                    t.RedWire || t.BlueWire || t.YellowWire || t.GreenWire || t.HasActuator) return false;
                if (t.HasTile && (t.TileType >= TileID.Count || Main.tileDungeon[t.TileType] ||
                    t.TileType is TileID.LivingWood or TileID.LivingMahogany or TileID.Cloud or TileID.RainCloud or
                        TileID.SnowCloud or TileID.SandstoneBrick or TileID.LihzahrdBrick)) return false;
                int dx = x - chest.x, dy = y - chest.y;
                if ((uint)dx < 2 && (uint)dy < 2 && (!t.HasTile || t.TileType != TileID.Containers ||
                    t.TileFrameX != top.TileFrameX + dx * 18 || t.TileFrameY != dy * 18)) return false;
            }
        return true;
    }

    private sealed record LooseChest(int Slot, Chest Original, int Style)
    {
        internal bool Touches(Column[] footprint) => Array.Exists(footprint, c =>
            c.X >= Original.x && c.X <= Original.x + 1 && c.Top <= Original.y + 2 && c.Bottom >= Original.y);

        internal IEnumerable<Column> Columns()
        {
            yield return new(Original.x, Original.y, Original.y + 1);
            yield return new(Original.x + 1, Original.y, Original.y + 1);
        }

        internal void Remove()
        {
            Main.chest[Slot] = null;
            for (int dx = 0; dx < 2; dx++)
                for (int dy = 0; dy < 2; dy++) Main.tile[Original.x + dx, Original.y + dy].ClearTile();
        }

        internal bool TryRehouse(OlympusRangeContext ctx)
        {
            foreach (int step in new[] { 0, 2 })
                for (int d = 0; d < ctx.Region.Width; d++)
                    if (TryShelf(Original.x - d, step) || d > 0 && TryShelf(Original.x + d, step)) return true;
            return false;

            bool TryShelf(int x, int maxStep)
            {
                int i = x - ctx.Region.StartX;
                if (i < 0 || i + 1 >= ctx.Region.Width || x + 1 >= ctx.LeftPeak - SummitRadius && x <= ctx.RightPeak + SummitRadius)
                    return false;
                int westY = ctx.MountainSurfaceTargets[i], eastY = ctx.MountainSurfaceTargets[i + 1];
                int floor = Math.Min(westY, eastY), step = Math.Abs(westY - eastY);
                if (step > maxStep) return false;
                for (int dx = 0; dx < 2; dx++)
                {
                    int col = i + dx, target = ctx.MountainSurfaceTargets[col];
                    if (ctx.NativeToe[col] || Borrowed(ctx, col) ||
                        ctx.SurfaceAirTop[col] > floor - 2 || !WorldGen.SolidTile(x + dx, target)) return false;
                    for (int y = floor - 2; y < target; y++)
                        if (Main.tile[x + dx, y].HasTile || Main.tile[x + dx, y].LiquidAmount > 0) return false;
                }
                int lowX = westY > eastY ? x : x + 1;
                var previous = new FangArenaTileSnapshot[step];
                for (int dy = 0; dy < step; dy++)
                {
                    previous[dy] = new(Main.tile[lowX, floor + dy]);
                    SetTile(lowX, floor + dy, TileID.Stone);
                }
                int placed = WorldGen.PlaceChest(x, floor - 1, TileID.Containers, style: Style);
                if (placed < 0)
                {
                    for (int dy = 0; dy < step; dy++) previous[dy].Restore(Main.tile[lowX, floor + dy]);
                    return false;
                }
                Main.chest[placed].item = Original.item;
                Main.chest[placed].name = Original.name;
                return true;
            }
        }
    }
}
