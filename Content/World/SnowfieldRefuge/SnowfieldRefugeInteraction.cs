using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ObjectData;

namespace Luxcinder.Content.World.SnowfieldRefuge;

public sealed class SnowfieldRefugeInteraction : GlobalTile
{
    public override void MouseOver(int i, int j, int type) => HideStockLabel(i, j, type, nearby: true);

    public override void MouseOverFar(int i, int j, int type) => HideStockLabel(i, j, type, nearby: false);

    private static void HideStockLabel(int i, int j, int type, bool nearby)
    {
        if (type is not (TileID.Containers or TileID.Containers2 or TileID.Dressers))
            return;

        Player player = Main.LocalPlayer;
        if (!player.cursorItemIconEnabled || string.IsNullOrEmpty(player.cursorItemIconText) ||
            !ModContent.GetInstance<SnowfieldRefugeStorage>().Contains(TileObjectData.TopLeft(i, j)))
            return;

        // Mirror the vanilla hover state of an unnamed container. The storage UI still uses its real name.
        player.cursorItemIconText = string.Empty;
        player.cursorItemIconEnabled = nearby;
        if (!nearby)
        {
            player.cursorItemIconID = ItemID.None;
            return;
        }
        int style = TileObjectData.GetTileStyle(Main.tile[i, j]);
        player.cursorItemIconID = type switch
        {
            TileID.Dressers => Chest.dresserTypeToIcon[style],
            TileID.Containers2 => Chest.chestTypeToIcon2[style],
            _ => Chest.chestTypeToIcon[style]
        };
        if (player.cursorItemIconID == ItemID.DeadMansChest)
            player.cursorItemIconID = ItemID.GoldChest;
    }

    public override void RightClick(int i, int j, int type)
    {
        if (type != TileID.Switches)
            return;
        var refuge = ModContent.GetInstance<SnowfieldRefugeSystem>();
        if (!refuge.Repaired && refuge.Origin is Point origin && new Point(i, j) == origin + SnowfieldRefugeFittings.Switch)
            refuge.RequestRepair(i, j);
    }
}
