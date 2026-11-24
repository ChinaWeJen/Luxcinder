#if !LUXCINDER_PRODUCTION
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Content.World.Troy;

internal enum TroyArt
{
    WestGate, BridgeBell, Pillar, BrokenPillar, Parapet, PitchChannel, Market, Arcade,
    Reservoir, Shelter, Lamp, Winch, Shutter, RaisedShutter, Hatch, RaisedHatch,
    Counterweight, Dock, Fittings, Bearers, WaterBearer, Waystone, SanctuaryDoor,
    PrisonDoor, Chalice, Diadem, Terraces, Aqueduct, FarCourt, Shaft, Paving, Wellhead, Olive, CourtPillar,
    Gallery, Viaduct, Bluff, EngineHouse, CourtFrieze, Clouds, LampLight, WellRim
}

internal readonly record struct TroyProp(TroyArt Art, int X, int Y, int Frame = 0);

internal static class TroyDressing
{
    private const string ArtPath = "Luxcinder/Content/World/Troy/Scenery/";
    private static Asset<Texture2D>[] textures;
    internal static readonly List<TroyProp> Props = Furnish();
    internal static bool LampColumn(int x) => x is 882 or 980 or 1051 or 1121;

    private static List<TroyProp> Furnish()
    {
        List<TroyProp> props = [];
        void Add(TroyArt art, int x, int y, int frame = 0) => props.Add(new(art,x,y,frame));
        void Surface(TroyArt art, int x, int frame = 0) => Add(art,x,TroyLayout.Surface(x),frame);

        // Far-to-near order within the wall plane. Feet are on tile tops, centres on tile centres.
        for (int x=868, n=0; x<1120; x+=46, n++) Add(TroyArt.Reservoir,x,TroyLayout.CisternFloor,n%2);
        Add(TroyArt.EngineHouse,1128,TroyLayout.CisternFloor);
        for (int y=TroyLayout.LandingY+12; y<=TroyLayout.CisternFloor; y+=12) Add(TroyArt.Shaft,1137,y);
        for (int x=464; x<=716; x+=12) Surface(TroyArt.Viaduct,x);
        Surface(TroyArt.Arcade,185); Surface(TroyArt.WestGate,TroyLayout.WestAnchor.X);
        Surface(TroyArt.BridgeBell,TroyLayout.BridgeBell.X);
        foreach (int x in new[] {223,252,284,343,402,432}) Surface(TroyArt.Parapet,x);
        foreach (int x in new[] {193,419,745,837,1020,1191,1328,1446,1609}) Surface(TroyArt.Olive,x);
        for (int x=448, n=0; x<715; x+=24, n++)
        {
            Surface(n%4 is 1 or 3 ? TroyArt.BrokenPillar : TroyArt.Pillar,x+1);
            if (n%3!=0) Surface(TroyArt.PitchChannel,x+11);
        }
        foreach (int x in new[] {756,829,865,970,1024,1060}) Surface(TroyArt.Arcade,x);
        for (int i=0; i<TroyLayout.MarketStalls.Length; i++)
            Surface(TroyArt.Market,TroyLayout.MarketStalls[i]+6,i%3);
        Surface(TroyArt.Wellhead,TroyLayout.WellX-9);
        Surface(TroyArt.WellRim,TroyLayout.WellX);
        Add(TroyArt.Shelter,870,TroyLayout.CisternFloor); Add(TroyArt.Shelter,945,TroyLayout.CisternFloor);
        for (int x=845; x<1150; x++)
            if (LampColumn(x)) Add(TroyArt.Lamp,x,TroyLayout.CisternFloor-3);
        for (int x=977; x<1020; x+=17) Add(TroyArt.Gallery,x,TroyLayout.GalleryY);
        Add(TroyArt.Winch,TroyLayout.GateX+4,TroyLayout.GalleryY);
        Add(TroyArt.Counterweight,TroyLayout.Counterweight.X,TroyLayout.Counterweight.Y+2);
        Add(TroyArt.Dock,1137,TroyLayout.CisternFloor);
        for (int x=1165, n=0; x<1404; x+=34, n++)
        {
            Surface(n%3==0 ? TroyArt.BrokenPillar : TroyArt.Pillar,x+1);
            Surface(TroyArt.Waystone,x+13);
        }
        Add(TroyArt.Diadem,TroyLayout.CourtCentre,TroyLayout.CourtFloor-34);
        Add(TroyArt.CourtFrieze,TroyLayout.CourtCentre,TroyLayout.CourtFloor);
        foreach (int x in new[] {1430,1469,1515,1573,1625,1664}) Add(TroyArt.CourtPillar,x,TroyLayout.CourtFloor);
        Add(TroyArt.SanctuaryDoor,TroyLayout.WestDoor.X,TroyLayout.CourtFloor);
        Add(TroyArt.PrisonDoor,TroyLayout.PrisonDoor.X,TroyLayout.CourtFloor);
        Add(TroyArt.Chalice,TroyLayout.Chalice.X,TroyLayout.CourtFloor);
        return props;
    }

    internal static void Load()
    {
        var names=Enum.GetValues<TroyArt>();
        textures=new Asset<Texture2D>[names.Length];
        foreach (var art in names) textures[(int)art]=ModContent.Request<Texture2D>(ArtPath+art);
    }
    internal static void Unload() => textures=null;
    internal static Texture2D Texture(TroyArt art) => textures[(int)art].Value;

    private static int FrameCount(TroyArt art) => art switch
    {
        TroyArt.Market => 3,
        TroyArt.Reservoir or TroyArt.Winch or TroyArt.Counterweight or TroyArt.Dock => 2,
        TroyArt.Bearers => 4,
        _ => 1
    };

    private static bool Anchored(TroyProp prop, int backing) => Main.tile[prop.X,prop.Y-1].WallType==backing;

    internal static void DrawLampLight(SpriteBatch batch)
    {
        int backing=ModContent.WallType<TroySceneryWall>();
        Texture2D tex=Texture(TroyArt.LampLight);
        var view=View();
        Point camera=Main.screenPosition.ToPoint();
        foreach (var prop in Props)
        {
            if (prop.Art!=TroyArt.Lamp || !Anchored(prop,backing)) continue;
            var bounds=new Rectangle(prop.X*16+16-tex.Width/2,prop.Y*16-100,tex.Width,tex.Height);
            if (view.Intersects(bounds))
                batch.Draw(tex,new Rectangle(bounds.X-camera.X,bounds.Y-camera.Y,bounds.Width,bounds.Height),Color.White);
        }
    }

    internal static Color Lit(int pixelX, int pixelY, bool interior)
    {
        var light=Lighting.GetColor(pixelX/16,pixelY/16);
        // Scattered daylight or cold reflected light remains in the painted shadow.
        var ambient=interior ? new Color(127,149,158) : new Color(174,156,159);
        return new Color(ambient.R+(255-ambient.R)*light.R/255,
            ambient.G+(255-ambient.G)*light.G/255,ambient.B+(255-ambient.B)*light.B/255);
    }

    private static Rectangle View()
    {
        var zoom=Main.GameViewMatrix.Zoom;
        int w=(int)Math.Ceiling(Main.screenWidth/Math.Min(1f,zoom.X));
        int h=(int)Math.Ceiling(Main.screenHeight/Math.Min(1f,zoom.Y));
        return new Rectangle((int)Main.screenPosition.X+(Main.screenWidth-w)/2-8,
            (int)Main.screenPosition.Y+(Main.screenHeight-h)/2-8,w+16,h+16);
    }

    internal static void Draw(SpriteBatch batch, int knockTick, int convoyTick, bool travelling)
    {
        Rectangle view=View();
        Point camera=Main.screenPosition.ToPoint();
        int backing=ModContent.WallType<TroySceneryWall>();
        bool pin=TroyLayout.IsSet(TroyLayout.EastPin), deck=TroyLayout.IsSet(TroyLayout.Counterweight);
        foreach (var prop in Props)
        {
            // The diadem is the widest object and is 520 world pixels either side of its anchor.
            int x=prop.X*16+8, y=prop.Y*16;
            if (x<view.Left-528 || x>view.Right+528 || y<view.Top-16 || y>view.Bottom+560 || !Anchored(prop,backing)) continue;
            int frame=prop.Frame;
            if (prop.Art==TroyArt.Winch) frame=pin ? 1 : 0;
            if (prop.Art is TroyArt.Counterweight or TroyArt.Dock) frame=deck ? 1 : 0;
            // The centre of the six contiguous vault spans is on a tile edge.
            if (prop.Art==TroyArt.Reservoir) x-=8;
            if (prop.Art==TroyArt.EngineHouse) x-=8;
            if (prop.Art==TroyArt.Gallery) y+=34;
            if (prop.Art==TroyArt.Shaft) x+=8;
            if (prop.Art==TroyArt.Dock) { x+=8; y+=16; }
            if (prop.Art==TroyArt.Winch) { x-=3; y-=6; }
            Stamp(prop.Art,x,y,frame);
        }
        bool opened=TroyLayout.IsSet(TroyLayout.Hatch);
        if (opened) Stamp(TroyArt.RaisedHatch,(TroyLayout.WellX-4)*16+8,TroyLayout.MarketFloor*16,0);
        else
        {
            int lift=knockTick is >=1 and <=38 && (knockTick-1)%15<6 ? 4 : 0;
            Stamp(TroyArt.Hatch,TroyLayout.WellX*16+8,TroyLayout.MarketFloor*16+12-lift,0);
        }
        Stamp(TroyArt.RaisedShutter,TroyLayout.GateX*16+8,(TroyLayout.GalleryY+2)*16+(pin ? 0 : 10),0);
        bool arrived=TroyLayout.IsSet(TroyLayout.UpperCall);
        float progress=travelling && !arrived ? MathHelper.SmoothStep(0,1,convoyTick/300f) : 1;
        float stretcherX=arrived ? 1466 : pin ? MathHelper.Lerp(982,1125,progress) : 982;
        int feet=(arrived ? TroyLayout.CourtFloor : TroyLayout.CisternFloor)*16;
        int step=travelling && pin && !arrived && convoyTick<300 ? convoyTick/10%4 : 0;
        Stamp(TroyArt.Bearers,2*(int)MathF.Round(stretcherX*8),feet,step);
        Stamp(TroyArt.WaterBearer,(arrived ? 1458 : pin ? 1081 : 886)*16,feet,0);

        void Stamp(TroyArt art, int x, int foot, int frame)
        {
            Texture2D tex=Texture(art);
            int h=tex.Height/FrameCount(art);
            var bounds=new Rectangle((x-tex.Width/2)&~1,(foot-h)&~1,tex.Width,h);
            if (!view.Intersects(bounds)) return;
            bool inside=foot>=336*16 || art==TroyArt.Shaft;
            if (art is TroyArt.Reservoir or TroyArt.Shaft or TroyArt.EngineHouse)
            {
                // Sample local light independently across the vault so a torch on the gallery
                // cannot brighten an entire 46-tile bay or the other side of the shutter.
                for (int sy=0; sy<h; sy+=32)
                for (int sx=0; sx<tex.Width; sx+=32)
                {
                    int w=Math.Min(32,tex.Width-sx), height=Math.Min(32,h-sy);
                    var cell=new Rectangle(bounds.X+sx,bounds.Y+sy,w,height);
                    if (!view.Intersects(cell)) continue;
                    var dest=new Rectangle(cell.X-camera.X,cell.Y-camera.Y,w,height);
                    batch.Draw(tex,dest,new Rectangle(sx,frame*h+sy,w,height),Lit(cell.Center.X,cell.Center.Y,true));
                }
                return;
            }
            if (art==TroyArt.Viaduct)
            {
                for (int sx=0; sx<tex.Width; sx+=16)
                {
                    int wx=(bounds.X/16)*16+sx;
                    int tx=wx/16;
                    if (tx<458 || tx>=723 || (tx-458)%52>=48) continue;
                    int wy=TroyLayout.AvenueDeck(tx)*16;
                    batch.Draw(tex,new Rectangle(wx-camera.X,wy-camera.Y,16,h),new Rectangle(sx,0,16,h),Lit(wx,wy,false));
                }
                return;
            }
            if (art==TroyArt.PitchChannel)
            {
                for (int sx=0; sx<tex.Width; sx+=2)
                {
                    int wx=bounds.X+sx;
                    int wy=TroyLayout.Surface(wx/16)*16-h;
                    batch.Draw(tex,new Rectangle(wx-camera.X,wy-camera.Y,2,h),new Rectangle(sx,0,2,h),Lit(wx,wy+h-8,false));
                }
                return;
            }
            Color tint=art==TroyArt.Lamp ? Color.White : Lit(x,foot-Math.Min(h/2,32),inside);
            batch.Draw(tex,new Rectangle(bounds.X-camera.X,bounds.Y-camera.Y,bounds.Width,h),new Rectangle(0,frame*h,tex.Width,h),tint);
        }
    }
}
#endif
