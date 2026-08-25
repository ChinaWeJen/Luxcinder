using Luxcinder.Content.Items.Mission;
using Luxcinder.Functions.Features.Cinematics.MysticScroll;
using Luxcinder.Functions.Features.LockedItems;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace Luxcinder.Content.Players;

public sealed class LuxMysticScrollPlayer : ModPlayer
{
    private const string ReceivedSaveKey = "ReceivedLuxMysticScroll";
    private const string RestoreAfterDeathSaveKey = "RestoreLuxMysticScrollAfterDeath";
    private const string CinematicReturnPendingSaveKey = "LuxMysticScrollCinematicReturnPending";

    private bool _received;
    private bool _restoreAfterDeath;
    private bool _cinematicReturnPending;
    private bool _recoverPendingAfterLoad;

    private static int ScrollType => ModContent.ItemType<LuxMysticScroll>();

    public override void SaveData(TagCompound tag)
    {
        if (_received)
            tag[ReceivedSaveKey] = true;
        if (_restoreAfterDeath)
            tag[RestoreAfterDeathSaveKey] = true;
        if (_cinematicReturnPending)
            tag[CinematicReturnPendingSaveKey] = true;
    }

    public override void LoadData(TagCompound tag)
    {
        _received = tag.GetBool(ReceivedSaveKey);
        _restoreAfterDeath = tag.GetBool(RestoreAfterDeathSaveKey);
        _cinematicReturnPending = tag.GetBool(CinematicReturnPendingSaveKey);
        _recoverPendingAfterLoad = _cinematicReturnPending;
    }

    public override void OnEnterWorld()
    {
        TryRecoverPendingCinematicScroll();
        TryCompleteFirstGrant();
    }

    public override void PostUpdate()
    {
        if (Player.whoAmI != Main.myPlayer)
            return;

        ProtectInventoryItems();
        ProtectMouseItem();
        RecoverFromTrashSlot();

        TryRecoverPendingCinematicScroll();

        if (!Player.dead && _restoreAfterDeath)
        {
            if (ContainsScroll(Player.inventory) || TryInsertIntoInventory(CreateScroll()))
                _restoreAfterDeath = false;
        }

        TryCompleteFirstGrant();
    }

    public override bool CanSellItem(NPC vendor, Item[] shopInventory, Item item)
    {
        return !IsProtectedScroll(item);
    }

    internal void BeginCinematicReturn()
    {
        _cinematicReturnPending = true;
    }

    internal void CompleteCinematicReturn()
    {
        _cinematicReturnPending = false;
        _recoverPendingAfterLoad = false;
    }

    public override bool PreKill(
        double damage,
        int hitDirection,
        bool pvp,
        ref bool playSound,
        ref bool genGore,
        ref PlayerDeathReason damageSource)
    {
        if (Player.difficulty != PlayerDifficultyID.MediumCore &&
            Player.difficulty != PlayerDifficultyID.Hardcore)
        {
            return true;
        }

        if (RemoveScrollsBeforeDeath())
            _restoreAfterDeath = true;

        return true;
    }

    public override void OnRespawn()
    {
        if (Player.whoAmI != Main.myPlayer || !_restoreAfterDeath)
            return;

        if (ContainsScroll(Player.inventory) || TryInsertIntoInventory(CreateScroll()))
            _restoreAfterDeath = false;
    }

    private void TryCompleteFirstGrant()
    {
        if (Player.whoAmI != Main.myPlayer || _received || Player.dead)
            return;

        if (ContainsScrollInPersonalStorage() || TryInsertIntoInventory(CreateScroll()))
            _received = true;
    }

    private void ProtectInventoryItems()
    {
        for (int i = 0; i < Player.inventory.Length; i++)
        {
            Item item = Player.inventory[i];
            if (IsProtectedScroll(item))
                item.favorited = true;
        }
    }

    private static void ProtectMouseItem()
    {
        if (IsProtectedScroll(Main.mouseItem))
            Main.mouseItem.favorited = true;
    }

    private void RecoverFromTrashSlot()
    {
        Item trashItem = Player.trashItem;
        if (!IsProtectedScroll(trashItem))
            return;

        Item scroll = trashItem.Clone();
        trashItem.TurnToAir();
        if (TryInsertIntoInventory(scroll))
            return;

        if (Main.mouseItem == null || Main.mouseItem.IsAir)
        {
            Main.mouseItem = scroll;
            return;
        }

        Player.trashItem = scroll;
        Player.trashItem.favorited = true;
    }

    private bool ContainsScrollInPersonalStorage()
    {
        return ContainsScroll(Player.inventory) ||
               ContainsScroll(Player.bank.item) ||
               ContainsScroll(Player.bank2.item) ||
               ContainsScroll(Player.bank3.item) ||
               ContainsScroll(Player.bank4.item);
    }

    private bool RemoveScrollsBeforeDeath()
    {
        bool removed = false;
        for (int i = 0; i < Player.inventory.Length; i++)
        {
            Item item = Player.inventory[i];
            if (!IsProtectedScroll(item))
                continue;

            item.TurnToAir();
            removed = true;
        }

        if (IsProtectedScroll(Player.trashItem))
        {
            Player.trashItem.TurnToAir();
            removed = true;
        }

        if (Player.whoAmI == Main.myPlayer && IsProtectedScroll(Main.mouseItem))
        {
            Main.mouseItem.TurnToAir();
            removed = true;
        }

        return removed;
    }

    private static bool ContainsScroll(Item[] items)
    {
        if (items == null)
            return false;

        for (int i = 0; i < items.Length; i++)
        {
            Item item = items[i];
            if (item != null && item.type == ScrollType)
                return true;
        }

        return false;
    }

    private bool TryInsertIntoInventory(Item item)
    {
        if (item == null || item.IsAir)
            return false;

        item.favorited = IsProtectedScroll(item);
        for (int i = 0; i < Player.inventory.Length; i++)
        {
            if (!Player.inventory[i].IsAir)
                continue;

            Player.inventory[i] = item;
            Recipe.FindRecipes();
            return true;
        }

        return false;
    }

    private void TryRecoverPendingCinematicScroll()
    {
        if (!_recoverPendingAfterLoad || !_cinematicReturnPending || Player.dead || LuxMysticScrollCinematicSystem.IsActive)
            return;

        if (Player.GetModPlayer<LuxLockedItemPlayer>().TryGiveToMainInventory(CreateCinematicReward()))
            CompleteCinematicReturn();
    }

    private static bool IsProtectedScroll(Item item)
    {
        return item?.ModItem is LuxMysticScroll scroll && !scroll.HasBeenRead;
    }

    private static Item CreateScroll()
    {
        return new Item(ScrollType)
        {
            favorited = true,
        };
    }

    private static Item CreateCinematicReward()
    {
        return new Item(ModContent.ItemType<WitheredStrangePlant>());
    }
}
