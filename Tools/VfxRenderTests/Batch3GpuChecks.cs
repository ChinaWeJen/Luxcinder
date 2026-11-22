using Luxcinder.Common.Graphics.Vfx;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

internal static class Batch3GpuChecks
{
    internal static int Run(GraphicsDevice gd,SpriteBatch batch,Texture2D pixel,Effect effect,string output,bool capture)
    {
        int checks=0;
        void Check(bool ok,string label) { if (!ok) throw new Exception(label); checks++; Console.WriteLine("PASS "+label); }
        const int width=640,height=400;
        using var target=new RenderTarget2D(gd,width,height,false,SurfaceFormat.Color,DepthFormat.None,0,RenderTargetUsage.PreserveContents);
        var frame=new VfxFrame(Vector2.Zero,Matrix.Identity,new(width,height),1,1);
        var pool=new VfxPool();
        Color[] Render(bool mask=false)
        {
            gd.SetRenderTarget(target); gd.Clear(Color.Black);
            using var renderer=new VfxRenderer();
            renderer.Prepare(gd,batch,pixel,effect,frame,pool,VfxSettings.Default,distortionMask:mask);
            if (mask && renderer.SurfaceTexture is Texture2D surface)
            {
                batch.Begin(SpriteSortMode.Immediate,BlendState.Opaque,SamplerState.LinearClamp,DepthStencilState.None,RasterizerState.CullNone,null,Matrix.Identity);
                batch.Draw(surface,new Rectangle(0,0,width,height),Color.White); batch.End();
            }
            else if (!mask) renderer.Draw(gd,batch,frame,Vector2.Zero);
            gd.SetRenderTarget(null); var colors=new Color[width*height]; target.GetData(colors); return colors;
        }
        void Save(Color[] data,string name)
        {
            using var texture=new Texture2D(gd,width,height); texture.SetData(data);
            string path=Path.Combine(output,name+".png"); Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            using var file=File.Create(path); texture.SaveAsPng(file,width,height);
        }
        var preset=VfxPresets.SpatialRift with { DurationTicks=100,Glow=1,Distortion=1 };
        long id=pool.Emit(preset,new(320,200),new VfxOptions { Seed=42,ScreenDistortion=1,Animation=new() {
            Scale=VfxCurve.Linear(1,0.5f),Intensity=VfxCurve.Linear(1,0.2f),Rotation=VfxCurve.Linear(0,0.8f),
            Glow=VfxCurve.Linear(1,0.3f),Distortion=VfxCurve.Linear(1,0.3f),ScreenDistortion=VfxCurve.Linear(1,0) } },96,true);
        for (int i=0;i<50;i++) pool.Update(96);
        Color[] animated=Render(),maskAnimated=Render(true);
        Check(pool.Patch(id,new VfxUpdate { Scale=.75f,Intensity=.6f,Rotation=.4f,Glow=.65f,Distortion=.65f,
            ScreenDistortion=.5f,Animation=default(VfxAnimation) }),"live reference parameters can replace a sampled animation without restarting");
        static bool Similar(Color[] a,Color[] b) => a.Zip(b).All(p=>Math.Abs(p.First.R-p.Second.R)<=2 && Math.Abs(p.First.G-p.Second.G)<=2 && Math.Abs(p.First.B-p.Second.B)<=2);
        Check(Similar(animated,Render()),"six animated channels match the actual equivalent GPU material and geometry");
        Check(Similar(maskAnimated,Render(true)),"refraction mask samples the same animated geometry and strength as emission");
        Check(pool.Patch(id,new VfxUpdate { Intensity=0 }) && Render().All(c=>c.R+c.G+c.B==0) && pool.Active(id),
            "muted live instances render no stale pixels while retaining their handle");
        pool.Patch(id,new VfxUpdate { Intensity=1,Animation=new VfxAnimation { Scale=VfxCurve.Linear(1,0) } });
        for (int i=0;i<60;i++) pool.Update(96);
        Check(Render().All(c=>c.R+c.G+c.B==0) && pool.Active(id),"zero-scale curve endpoints skip rendering safely for sustained owners");
        pool.Patch(id,new VfxUpdate { Scale=1,Animation=default(VfxAnimation),Position=new(120,200),Radius=60 });
        Color[] beforeMove=Render(); pool.Patch(id,new VfxUpdate { Position=new(520,200) }); Color[] afterMove=Render();
        Check(beforeMove.Where((c,i)=>i%width>320).All(c=>c.R+c.G+c.B==0)
            && afterMove.Where((c,i)=>i%width<320).All(c=>c.R+c.G+c.B==0) && afterMove.Any(c=>c.R+c.G+c.B>0),
            "live position and radius changes cull old bounds without leaving a ghost");
        pool.Clear();
        using (var atlas=new Texture2D(gd,32,16))
        {
            atlas.SetData(Enumerable.Range(0,512).Select(i=>i%32<16?Color.Red:Color.Lime).ToArray());
            long sprite=pool.Emit(VfxPresets.PhaseDissolve with { Primary=Color.Lime,Secondary=Color.Lime },new(320,200),new VfxOptions {
                Sprite=atlas,SpriteSize=new Vector2(128),SpriteSource=new Rectangle(0,0,16,16),Seed=42 },96);
            for (int i=0;i<20;i++) pool.Update(96);
            Check(Render().Any(c=>c.R>0) && pool.Patch(sprite,new VfxUpdate { SpriteSource=new Rectangle(16,0,16,16),SpriteSize=new Vector2(160) })
                && Render().All(c=>c.R==0),"live atlas frame and sprite size updates replace source pixels without adjacent-frame bleeding");
            Check(!pool.Patch(sprite,new VfxUpdate { SpriteSource=new Rectangle(31,0,16,16) }) && Render().All(c=>c.R==0),
                "out-of-bounds live atlas updates preserve the previous valid source");
            atlas.Dispose(); Check(Render().All(c=>c.R+c.G+c.B==0),"disposing a borrowed sprite after playback starts skips its GPU draw safely");
        }
        if (capture)
        {
            pool.Clear();
            long rift=pool.Emit(VfxPresets.SpatialRift with { DurationTicks=90 },new(175,220),new VfxOptions { Seed=42,
                Animation=new() { Intensity=VfxCurve.Pulse(.35f,1),Scale=VfxCurve.Pulse(.6f,1.1f),Rotation=VfxCurve.Linear(0,MathHelper.TwoPi),LoopTicks=72 } },96,true);
            long beam=pool.Emit(VfxPresets.ArcBeam with { Radius=260,DurationTicks=30 },new(475,220),new VfxOptions {
                Beam=new(new(-135,50),new(0,-110),new(135,50),9,0),Seed=7 },96,true);
            for (int i=0;i<72;i++)
            {
                pool.Update(96); float phase=i/72f*MathHelper.TwoPi;
                pool.Patch(beam,new VfxUpdate { Beam=new(new(-135,50),new(40*MathF.Sin(phase),-100+55*MathF.Cos(phase)),new(135,50),9,0) });
                frame=frame with { Time=i/24f };
                Save(Render(),"batch3-frames/"+i.ToString("D3"));
            }
        }
        Console.WriteLine($"{checks} batch-three GPU animation checks passed."); return checks;
    }
}
