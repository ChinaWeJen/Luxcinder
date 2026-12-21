using System;
using System.Collections.Generic;
using System.IO;
using Luxcinder.Functions.Networking;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace Luxcinder.Functions.Features.LockedItems;

public sealed partial class LuxLockedItemPlayer
{
    private const string RelicBagSaveKey = "LuxRelicBag";
    private readonly List<Item> _relics = [];
    private readonly HashSet<int> _serverRelicTypes = [];
    private bool _relicTypesDirty;

    internal int RelicCount => _relics.Count;
    internal Item GetRelic(int slot) => (uint)slot < _relics.Count ? _relics[slot] : null;

    private void SaveRelicBag(TagCompound tag)
    {
        if (_relics.Count > 0)
            tag[RelicBagSaveKey] = _relics.ConvertAll(ItemIO.Save);
    }

    private void LoadRelicBag(TagCompound tag)
    {
        _relics.Clear();
        foreach (TagCompound itemTag in tag.GetList<TagCompound>(RelicBagSaveKey))
        {
            Item item = ItemIO.Load(itemTag);
            if (!item.IsAir)
                _relics.Add(item);
        }
    }

    internal static bool HasRelicOrInventoryItem(Player player, int type)
    {
        if (player.HasItem(type))
            return true;

        LuxLockedItemPlayer bag = player.GetModPlayer<LuxLockedItemPlayer>();
        return Main.netMode == NetmodeID.Server
            ? bag._serverRelicTypes.Contains(type)
            : bag._relics.Exists(item => item.type == type);
    }

    internal bool TryStoreRelic(Item item)
    {
        if (!LuxLockedItem.IsLocked(item))
            return false;

        _relics.Add(item);
        item.favorited = false;
        SetKeepInInventory(item, false);
        _relicTypesDirty = true;
        return true;
    }

    private void StoreIncomingRelics()
    {
        bool changed = false;
        for (int slot = 0; slot < LuxLockedSlotSystem.MainInventorySlotCount; slot++)
        {
            Item item = Player.inventory[slot];
            if (!LuxLockedItem.IsLocked(item) ||
                item.TryGetGlobalItem(out LuxLockedItemIdentityGlobalItem identity) && identity.KeepInInventory)
                continue;

            TryStoreRelic(item);
            Player.inventory[slot] = new Item();
            changed = true;
        }

        if (changed)
            Recipe.FindRecipes();
    }

    internal bool ClickRelic(int slot, bool toInventory)
    {
        Item stored = GetRelic(slot);
        if (toInventory)
        {
            if (!Main.mouseItem.IsAir || stored == null || !TryFindEmptyMainInventorySlot(out int inventorySlot))
                return false;

            SetKeepInInventory(stored, true);
            RemoveRelicAt(slot);
            StoreExistingItem(stored, inventorySlot);
            return true;
        }

        Item cursor = Main.mouseItem;
        if (!cursor.IsAir)
        {
            if (!TryStoreRelic(cursor))
                return false;
        }
        else if (stored == null)
        {
            return false;
        }

        if (stored != null)
        {
            if (cursor.IsAir)
                RemoveRelicAt(slot);
            else
            {
                _relics[slot] = cursor;
                RemoveRelicAt(_relics.Count - 1);
            }
            SetKeepInInventory(stored, true);
        }
        Main.mouseItem = stored ?? new Item();
        return true;
    }

    internal Item TakeRelic(Predicate<Item> match)
    {
        int slot = _relics.FindIndex(match);
        if (slot < 0)
            return null;

        Item item = _relics[slot];
        RemoveRelicAt(slot);
        return item;
    }

    private void RemoveRelicAt(int slot)
    {
        _relics.RemoveAt(slot);
        _relicTypesDirty = true;
    }

    private static void SetKeepInInventory(Item item, bool keep)
    {
        if (item.TryGetGlobalItem(out LuxLockedItemIdentityGlobalItem identity))
            identity.KeepInInventory = keep;
    }

    private void SyncRelicTypes()
    {
        if (!_relicTypesDirty || Main.netMode != NetmodeID.MultiplayerClient)
            return;

        _relicTypesDirty = false;
        HashSet<int> types = [];
        foreach (Item item in _relics)
            types.Add(item.type);

        ModPacket packet = Mod.GetPacket();
        packet.Write((byte)LuxPacketId.RelicBag_Possession);
        packet.Write(types.Count);
        foreach (int type in types)
            packet.Write(type);
        packet.Send();
    }

    internal static void ReceiveRelicTypes(BinaryReader reader, int sender)
    {
        if (Main.netMode != NetmodeID.Server || (uint)sender >= Main.maxPlayers || !Main.player[sender].active ||
            reader.BaseStream.Length - reader.BaseStream.Position < sizeof(int))
            return;

        int count = reader.ReadInt32();
        if (count < 0 || count > ItemLoader.ItemCount ||
            reader.BaseStream.Length - reader.BaseStream.Position < (long)count * sizeof(int))
            return;

        HashSet<int> types = Main.player[sender].GetModPlayer<LuxLockedItemPlayer>()._serverRelicTypes;
        types.Clear();
        for (int slot = 0; slot < count; slot++)
        {
            int type = reader.ReadInt32();
            if (type > 0 && type < ItemLoader.ItemCount && ItemLoader.GetItem(type) is ILuxLockedItem)
                types.Add(type);
        }
    }
}
