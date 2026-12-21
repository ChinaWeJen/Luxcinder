using Luxcinder.Content.Vehicles.Boats;
using Luxcinder.Content.World.OlympusRange;
using Luxcinder.Functions.Features.LockedItems;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.Vehicles;

public sealed class OlympusBoatItem : ModItem, ILuxLockedItem
{
    internal const int MountSlot = 3;

    internal static bool IsEquipped(Player player) =>
        player.miscEquips[MountSlot].type == ModContent.ItemType<OlympusBoatItem>();

    internal static bool IsCarried(Player player) =>
        IsEquipped(player) || LuxLockedItemPlayer.HasRelicOrInventoryItem(player, ModContent.ItemType<OlympusBoatItem>());

    bool ILuxLockedItem.CanTakeFromWorldChest => true;

    bool ILuxLockedItem.CanEquipInMiscSlot(int slot) => slot == MountSlot;

    public override void SetDefaults()
    {
        Item.width = 32;
        Item.height = 32;
        Item.rare = ItemRarityID.Blue;
        Item.useStyle = ItemUseStyleID.HoldUp;
        Item.useTime = Item.useAnimation = 20;
        Item.noUseGraphic = true;
        Item.mountType = ModContent.MountType<BoatMount>();
    }

    public override bool CanUseItem(Player player) => IsEquipped(player) &&
        player.GetModPlayer<OlympusVoyagePlayer>().CanBoardEquippedBoat();

    public override bool? UseItem(Player player)
    {
        if (player.whoAmI == Main.myPlayer && Main.netMode != NetmodeID.Server)
            player.GetModPlayer<OlympusVoyagePlayer>().BoardEquippedBoat();
        return true;
    }
}
