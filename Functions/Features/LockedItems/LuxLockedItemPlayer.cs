using System.Collections.Generic;
using Luxcinder.Content.World.OlympusRange;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.UI;

namespace Luxcinder.Functions.Features.LockedItems;

[LegacyName("bN")]
public sealed partial class LuxLockedItemPlayer : ModPlayer
{
    private const string DeathRestoreSaveKey = "LuxLockedItemsPendingDeathRestore";
    private const int CursorInventorySlot = 58;

    private readonly List<Item> _pendingDeathRestore = [];
    private readonly HashSet<string> _seenInstanceIds = [];

    public override void SaveData(TagCompound tag)
    {
        SaveRelicBag(tag);
        if (_pendingDeathRestore.Count == 0)
            return;

        List<TagCompound> serializedItems = [];
        foreach (Item item in _pendingDeathRestore)
            serializedItems.Add(ItemIO.Save(item));
        tag[DeathRestoreSaveKey] = serializedItems;
    }

    public override void LoadData(TagCompound tag)
    {
        LoadRelicBag(tag);
        _pendingDeathRestore.Clear();
        foreach (TagCompound itemTag in tag.GetList<TagCompound>(DeathRestoreSaveKey))
            _pendingDeathRestore.Add(ItemIO.Load(itemTag));
    }

    public override void OnEnterWorld()
    {
        RestorePendingDeathItems();
        _relicTypesDirty = true;
    }

    public override void PostUpdate()
    {
        if (Player.whoAmI != Main.myPlayer)
            return;

        if (LuxLockedItem.HasDebugBypass(Player))
        {
            DisableProtectionForDebugging();
            SyncRelicTypes();
            return;
        }

        RestoreDebugBypassState();
        ProtectMainInventory();
        RecoverFromArray(Player.inventory, LuxLockedSlotSystem.MainInventorySlotCount);
        RecoverFromArray(Player.bank.item, 0);
        RecoverFromArray(Player.bank2.item, 0);
        RecoverFromArray(Player.bank3.item, 0);
        RecoverFromArray(Player.bank4.item, 0);
        RecoverFromOpenWorldChest();
        RecoverTrashItem();
        RemoveDuplicateLockedInstances();

        if (!Player.dead)
        {
            RestorePendingDeathItems();
            StoreIncomingRelics();
        }
        SyncRelicTypes();
    }

    public override bool ShiftClickSlot(Item[] inventory, int context, int slot)
    {
        Item item = inventory != null && slot >= 0 && slot < inventory.Length
            ? inventory[slot]
            : null;
        if (LuxLockedItem.HasDebugBypass(Player) || !LuxLockedItem.IsLocked(item))
            return false;

        bool fromWorldChest = context == ItemSlot.Context.ChestItem && Player.chest >= 0 &&
            LuxLockedItem.CanTakeFromWorldChest(item);
        if (!LuxLockedSlotSystem.IsMainInventorySlot(inventory, slot) && !fromWorldChest)
            return true;

        TryStoreRelic(item);
        inventory[slot] = new Item();
        if (fromWorldChest && Main.netMode == NetmodeID.MultiplayerClient)
            NetMessage.SendData(MessageID.SyncChestItem, number: Player.chest, number2: slot);
        Recipe.FindRecipes();
        Terraria.Audio.SoundEngine.PlaySound(SoundID.Grab);
        return true;
    }

    public override bool CanSellItem(NPC vendor, Item[] shopInventory, Item item)
        => LuxLockedItem.HasDebugBypass(Player) || !LuxLockedItem.IsLocked(item);

    public override bool PreKill(
        double damage,
        int hitDirection,
        bool pvp,
        ref bool playSound,
        ref bool genGore,
        ref PlayerDeathReason damageSource)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient && Player.whoAmI != Main.myPlayer)
            return true;

        if (LuxLockedItem.HasDebugBypass(Player) || OlympusDarkSeaDeath.KeepsInventory(Player))
            return true;

        if (Player.difficulty != PlayerDifficultyID.MediumCore &&
            Player.difficulty != PlayerDifficultyID.Hardcore)
        {
            return true;
        }

        MoveLockedItemsToDeathRestore(Player.inventory);
        MoveLockedItemsToDeathRestore(Player.miscEquips);
        if (Player.whoAmI == Main.myPlayer && LuxLockedItem.IsLocked(Main.mouseItem))
        {
            _pendingDeathRestore.Add(Main.mouseItem);
            Main.mouseItem = new Item();
        }

        return true;
    }

    public override void OnRespawn() => RestorePendingDeathItems();

    private void ProtectMainInventory()
    {
        int count = System.Math.Min(LuxLockedSlotSystem.MainInventorySlotCount, Player.inventory.Length);
        for (int slot = 0; slot < count; slot++)
        {
            Item item = Player.inventory[slot];
            if (LuxLockedItem.IsLocked(item))
                item.favorited = true;
        }
    }

    private void DisableProtectionForDebugging()
    {
        SetDebugBypassForArray(Player.inventory, enabled: true);
        SetDebugBypassForArray(Player.miscEquips, enabled: true);
        SetDebugBypassForArray(Player.bank.item, enabled: true);
        SetDebugBypassForArray(Player.bank2.item, enabled: true);
        SetDebugBypassForArray(Player.bank3.item, enabled: true);
        SetDebugBypassForArray(Player.bank4.item, enabled: true);
        LuxLockedItem.SetDebugBypass(Player.trashItem, enabled: true);
        LuxLockedItem.SetDebugBypass(Main.mouseItem, enabled: true);
        SetDebugBypassForOpenChest(enabled: true);
    }

    private void RestoreDebugBypassState()
    {
        SetDebugBypassForArray(Player.inventory, enabled: false);
        SetDebugBypassForArray(Player.miscEquips, enabled: false);
        SetDebugBypassForArray(Player.bank.item, enabled: false);
        SetDebugBypassForArray(Player.bank2.item, enabled: false);
        SetDebugBypassForArray(Player.bank3.item, enabled: false);
        SetDebugBypassForArray(Player.bank4.item, enabled: false);
        LuxLockedItem.SetDebugBypass(Player.trashItem, enabled: false);
        LuxLockedItem.SetDebugBypass(Main.mouseItem, enabled: false);
        SetDebugBypassForOpenChest(enabled: false);
    }

    private static void SetDebugBypassForArray(Item[] items, bool enabled)
    {
        if (items == null)
            return;

        for (int slot = 0; slot < items.Length; slot++)
            LuxLockedItem.SetDebugBypass(items[slot], enabled);
    }

    private void SetDebugBypassForOpenChest(bool enabled)
    {
        int chestIndex = Player.chest;
        if (chestIndex < 0 || chestIndex >= Main.maxChests || Main.chest[chestIndex] == null)
            return;

        SetDebugBypassForArray(Main.chest[chestIndex].item, enabled);
    }

    private void RecoverFromArray(Item[] items, int startIndex)
    {
        if (items == null)
            return;

        for (int slot = startIndex; slot < items.Length; slot++)
        {
            if (LuxLockedItem.IsLocked(items[slot]))
                TryMoveFromArray(items, slot);
        }
    }

    private void RecoverFromOpenWorldChest()
    {
        int chestIndex = Player.chest;
        if (chestIndex < 0 || chestIndex >= Main.maxChests)
            return;

        Chest chest = Main.chest[chestIndex];
        if (chest == null)
            return;

        for (int slot = 0; slot < chest.item.Length; slot++)
        {
            Item item = chest.item[slot];
            if (!LuxLockedItem.IsLocked(item) || LuxLockedItem.CanTakeFromWorldChest(item) ||
                !TryMoveFromArray(chest.item, slot))
                continue;

            if (Main.netMode == NetmodeID.MultiplayerClient)
                NetMessage.SendData(MessageID.SyncChestItem, number: chestIndex, number2: slot);
        }
    }

    private void RecoverTrashItem()
    {
        Item item = Player.trashItem;
        if (!TryStoreRelic(item))
            return;

        Player.trashItem = new Item();
    }

    internal void RecoverClosedInventoryCursor()
    {
        Item item = Main.mouseItem;
        Main.mouseItem = new Item();
        if (!TryGiveToMainInventory(item) && !TryStoreRelic(item))
            _pendingDeathRestore.Add(item);
    }

    private bool TryMoveFromArray(Item[] sourceItems, int sourceSlot)
    {
        if (IsInventoryCursorMirror(sourceItems, sourceSlot) || !TryStoreRelic(sourceItems[sourceSlot]))
        {
            return false;
        }

        sourceItems[sourceSlot] = new Item();
        return true;
    }

    private bool TryGiveToMainInventory(Item item)
    {
        if (!LuxLockedItem.IsLocked(item) || !TryFindEmptyMainInventorySlot(out int storedSlot))
            return false;

        StoreExistingItem(item, storedSlot);
        return true;
    }

    internal bool TryReceiveLockedItem(Item item)
        => Player.whoAmI == Main.myPlayer && !LuxLockedItem.HasDebugBypass(Player) && TryStoreRelic(item) ||
            TryGiveToMainInventory(item);

    private bool TryFindEmptyMainInventorySlot(out int storedSlot)
    {
        storedSlot = -1;

        int count = System.Math.Min(LuxLockedSlotSystem.MainInventorySlotCount, Player.inventory.Length);
        for (int slot = 0; slot < count; slot++)
        {
            if (!Player.inventory[slot].IsAir)
                continue;

            storedSlot = slot;
            return true;
        }

        return false;
    }

    private void StoreExistingItem(Item item, int storedSlot)
    {
        item.favorited = true;
        Player.inventory[storedSlot] = item;
        Recipe.FindRecipes();
        if (Main.netMode != NetmodeID.SinglePlayer)
            NetMessage.SendData(MessageID.SyncEquipment, number: Player.whoAmI, number2: storedSlot);
    }

    private void RemoveDuplicateLockedInstances()
    {
        _seenInstanceIds.Clear();
        bool changed = false;

        if (Main.playerInventory && LuxLockedItem.TryGetInstanceId(Main.mouseItem, out string mouseInstanceId))
            _seenInstanceIds.Add(mouseInstanceId);

        for (int slot = _relics.Count - 1; slot >= 0; slot--)
        {
            if (!LuxLockedItem.TryGetInstanceId(_relics[slot], out string instanceId) || _seenInstanceIds.Add(instanceId))
                continue;

            RemoveRelicAt(slot);
            changed = true;
        }

        changed |= RemoveDuplicatesFromArray(Player.inventory, _seenInstanceIds, PlayerItemSlotID.Inventory0);
        changed |= RemoveDuplicatesFromArray(Player.miscEquips, _seenInstanceIds, PlayerItemSlotID.Misc0);
        changed |= RemoveDuplicatesFromArray(Player.bank.item, _seenInstanceIds);
        changed |= RemoveDuplicatesFromArray(Player.bank2.item, _seenInstanceIds);
        changed |= RemoveDuplicatesFromArray(Player.bank3.item, _seenInstanceIds);
        changed |= RemoveDuplicatesFromArray(Player.bank4.item, _seenInstanceIds);

        if (LuxLockedItem.TryGetInstanceId(Player.trashItem, out string trashInstanceId) &&
            !_seenInstanceIds.Add(trashInstanceId))
        {
            Player.trashItem = new Item();
            changed = true;
        }

        int chestIndex = Player.chest;
        if (chestIndex >= 0 && chestIndex < Main.maxChests && Main.chest[chestIndex] != null)
        {
            Item[] chestItems = Main.chest[chestIndex].item;
            for (int slot = 0; slot < chestItems.Length; slot++)
            {
                if (!LuxLockedItem.TryGetInstanceId(chestItems[slot], out string instanceId) || _seenInstanceIds.Add(instanceId))
                    continue;

                chestItems[slot] = new Item();
                changed = true;
                if (Main.netMode == NetmodeID.MultiplayerClient)
                    NetMessage.SendData(MessageID.SyncChestItem, number: chestIndex, number2: slot);
            }
        }

        if (changed)
            Recipe.FindRecipes();
    }

    private bool RemoveDuplicatesFromArray(Item[] items, HashSet<string> seenInstanceIds, int firstSyncSlot = -1)
    {
        if (items == null)
            return false;

        bool changed = false;
        for (int slot = 0; slot < items.Length; slot++)
        {
            if (IsInventoryCursorMirror(items, slot) ||
                !LuxLockedItem.TryGetInstanceId(items[slot], out string instanceId) || seenInstanceIds.Add(instanceId))
                continue;

            items[slot] = new Item();
            changed = true;
            if (firstSyncSlot >= 0 && Main.netMode != NetmodeID.SinglePlayer)
                NetMessage.SendData(MessageID.SyncEquipment, number: Player.whoAmI, number2: firstSyncSlot + slot);
        }

        return changed;
    }

    private bool IsInventoryCursorMirror(Item[] items, int slot) =>
        slot == CursorInventorySlot && ReferenceEquals(items, Player.inventory) && Main.playerInventory &&
        LuxLockedItem.TryGetInstanceId(Main.mouseItem, out string cursorId) &&
        LuxLockedItem.TryGetInstanceId(items[slot], out string slotId) && cursorId == slotId;

    private void MoveLockedItemsToDeathRestore(Item[] items)
    {
        if (items == null)
            return;

        for (int slot = 0; slot < items.Length; slot++)
        {
            Item item = items[slot];
            if (!LuxLockedItem.IsLocked(item))
                continue;

            _pendingDeathRestore.Add(item);
            items[slot] = new Item();
        }
    }

    private void RestorePendingDeathItems()
    {
        if ((Main.netMode == NetmodeID.MultiplayerClient && Player.whoAmI != Main.myPlayer) ||
            Player.dead ||
            _pendingDeathRestore.Count == 0)
        {
            return;
        }

        for (int index = _pendingDeathRestore.Count - 1; index >= 0; index--)
        {
            Item item = _pendingDeathRestore[index];
            if (TryReceiveLockedItem(item))
                _pendingDeathRestore.RemoveAt(index);
        }
    }

}
