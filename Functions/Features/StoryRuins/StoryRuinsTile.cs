using Luxcinder.Core;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.Enums;
using Terraria.ModLoader;
using Terraria.ObjectData;

namespace Luxcinder.Content.Tiles.Building.StoryRuins;

public abstract class StoryRuinsTile : ModTile
{
    protected abstract int BuildingWidth { get; }
    protected abstract int BuildingHeight { get; }
    protected abstract Color MapColor { get; }
    protected virtual bool HasLockedMapEntry => true;

    public override void SetStaticDefaults()
    {
        Main.tileFrameImportant[Type] = true;
        Main.tileNoAttach[Type] = true;
        Main.tileLavaDeath[Type] = false;
        Main.tileSolid[Type] = false;
        Main.tileSolidTop[Type] = false;
        Main.tileBlockLight[Type] = false;
        TileObjectData.newTile.CopyFrom(TileObjectData.Style3x3);
        TileObjectData.newTile.Width = BuildingWidth;
        TileObjectData.newTile.Height = BuildingHeight;
        TileObjectData.newTile.CoordinateWidth = 16;
        TileObjectData.newTile.CoordinatePadding = 2;
        TileObjectData.newTile.CoordinateHeights = Enumerable.Repeat(16, BuildingHeight).ToArray();
        Point origin = RuinsCoordinates.PlacementOrigin(BuildingWidth, BuildingHeight);
        TileObjectData.newTile.Origin = new Point16(origin.X, origin.Y);
        TileObjectData.newTile.AnchorBottom = new AnchorData(
            AnchorType.SolidTile | AnchorType.SolidWithTop | AnchorType.SolidSide, BuildingWidth, 0);
        TileObjectData.addTile(Type);
        if (HasLockedMapEntry)
            AddMapEntry(Color.Black, CreateMapEntryName());
        AddMapEntry(MapColor, CreateMapEntryName());
        DustType = Terraria.ID.DustID.Stone;
        HitSound = Terraria.ID.SoundID.Tink;
        LuxUnbreakableBuilding.Mark(this);
    }

    public override void PlaceInWorld(int i, int j, Item item)
    {
        if (RuinsBuildingShared.TryGetSiteId(Type, out RuinsSiteId id))
            RuinsBuildingPlacement.RegisterPlayerPlacedSite(id, i, j);
        if (item?.ModItem is global::Luxcinder.Content.Items.Debug.RuinsBuildingDebugPlacer)
            global::Luxcinder.Functions.Features.Blueprints.BlueprintAPI.Unlock(
                global::Luxcinder.Functions.Features.Blueprints.BlueprintIds.RestoredRuins1, announce: false);
    }

    public override bool RightClick(int i, int j)
        => RuinsEncounterSystem.RequestSummon(Main.LocalPlayer, i, j);

    public override bool CanDrop(int i, int j) => false;
    public override bool CanExplode(int i, int j) => false;
}
