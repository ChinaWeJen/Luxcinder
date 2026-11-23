using Luxcinder.Functions.Networking;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace Luxcinder.Content.World.SnowfieldRefuge;

public sealed class SnowfieldRefugeInteraction : GlobalTile
{
    private const string TextPrefix = "Mods.Luxcinder.SnowfieldRefuge.";

    public override void MouseOver(int i, int j, int type)
    {
        var refuge = ModContent.GetInstance<SnowfieldRefugeSystem>();
        string key = GetMarker(refuge, i, j, type);
        if (key == null)
            return;
        Player player = Main.LocalPlayer;
        player.cursorItemIconEnabled = true;
        player.cursorItemIconID = -1;
        player.cursorItemIconText = Language.GetTextValue(TextPrefix + key);
    }

    public override void RightClick(int i, int j, int type)
    {
        var refuge = ModContent.GetInstance<SnowfieldRefugeSystem>();
        string marker = GetMarker(refuge, i, j, type);
        string detail = marker switch
        {
            "RationsName" => "RationsDetail",
            "BadgeName" => "BadgeDetail",
            "CouplingName" => refuge.GateOpen ? "CouplingRestored" : "CouplingWarming",
            _ => null
        };
        if (detail != null)
            Main.NewText(Language.GetTextValue(TextPrefix + detail), new Color(180, 225, 232));
        if (marker != "CouplingAction")
            return;

        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            ModPacket packet = Mod.GetPacket();
            packet.Write((byte)LuxPacketId.SnowfieldRefuge_Repair);
            packet.Write((short)i);
            packet.Write((short)j);
            packet.Send();
        }
        else
            refuge.TryRepair(Main.LocalPlayer, i, j);
    }

    private static string GetMarker(SnowfieldRefugeSystem refuge, int i, int j, int type)
    {
        if (type != TileID.Switches && type != TileID.Bookcases && type != TileID.Painting3X2 &&
            type != TileID.Painting3X3 && type != TileID.Painting2X3)
            return null;
        if (refuge.Origin is not Point origin)
            return null;

        Point local = new(i - origin.X, j - origin.Y);
        if (type == TileID.Switches && local == SnowfieldRefugeFittings.Switch)
            return refuge.Repaired ? "CouplingName" : "CouplingAction";
        if (type == TileID.Bookcases && local.X is >= 43 and < 46 && local.Y is >= 35 and < 39)
            return "RationsName";
        if (type != TileID.Switches && local.X is >= 56 and < 59 && local.Y is >= 34 and < 37)
            return "BadgeName";
        return null;
    }
}
