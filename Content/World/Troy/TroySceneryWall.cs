#if !LUXCINDER_PRODUCTION
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace Luxcinder.Content.World.Troy;

// Backing for the painted architecture. Real foreground walls and tiles still occlude the art.
public sealed class TroySceneryWall : ModWall
{
    public override string Texture => "Terraria/Images/Wall_" + WallID.StoneSlab;
    public override void SetStaticDefaults() => AddMapEntry(new Color(92, 96, 91), CreateMapEntryName());
    public override bool PreDraw(int i, int j, SpriteBatch spriteBatch) => false;

    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        if (j < 336)
        {
            int depth=j-TroyLayout.Surface(i);
            if (depth is >=3 and <11)
            {
                float dusk=(11-depth)*.024f;
                (r,g,b)=(dusk,dusk*.86f,dusk*.81f);
            }
            return;
        }
        if (j==TroyLayout.CisternFloor-4 && TroyDressing.LampColumn(i))
        {
            (r,g,b)=(1f,.66f,.34f);
            return;
        }
        if (j==345 && i>=845 && i<1107 && (i-845)%92 is 21 or 72)
        {
            (r,g,b)=(.27f,.40f,.46f);
            return;
        }
        r = Math.Max(r, .10f);
        g = Math.Max(g, .14f);
        b = Math.Max(b, .17f);
    }
}

public sealed class TroySceneryInstallation : ModSystem
{
    private bool installed;
    public override void ClearWorld() => installed = false;
    public override void LoadWorldData(TagCompound tag) => installed = tag.GetBool("DressedCapital");
    public override void SaveWorldData(TagCompound tag)
    {
        if (installed) tag["DressedCapital"] = true;
    }

    internal void Install()
    {
        if (installed) return;
        ushort backing = (ushort)ModContent.WallType<TroySceneryWall>();
        RemoveGreyboxFacades();
        for (int x=172; x<=1675; x++)
        {
            int top=TroyLayout.Surface(x);
            for (int y=top+3; y<top+11; y++)
            {
                Tile tile=Main.tile[x,y];
                if (tile.HasTile && tile.TileType is TileID.Stone or TileID.SandstoneBrick && tile.WallType==WallID.None)
                    tile.WallType=backing;
            }
        }

        // The painted vault follows the original excavation. Keep the rope wells, furniture,
        // foreground blocks, latched mechanisms and any replacement wall installed by a player.
        for (int x = 845; x <= 1106; x++)
        {
            double span = Math.Abs((x - 845) % 46 - 23) / 23.0;
            int ceiling = 337 + (int)(9 * span * span);
            for (int y = ceiling; y < TroyLayout.CisternFloor; y++)
            {
                Tile tile = Main.tile[x,y];
                if (!Original(tile)) continue;
                if (tile.WallType is WallID.GraniteBlock or WallID.SmoothSandstone ||
                    (x-845)%46 < 4 && tile.WallType == WallID.StoneSlab ||
                    y is 362 or 363 && tile.WallType is WallID.CopperPlating or WallID.TinPlating ||
                    x == TroyLayout.GateX && tile.WallType == WallID.IronBrick ||
                    x >= TroyLayout.GateX+6 && x <= TroyLayout.GateX+9 && y is >= 346 and < 350 && tile.WallType == WallID.CopperPlating)
                    tile.WallType = backing;
            }
        }
        foreach (int x in new[] { 858, 884, 913, 940, 967, 993, 1016, 1040, 1066, 1091 })
        {
            for (int i = x-1; i <= x+1; i++)
            for (int j = 351; j < 357; j++)
                Replace(i,j,WallID.CopperPlating,backing);
            RemoveOriginalTorch(x,354);
        }
        for (int y = TroyLayout.LandingY; y < TroyLayout.CisternFloor; y++)
        for (int x = TroyLayout.LiftX-3; x <= TroyLayout.LiftX+6; x++)
        {
            ushort wall = Main.tile[x,y].WallType;
            if (wall is WallID.StoneSlab or WallID.TinPlating or WallID.CopperPlating)
                Replace(x,y,wall,backing);
        }
        for (int x=TroyLayout.Counterweight.X-1; x<=TroyLayout.Counterweight.X+1; x++)
        for (int y=343; y<357; y++)
            Replace(x,y,WallID.TinPlating,backing);
        for (int x=1107; x<1150; x++)
        for (int y=342; y<TroyLayout.CisternFloor; y++)
            Replace(x,y,WallID.StoneSlab,backing);
        foreach (var prop in TroyDressing.Props)
        {
            Tile tile = Main.tile[prop.X,prop.Y-1];
            if (tile.WallType == WallID.None || prop.Y >= 342 && tile.WallType == WallID.StoneSlab && Original(tile))
                tile.WallType = backing;
        }
        installed = true;
    }

    private static bool Original(Tile tile) => tile.WallColor == 0 && !tile.IsWallInvisible && !tile.IsWallFullbright;
    private static void Replace(int x, int y, ushort expected, ushort replacement = WallID.None)
    {
        Tile tile = Main.tile[x,y];
        if (tile.WallType == expected && Original(tile)) tile.WallType = replacement;
    }

    private static void RemoveOriginalTorch(int x, int y)
    {
        Tile tile = Main.tile[x,y];
        if (tile.HasTile && tile.TileType == TileID.Torches && tile.TileFrameY == 0 &&
            tile.TileColor == 0 && !tile.IsTileFullbright && !tile.IsTileInvisible)
            tile.ClearTile();
    }

    // Exact footprints of the retired wall-built stand-ins, including the cut in the dome.
    // This runs once per saved capital. No floor, furniture or interaction tile is regenerated.
    private static void RemoveGreyboxFacades()
    {
        static void Box(int x, int y, int w, int h, ushort type)
        {
            for (int i = x; i < x+w; i++)
            for (int j = y; j < y+h; j++) Replace(i,j,type);
        }
        static void Column(int x, int y, int h, ushort type)
        {
            Box(x-1,y-h,5,2,type); Box(x,y-h+2,3,h-4,type); Box(x-1,y-2,5,2,type);
        }
        static void Portal(int x, int y, int h, ushort stone, ushort trim)
        {
            Column(x-7,y,h-4,stone); Column(x+5,y,h-4,stone);
            for (int dx=-7; dx<=7; dx++) Box(x+dx,y-h+dx*dx/13,1,2,trim);
        }
        Portal(207,220,21,WallID.MarbleBlock,WallID.CopperPlating);
        Box(206,215,3,5,WallID.SandstoneBrick);
        int bell = TroyLayout.BridgeBell.X;
        Box(bell-2,212,1,8,WallID.Planked); Box(bell+2,212,1,8,WallID.Planked);
        Box(bell-3,211,7,2,WallID.SandstoneBrick); Box(bell,213,1,2,WallID.TinPlating);
        Box(bell-1,215,3,2,WallID.CopperPlating); Box(bell-2,217,5,1,WallID.CopperPlating);
        for (int x=250; x<432; x+=30) { Box(x-2,217,3,3,WallID.SandstoneBrick); RemoveOriginalTorch(x-1,217); }
        for (int x=448; x<715; x+=24) Column(x,TroyLayout.Surface(x),x%5==0 ? 8 : 16,WallID.MarbleBlock);
        foreach (int x in TroyLayout.MarketStalls)
        {
            int y = TroyLayout.Surface(x);
            Box(x,y-7,1,7,WallID.Planked); Box(x+11,y-7,1,7,WallID.Planked);
            for (int dx=-1; dx<=12; dx++) Box(x+dx,y-7-Math.Min(dx+1,12-dx)/3,1,2,
                x%3==0 ? WallID.BlueDungeonSlab : WallID.RedBrick);
        }
        int well = TroyLayout.WellX, market = TroyLayout.MarketFloor;
        Box(well-10,market-5,3,5,WallID.GrayBrick); Box(well-11,market-6,5,2,WallID.StoneSlab);
        Box(well+4,market-5,4,5,WallID.SandstoneBrick); Box(well+4,market-5,1,5,WallID.CopperPlating);
        Box(well-4,market-3,1,5,WallID.CopperPlating); Box(well+3,market-3,1,3,WallID.CopperPlating);
        Box(well-6,market-1,13,1,WallID.TinPlating);
        for (int x=1165; x<1404; x+=34)
        {
            int y=TroyLayout.Surface(x);
            Column(x,y,11+x%4*2,WallID.SmoothSandstone); Box(x,y-5,2,1,WallID.GoldBrick);
        }
        int court=TroyLayout.CourtCentre, floor=TroyLayout.CourtFloor;
        for (int x=1430; x<1667; x+=39) Column(x,floor,36,WallID.MarbleBlock);
        for (int dx=-31; dx<=31; dx++)
            if (dx is <8 or >13) Box(court+dx,(int)(floor-40-19*Math.Sqrt(1-dx*dx/1024.0)),1,3,WallID.GoldBrick);
        Portal(TroyLayout.WestDoor.X,floor,14,WallID.MarbleBlock,WallID.CopperPlating);
        Portal(TroyLayout.PrisonDoor.X,floor,14,WallID.GraniteBlock,WallID.BlueDungeonSlab);
        for (int x=TroyLayout.PrisonDoor.X-2; x<=TroyLayout.PrisonDoor.X+2; x+=2) Box(x,floor-9,1,5,WallID.TinPlating);
        for (int x=TroyLayout.WestDoor.X; x<=TroyLayout.PrisonDoor.X; x++) Replace(x,floor-1,x<court ? WallID.TinPlating : WallID.GoldBrick);
        Box(court-2,floor-2,5,2,WallID.CopperPlating); Box(court-2,floor-5,5,1,WallID.GoldBrick);
        Box(court,floor-4,1,3,WallID.GoldBrick);
    }
}
#endif
