using Luxcinder.Common.Graphics.Vfx;
using Microsoft.Xna.Framework;
using VfxConsumerSample;

internal static class Batch3BoundaryChecks
{
    internal static int Run()
    {
        int count=0;
        void Check(bool value,string label) { if (!value) throw new Exception(label); count++; Console.WriteLine("PASS "+label); }
        VfxSystem.Instance=new VfxSystem();
        Func<object[],object> call=VfxExternalApi.Call;
        IDictionary<string,object> Request(string operation,params object[] args)=>OptionalVfxConsumer.Request(call,operation,args);
        var capabilities=Request("Capabilities");
        Check((bool)capabilities["ok"] && ((IDictionary<string,object>)capabilities["value"])["localOnly"] is true,
            "an independent consumer can negotiate capabilities without a Luxcinder assembly reference");
        long id=OptionalVfxConsumer.StartCharge(call,new Vector2(200,120));
        Check(id>0 && (bool)Request("IsActive",id)["value"],"independent consumer starts a live effect with a structured curve");
        var handle=new VfxHandle(id);
        var capabilitiesValue=(IDictionary<string,object>)capabilities["value"];
        Check(capabilitiesValue["surfaceMaterials"] is true,"optional callers can discover advanced surface support");
        var updateSurface=new Dictionary<string,object> { ["surface"]=new Dictionary<string,object> { ["roughness"]=.25f,["exposure"]=.8f,["flow"]=new Vector2(.2f,-.4f) } };
        Check((bool)Request("Update",id,updateSurface)["ok"] && handle.TryGet(out var surfaceState) && surfaceState.Options.Surface.Roughness==.25f,
            "structured optional material updates reach the live baseline");
        Check(!(bool)Request("Update",id,new Dictionary<string,object> { ["surface"]=new Dictionary<string,object> { ["roughness"]=float.NaN } })["ok"]
            && handle.TryGet(out surfaceState) && surfaceState.Options.Surface.Roughness==.25f,"invalid material updates preserve the previous valid surface");
        long ward=(long)Request("Start","barrier",Vector2.One)["value"];
        Check(ward>0 && (bool)Request("Stop",ward,0)["ok"],"advanced barrier supports an externally owned sustained lifetime");
        for (int i=0;i<20;i++) VfxSystem.Instance.Pool.Update(24);
        Check(handle.TryGet(out var before) && handle.Update(new VfxUpdate { Primary=Color.Magenta })
            && handle.TryGet(out var after) && before.Progress==after.Progress,"typed facade patches and queries retain progress");
        Check((bool)Request("Update",id,new Dictionary<string,object> { ["scale"]=1.5f,["position"]=Vector2.One })["ok"],
            "independent consumer updates scale and position through the stable protocol");
        Check(!(bool)Request("Update",id,new Dictionary<string,object> { ["radius"]=float.NaN,["position"]=new Vector2(500) })["ok"]
            && handle.TryGet(out after) && after.Position==Vector2.One,"invalid external patches preserve all live values");
        foreach (object[] args in new[]{new object[]{"LuxVfx",2,"Capabilities"},new object[]{"LuxVfx",1,"Emit","missing",Vector2.Zero},
            new object[]{"LuxVfx",1,"Update",id,new Dictionary<string,object> { ["mask"]=new Dictionary<string,object>() }},
            new object[]{"LuxVfx",1,"Update",id,new Dictionary<string,object> { ["scale"]="1" }},
            new object[]{"LuxVfx",1,"Update",id,new Dictionary<string,object> { ["typo"]=1f }},new object[]{"LuxVfx",1,"Stop",id,1f},
            new object[]{"LuxVfx",1,"Emit"}})
        {
            var reply=(IDictionary<string,object>)call(args);
            Check(reply["ok"] is false && reply["error"] is string,"malformed optional API requests return a structured error");
        }
        long beam=(long)Request("EmitBeam","fork",Vector2.Zero,new Vector2(150,-80),new Vector2(300,0))["value"];
        var beamHandle=new VfxHandle(beam);
        VfxState beamState=default;
        Check(beamHandle.UpdateBeam(new Vector2(200,80),new Vector2(400,-100),new Vector2(600,80),10,60)
            && beamHandle.TryGet(out beamState) && beamState.Position.X==400,"world-space beam updates recompute origin, radius and path together");
        Check(!beamHandle.UpdateBeam(Vector2.Zero,Vector2.Zero,Vector2.Zero) && beamHandle.TryGet(out var preserved)
            && preserved.Position==beamState.Position,"degenerate dynamic beams cannot replace the previous valid geometry");
        Check((bool)Request("UpdateBeam",beam,new Vector2(100,80),new Vector2(300,-100),new Vector2(500,80),
            new Dictionary<string,object> { ["width"]=8f,["spread"]=40f })["ok"] && beamHandle.TryGet(out preserved) && preserved.Position.X==300,
            "independent callers update world-space beams without computing local bounds");
        Terraria.Main.dedServ=true;
        int requests=Terraria.ModLoader.ModContent.Requests;
        Check(!(bool)Request("Emit","dissolve",Vector2.Zero)["ok"] && !handle.Update(new VfxUpdate { Intensity=0 })
            && !handle.TryGet(out _) && Terraria.ModLoader.ModContent.Requests==requests,
            "server API requests reject visual state and do not resolve sprite assets");
        Check((bool)Request("Capabilities")["ok"],"capability negotiation stays available on a dedicated server");
        Terraria.Main.dedServ=false; Terraria.Program.IsMainThread=false;
        Check(!(bool)Request("Update",id,new Dictionary<string,object> { ["scale"]=1f })["ok"],"external mutation enforces the game-thread guard");
        Terraria.Program.IsMainThread=true;
        Check((bool)Request("Stop",id,0)["ok"] && Request("IsActive",id)["value"] is false,"independent consumer stops and observes its stale handle");
        VfxSystem.Instance=null;
        Check(!(bool)Request("Start","charge",Vector2.Zero)["ok"],"optional integration is safe after runtime unload");
        Console.WriteLine($"{count} batch-three external integration checks passed."); return count;
    }
}
