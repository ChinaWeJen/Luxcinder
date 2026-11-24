using System.IO;
using Terraria.ID;
using Terraria.Utilities;

namespace Luxcinder.Content.World;

internal static class BuildingChest
{
    internal readonly record struct Supply(int Item, int Stack);
    internal sealed record Stock(Supply[] Slots, int RandomSlot, int[] Pool)
    {
        internal Supply[] Resolve(Chest chest)
        {
            if (RandomSlot < 0) return Slots;
            // A chest's roll is independent of load order and other world-generation RNG calls.
            int seed = unchecked(Main.ActiveWorldFileData.Seed ^ (chest.x * 73856093) ^ (chest.y * 19349663));
            var random = new UnifiedRandom(seed);
            var resolved = (Supply[])Slots.Clone();
            resolved[RandomSlot] = new(Pool[random.Next(Pool.Length)], 1);
            return resolved;
        }
    }

    internal static Stock ReadStock(ReadOnlySpan<string> entries, char separator)
    {
        if (entries.Length > Chest.maxItems) throw new InvalidDataException("Too many chest slots.");
        var slots = new Supply[entries.Length];
        int[] pool = [];
        int randomSlot = -1;
        for (int i = 0; i < entries.Length; i++)
        {
            string token = entries[i];
            if (token == "-") continue;
            if (token.StartsWith('?'))
            {
                if (randomSlot >= 0) throw new InvalidDataException("Duplicate chest loot table.");
                pool = token[1..].Split(',').Select(VanillaItem).ToArray();
                if (pool.Distinct().Count() != pool.Length) throw new InvalidDataException(token);
                randomSlot = i;
                continue;
            }
            string[] pair = token.Split(separator);
            int type = VanillaItem(pair[0]);
            if (pair.Length != 2 || !int.TryParse(pair[1], out int count) ||
                count < 1 || count > ContentSamples.ItemsByType[type].maxStack)
                throw new InvalidDataException(token);
            slots[i] = new(type, count);
        }
        return new(slots, randomSlot, pool);
    }

    private static int VanillaItem(string key)
    {
        if (!ItemID.Search.TryGetId(key, out int type) || type <= ItemID.None || type >= ItemID.Count)
            throw new InvalidDataException($"Invalid vanilla chest item '{key}'.");
        return type;
    }

    internal static void Fill(Chest chest, Stock stock)
    {
        var supplies = stock.Resolve(chest);
        for (int i = 0; i < supplies.Length; i++)
        {
            var supply = supplies[i];
            if (supply.Item != 0) chest.item[i] = new Item(supply.Item, supply.Stack);
        }
    }

    internal static bool Place(Point bottomLeft, Item style, string stock)
    {
        int index = WorldGen.PlaceChest(bottomLeft.X, bottomLeft.Y, (ushort)style.createTile, style: style.placeStyle);
        if (index < 0) return false;
        if (!string.IsNullOrEmpty(stock))
            Fill(Main.chest[index], ReadStock(stock.Split(' ', StringSplitOptions.RemoveEmptyEntries), ':'));
        return true;
    }
}
