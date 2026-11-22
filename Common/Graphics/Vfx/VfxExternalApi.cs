using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Luxcinder.Common.Graphics.Vfx;

/// <summary>Versioned optional integration. Payloads use BCL/FNA types, never Luxcinder types.</summary>
internal static class VfxExternalApi
{
    internal static bool Accepts(object[] args) => args?.Length>0 && args[0] is string route && route=="LuxVfx";
    private static Dictionary<string,object> Reply(bool ok,object value=null,string error=null)
        => new() { ["ok"]=ok,["value"]=value,["error"]=error,["apiVersion"]=LuxVfx.ApiVersion };
    internal static object Call(object[] args)
    {
        if (!Accepts(args) || args.Length<3 || args[1] is not int version || args[2] is not string operation)
            return Reply(false,error:"invalid_request");
        if (version!=LuxVfx.ApiVersion) return Reply(false,error:"unsupported_version");
        try
        {
            object Result(VfxHandle h) => h.IsActive?Reply(true,h.Id):Reply(false,error:"unavailable_or_rejected");
            object Mutation(bool ok) => ok?Reply(true,true):Reply(false,error:"inactive_or_invalid_update");
            VfxHandle Handle(int i) => args[i] is long id && id>0 ? new(id) : throw new ArgumentException();
            Vector2 Point(int i) => args[i] is Vector2 v && VfxMath.Finite(v) ? v : throw new ArgumentException();
            switch (operation)
            {
                case "Capabilities" when args.Length==3:
                    return Reply(true,new Dictionary<string,object> { ["protocolVersion"]="1.1.0",["surfaceMaterials"]=true,["presetSchemaVersion"]=VfxRecipeCodec.SchemaVersion,
                        ["localOnly"]=true,["presets"]=VfxCatalog.Names,["operations"]=new[]{"Capabilities","Emit","Start","EmitRecipe","EmitBeam","UpdateBeam","Dissolve","Reassemble","Update","Move","Stop","IsActive","GetState"} });
                case "Emit" or "Start" when args.Length is 5 or 6:
                {
                    if (args[3] is not string name || !VfxCatalog.TryGet(name,out var recipe)) return Reply(false,error:"unknown_preset");
                    if (args.Length==6) recipe=PatchRecipe(recipe,Map(args[5]));
                    return Result(LuxVfx.Play(recipe,Point(4),operation=="Start"));
                }
                case "EmitRecipe" when args.Length is 5 or 6:
                    if (args[3] is not string json || !VfxRecipeCodec.TryDecode(json,out var decoded,out _)) return Reply(false,error:"invalid_recipe");
                    if (args.Length==6 && args[5] is not bool) throw new ArgumentException();
                    return Result(LuxVfx.Play(decoded,Point(4),args.Length==6 && (bool)args[5]));
                case "EmitBeam" when args.Length is 7 or 8:
                {
                    if (args[3] is not string name || !VfxCatalog.TryGet(name,out var recipe)
                        || recipe.Preset.Kind is not (VfxKind.CurveBeam or VfxKind.ForkBeam)) return Reply(false,error:"unknown_preset");
                    float width=recipe.Options.Beam.Width,spread=recipe.Options.Beam.Spread;
                    if (args.Length==8)
                    {
                        var fields=new Dictionary<string,object>(Map(args[7]));
                        if (fields.Remove("width",out var w)) width=Number(w);
                        if (fields.Remove("spread",out var s)) spread=Number(s);
                        if (fields.ContainsKey("radius") || fields.ContainsKey("beam") || fields.ContainsKey("source") || fields.ContainsKey("spriteSize")) throw new ArgumentException();
                        recipe=PatchRecipe(recipe,fields);
                    }
                    return Result(LuxVfx.EmitBeam(recipe.Preset,Point(4),Point(5),Point(6),width,spread,recipe.Options));
                }
                case "UpdateBeam" when args.Length is 7 or 8:
                {
                    float width=12,spread=90;
                    if (args.Length==8)
                    {
                        var fields=Map(args[7]); Keys(fields,"width","spread");
                        if (fields.TryGetValue("width",out var w)) width=Number(w);
                        if (fields.TryGetValue("spread",out var s)) spread=Number(s);
                    }
                    return Mutation(Handle(3).UpdateBeam(Point(4),Point(5),Point(6),width,spread));
                }
                case "Dissolve" or "Reassemble" when args.Length is 6 or 7:
                {
                    if (args[3] is not Texture2D texture) throw new ArgumentException();
                    Vector2 size=Point(5);
                    var recipe=new VfxRecipe("sprite",VfxPresets.PhaseDissolve with { Radius=size.Length()*.5f+8,
                        Kind=operation=="Reassemble"?VfxKind.Reassemble:VfxKind.Dissolve },new VfxOptions());
                    if (args.Length==7)
                    {
                        var fields=Map(args[6]); if (fields.ContainsKey("spriteSize")) throw new ArgumentException();
                        recipe=PatchRecipe(recipe,fields);
                    }
                    return Result(LuxVfx.EmitSprite(recipe.Preset,texture,Point(4),size,
                        recipe.Options.SpriteSource==Rectangle.Empty?null:recipe.Options.SpriteSource,recipe.Options));
                }
                case "Update" when args.Length==5:
                    return Mutation(Handle(3).Update(Patch(Map(args[4]))));
                case "Move" when args.Length==5:
                    return Mutation(Handle(3).MoveTo(Point(4)));
                case "Stop" when args.Length is 4 or 5:
                    if (args.Length==5 && args[4] is not int) throw new ArgumentException();
                    return Mutation(Handle(3).Stop(args.Length==5?(int)args[4]:8));
                case "IsActive" when args.Length==4: return Reply(true,Handle(3).IsActive);
                case "GetState" when args.Length==4:
                    if (!Handle(3).TryGet(out var state)) return Reply(false,error:"inactive_handle");
                    return Reply(true,new Dictionary<string,object> { ["position"]=state.Position,["progress"]=state.Progress,
                        ["kind"]=state.Preset.Kind.ToString(),["radius"]=state.Preset.Radius,["scale"]=state.Options.Scale,
                        ["intensity"]=state.Options.Intensity,["sustained"]=state.Sustained,["stopping"]=state.Stopping });
                default: return Reply(false,error:"unknown_operation_or_arity");
            }
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidCastException or OverflowException or KeyNotFoundException)
        { return Reply(false,error:"invalid_arguments"); }
    }
    private static IDictionary<string,object> Map(object value) => value is IDictionary<string,object> map && map.Count<=32 ? map : throw new ArgumentException();
    private static float Number(object value) => value switch {
        float n when float.IsFinite(n)=>n,int n=>n,double n when double.IsFinite(n) && n>=-float.MaxValue && n<=float.MaxValue=>(float)n,
        _=>throw new ArgumentException() };
    private static T Typed<T>(object value) => value is T result?result:throw new ArgumentException();
    private static VfxUpdate Patch(IDictionary<string,object> fields)
    {
        var patch=new VfxUpdate();
        foreach (var (key,value) in fields)
            patch=key switch {
                "position"=>patch with { Position=Typed<Vector2>(value) },"radius"=>patch with { Radius=Number(value) },
                "scale"=>patch with { Scale=Number(value) },"intensity"=>patch with { Intensity=Number(value) },
                "rotation"=>patch with { Rotation=Number(value) },"glow"=>patch with { Glow=Number(value) },
                "distortion"=>patch with { Distortion=Number(value) },"screenDistortion"=>patch with { ScreenDistortion=Number(value) },
                "noiseScale"=>patch with { NoiseScale=Number(value) },"flowSpeed"=>patch with { FlowSpeed=Number(value) },
                "primary"=>patch with { Primary=Typed<Color>(value) },"secondary"=>patch with { Secondary=Typed<Color>(value) },
                "layer"=>patch with { Layer=EnumValue<VfxLayer>(value) },
                "source"=>patch with { SpriteSource=Typed<Rectangle>(value) },"spriteSize"=>patch with { SpriteSize=Typed<Vector2>(value) },
                "mask"=>patch with { Mask=Mask(Map(value)) },"beam"=>patch with { Beam=Beam(Map(value)) },
                "animation"=>patch with { Animation=Animation(Map(value)) },
                "surface"=>patch with { Surface=Surface(Map(value)) },
                _=>throw new ArgumentException() };
        return patch;
    }
    private static T EnumValue<T>(object value) where T:struct,Enum
        => value is string s && Enum.TryParse(s,false,out T result) && Enum.IsDefined(result)?result:throw new ArgumentException();
    private static void Keys(IDictionary<string,object> map,params string[] allowed)
    { foreach (string key in map.Keys) if (Array.IndexOf(allowed,key)<0) throw new ArgumentException(); }
    private static VfxMask Mask(IDictionary<string,object> map)
    {
        Keys(map,"shape","halfSize","feather");
        return new(EnumValue<VfxMaskShape>(map["shape"]),Typed<Vector2>(map["halfSize"]),map.TryGetValue("feather",out var f)?Number(f):0.08f);
    }
    private static VfxBeamPath Beam(IDictionary<string,object> map)
    {
        Keys(map,"start","control","end","width","spread");
        return new(Typed<Vector2>(map["start"]),Typed<Vector2>(map["control"]),Typed<Vector2>(map["end"]),
            map.TryGetValue("width",out var w)?Number(w):12,map.TryGetValue("spread",out var s)?Number(s):0);
    }
    private static VfxCurve Curve(object value)
    {
        var map=Map(value); Keys(map,"ease","keys");
        if (map["keys"] is not float[] data || data.Length is < 4 or > 32 || data.Length%2!=0) throw new ArgumentException();
        var keys=new VfxKeyframe[data.Length/2]; for (int i=0;i<keys.Length;i++) keys[i]=new(data[i*2],data[i*2+1]);
        return new(map.TryGetValue("ease",out var ease)?EnumValue<VfxEase>(ease):VfxEase.Smooth,keys);
    }
    private static VfxSurface Surface(IDictionary<string,object> map)
    {
        Keys(map,"enabled","roughness","rimPower","detailStrength","detailScale","flow","exposure","saturation","edgeSoftness","highlight");
        var s=new VfxSurface { Enabled=true };
        foreach (var (key,value) in map) s=key switch {
            "enabled"=>s with { Enabled=Typed<bool>(value) },"roughness"=>s with { Roughness=Number(value) },
            "rimPower"=>s with { RimPower=Number(value) },"detailStrength"=>s with { DetailStrength=Number(value) },
            "detailScale"=>s with { DetailScale=Number(value) },"flow"=>s with { Flow=Typed<Vector2>(value) },
            "exposure"=>s with { Exposure=Number(value) },"saturation"=>s with { Saturation=Number(value) },
            "edgeSoftness"=>s with { EdgeSoftness=Number(value) },"highlight"=>s with { Highlight=Typed<Color>(value) },_=>throw new ArgumentException() };
        return s;
    }
    private static VfxAnimation Animation(IDictionary<string,object> map)
    {
        Keys(map,"scale","intensity","rotation","glow","distortion","screenDistortion","loopTicks");
        VfxCurve Read(string key)=>map.TryGetValue(key,out var value)?Curve(value):null;
        return new() { Scale=Read("scale"),Intensity=Read("intensity"),Rotation=Read("rotation"),Glow=Read("glow"),
            Distortion=Read("distortion"),ScreenDistortion=Read("screenDistortion"),LoopTicks=map.TryGetValue("loopTicks",out var t)?Typed<int>(t):0 };
    }
    private static VfxRecipe PatchRecipe(VfxRecipe recipe,IDictionary<string,object> fields)
    {
        var remaining=new Dictionary<string,object>(fields);
        VfxOptions options=recipe.Options;
        VfxPreset preset=recipe.Preset;
        if (remaining.Remove("durationTicks",out var duration)) preset=preset with { DurationTicks=Typed<int>(duration) };
        if (remaining.Remove("source",out var source)) options=options with { SpriteSource=Typed<Rectangle>(source) };
        VfxUpdate p=Patch(remaining);
        preset=preset with { Radius=p.Radius??preset.Radius,Primary=p.Primary??preset.Primary,Secondary=p.Secondary??preset.Secondary,
            Glow=p.Glow??preset.Glow,Distortion=p.Distortion??preset.Distortion,NoiseScale=p.NoiseScale??preset.NoiseScale,FlowSpeed=p.FlowSpeed??preset.FlowSpeed };
        options=options with { Scale=p.Scale??options.Scale,Intensity=p.Intensity??options.Intensity,Rotation=p.Rotation??options.Rotation,
            ScreenDistortion=p.ScreenDistortion??options.ScreenDistortion,Layer=p.Layer??options.Layer,Mask=p.Mask??options.Mask,
            Beam=p.Beam??options.Beam,Animation=p.Animation??options.Animation,Surface=p.Surface??options.Surface };
        options=options with { SpriteSize=p.SpriteSize??options.SpriteSize };
        if (p.Position.HasValue) throw new ArgumentException();
        return recipe with { Preset=preset,Options=options };
    }
}
