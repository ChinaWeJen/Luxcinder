using Luxcinder.Common.Graphics.Vfx;
using Microsoft.Xna.Framework;

internal static class Batch3Checks
{
    internal static int Run(string root)
    {
        int count=0;
        void Check(bool ok,string name) { if (!ok) throw new Exception(name); count++; Console.WriteLine("PASS "+name); }
        var keys=new[]{new VfxKeyframe(0,0),new VfxKeyframe(1,1)};
        var smooth=new VfxCurve(VfxEase.Smooth,keys); keys[1]=new(1,999);
        Check(Math.Abs(smooth.Evaluate(0.25f)-0.15625f)<0.00001f && smooth.Evaluate(-1)==0 && smooth.Evaluate(2)==1,"curves copy input keys and clamp endpoint evaluation");
        var hold=new VfxCurve(VfxEase.Hold,new(0,2),new(0.4f,5),new(1,9));
        Check(hold.Evaluate(0.39f)==2 && hold.Evaluate(0.4f)==5 && hold.Evaluate(1)==9,"hold keys switch exactly at the declared time");
        foreach (var invalid in new[]{new[]{new VfxKeyframe(0,1),new VfxKeyframe(0,2)},
            new[]{new VfxKeyframe(0,float.NaN),new VfxKeyframe(1,1)},new[]{new VfxKeyframe(.1f,1),new VfxKeyframe(1,2)}})
        {
            bool rejected=false; try { _=new VfxCurve(VfxEase.Linear,invalid); } catch (ArgumentException) { rejected=true; }
            Check(rejected,"malformed curve keys are rejected at construction");
        }
        var pool=new VfxPool();
        long id=pool.Emit(VfxPresets.SpatialRift,Vector2.Zero,new VfxOptions { Animation=new() { Intensity=VfxCurve.Linear(0,1),LoopTicks=8 } },24,true);
        for (int i=0;i<10;i++) pool.Update(24);
        Check(pool.Items[0].Sample().Options.Intensity==0.25f,"loop curves use their own clock across the period boundary");
        var settled=new VfxPool();
        settled.Emit(VfxPresets.AetherCharge with { DurationTicks=4 },Vector2.Zero,new VfxOptions {
            Animation=new() { Intensity=VfxCurve.Linear(0,1),LoopTicks=8 } },24,true);
        for (int i=0;i<18;i++) settled.Update(24);
        Check(settled.Items[0].Progress==1 && settled.Items[0].Sample().Options.Intensity==0.25f,"loop time continues after sustained lifetime progress has settled");
        float progress=pool.Items[0].Progress;
        Check(pool.Patch(id,new VfxUpdate { Position=Vector2.One,Primary=Color.Red,Scale=1.5f })
            && pool.Items[0].Progress==progress && pool.Items[0].Preset.Primary==Color.Red,"atomic live updates preserve identity and lifetime progress");
        Check(!pool.Patch(id,new VfxUpdate { Position=new Vector2(200),Radius=float.NaN,Primary=Color.Blue })
            && pool.Items[0].Position==Vector2.One && pool.Items[0].Preset.Primary==Color.Red,"an invalid patch cannot partially mutate live state");
        Check(pool.Patch(id,new VfxUpdate { Intensity=0 }) && pool.Active(id),"temporary zero intensity preserves the live handle");
        Check(!pool.Patch(id,new VfxUpdate { Scale=8,Animation=new() { Scale=VfxCurve.Linear(1,2) } }),"curve extrema cannot exceed the base scale and radius budget");
        Check(pool.TryGet(id,out var snapshot) && snapshot.Sustained && !snapshot.Stopping && snapshot.Options.Intensity==0,"snapshots expose baseline parameters rather than curve samples");
        pool.Stop(id,8); float frozen=pool.Items[0].CurveTime;
        float fading=pool.Items[0].Opacity; pool.Patch(id,new VfxUpdate { Primary=Color.Yellow }); pool.Update(24);
        Check(pool.Items[0].Opacity<=fading && pool.Items[0].StopDuration==8,"live edits cannot restart a stop envelope");
        Check(pool.Items[0].CurveTime==frozen,"stopping freezes curve time so rising animation cannot counteract the fade");
        pool.Clear(); Check(!pool.Patch(id,new VfxUpdate()) && !pool.TryGet(id,out _),"cleared handles cannot update or query a later world");
        foreach (string name in VfxCatalog.Names)
        {
            Check(VfxCatalog.TryGet(name,out var recipe) && VfxRecipeCodec.TryDecode(VfxRecipeCodec.Encode(recipe),out var copy,out _)
                && VfxRecipeCodec.Encode(recipe)==VfxRecipeCodec.Encode(copy),"portable recipe round trip: "+name);
            if (name is "barrier" or "sigil" or "plasma" or "voidrift" or "sunburst")
            { Directory.CreateDirectory(root); File.WriteAllText(Path.Combine(root,name+".json"),VfxRecipeCodec.Encode(recipe)); }
        }
        VfxCatalog.TryGet("rift",out var animated);
        animated=animated with { Options=animated.Options with { Animation=new() { Intensity=VfxCurve.Pulse(),Rotation=VfxCurve.Linear(0,3),LoopTicks=90 },
            Mask=new(VfxMaskShape.Rectangle,new Vector2(.7f,.4f),.12f) } };
        string json=VfxRecipeCodec.Encode(animated);
        var oldDocument=System.Text.Json.Nodes.JsonNode.Parse(json);
        oldDocument["recipe"]["options"].AsObject().Remove("surface");
        Check(VfxRecipeCodec.TryDecode(oldDocument.ToJsonString(),out var oldRecipe,out _) && !oldRecipe.Options.Surface.Enabled,
            "older schema-one presets without surface fields retain legacy rendering");
        var surfaced=animated with { Options=animated.Options with { Surface=VfxSurfaces.ArcaneGold } };
        long liveMaterial=pool.Emit(animated.Preset,Vector2.Zero,animated.Options,24,true);
        Check(VfxRecipeCodec.TryDecode(VfxRecipeCodec.Encode(surfaced),out var surfacedCopy,out _) && surfacedCopy.Options.Surface==surfaced.Options.Surface,
            "advanced surface colors, vectors and response values survive portable JSON");
        foreach (var invalid in new[]{VfxSurfaces.ArcaneGold with { Roughness=float.NaN },VfxSurfaces.ArcaneGold with { Flow=new(float.PositiveInfinity,0) },
            VfxSurfaces.ArcaneGold with { Exposure=8 },VfxSurfaces.ArcaneGold with { DetailScale=100 }})
            Check(!pool.Patch(liveMaterial,new VfxUpdate { Surface=invalid }) && !VfxMath.Valid(animated.Preset,Vector2.Zero,animated.Options with { Surface=invalid }),
                "invalid material controls are rejected before reaching the GPU");
        Check(pool.Patch(liveMaterial,new VfxUpdate { Surface=VfxSurfaces.ArcaneGold }) && pool.TryGet(liveMaterial,out var materialState)
            && materialState.Options.Surface==VfxSurfaces.ArcaneGold,"valid surface patches apply atomically to a live instance");
        Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(Path.GetFullPath(root),"prismatic-barrier.json"),VfxRecipeCodec.Encode(new VfxRecipe("prismatic-barrier",VfxPresets.PrismaticBarrier,
            new VfxOptions { Surface=VfxSurfaces.PrismaticGlass })));
        Check(VfxRecipeCodec.TryDecode(json,out var restored,out _) && restored.Options.Animation.LoopTicks==90
            && restored.Options.Animation.Intensity.Evaluate(.5f)==1 && restored.Options.Mask.HalfSize==new Vector2(.7f,.4f),"curves, colors and local masks survive recipe serialization");
        foreach (string bad in new[]{json.Replace("\"schemaVersion\": 1","\"schemaVersion\": 99"),
            json.Replace("\"schemaVersion\": 1","\"schemaVersion\": 1, \"schemaVersion\": 1"),
            json.Replace("\"recipe\":", "\"unknown\": 1, \"recipe\":"),"{}",new string(' ',65537)})
            Check(!VfxRecipeCodec.TryDecode(bad,out _,out _),"invalid, oversized or future-schema recipes fail without a candidate");
        string directory=Path.Combine(Path.GetFullPath(root),"store-"+Guid.NewGuid().ToString("N"));
        var store=new VfxRecipeStore(directory);
        Check(store.TrySave("pulse",animated,out _) && store.TryLoad("pulse",out var loaded,out _)
            && VfxRecipeCodec.Encode(loaded)==json && store.List().SequenceEqual(new[]{"pulse"}),"atomic disk save/load preserves the full portable recipe");
        Check(!store.TrySave("../escape",animated,out _) && !store.TryLoad("../escape",out _,out _),"preset names cannot escape their store directory");
        File.WriteAllText(Path.Combine(directory,"broken.json"),"{");
        Check(!store.TryLoad("broken",out _,out _) && store.TryLoad("pulse",out _,out _),"corrupted saved entries cannot damage valid neighbors");
        Check(!Directory.EnumerateFiles(directory,"*.tmp").Any(),"successful atomic saves leave no temporary files");
        Directory.CreateDirectory(root); File.WriteAllText(Path.Combine(root,"animated-rift.json"),json);
        Console.WriteLine($"{count} batch-three lifecycle and persistence checks passed."); return count;
    }
}
