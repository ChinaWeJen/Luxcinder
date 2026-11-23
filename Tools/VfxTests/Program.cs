using Luxcinder.Common.Graphics.Vfx;
using Microsoft.Xna.Framework;

int checks = 0;
void Check(bool pass, string description)
{ if (!pass) throw new Exception(description); checks++; Console.WriteLine("PASS " + description); }
var pool = new VfxPool();
var preset = VfxPresets.AbyssImpact;
var options = new VfxOptions();
long id = pool.Emit(preset, new Vector2(200, 300), options, 24);
Check(id != 0 && pool.Active(id) && pool.Count == 1, "emit returns an active local identity");
for (int tick = 0; tick < preset.DurationTicks - 1; tick++) pool.Update(24);
Check(pool.Active(id), "burst survives until its declared last tick");
pool.Update(24);
Check(!pool.Active(id) && pool.Count == 0, "burst expires on schedule without retaining a slot");
long timedWave = pool.Emit(preset with { Kind = VfxKind.PressureWave }, Vector2.Zero, options, 24);
Check(pool.SetExternalAge(timedWave, 17), "a synchronized pressure wave can start mid-flight");
pool.Update(24);
Check(pool.Items[0].Age == 17, "pool updates leave the synchronized wave on its authoritative frame");
pool.SetExternalAge(timedWave, preset.DurationTicks);
pool.Update(24);
Check(!pool.Active(timedWave), "a synchronized wave expires at the end of its timeline");
long sustained = pool.Emit(VfxPresets.AetherCharge, Vector2.Zero, options, 24, sustained: true);
for (int tick = 0; tick < 10000; tick++) pool.Update(24);
Check(pool.Active(sustained) && pool.Items[0].Progress == 1f && pool.Items[0].Opacity == 1f,
    "sustained charge settles and remains bounded during long playback");
Check(pool.Move(sustained, new Vector2(40, 50)) && pool.Items[0].Position == new Vector2(40, 50),
    "live effects follow their owner without restarting their age");
Check(!pool.Move(sustained, new Vector2(float.NaN, 0)) && pool.Items[0].Position == new Vector2(40, 50),
    "invalid movement preserves the last valid position");
pool.Stop(sustained, 8);
float previous = 1f;
for (int tick = 0; tick < 7; tick++)
{
    pool.Update(24); float opacity = pool.Items[0].Opacity;
    if (opacity > previous || opacity < 0f) throw new Exception("stop envelope must decrease monotonically");
    previous = opacity;
    pool.Stop(sustained, 8);
}
pool.Update(24);
Check(!pool.Active(sustained), "repeated stop calls do not extend or restart the fade");
long fading = pool.Emit(preset, Vector2.Zero, options, 24);
for (int tick = 0; tick < 40; tick++) pool.Update(24);
float beforeStop = pool.Items[0].Opacity;
pool.Stop(fading, 8);
Check(Math.Abs(pool.Items[0].Opacity - beforeStop) < 0.00001f, "stopping a fading burst does not brighten it");
pool.Clear();
long earlyStop = pool.Emit(preset, Vector2.Zero, options, 24);
pool.Update(24);
float birthOpacity = pool.Items[0].Opacity;
pool.Stop(earlyStop, 8);
pool.Update(24);
Check(pool.Items[0].Opacity <= birthOpacity, "cancelling during birth cannot brighten the effect");
pool.Clear();
long fresh = pool.Emit(preset, Vector2.Zero, options, 24);
Check(fresh != id && !pool.Active(id) && !pool.Move(id, Vector2.One), "clearing a world cannot recycle stale handle identities");
pool.Clear();
long live = pool.Emit(VfxPresets.SpatialRift, Vector2.Zero, options, 1, sustained: true);
Check(pool.Emit(preset, Vector2.Zero, options, 1) == 0 && pool.Active(live),
    "equal-priority bursts cannot evict a sustained owner");
long important = pool.Emit(preset, Vector2.Zero, options with { Priority = 1 }, 1);
Check(important != 0 && !pool.Active(live), "higher-priority effects can replace a lower-priority sustained effect");
Check(pool.Emit(preset, Vector2.Zero, options, 1) == 0 && pool.Active(important),
    "lower-priority bursts cannot replace important effects");
pool.Clear();
long oldest = pool.Emit(preset, Vector2.Zero, options, 2);
long newer = pool.Emit(preset, Vector2.Zero, options, 2);
long newest = pool.Emit(preset, Vector2.Zero, options, 2);
Check(!pool.Active(oldest) && pool.Active(newer) && pool.Active(newest), "overflow replaces the oldest equal-priority burst");
for (int i = 0; i < 128; i++) pool.Emit(preset, Vector2.Zero, options, 128);
pool.Update(24);
Check(pool.Count == 24, "lowering quality enforces the new capacity on the next update");
foreach (var invalid in new[] { preset with { Radius = float.NaN }, preset with { Radius = 0 },
    preset with { DurationTicks = 0 }, preset with { Kind = (VfxKind)99 }, preset with { Glow = float.PositiveInfinity },
    preset with { Distortion = -1f }, preset with { FlowSpeed = float.NaN }, preset with { NoiseScale = 0f } })
    Check(pool.Emit(invalid, Vector2.Zero, options, 24) == 0, "invalid preset cannot enter the render queue: " + invalid);
foreach (var invalid in new[] { options with { Scale = float.NaN }, options with { Scale = 0 },
    options with { Intensity = float.PositiveInfinity }, options with { Intensity = 0 }, options with { Rotation = float.NaN } })
    Check(pool.Emit(preset, Vector2.Zero, invalid, 24) == 0, "invalid or invisible options cannot consume budget");
Check(pool.Emit(preset, new Vector2(float.PositiveInfinity, 0), options, 24) == 0, "nonfinite positions are rejected");
foreach (VfxQuality quality in Enum.GetValues<VfxQuality>())
{
    var settings = VfxSettings.Default with { Quality = quality, InstanceLimit = 128 };
    Check(settings.Budget == settings.Profile.MaxInstances && settings.Profile.NoiseOctaves is >= 1 and <= 4
        && settings.Profile.ResolutionScale is >= 0.5f and <= 1f, "quality resolves to concrete bounded rendering costs: " + quality);
}
pool.Clear();
var beamPath=new VfxBeamPath(new Vector2(-100,0),new Vector2(0,-80),new Vector2(100,0),8,40);
long curve=pool.Emit(VfxPresets.ArcBeam,Vector2.Zero,new VfxOptions { Beam=beamPath,Layer=VfxLayer.OverWorld,
    Mask=new VfxMask(VfxMaskShape.Ellipse,new Vector2(0.8f)),ScreenDistortion=0.6f },24);
Check(curve!=0 && pool.Items[0].Options.Layer==VfxLayer.OverWorld,"beam, layer, local mask and refraction settings survive pool admission");
foreach (var invalid in new[] { new VfxOptions { Layer=(VfxLayer)99 },new VfxOptions { ScreenDistortion=float.NaN },
    new VfxOptions { Mask=new VfxMask((VfxMaskShape)99,Vector2.One) },
    new VfxOptions { Mask=new VfxMask(VfxMaskShape.Ellipse,new Vector2(-1,1)) },
    new VfxOptions { Mask=new VfxMask(VfxMaskShape.Rectangle,Vector2.One,float.NaN) } })
    Check(pool.Emit(preset,Vector2.Zero,invalid,24)==0,"invalid layer, mask or scene strength cannot enter playback");
foreach (var invalid in new[]{beamPath with { Width=0 },beamPath with { End=beamPath.Start },
    beamPath with { Spread=float.NaN },beamPath with { Control=new Vector2(10000,0) }})
    Check(pool.Emit(VfxPresets.ArcBeam,Vector2.Zero,new VfxOptions { Beam=invalid },24)==0,"invalid or out-of-bounds beam path is rejected");
Check(pool.Emit(VfxPresets.PhaseDissolve,Vector2.Zero,new VfxOptions(),24)==0,"textureless dissolve cannot enter playback");
int scratch=Array.IndexOf(args,"--store-root");
checks+=Batch3Checks.Run(scratch>=0?args[scratch+1]:Path.Combine(AppContext.BaseDirectory,"preset-checks"));
string production=args.FirstOrDefault(arg=>arg.EndsWith(".dll",StringComparison.OrdinalIgnoreCase));
if (production!=null)
{
    using var file = File.OpenRead(production);
    using var pe = new System.Reflection.PortableExecutable.PEReader(file);
    var metadata = System.Reflection.Metadata.PEReaderExtensions.GetMetadataReader(pe);
    var types = metadata.TypeDefinitions.Select(handle => metadata.GetTypeDefinition(handle))
        .Where(type => metadata.GetString(type.Namespace).StartsWith("Luxcinder.Common.Graphics.Vfx", StringComparison.Ordinal))
        .ToDictionary(type => metadata.GetString(type.Namespace) + "." + metadata.GetString(type.Name));
    foreach (string name in new[] { "LuxVfx", "VfxHandle", "VfxPreset", "VfxOptions", "VfxPresets",
        "VfxQuality", "VfxKind", "BeamMaterial", "ShockwaveMaterial", "FlowTrailMaterial", "VfxMaterials",
        "VfxLayer","VfxMaskShape","VfxMask","VfxBeamPath","SpriteFieldMaterial","TextFieldMaterial","LightWallMaterial","LightShardMaterial",
        "VfxEase","VfxKeyframe","VfxCurve","VfxAnimation","VfxUpdate","VfxState","VfxRecipe","VfxRecipeCodec","VfxRecipeStore","VfxCatalog","VfxSurface","VfxSurfaces","VfxArtStyle" })
        Check(types.ContainsKey("Luxcinder.Common.Graphics.Vfx." + name), "production retains public API type: " + name);
    var methods = types["Luxcinder.Common.Graphics.Vfx.LuxVfx"].GetMethods()
        .Select(handle => metadata.GetString(metadata.GetMethodDefinition(handle).Name)).ToArray();
    Check(new[] { "Emit", "Start", "DrawTrail","EmitBeam","Dissolve","Play" }.All(methods.Contains), "production retains public entry point names after obfuscation");
    Check(!types.ContainsKey("Luxcinder.Common.Graphics.Vfx.Development.VfxPreviewCommand"), "production excludes the preview command");
    Check(!types.ContainsKey("Luxcinder.Common.Graphics.Vfx.Development.VfxServerProbe"), "production excludes the opt-in server probe");
    Check(!types.ContainsKey("Luxcinder.Common.Graphics.Vfx.Development.VfxEditorSystem"),"production excludes the development editor");
}
Console.WriteLine($"{checks} VFX lifecycle and API checks passed.");
