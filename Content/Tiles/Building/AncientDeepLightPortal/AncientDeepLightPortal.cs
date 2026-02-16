using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.Enums;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ObjectData;
using Luxcinder.Core;

namespace Luxcinder.Content.Tiles.Building.AncientDeepLightPortal
{
    public class AncientDeepLightPortal : ModTile
    {
        public override void SetStaticDefaults()
        {
            Main.tileFrameImportant[Type] = true;
            Main.tileNoAttach[Type] = true;
            Main.tileLavaDeath[Type] = false;
            Main.tileSolid[Type] = false;
            Main.tileSolidTop[Type] = false;
            Main.tileBlockLight[Type] = false;
            TileID.Sets.PreventsTileRemovalIfOnTopOfIt[Type] = true;

            TileObjectData.newTile.CopyFrom(TileObjectData.Style3x3);
            TileObjectData.newTile.Width = AncientDeepLightPortalShared.Width;
            TileObjectData.newTile.Height = AncientDeepLightPortalShared.Height;

            TileObjectData.newTile.CoordinateHeights = new int[AncientDeepLightPortalShared.Height];
            for (int i = 0; i < AncientDeepLightPortalShared.Height; i++)
                TileObjectData.newTile.CoordinateHeights[i] = 16;

            TileObjectData.newTile.CoordinateWidth = 16;
            TileObjectData.newTile.CoordinatePadding = 2;
            TileObjectData.newTile.Origin = new Point16(AncientDeepLightPortalShared.OriginX, AncientDeepLightPortalShared.OriginY);
            TileObjectData.newTile.AnchorBottom = new AnchorData(
                AnchorType.SolidTile | AnchorType.SolidWithTop | AnchorType.SolidSide,
                AncientDeepLightPortalShared.Width,
                0
            );

            TileObjectData.addTile(Type);
            AddMapEntry(new Color(150, 150, 150), CreateMapEntryName());
            LuxUnbreakableBuilding.Mark(this);
        }

        public override void NumDust(int i, int j, bool fail, ref int num) => num = fail ? 1 : 3;

    }
}
