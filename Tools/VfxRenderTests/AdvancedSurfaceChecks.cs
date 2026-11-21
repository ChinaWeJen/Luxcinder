using Luxcinder.Common.Graphics.Vfx;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

internal static class AdvancedSurfaceChecks
{
    internal static int Run(GraphicsDevice gd,SpriteBatch batch,Texture2D pixel,Effect shader,string output,bool capture,Microsoft.Xna.Framework.Content.ContentManager game)
    {
        const int W=640,H=400; int count=0;
        void Check(bool ok,string label) { if (!ok) throw new Exception(label); count++; Console.WriteLine("PASS "+label); }
        using var target=new RenderTarget2D(gd,W,H,false,SurfaceFormat.Color,DepthFormat.None,0,RenderTargetUsage.PreserveContents);
        var material=new ProceduralVfxMaterial(shader);
        var frame=new VfxFrame(Vector2.Zero,Matrix.Identity,new(W,H),1,2);
        var projection=Matrix.CreateOrthographicOffCenter(0,W,H,0,0,1);
        VfxInstance Item(string name)
        {
            if (!VfxCatalog.TryGet(name,out var r)) throw new Exception(name);
            return new() { Id=42,Position=new(W/2,H/2),Preset=r.Preset,Options=r.Options with { Seed=42 },Age=30 };
        }
        Color[] Render(VfxInstance item,VfxQuality quality=VfxQuality.High,bool bounded=false,float resolution=1,float time=2,VfxArtStyle style=VfxArtStyle.Legacy)
        {
            gd.SetRenderTarget(target); gd.Clear(Color.Black);
            material.Configure(item,item.Position*resolution,resolution,projection,time,VfxSettings.Default with { Quality=quality,ArtStyle=style });
            batch.Begin(SpriteSortMode.Immediate,BlendState.Additive,SamplerState.LinearClamp,DepthStencilState.None,RasterizerState.CullNone,shader,Matrix.Identity);
            try { batch.Draw(pixel,bounded?VfxGeometry.Bounds(item,frame,resolution):new Rectangle(0,0,W,H),Color.White); } finally { batch.End(); }
            gd.SetRenderTarget(null); var colors=new Color[W*H]; target.GetData(colors); return colors;
        }
        void Save(Color[] data,string name)
        {
            using var t=new Texture2D(gd,W,H); t.SetData(data);
            string path=Path.Combine(output,name+".png"); Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            using var file=File.Create(path); t.SaveAsPng(file,W,H);
        }
        long Energy(Color[] data)=>data.Sum(c=>(long)c.R+c.G+c.B);
        foreach (string name in new[]{"barrier","sigil","plasma","voidrift","sunburst"})
        foreach (var quality in Enum.GetValues<VfxQuality>())
        {
            var image=Render(Item(name),quality);
            Check(Energy(image)>0 && image.Take(W*15).All(c=>c.R+c.G+c.B==0),"advanced preset renders with bounded emission: "+name+" / "+quality);
            Save(image,"advanced/"+name+"-"+quality);
        }
        var barrier=Item("barrier");
        Color[] baseline=Render(barrier);
        foreach (var changed in new[]{barrier.Options.Surface with { Roughness=.9f },barrier.Options.Surface with { RimPower=1 },
            barrier.Options.Surface with { DetailStrength=0 },barrier.Options.Surface with { DetailScale=18 },
            barrier.Options.Surface with { Flow=new(2,1) },barrier.Options.Surface with { EdgeSoftness=1.9f },
            barrier.Options.Surface with { Highlight=Color.OrangeRed }})
        {
            var item=barrier; item.Options=item.Options with { Surface=changed };
            Check(!Render(item).SequenceEqual(baseline),"actual GPU surface responds to independent roughness/rim/detail/flow/edge/highlight controls");
        }
        var grey=barrier; grey.Options=grey.Options with { Surface=grey.Options.Surface with { Saturation=0 } };
        Check(Render(grey).All(c=>Math.Abs(c.R-c.G)<=1 && Math.Abs(c.G-c.B)<=1),"zero saturation yields neutral emission without changing alpha coverage");
        var dim=barrier; dim.Options=dim.Options with { Surface=dim.Options.Surface with { Exposure=.2f } };
        Check(Energy(Render(dim))<Energy(baseline),"exposure dims emission without introducing a white background rectangle");
        var quiet=barrier; quiet.Options=quiet.Options with { Surface=quiet.Options.Surface with { DetailStrength=0 } };
        Save(Render(quiet),"advanced/barrier-clean");
        Check(baseline[(H/2)*W+W/2].R+baseline[(H/2)*W+W/2].G+baseline[(H/2)*W+W/2].B<40,"barrier center remains transparent enough for combat readability");
        var sigil=Render(Item("sigil"));
        Check(sigil.Where((c,i)=>Vector2.Distance(new(i%W,i/W),new(W/2,H/2))<25).All(c=>c.R+c.G+c.B==0),"telegraph center is intentionally empty");
        Check(!baseline.SequenceEqual(Render(barrier,time:3)),"surface detail flows with actual shader time");
        Color[] flat=Render(barrier,style:VfxArtStyle.Pixel);
        Check(flat.Where((c,i)=>Vector2.Distance(new(i%W,i/W),new(W/2,H/2))<70).All(c=>c.R+c.G+c.B==0),
            "pixel barrier has no spherical center highlight or filled glass surface");
        Check(!flat.SequenceEqual(baseline) && !Render(barrier,style:VfxArtStyle.Cinematic).SequenceEqual(baseline),
            "art style changes geometry independently of performance quality");
        foreach (string name in new[]{"barrier","sigil","beam","fork"})
        foreach (float resolution in new[]{1f,.375f,.125f})
        foreach (var style in Enum.GetValues<VfxArtStyle>())
        {
            var item=Item(name); item.Options=item.Options with { Rotation=.65f,Surface=VfxSurfaces.PrismaticGlass with { EdgeSoftness=2 } };
            var a=Render(item,bounded:true,resolution:resolution,style:style); var b=Render(item,resolution:resolution,style:style);
            int delta=a.Zip(b).Max(p=>Math.Max(Math.Abs(p.First.R-p.Second.R),Math.Max(Math.Abs(p.First.G-p.Second.G),Math.Abs(p.First.B-p.Second.B))));
            if (delta>2) { Save(a,"debug-bounded"); Save(b,"debug-full"); }
            Check(delta<=2,"advanced soft edges fit rotated/adaptive geometry: "+name+" / "+resolution+" / "+style+" delta "+delta);
        }
        if (capture)
        {
            foreach (string name in new[]{"barrier","sigil","beam","fork","plasma","voidrift","sunburst"})
            foreach (VfxArtStyle style in Enum.GetValues<VfxArtStyle>())
                Save(Render(Item(name),style:style),"art/"+name+"-"+style);
            Texture2D tiles=game.Load<Texture2D>("Images/Tiles_0"),pickaxe=game.Load<Texture2D>("Images/Item_1");
            foreach (string name in new[]{"barrier","sigil","beam","fork"})
            foreach (var style in new[]{VfxArtStyle.Pixel,VfxArtStyle.Legacy})
            foreach (bool bright in new[]{false,true})
            {
                Color[] emission=Render(Item(name),style:style);
                using var texture=new Texture2D(gd,W,H); texture.SetData(emission);
                gd.SetRenderTarget(target); gd.Clear(bright?new Color(95,150,180):new Color(14,20,34));
                batch.Begin(SpriteSortMode.Immediate,BlendState.AlphaBlend,SamplerState.PointClamp,DepthStencilState.None,RasterizerState.CullNone,null,Matrix.Identity);
                for (int y=304;y<H;y+=32) for(int x=0;x<W;x+=32) batch.Draw(tiles,new Rectangle(x,y,32,32),new Rectangle(18,18,16,16),bright?Color.White:new Color(80,80,100));
                batch.Draw(pickaxe,new Rectangle(300,202,40,40),Color.White); batch.End();
                batch.Begin(SpriteSortMode.Immediate,BlendState.Additive,SamplerState.PointClamp,DepthStencilState.None,RasterizerState.CullNone,null,Matrix.Identity);
                batch.Draw(texture,new Rectangle(0,0,W,H),Color.White); batch.End();
                gd.SetRenderTarget(null); var composed=new Color[W*H]; target.GetData(composed);
                Save(composed,"context/"+name+"-"+style+"-"+(bright?"bright":"dark"));
            }
            for (int i=0;i<72;i++)
            {
                // Two panels, independent poses; stored as real material renders for compositing labels only.
                foreach (string name in new[]{"barrier","sigil"})
                {
                    var item=Item(name); item.Age=Math.Min(i+3,70);
                    Save(Render(item,time:i/24f),"advanced-frames/"+name+"-"+i.ToString("D3"));
                    Save(Render(item,time:i/24f,style:VfxArtStyle.Pixel),"art-frames/"+name+"-"+i.ToString("D3"));
                }
            }
        }
        Console.WriteLine($"{count} advanced surface GPU checks passed."); return count;
    }
}
