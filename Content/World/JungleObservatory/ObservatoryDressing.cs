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
            if (fitting.Item < 0)
            {
                BuildingModFurniture.Place(fitting.Item, site.At(fitting.Left, fitting.Floor), fitting.Facing, site.Direction);
                continue;
            }
            Item item = new(fitting.Item);
            TileObjectData data = TileObjectData.GetTileData(item.createTile, item.placeStyle);
            int left = site.Direction == 1 ? fitting.Left : fitting.Left + data.Width - 1;
            Point top = site.At(left, fitting.Floor - data.Height);
            Point anchor = new(top.X + data.Origin.X, top.Y + data.Origin.Y);
            if (item.createTile is TileID.Containers or TileID.Containers2 or TileID.Dressers)
            {
                int index = WorldGen.PlaceChest(anchor.X, anchor.Y, (ushort)item.createTile, style: item.placeStyle);
                if (index >= 0) FillChest(Main.chest[index], fitting.Supplies, loot);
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

    private static void FillChest(Chest chest, BuildingChest.Stock stock, Queue<GeneratedChest> loot)
    {
        var supplies = stock.Resolve(chest);
        // Keep displaced vanilla inventories intact, including their prefixes and custom names.
        if (loot.TryPeek(out var generated) && generated.Chest.item.Count(slot => slot is null || slot.IsAir) >= supplies.Count(s => s.Item != 0))
        {
            loot.Dequeue();
            chest.item = generated.Chest.item;
            chest.name = generated.Chest.name;
        }
        int next = 0;
        for (int i = 0; i < supplies.Length; i++)
        {
            var supply = supplies[i];
            if (supply.Item == 0) continue;
            if (chest.item[i] is { IsAir: false } existing)
            {
                while ((next < supplies.Length && supplies[next].Item != 0) || chest.item[next] is { IsAir: false }) next++;
                chest.item[next++] = existing;
            }
            chest.item[i] = new Item(supply.Item, supply.Stack);
        }
    }
}
