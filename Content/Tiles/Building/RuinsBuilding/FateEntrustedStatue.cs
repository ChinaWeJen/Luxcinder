using Microsoft.Xna.Framework;
using Luxcinder.Content.Items.Debug;
using Luxcinder.Functions.Features.Blueprints;
using Luxcinder.Core;
using Terraria;
using Terraria.DataStructures;
using Terraria.Enums;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ObjectData;

namespace Luxcinder.Content.Tiles.Building.RuinsBuilding;

/// <summary>19×9 的命运托付者雕像。</summary>
public sealed class FateEntrustedStatue : ModTile
{
    public const int TileWidth = 19;
    public const int TileHeight = 9;

    public override void SetStaticDefaults()
    {
        Main.tileFrameImportant[Type] = true;
        Main.tileNoAttach[Type] = true;
        Main.tileLavaDeath[Type] = false;
        Main.tileSolid[Type] = false;
        Main.tileSolidTop[Type] = false;
        Main.tileBlockLight[Type] = false;

        TileObjectData.newTile.CopyFrom(TileObjectData.Style3x3);
        TileObjectData.newTile.Width = TileWidth;
        TileObjectData.newTile.Height = TileHeight;
        TileObjectData.newTile.CoordinateWidth = 16;
        TileObjectData.newTile.CoordinatePadding = 2;
        TileObjectData.newTile.CoordinateHeights = new int[TileHeight];
        for (int y = 0; y < TileHeight; y++)
            TileObjectData.newTile.CoordinateHeights[y] = 16;

        TileObjectData.newTile.Origin = new Point16(TileWidth / 2, TileHeight - 1);
        TileObjectData.newTile.AnchorBottom = new AnchorData(
            AnchorType.SolidTile | AnchorType.SolidWithTop | AnchorType.SolidSide,
            TileWidth,
            0);
        TileObjectData.addTile(Type);

        AddMapEntry(Color.Black, CreateMapEntryName());
        AddMapEntry(new Color(132, 124, 116), CreateMapEntryName());
        DustType = DustID.Stone;
        HitSound = SoundID.Tink;
        LuxUnbreakableBuilding.Mark(this);
    }

    public override ushort GetMapOption(int i, int j)
        => RuinsRestorationWorldSystem.IsTileLocked(i, j, Type) ? (ushort)0 : (ushort)1;

    public override bool RightClick(int i, int j)
        => RuinsRestorationWorldSystem.TryBeginNearest(Main.LocalPlayer);

    public override void PlaceInWorld(int i, int j, Item item)
    {
        RuinsBuildingPlacement.RegisterPlayerPlacedSite(RuinsSiteId.FateEntrustedStatue, i, j);
        if (item?.ModItem is RuinsBuildingDebugPlacer)
            BlueprintAPI.Unlock(BlueprintIds.RestoredRuins1, announce: false);
    }
}
