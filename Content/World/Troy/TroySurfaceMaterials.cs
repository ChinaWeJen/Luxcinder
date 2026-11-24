#if !LUXCINDER_PRODUCTION
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.World.Troy;

// Only the authored, unpainted structures receive these faces. Physics and TileIDs remain native.
public sealed class TroySurfaceMaterials : GlobalTile
{
    public override bool PreDraw(int i, int j, int type, SpriteBatch spriteBatch)
    {
        if (!TroySubworld.Active || i<172 || i>1675 || j<194 || j>TroyLayout.CisternFloor)
            return true;
        Tile tile=Main.tile[i,j];
        if (tile.TileColor!=0 || tile.IsTileInvisible || tile.IsTileFullbright || tile.IsActuated ||
            tile.IsHalfBlock || tile.Slope!=SlopeType.Solid) return true;

        TroyArt art;
        Rectangle source;
        if (i>=TroyLayout.LiftX-3 && i<=TroyLayout.LiftX+6 &&
            (j==TroyLayout.CisternFloor && type is TileID.StoneSlab or TileID.CopperPlating ||
             j==TroyLayout.CisternFloor-1 && type==TileID.TinPlating))
        {
            int row=TroyLayout.IsSet(TroyLayout.Counterweight) ? 32 : 0;
            if (j==TroyLayout.CisternFloor) row+=16;
            art=TroyArt.Dock;
            source=new((i-TroyLayout.LiftX+3)*16,row,16,16);
        }
        else if (type==TileID.Platforms && i is >=969 and <1020 && j==TroyLayout.GalleryY)
        {
            art=TroyArt.Gallery;
            source=new((i-969)%17*16,34,16,16);
        }
        else if (type==TileID.Platforms && i is >=458 and <723 && (i-458)%52<48 && j==TroyLayout.AvenueDeck(i))
        {
            art=TroyArt.Viaduct;
            source=new((i-458)%12*16,0,16,16);
        }
        else if (type==TileID.IronBrick && i>=TroyLayout.GateX-1 && i<=TroyLayout.GateX+1 &&
            j>=TroyLayout.GalleryY+2 && j<TroyLayout.CisternFloor)
        {
            art=TroyArt.Shutter;
            source=new((i-TroyLayout.GateX+1)*16,(j-TroyLayout.GalleryY-2)*16,16,16);
        }
        else if (type==TileID.TinPlating && j==TroyLayout.MarketFloor && i>=TroyLayout.WellX-3 && i<=TroyLayout.WellX+3)
        {
            art=TroyArt.Hatch;
            source=new((i-TroyLayout.WellX+3)*16,0,16,16);
        }
        else if (j==TroyLayout.CisternFloor && i>=845 && i<1150 && type==TileID.StoneSlab)
        {
            art=TroyArt.Paving;
            source=new((i%8)*16,3*48,16,16);
        }
        else
        {
            if (type is not (TileID.MarbleBlock or TileID.GraniteBlock or TileID.SandstoneBrick or TileID.Stone)) return true;
            int depth=j-TroyLayout.Surface(i);
            if (depth is >=3 and <11 && type is TileID.Stone or TileID.SandstoneBrick &&
                tile.WallType==ModContent.WallType<TroySceneryWall>())
            {
                art=TroyArt.Bluff;
                source=new((i%24)*16,(depth-3)*16,16,16);
            }
            else
            {
                if (depth<0 || depth>2 || depth==0 && type is not (TileID.MarbleBlock or TileID.GraniteBlock) ||
                    depth>0 && type!=TileID.SandstoneBrick) return true;
                int course=i>=1160 && i<=TroyLayout.PrisonDoor.X ? 2 : type==TileID.GraniteBlock ? 1 : 0;
                art=TroyArt.Paving;
                source=new((i%8)*16,course*48+depth*16,16,16);
            }
        }
        Point pos=new(i*16-(int)Main.screenPosition.X,j*16-(int)Main.screenPosition.Y);
        if (!Main.drawToScreen) pos+=new Point(Main.offScreenRange,Main.offScreenRange);
        Color tint=TroyDressing.Lit(i*16+8,j*16+8,j>=336);
        spriteBatch.Draw(TroyDressing.Texture(art),new Rectangle(pos.X,pos.Y,16,16),source,tint);
        return false;
    }
}
#endif
