using Terraria.ID;
using Terraria.ObjectData;

namespace Luxcinder.Content.World.JungleObservatory;

internal static class ObservatoryDressing
{
    internal readonly record struct GeneratedChest(Chest Chest, ushort Tile, int Style);

    internal static Queue<GeneratedChest> CollectGeneratedChests(Rectangle[] cuts)
    {
        var loot = new Queue<GeneratedChest>();
        Rectangle bounds = cuts.Aggregate(Rectangle.Union);
        for (int i = 0; i < Main.chest.Length; i++)
        {
            Chest chest = Main.chest[i];
            if (chest is null) continue;
            Point top = new(chest.x, chest.y);
            Tile tile = Main.tile[top];
            if (!tile.HasTile || !TileID.Sets.BasicChest[tile.TileType]) continue;
            Rectangle box = new(top.X, top.Y, 2, 3); // includes the supporting floor
            if (!bounds.Intersects(box) || !cuts.Any(c => c.Intersects(box))) continue;
            loot.Enqueue(new(chest, tile.TileType, tile.TileFrameX / 36));
            Main.chest[i] = null;
            for (int dx = 0; dx < 2; dx++)
            for (int dy = 0; dy < 2; dy++)
                Main.tile[top.X + dx, top.Y + dy].ClearTile();
        }
        return loot;
    }

    internal static void Place(ObservatoryLayout site, Queue<GeneratedChest> loot)
    {
        foreach (var fitting in site.Plan.Fittings)
        {
            Item item = new(fitting.Item);
            TileObjectData data = TileObjectData.GetTileData(item.createTile, item.placeStyle);
            int left = site.Direction == 1 ? fitting.Left : fitting.Left + data.Width - 1;
            Point top = site.At(left, fitting.Floor - data.Height);
            Point anchor = new(top.X + data.Origin.X, top.Y + data.Origin.Y);
            if (item.createTile is TileID.Containers or TileID.Dressers)
            {
                int index = WorldGen.PlaceChest(anchor.X, anchor.Y, (ushort)item.createTile, style: item.placeStyle);
                if (index >= 0 && fitting.Supplies)
                {
                    Chest chest = Main.chest[index];
                    Stock(chest.item[0], ItemID.RichMahoganyPlatform, 12);
                    Stock(chest.item[1], ItemID.Torch, 12);
                    Stock(chest.item[2], ItemID.RecallPotion, 2);
                    Stock(chest.item[3], ItemID.BottledWater, 4);
                }
                else if (index >= 0 && loot.TryDequeue(out var generated))
                {
                    Main.chest[index].item = generated.Chest.item;
                    Main.chest[index].name = generated.Chest.name;
                }
            }
            else
                WorldGen.PlaceObject(anchor.X, anchor.Y, item.createTile, mute: true, style: item.placeStyle,
                    random: 0, direction: site.Direction * fitting.Facing);
        }
        foreach (var saved in loot)
        {
            // Preserve an overflow chest at its original position if every fitting was used.
            Chest chest = saved.Chest;
            for (int x = chest.x; x < chest.x + 2; x++)
            {
                for (int y = chest.y; y < chest.y + 2; y++) Main.tile[x, y].ClearTile();
                Tile floor = Main.tile[x, chest.y + 2];
                floor.ClearTile();
                floor.HasTile = true;
                floor.TileType = TileID.StoneSlab;
            }
            int index = WorldGen.PlaceChest(chest.x, chest.y + 1, saved.Tile, style: saved.Style);
            if (index < 0) throw new InvalidOperationException("Could not restore observatory overflow chest.");
            Main.chest[index].item = chest.item;
            Main.chest[index].name = chest.name;
        }
    }

    private static void Stock(Item slot, int type, int count)
    {
        slot.SetDefaults(type);
        slot.stack = count;
    }
}
