#nullable enable
using System.Collections.Generic;
using System.IO;
using Luxcinder.Content.Tiles.Building.RuinsBuilding;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace Luxcinder.Content.Items.Debug;

public sealed class RuinsBuildingDebugPlacer : ModItem
{
    private const string SelectionSaveKey = "SelectedRuinsSite";
    private RuinsSiteId _selectedSite;

    public override string Texture => "Luxcinder/Content/Items/Debug/TaskDebugging";

    public override void SetDefaults()
    {
        Item.DefaultToPlaceableTile(RuinsBuildingShared.GetInfo(_selectedSite).TileType);
        Item.width = 28;
        Item.height = 28;
        Item.maxStack = 1;
        Item.consumable = false;
        Item.autoReuse = false;
        Item.rare = ItemRarityID.Expert;
        Item.value = 0;
    }

    public override bool AltFunctionUse(Player player) => true;

    public override bool CanUseItem(Player player)
    {
        if (player.altFunctionUse == 2)
        {
            Item.createTile = -1;
            Item.useStyle = ItemUseStyleID.HoldUp;
            Item.UseSound = SoundID.MenuTick;
            return true;
        }

        ApplySelection();
        Item.useStyle = ItemUseStyleID.Swing;
        Item.UseSound = SoundID.Dig;
        return true;
    }

    public override bool? UseItem(Player player)
    {
        if (player.altFunctionUse != 2 || player.whoAmI != Main.myPlayer)
            return null;

        _selectedSite = _selectedSite == RuinsSiteId.AncientRomanGate
            ? RuinsSiteId.FateEntrustedStatue
            : RuinsSiteId.AncientRomanGate;

        Main.NewText(
            Language.GetTextValue("Mods.Luxcinder.Debug.RuinsBuildingPlacer.Selected", GetSelectedName()),
            new Color(190, 150, 235));
        return true;
    }

    public override void HoldItem(Player player)
    {
        if (player.altFunctionUse != 2)
            ApplySelection();
    }

    public override void UpdateInventory(Player player) => ApplySelection();

    public override void ModifyTooltips(List<TooltipLine> tooltips)
    {
        tooltips.Add(new TooltipLine(
            Mod,
            "SelectedBuilding",
            Language.GetTextValue("Mods.Luxcinder.Debug.RuinsBuildingPlacer.Current", GetSelectedName()))
        {
            OverrideColor = new Color(190, 150, 235),
        });
    }

    public override void SaveData(TagCompound tag)
        => tag[SelectionSaveKey] = (byte)_selectedSite;

    public override void LoadData(TagCompound tag)
    {
        _selectedSite = ReadSiteId(tag.GetByte(SelectionSaveKey));
        ApplySelection();
    }

    public override void NetSend(BinaryWriter writer)
        => writer.Write((byte)_selectedSite);

    public override void NetReceive(BinaryReader reader)
    {
        _selectedSite = ReadSiteId(reader.ReadByte());
        ApplySelection();
    }

    private void ApplySelection()
        => Item.createTile = RuinsBuildingShared.GetInfo(_selectedSite).TileType;

    private string GetSelectedName()
        => Language.GetTextValue("Mods.Luxcinder.Debug.RuinsBuildingPlacer.Options." + _selectedSite);

    private static RuinsSiteId ReadSiteId(byte value)
        => System.Enum.IsDefined(typeof(RuinsSiteId), value)
            ? (RuinsSiteId)value
            : RuinsSiteId.AncientRomanGate;
}
