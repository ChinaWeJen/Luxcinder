using System.Collections.Generic;
using Luxcinder.Content.Items.Debug;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Localization;
using Terraria.ModLoader;

namespace Luxcinder.Functions.Features.LockedItems;

public sealed class LuxLockedGlobalItem : GlobalItem
{
    public override bool CanResearch(Item item)
        => !LuxLockedItem.IsLocked(item) || LuxLockedItem.HasDebugBypass(Main.LocalPlayer);

    public override bool ConsumeItem(Item item, Player player)
        => !LuxLockedItem.IsLocked(item) || LuxLockedItem.HasDebugBypass(player);

    public override bool ItemSpace(Item item, Player player)
        => player.whoAmI == Main.myPlayer && LuxLockedItem.IsLocked(item) && !LuxLockedItem.HasDebugBypass(player);

    public override bool OnPickup(Item item, Player player)
    {
        if (!ItemSpace(item, player) || (item.uniqueStack && LuxLockedItemPlayer.HasRelicOrInventoryItem(player, item.type)))
            return true;

        if (!player.GetModPlayer<LuxLockedItemPlayer>().TryStoreRelic(item.Clone()))
            return true;

        PopupText.NewText(PopupTextContext.RegularItemPickup, item, item.stack);
        Terraria.Audio.SoundEngine.PlaySound(Terraria.ID.SoundID.Grab);
        return false;
    }

    public override void Update(Item item, ref float gravity, ref float maxFallSpeed)
    {
        bool debugBypass = LuxLockedItem.AnyActivePlayerHasDebugBypass();
        LuxLockedItem.SetDebugBypass(item, debugBypass);
        if (LuxLockedItem.IsLocked(item) && !debugBypass)
            item.timeSinceItemSpawned = 0;
    }

    public override void ModifyTooltips(Item item, List<TooltipLine> tooltips)
    {
        if (!LuxLockedItem.IsLocked(item))
            return;

        tooltips.Add(new TooltipLine(Mod, "LuxLockedSlot", Language.GetTextValue("Mods.Luxcinder.UI.LuxLockedSlot"))
        {
            OverrideColor = new Color(170, 126, 255),
        });
    }
}

public static class LuxLockedItem
{
    private static int DebugToolType => ModContent.ItemType<TaskDebuggingTool>();

    public static bool IsLockable(Item item)
        => item != null && !item.IsAir && item.ModItem is ILuxLockedItem;

    public static bool IsLocked(Item item)
        => IsLockable(item) && ((ILuxLockedItem)item.ModItem).IsLocked;

    internal static bool CanTakeFromWorldChest(Item item)
        => item?.ModItem is ILuxLockedItem { CanTakeFromWorldChest: true };

    public static bool TryGetInstanceId(Item item, out string instanceId)
    {
        instanceId = null;
        if (!IsLockable(item) || !item.TryGetGlobalItem(out LuxLockedItemIdentityGlobalItem identity))
            return false;

        instanceId = identity.InstanceId;
        return !string.IsNullOrWhiteSpace(instanceId);
    }

    public static void SetDebugBypass(Item item, bool enabled)
    {
        if (!IsLockable(item) || !item.TryGetGlobalItem(out LuxLockedItemIdentityGlobalItem identity))
            return;

        identity.SetDebugBypass(item, enabled);
    }

    public static bool HasDebugBypass(Player player)
    {
        if (player?.inventory == null)
            return false;

        int debugToolType = DebugToolType;
        for (int slot = 0; slot < player.inventory.Length; slot++)
        {
            Item item = player.inventory[slot];
            if (item != null && !item.IsAir && item.type == debugToolType)
                return true;
        }

        return player.whoAmI == Main.myPlayer &&
            Main.mouseItem != null &&
            !Main.mouseItem.IsAir &&
            Main.mouseItem.type == debugToolType;
    }

    public static bool AnyActivePlayerHasDebugBypass()
    {
        for (int playerIndex = 0; playerIndex < Main.maxPlayers; playerIndex++)
        {
            Player player = Main.player[playerIndex];
            if (player != null && player.active && HasDebugBypass(player))
                return true;
        }

        return false;
    }
}
