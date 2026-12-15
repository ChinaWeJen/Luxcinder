using Luxcinder.Common.Graphics.Vfx;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;

internal static class Batch2Checks
{
    private const int W=640,H=400;
    internal static int Run(GraphicsDevice gd,SpriteBatch batch,Texture2D pixel,Effect shader,ContentManager content,
        ContentManager game,string output,bool capture)
    {
        int checks=0;
        void Check(bool value,string name) { if (!value) throw new Exception(name); checks++; Console.WriteLine("PASS "+name); }
        using var scene=new RenderTarget2D(gd,W,H,false,SurfaceFormat.Color,DepthFormat.None,0,RenderTargetUsage.PreserveContents);
        var frame=new VfxFrame(Vector2.Zero,Matrix.Identity,new Vector2(W,H),1,2.5f);
        var settings=VfxSettings.Default;
        var full=new Rectangle(0,0,W,H);
        var matrix=Matrix.CreateOrthographicOffCenter(0,W,H,0,0,1);
        var pool=new VfxPool();
        Texture2D star=game.Load<Texture2D>("Images/Item_1");
        Effect bloom=content.Load<Effect>("LuxVfxComposite"),refraction=content.Load<Effect>("LuxVfxRefraction");
        void BeginScene() { gd.SetRenderTarget(scene); gd.Viewport=new Viewport(0,0,W,H); gd.Clear(Color.Black); }
        Color[] Read() { gd.SetRenderTarget(null); var data=new Color[W*H]; scene.GetData(data); return data; }
        void Save(Color[] data,string name)
        {
            using var image=new Texture2D(gd,W,H); image.SetData(data);
            string path=Path.Combine(output,name+".png"); Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            using var file=File.Create(path); image.SaveAsPng(file,W,H);
        }
        long Energy(Color[] image)=>image.Sum(c=>(long)c.R+c.G+c.B);
        Color[] Render(VfxSettings? chosen=null,VfxLayer layer=VfxLayer.AfterTiles,Effect post=null)
        {
            BeginScene(); using var renderer=new VfxRenderer();
            renderer.Prepare(gd,batch,pixel,shader,frame,pool,chosen??settings,layer,post);
            renderer.Draw(gd,batch,frame,Vector2.Zero); return Read();
        }
        void Single(VfxPreset preset,VfxOptions options)
        {
            pool.Clear(); Check(pool.Emit(preset,new Vector2(W/2,H/2),options,128)!=0,"new material enters bounded playback: "+preset.Kind);
            for (int i=0;i<20;i++) pool.Update(128);
        }
        VfxOptions Options(VfxKind kind)=>kind is VfxKind.Dissolve or VfxKind.Reassemble
            ? new VfxOptions { Seed=42,Sprite=star,SpriteSource=star.Bounds,SpriteSize=new Vector2(star.Width,star.Height)*4 }
            : new VfxOptions { Seed=42,Beam=new VfxBeamPath(new(-240,70),new(0,-190),new(240,70),9,kind==VfxKind.ForkBeam?80:0) };
        foreach (VfxKind kind in new[]{VfxKind.CurveBeam,VfxKind.ForkBeam,VfxKind.Dissolve,VfxKind.Reassemble})
        foreach (VfxQuality quality in Enum.GetValues<VfxQuality>())
        {
            Single((kind is VfxKind.Dissolve or VfxKind.Reassemble ? VfxPresets.PhaseDissolve : VfxPresets.ArcBeam)
                with { Kind=kind,Radius=450 },Options(kind));
            var result=Render(settings with { Quality=quality });
            Check(Energy(result)>0,"actual new material renders at "+quality+": "+kind);
            Save(result,kind+"-"+quality);
        }
        var material=new ProceduralVfxMaterial(shader);
        Color[] Direct(VfxInstance item,bool bounded,float time=2.5f,float resolution=1)
        {
            BeginScene(); material.Configure(item,new Vector2(W/2,H/2)*resolution,resolution,matrix,time,settings);
            batch.Begin(SpriteSortMode.Immediate,BlendState.Additive,SamplerState.LinearClamp,DepthStencilState.None,RasterizerState.CullNone,shader);
            try { batch.Draw(pixel,bounded?VfxGeometry.Bounds(item,frame,resolution):full,Color.White); }
            finally { batch.End(); }
            return Read();
        }
        VfxInstance Item(VfxKind kind,float progress)=>new() { Id=1,Position=new Vector2(W/2,H/2),
            Preset=VfxPresets.PhaseDissolve with { Kind=kind,Radius=450,DurationTicks=100 },Options=Options(kind),
            Age=(int)MathF.Round(progress*100),StopDuration=1,StopRemaining=1,StopOpacity=1 };
        foreach (var kind in new[]{VfxKind.CurveBeam,VfxKind.ForkBeam,VfxKind.Dissolve,VfxKind.Reassemble})
        foreach (float rotation in new[]{0,0.7f,1.5f})
        {
            var item=Item(kind,0.35f); item.Options=item.Options with { Rotation=rotation };
            var a=Direct(item,true); var b=Direct(item,false);
            Check(a.Zip(b).Max(p=>Math.Max(Math.Abs(p.First.R-p.Second.R),Math.Max(Math.Abs(p.First.G-p.Second.G),Math.Abs(p.First.B-p.Second.B))))<=2,
                "tight bounds preserve rotated material: "+kind+" @ "+rotation);
        }
        foreach (var kind in new[]{VfxKind.CurveBeam,VfxKind.ForkBeam})
        foreach (float resolution in new[]{0.125f,0.375f})
        {
            var item=Item(kind,0.35f); item.Options=item.Options with { Rotation=0.7f,Beam=Options(kind).Beam with { Width=1 } };
            var a=Direct(item,true,resolution:resolution); var b=Direct(item,false,resolution:resolution);
            Check(a.Zip(b).All(p=>Math.Abs(p.First.R-p.Second.R)<=2 && Math.Abs(p.First.G-p.Second.G)<=2 && Math.Abs(p.First.B-p.Second.B)<=2),
                "adaptive beam bounds preserve thin antialiased edges: "+kind+" @ "+resolution);
        }
        Check(Energy(Direct(Item(VfxKind.Dissolve,0),true))>0 && Energy(Direct(Item(VfxKind.Dissolve,1),true))==0,
            "dissolve material begins intact and ends with no residual rectangle");
        Check(Energy(Direct(Item(VfxKind.Reassemble,0),true))==0 && Energy(Direct(Item(VfxKind.Reassemble,1),true))>0,
            "reassembly material begins empty and ends intact before caller handoff");
        Check(Direct(Item(VfxKind.Dissolve,0.35f),true).Zip(Direct(Item(VfxKind.Reassemble,0.65f),true))
            .Max(p=>Math.Max(Math.Abs(p.First.R-p.Second.R),Math.Max(Math.Abs(p.First.G-p.Second.G),Math.Abs(p.First.B-p.Second.B))))<=2,
            "reassembly reverses the same stationary source threshold");
        Check(!Direct(Item(VfxKind.ForkBeam,0.4f),true,1).SequenceEqual(Direct(Item(VfxKind.ForkBeam,0.4f),true,2)),
            "branch motion and traveling beam highlights change with shader time");
        using (var atlas=new Texture2D(gd,32,16))
        {
            atlas.SetData(Enumerable.Range(0,512).Select(i=>i%32<16?Color.Red:Color.Lime).ToArray());
            var item=Item(VfxKind.Dissolve,0); item.Options=item.Options with { Sprite=atlas,SpriteSource=new Rectangle(0,0,16,16) };
            Check(Direct(item,true).All(c=>c.G==0),"source rectangles do not bleed adjacent atlas colors through linear sampling");
        }
        Single(VfxPresets.AetherCharge,new VfxOptions { Seed=42 });
        long unclipped=Energy(Render());
        foreach (VfxMaskShape shape in new[]{VfxMaskShape.Ellipse,VfxMaskShape.Rectangle})
        {
            Single(VfxPresets.AetherCharge,new VfxOptions { Seed=42,Mask=new VfxMask(shape,new Vector2(0.5f)) });
            Color[] masked=Render();
            Check(Energy(masked)>0 && Energy(masked)<unclipped,"local mask clips emission: "+shape);
            Check(masked.Where((c,i)=>Math.Abs(i%W-W/2)>54 || Math.Abs(i/W-H/2)>54).All(c=>c.R==0&&c.G==0&&c.B==0),
                "local mask leaves pixels outside its extent untouched: "+shape);
            Save(masked,"Mask-"+shape);
        }
        pool.Clear();
        pool.Emit(VfxPresets.AetherCharge,new Vector2(120,200),new VfxOptions(),96,true);
        pool.Emit(VfxPresets.AetherCharge,new Vector2(520,200),new VfxOptions { Layer=VfxLayer.OverWorld },96,true);
        for (int i=0;i<40;i++) pool.Update(96);
        Color[] tiles=Render(),front=Render(layer:VfxLayer.OverWorld);
        Check(tiles.Where((c,i)=>i%W>W/2).All(c=>c.R+c.G+c.B==0) && Energy(tiles)>0,"after-tile layer excludes foreground instances");
        Check(front.Where((c,i)=>i%W<W/2).All(c=>c.R+c.G+c.B==0) && Energy(front)>0,"foreground layer excludes after-tile instances");
        Single(VfxPresets.AetherCharge,new VfxOptions { Seed=42 });
        Color[] noBloom=Render(),withBloom=Render(post:bloom);
        Check(Energy(withBloom)>Energy(noBloom),"separable bloom adds measured emission to the composite");
        Save(withBloom,"Bloom-On"); Save(noBloom,"Bloom-Off");
        Check(Render(settings with { Bloom=0 },post:bloom).SequenceEqual(noBloom),"disabling bloom leaves no previous blur surface in the output");
        Check(Render(settings with { Quality=VfxQuality.Low },post:bloom).SequenceEqual(Render(settings with { Quality=VfxQuality.Low })),
            "low quality bypasses bloom passes completely");
        using (var reuse=new VfxRenderer())
        {
            BeginScene(); gd.Textures[1]=star; gd.SamplerStates[1]=SamplerState.PointWrap;
            gd.BlendState=BlendState.AlphaBlend; gd.ScissorRectangle=new Rectangle(7,9,300,200);
            var viewport=gd.Viewport;
            reuse.Prepare(gd,batch,pixel,shader,frame,pool,settings,postEffect:bloom);
            Check(gd.GetRenderTargets().Length==1 && gd.GetRenderTargets()[0].RenderTarget==scene && gd.Viewport.Equals(viewport),
                "bloom preparation restores the caller render target and viewport");
            Check(gd.Textures[1]==star && gd.SamplerStates[1]==SamplerState.PointWrap && gd.BlendState==BlendState.AlphaBlend
                && gd.ScissorRectangle==new Rectangle(7,9,300,200),"bloom preparation restores texture slot one, sampler, blend and scissor");
            reuse.Draw(gd,batch,frame,Vector2.Zero);
            Check(gd.Textures[1]==star && gd.SamplerStates[1]==SamplerState.PointWrap && gd.BlendState==BlendState.AlphaBlend,
                "bloom composition restores the caller secondary texture and blend state");
            int allocations=reuse.AuxiliaryAllocations;
            reuse.Prepare(gd,batch,pixel,shader,frame,pool,settings,postEffect:bloom); reuse.Draw(gd,batch,frame,Vector2.Zero);
            Check(allocations==2 && reuse.AuxiliaryAllocations==2,"bloom reuses two half-size targets without frame allocations");
        }
        // The field contains only explicitly opted-in instances, from either layer.
        Single(VfxPresets.SpatialRift,new VfxOptions { Seed=42,ScreenDistortion=1,Layer=VfxLayer.OverWorld });
        using (var maskRenderer=new VfxRenderer())
        using (var grid=new Texture2D(gd,W,H))
        {
            grid.SetData(Enumerable.Range(0,W*H).Select(i=>new Color((i%W/12%2)*160+30,(i/W/12%2)*160+30,80)).ToArray());
            BeginScene(); maskRenderer.Prepare(gd,batch,pixel,shader,frame,pool,settings with { Quality=VfxQuality.Low },distortionMask:true);
            Texture2D mask=maskRenderer.SurfaceTexture!;
            Check(mask!=null,"opted-in foreground instance contributes to the refraction mask");
            var moved=frame with { Camera=new Vector2(16,8) };
            Vector2 center=Vector2.Transform(new Vector2(304,192),maskRenderer.MaskTransform(moved));
            Check(Vector2.Distance(center,new Vector2(0.5f))<0.00001f,"refraction mask reconciles late camera movement");
            Color[] Refract(float intensity)
            {
                BeginScene(); refraction.CurrentTechnique=refraction.Techniques[0];
                refraction.Parameters["uMaskTransform"].SetValue(maskRenderer.MaskTransform(frame));
                refraction.Parameters["uScreenSize"].SetValue(frame.Size);
                refraction.Parameters["uMaskTexel"].SetValue(new Vector2(1f/mask.Width,1f/mask.Height));
                refraction.Parameters["uIntensity"].SetValue(intensity); refraction.Parameters["uOpacity"].SetValue(1f);
                batch.Begin(SpriteSortMode.Immediate,BlendState.Opaque,SamplerState.LinearClamp,DepthStencilState.None,RasterizerState.CullNone,refraction);
                try { gd.Textures[1]=mask; gd.SamplerStates[1]=SamplerState.LinearClamp; batch.Draw(grid,full,Color.White); }
                finally { batch.End(); }
                return Read();
            }
            var identity=Refract(0); var bent=Refract(1);
            Check(!identity.SequenceEqual(bent),"generic refraction displaces actual scene pixels through the opted-in mask");
            Check(identity.Take(W*30).SequenceEqual(bent.Take(W*30)),"refraction preserves scene pixels outside the local field");
            Save(identity,"Refraction-Off"); Save(bent,"Refraction-On");
        }
        Single(VfxPresets.AetherCharge,new VfxOptions());
        using (var unused=new VfxRenderer())
        {
            BeginScene(); unused.Prepare(gd,batch,pixel,shader,frame,pool,settings,distortionMask:true);
            Check(unused.SurfaceAllocations==0 && unused.SurfaceTexture==null,"unrequested scene distortion allocates no mask target");
        }
        foreach (string name in new[]{"MaliceTrail","RingTrail","FilthArrow","MuzzleSpark","AlloySlashTrail","NightmareContractSlashTrail","BloodthirstySlashTrail"})
            Check(VfxMaterials.TryConfigurePrimitive(content.Load<Effect>(name),matrix,1),"legacy primitive contract: "+name);
        foreach (string name in new[]{"PortalOrbit","ManaAftermathBurst"})
            Check(VfxMaterials.TryConfigureSpriteField(content.Load<Effect>(name),new SpriteFieldMaterial(0.4f,new Vector2(180),Vector3.One,Vector3.One),matrix,1),"legacy sprite-field contract: "+name);
        {
            Effect blood=content.Load<Effect>("BloodImpact");
            var bloodSize=new Vector2(240,80);
            using var bloodNoise=new Texture2D(gd,64,64);
            bloodNoise.SetData(Enumerable.Range(0,64*64).Select(i=>{int x=i%64,y=i/64;byte v=(byte)((x*73+y*151+x*y*7)%256);return new Color(v,v,v);}).ToArray());
            Color[] DrawBlood(bool land,float progress)
            {
                BeginScene();
                Check(VfxMaterials.TryConfigureSpriteField(blood,new SpriteFieldMaterial(progress,bloodSize,new Vector3(1f,0.36f,0.33f),new Vector3(0.34f,0.03f,0.07f)),matrix,1),
                    "blood impact sprite-field contract: "+(land?"land":"launch"));
                batch.Begin(SpriteSortMode.Immediate,BlendState.NonPremultiplied,SamplerState.LinearWrap,DepthStencilState.None,RasterizerState.CullNone,null,Matrix.Identity);
                try
                {
                    blood.CurrentTechnique.Passes[land?1:0].Apply();
                    gd.Textures[1]=bloodNoise; gd.SamplerStates[1]=SamplerState.LinearWrap;
                    batch.Draw(pixel,new Rectangle(W/2-120,H/2-40,240,80),Color.White);
                }
                finally { batch.End(); }
                return Read();
            }
            long Box(Color[] image,int x0,int x1,int y0,int y1)
            {
                long sum=0;
                for(int y=y0;y<y1;y++) for(int x=x0;x<x1;x++) sum+=image[y*W+x].R+image[y*W+x].G+image[y*W+x].B;
                return sum;
            }
            Color[] launch=DrawBlood(false,0.45f);
            long above=Box(launch,W/2-90,W/2+90,H/2-38,H/2-20),below=Box(launch,W/2-90,W/2+90,H/2+20,H/2+38);
            Check(below>above*2,"blood launch pushes into the lower half instead of ringing 360°: "+below+" vs "+above);
            Color[] landing=DrawBlood(true,0.5f);
            int center=landing[H/2*W+W/2].R, rim=0;
            for(int dx=88;dx<=112;dx++) rim=Math.Max(rim,landing[H/2*W+W/2+dx].R);
            Check(center<rim-30,"blood landing pools dark in the middle with a bright rim: "+center+" vs "+rim);
            Save(launch,"BloodImpact-Launch"); Save(landing,"BloodImpact-Land");

            Effect fire=content.Load<Effect>("FireBurst");
            var fireMaterial=new SpriteFieldMaterial(0.35f,new Vector2(220),new Vector3(1f,0.73f,0.25f),new Vector3(0.88f,0.25f,0.06f));
            Check(VfxMaterials.TryConfigureSpriteField(fire,fireMaterial,matrix,1),"fire burst sprite-field contract");
            BeginScene();
            VfxMaterials.TryConfigureSpriteField(fire,fireMaterial,matrix,1);
            batch.Begin(SpriteSortMode.Immediate,BlendState.Additive,SamplerState.LinearWrap,DepthStencilState.None,RasterizerState.CullNone,null,Matrix.Identity);
            try
            {
                fire.CurrentTechnique.Passes[0].Apply();
                gd.Textures[1]=bloodNoise; gd.SamplerStates[1]=SamplerState.LinearWrap;
                batch.Draw(pixel,new Rectangle(W/2-110,H/2-110,220,220),Color.White);
            }
            finally { batch.End(); }
            Color[] fireImage=Read();
            Check(Energy(fireImage)>0,"fire burst renders");
            int whitePx=fireImage.Count(c=>c.R>240&&c.G>240&&c.B>240);
            Check(whitePx==0,"fire burst has no white core pixels: "+whitePx);
            Save(fireImage,"FireBurst");
        }
        foreach (string name in new[]{"IceRiftPortal"})
            Check(VfxMaterials.TryConfigurePortal(content.Load<Effect>(name),0.5f,matrix,1),"legacy portal contract: "+name);
        Check(VfxMaterials.TryConfigureText(content.Load<Effect>("FrozenRarity"),new TextFieldMaterial(Vector2.Zero,new Vector2(180,40)),matrix,1),"legacy frozen text contract");
        Check(VfxMaterials.TryConfigureText(content.Load<Effect>("VowroseName"),new TextFieldMaterial(Vector2.Zero,new Vector2(180,40),Vector3.One,Vector3.One),matrix,1,true),"legacy metallic text contract");
        Check(VfxMaterials.TryConfigureBrightness(content.Load<Effect>("BrightnessShader"),1,1),"legacy UI brightness contract");
        Check(VfxMaterials.TryConfigureFlow(content.Load<Effect>("StandardFlowShader"),Vector2.One,new Vector2(100),1,Vector4.One),"shared flow contract uses the cached material layer");
        Check(VfxMaterials.TryConfigurePixelation(content.Load<Effect>("Pixelation"),new Vector2(320,200)),"legacy world/UI pixelation contract");
        Effect wall=content.Load<Effect>("AquariusLightWalls");
        Check(VfxMaterials.TryConfigureLightWall(wall,new LightWallMaterial(new Vector4(10,10,600,350),0,0,1,3),matrix,1,1),"legacy wall material contract");
        Check(VfxMaterials.TryConfigureLightShard(wall,new LightShardMaterial(new Vector2(320,200),new Vector4(1,0,.01f,.01f),1,3)),"legacy shard material contract");
        Effect ice=content.Load<Effect>("IceCrackTrail");
        Check(VfxMaterials.TryConfigureIceCrack(ice,1),"legacy ice crack exposes its restored functional parameters");
        using (var noise=new Texture2D(gd,16,16))
        {
            noise.SetData(Enumerable.Range(0,256).Select(i=>new Color(255,255,255,(i*53)%256)).ToArray());
            BeginScene(); batch.Begin(SpriteSortMode.Immediate,BlendState.Additive,SamplerState.LinearClamp,DepthStencilState.None,RasterizerState.CullNone,ice);
            try { gd.Textures[1]=noise; batch.Draw(pixel,new Rectangle(80,150,480,100),new Color(100,200,255)); }
            finally { batch.End(); }
            var cracks=Read();
            Check(Energy(cracks)>0 && cracks.All(c=>!(c.R==255&&c.G==255&&c.B==255)),"restored ice crack has colored geometry without a solid white strip");
            Check(cracks[150*W+100].R+cracks[150*W+100].G+cracks[150*W+100].B<5,"ice crack edge mask remains transparent");
            Save(cracks,"IceCrack-Restored");
        }
        Check(!VfxMaterials.TryConfigureText(shader,new TextFieldMaterial(Vector2.Zero,Vector2.One),matrix,1)
            && !VfxMaterials.TryConfigurePortal(shader,float.NaN,matrix,1),"wrong and nonfinite legacy contracts fail safely");
        if (capture)
        {
            for (int i=0;i<72;i++)
            {
                BeginScene();
                foreach (var kind in new[]{VfxKind.CurveBeam,VfxKind.ForkBeam,VfxKind.Dissolve,VfxKind.Reassemble})
                {
                    var item=Item(kind,(i%72)/71f); item.Options=item.Options with { Scale=kind is VfxKind.CurveBeam or VfxKind.ForkBeam?0.46f:0.8f };
                    Vector2 position=kind switch { VfxKind.CurveBeam=>new(165,110),VfxKind.ForkBeam=>new(475,110),VfxKind.Dissolve=>new(165,290),_=>new(475,290) };
                    material.Configure(item,position,1,matrix,i/24f,settings);
                    batch.Begin(SpriteSortMode.Immediate,BlendState.Additive,SamplerState.LinearClamp,DepthStencilState.None,RasterizerState.CullNone,shader);
                    try { batch.Draw(pixel,full,Color.White); } finally { batch.End(); }
                }
                Save(Read(),"batch2-frames/"+i.ToString("D3"));
            }
        }
        gd.Textures[1]=null;
        Console.WriteLine($"{checks} batch-two GPU checks passed.");
        return checks;
    }
}
