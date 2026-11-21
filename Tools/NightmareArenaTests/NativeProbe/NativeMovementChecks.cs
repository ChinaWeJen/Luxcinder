using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Luxcinder.Common.Systems;
namespace NightmareTerrainProbe;
internal static class NativeMovementChecks
{
    // Uses the loaded engine's jump routine and tile collision, without accessories, wings or extra jumps.
    internal static object Run()
    {
        Rectangle b=NightmarePlaceCorruptionGen.BuildingBounds;
        List<Rectangle> pads=new();
        for(int y=b.Top;y<b.Bottom;y++)
        {
            int start=-1;
            for(int x=b.Left;x<=b.Right;x++)
            {
                bool safe=x<b.Right&&Main.tile[x,y].HasTile&&Main.tile[x,y].TileType==TileID.Platforms&&
                    !Collision.SolidCollision(new Vector2(x*16-2,y*16-42),20,42);
                if(safe&&start<0)start=x;
                if(!safe&&start>=0){pads.Add(new Rectangle(start,y,x-start,1));start=-1;}
            }
        }
        for(int y=b.Y+36;y<b.Y+55;y++)
            for(int x=b.Left;x<b.Right;x++)
                if(Main.tile[x,y].HasTile && Main.tile[x,y].Slope is SlopeType.SlopeDownLeft or SlopeType.SlopeDownRight)
                    pads.Add(new Rectangle(x-1,y,3,1));
        int startIndex=pads.FindIndex(p=>p.Y==b.Y+82&&p.Width>100);
        HashSet<int> reached=new(){startIndex};Queue<int> q=new();q.Enqueue(startIndex);
        int trials=0;
        while(q.Count>0)
        {
            int from=q.Dequeue();if(from<0)break;
            for(int to=0;to<pads.Count;to++)
            {
                if(reached.Contains(to))continue;
                Rectangle a=pads[from],z=pads[to];int rise=a.Y-z.Y;
                if(rise < -70||rise>6||Math.Max(a.Left,z.Left)-Math.Min(a.Right,z.Right)>10)continue;
                trials++;
                if(Jump(a,z)){reached.Add(to);q.Enqueue(to);}
            }
        }
        var missing=pads.Select((p,i)=>(p,i)).Where(t=>t.p.Y>=b.Top+12&&t.p.Y<=b.Y+82&&!reached.Contains(t.i)).Select(t=>t.p).ToArray();
        return new{routeComplete=missing.All(p=>p.Y==b.Y+60||p.Y==b.Y+62),platformRuns=pads.Count,reached=reached.Count,trials,unreached=missing.Select(p=>p.ToString()),topReached=pads.Where((p,i)=>reached.Contains(i)).Min(p=>p.Y)-b.Y};
    }
    private static bool Jump(Rectangle a,Rectangle target)
    {
        int oldHeight=Player.jumpHeight;float oldSpeed=Player.jumpSpeed;
        try
        {
            Player.jumpHeight=15;Player.jumpSpeed=5.01f;
            float targetLeft=target.Left*16+11,targetRight=target.Right*16-11;
            if(targetRight<targetLeft)return false;
            float sx=Math.Clamp((targetLeft+targetRight)/2,a.Left*16+11,a.Right*16-11);
            float tx=Math.Clamp(sx,targetLeft,targetRight);
            Player p=new(){width=20,height=42,gravDir=1f,gravity=.4f,releaseJump=true,position=new Vector2(sx-10,a.Y*16-42-16)};
            for(int settle=0;settle<30;settle++)
            {
                p.velocity=Collision.TileCollision(p.position,new Vector2(0,.8f),20,42,false,false,1);
                p.position+=p.velocity;p.SlopingCollision(false,false);
                if(p.velocity.Y==0)break;
            }
            p.velocity=Vector2.Zero;
            bool down=target.Y>a.Y;
            p.controlJump=!down;
            for(int tick=0;tick<90;tick++)
            {
                p.JumpMovement();
                p.velocity.X=Math.Clamp(tx-p.Center.X,-3f,3f);
                p.velocity.Y=Math.Min(10f,p.velocity.Y+.4f);
                float vy=p.velocity.Y;
                p.velocity=Collision.TileCollision(p.position,p.velocity,p.width,p.height,down && p.Bottom.Y<=a.Y*16+8,false,1);
                p.position+=p.velocity;
                p.controlDown=down && p.Bottom.Y<=a.Y*16+8;
                p.SlopingCollision(p.controlDown,p.controlDown);
                if(tick>3&&vy>=0&&p.velocity.Y==0)
                    return Math.Abs(p.Bottom.Y-target.Y*16)<17f&&p.Center.X>=targetLeft-1&&p.Center.X<=targetRight+1;
                if(p.Bottom.Y>a.Y*16+96)return false;
            }
            return false;
        }
        finally{Player.jumpHeight=oldHeight;Player.jumpSpeed=oldSpeed;}
    }
}
