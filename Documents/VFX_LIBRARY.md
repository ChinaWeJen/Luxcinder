# Local visual effects library

The library provides typed materials for reusable legacy effects, shared projectile trails, procedural impacts/charges/rifts, quadratic beams, branching lightning, sprite dissolve/reassembly, Fresnel barriers and readable arcane telegraphs. All playback is client-local and visual. It does not create projectiles, change damage, or send packets.

## Playback

Call from the game thread in a world, for example in a projectile hit callback. Radius and positions use world pixels, rotations use radians, and durations use game ticks. The default presets contain their own timing and palette.

```csharp
using Luxcinder.Common.Graphics.Vfx;

LuxVfx.Emit(VfxPresets.AbyssImpact, target.Center, scale: 1.4f, intensity: 0.8f);

// A sustained charge or rift needs an owner that stores and stops its handle.
VfxHandle charge = LuxVfx.Start(VfxPresets.AetherCharge, projectile.Center);
charge.MoveTo(projectile.Center); // Update from the owner's AI.
charge.Stop(fadeTicks: 8);        // Stop when the owner ends or is killed.
```

`Emit` returns a handle too. `Start` supports charge/rift/barrier/sigil presets and beams with an explicitly configured `VfxBeamPath`; impacts and sprite transitions are finite bursts. A default handle is inactive. Server calls, calls outside a world, background-thread calls, invalid parameters and rejected budget requests return an inactive handle. Check `IsActive` if playback is optional. A stale handle never refers to a different instance after a world is cleared.

Configure a variation by copying a preset. The preset is a value; changing it cannot mutate other effects.

```csharp
var roseRift = VfxPresets.SpatialRift with {
    Primary = Color.HotPink,
    Secondary = Color.DarkViolet,
    Radius = 180f,
    DurationTicks = 150,
    FlowSpeed = 0.7f
};
var handle = LuxVfx.Emit(roseRift, position, new VfxOptions {
    Scale = 1.2f, Intensity = 0.9f, Rotation = MathHelper.PiOver4,
    Seed = projectile.identity, Priority = 1
});
```

In multiplayer, invoke local playback on clients that should see the effect, from an existing synchronized gameplay event. Calling the API on a dedicated server intentionally does nothing. The library does not infer event recipients or add a networking protocol.

## Beams and sprite transitions

`EmitBeam` takes three world-space points describing a quadratic Bezier curve. It derives the local origin/radius and returns a finite handle. Width and branch spread use world pixels. The curve reveals from the start; forks jitter and carry traveling highlights. Detail layers control the number of branches. Degenerate endpoints, nonfinite values and paths exceeding radius limits are rejected.

```csharp
LuxVfx.EmitBeam(VfxPresets.ArcBeam, from, (from + to) * 0.5f - new Vector2(0, 180), to,
    width: 10f);
LuxVfx.EmitBeam(VfxPresets.ForkedLightning, from, control, to, width: 12f, spread: 90f,
    options: new VfxOptions { Layer = VfxLayer.OverWorld, Seed = projectile.identity });

LuxVfx.Dissolve(texture, position, new Vector2(96, 96), durationTicks: 75, source: currentFrame);
LuxVfx.Dissolve(texture, position, new Vector2(96, 96), reassemble: true,
    durationTicks: 75, source: currentFrame);
```

The caller retains ownership of `texture`; keep it alive through playback. A disposed texture is skipped. Supply the current frame rectangle for an animation atlas. Sampling stays inside that rectangle to avoid adjacent-frame bleeding. These transitions are additive, emissive sprite overlays with a stable noise threshold and a moving luminous edge. They do not generate physical fragments or replace an opaque entity draw. Reassembly ends when its finite handle expires; the owner must resume the actual sprite at completion. Dissolve/reassembly use opposite progress over the same threshold field.

## Live parameters and curves

`VfxHandle.Update(VfxUpdate)` atomically patches a live instance. Null fields preserve previous values. A rejected patch changes nothing. It preserves identity, lifetime progress and any stop envelope; kind, duration, seed and priority are fixed for that playback. Update the recipe and replay to change duration/kind. `TryGet(out VfxState)` reads a baseline snapshot rather than an animated sample. Handles are local to the running world and must not be serialized or sent as a networking identity.

```csharp
var charge = LuxVfx.Start(VfxPresets.AetherCharge, position, new VfxOptions {
    Animation = new VfxAnimation {
        Scale = VfxCurve.Pulse(0.8f, 1.2f),
        Intensity = VfxCurve.Pulse(0.5f, 1f),
        Rotation = VfxCurve.Linear(0f, MathHelper.TwoPi),
        LoopTicks = 120
    }
});
charge.Update(new VfxUpdate { Position = projectile.Center, Primary = Color.Cyan });
beamHandle.UpdateBeam(from, control, to, width: 12f, spread: 80f);
spriteHandle.Update(new VfxUpdate { SpriteSource = currentFrame, SpriteSize = new Vector2(96) });
charge.Stop(12);
```

Curves are immutable copies of 2..16 strictly ordered keys, with endpoints at normalized times zero and one. `Linear`, `Smooth` and `Hold` easing are supported; hold switches at the next key. Scale, intensity, glow, distortion and screen-distortion tracks multiply their baseline values. Rotation adds a radian offset. Missing tracks preserve the baseline. `LoopTicks = 0` follows lifetime progress, which settles at one for sustained effects; a period of 1..3600 ticks loops independently even after that point. Changing the period resets the loop clock; other patches preserve its phase. Stopping freezes the curve time while opacity fades, so an increasing curve cannot automatically counteract the stop.

Curve extrema must fit the same size/material limits as their baseline. Zero sampled scale/intensity skips drawing without destroying the handle. Emission bounds, pixel budgets, shader uniforms and the refraction field all use the same animated sample. Atlas changes validate the new rectangle against the borrowed texture before applying it. The library does not dispose borrowed textures.

## Portable recipes and the development editor

`VfxRecipe` contains a name, preset, options and optional `SpriteAsset` path such as `Terraria/Images/Item_1`. It contains no serialized GPU resource. `VfxRecipeCodec.Encode` / `TryDecode` provide schema version 1 JSON; colors are RGBA byte arrays, vectors are two-element arrays and rectangles are four integers. Curve keys contain normalized time/value pairs. Unknown fields, duplicate fields, invalid bounds, unsupported schemas and inputs over 64 KiB are rejected. `SpriteSource = Rectangle.Empty` means the whole sprite when a recipe is played. For an animation atlas, provide the current frame instead. `LuxVfx.Play(recipe, position, sustained)` resolves a required sprite on the game thread and uses normal playback guards and budgets. Missing resources return an inactive handle.

`VfxCatalog.TryGet` returns a fresh immutable built-in recipe for `impact`, `charge`, `rift`, `beam`, `fork`, `dissolve`, `reassemble`, `barrier`, `sigil`, `plasma`, `voidrift` or `sunburst`. The two sprite examples use a static vanilla pickaxe. Presets do not override a player's global quality/bloom/refraction preferences.

## Advanced emission surfaces

### Art direction and compatibility

The client config defaults to `VfxArtStyle.Pixel`, independently of performance quality. Pixel uses a two-world-pixel authored local sampling grid (scaled with the instance), stepped emission values, nearest-neighbor surface composition and 30% of the requested extra bloom. Sprite transitions retain source sampling to preserve atlas frames. Lightning jitter changes at a bounded cadence.

`Cinematic` retains smooth contours and full requested bloom but uses a planar barrier. `Legacy` retains the earlier spherical barrier, smooth sampling and reflection highlight. Only Legacy uses barrier roughness/Fresnel parameters. Select Legacy for visual compatibility with the earlier release. Recipes and public playback remain compatible; presentation follows the receiving player's client config. Disabling Surface bypasses material grading, not the player's art-style setting.

The planar barrier has an empty center, colored outer silhouette, broken inner arcs, eight rune marks and traveling edge highlights. Pixel beams have tapered variable-width bodies, intermittent bright cores and narrower irregular branches. Other library procedural presets inherit stepped sampling; specialized portal/Boss pipelines are not restyled by this setting.

Use `/luxvfx tune style Pixel`, `Cinematic` or `Legacy` for temporary comparisons. The editor has a separate lower-left style switch; `/luxvfx reset` clears temporary overrides. Persist the choice in client configuration. Extreme pixel-budget reduction still loses detail; nearest-neighbor composition avoids extra linear blur but does not guarantee invariant apparent pixel size across all zoom/adaptive-resolution tiers.

Offline review includes three actual shader iterations, bright/dark reference compositions using vanilla tile/item assets, and actual compiled editor interactions. These establish an art-review candidate, not final world-lighting, occlusion, camera-motion or player-preference acceptance.

`VfxOptions.Surface` is an optional `VfxSurface`. Leaving it disabled bypasses optional material grading; the selected art style still applies. Existing schema-one JSON without a surface field remains valid. Enabling it adds exposure (0.1..2), saturation (0..1.5), edge softness (0.5..2), detail strength (0..1), detail scale (2..24), a two-axis detail flow (-3..3 each) and a highlight color. `Roughness` (0.05..1) controls the barrier's specular lobe; `RimPower` (1..8) controls its Fresnel falloff. These two geometry-specific controls do not turn ordinary trails/textures into physically lit surfaces.

`VfxSurfaces.PrismaticGlass`, `ArcaneGold`, `VoidEnergy` and `MoltenPlasma` supply restrained starting materials. `VfxPresets.PrismaticBarrier` and `ArcaneSigil` add two new kinds. Barrier approximates a spherical normal field, Fresnel edge, roughness-controlled highlight, subtle flowing hex cells and a colored rim. Sigil provides an expanding concentric boundary, engraved angular markers, rotating polygon and traveling edge energy with an empty center. Its detail scale determines angular marker density. These are additive emission overlays, not PBR materials, opaque shields, collision volumes, damage zones or full-scene glass transmission.

```csharp
var ward = LuxVfx.Start(VfxPresets.PrismaticBarrier, player.Center, new VfxOptions {
    Surface = VfxSurfaces.PrismaticGlass,
    Layer = VfxLayer.OverWorld
});
ward.Update(new VfxUpdate { Position = player.Center,
    Surface = VfxSurfaces.PrismaticGlass with { Roughness = 0.45f, Exposure = 0.8f } });
// Stop when the gameplay owner ends; the library does not infer that lifetime.
ward.Stop(10);

VfxCatalog.TryGet("sigil", out var telegraph);
LuxVfx.Play(telegraph, targetPosition); // Finite by default; opt into sustained playback explicitly.
```

Exposure/saturation apply to all library kinds, including sprite transitions when opted in. Edge softness affects procedural bands; sprite transparency still comes from its source alpha and dissolve threshold. Flowing microdetail is available on procedural emission from Balanced upward; Low omits the extra detail sample/hex cells/engravings. Surface flow multiplies the preset's flow speed. A zero flow speed freezes the material's local temporal motion. Global quality, intensity, glow, bloom and reduced-flash controls remain authoritative. High exposure can clip LDR emission, so prefer restrained exposure and colored highlights over maxing intensity.

The editor's second gallery page contains the five additional recipes. Use the lower-left advanced-material toggle for a separate material control page and four cycling material schemes. Both pages edit the same recipe/live instance. Saved surface settings round-trip through the normal codec and atomic store. `Surface` live patches replace the complete surface value rather than merging individual fields.

Optional `Mod.Call` capabilities now advertise `protocolVersion = 1.1.0` and `surfaceMaterials = true`; the major route remains `("LuxVfx", 1, ...)`. Spawn/update dictionaries accept `surface` with `enabled`, `roughness`, `rimPower`, `detailStrength`, `detailScale`, `flow` (Vector2), `exposure`, `saturation`, `edgeSoftness`, `highlight` (Color). Omitted keys use material defaults; enabled defaults to true for the map. Unknown/invalid values reject the complete patch. Check the capability before using it against an older build.

`LuxVfxProcedural.fxbuild.json` disables FXC preshaders because the expanded uniform contract exposed an FNA precomputation regression. Keep the profile with the FX source for CLI and development hot reload. Edge derivatives are evaluated outside dynamic curve loops to remain valid on Shader Model 3. Beam bounds account for enabled edge softness; new radial effects stay inside the existing bounded surface.

In a Development build, `/luxvfx editor` or `/luxvfx gallery` opens the in-game catalog/editor. It provides built-in and saved entries, radius/duration/scale/intensity/glow/distortion/rotation/color/refraction controls, beam width/spread, layer/mask selection, curve examples, play/hold/stop and save/load. Live edits preserve playback progress; changing duration applies to the next playback. The curve button supplies none, looping pulse, fade and growth examples; edit the saved JSON for arbitrary keys or the other tracks. Closing the panel or unloading the world stops its preview. The full controls require at least 640 × 600 UI pixels; reduce UI scale on smaller windows.

Saved files live under `Main.SavePath/Luxcinder/VfxPresets`. Names use 1..48 letters/digits/underscores/hyphens. The store lists up to 128 presets, bounds reads to 64 KiB, validates before writing and atomically replaces the destination. Saving an existing name updates that preset. Invalid loads leave the current editor state intact. These files are separate from mod sources and player/global VFX preferences. The editor and preview command are excluded from Production; portable recipes and public playback remain available.

## Optional cross-mod protocol

The stable optional entry point is `Mod.Call("LuxVfx", 1, operation, ...)`, available in Development and Production. The integer is the protocol major version. Negotiate `Capabilities` first. Future incompatible versions require a new major; additional optional operations can be discovered through capabilities. Recipe schema version is separate. The existing `Luxcinder.Dev.v1` development protocol continues to use its own route and is absent in Production.

Every VFX reply is `IDictionary<string, object>` with `ok` (bool), `value` (result or null), `error` (code or null), and `apiVersion` (int). Playback returns an opaque positive `long` token; a rejected/server/menu/thread/budget/resource request returns an error, never a queued draw. `Capabilities` works without a world or graphics device. Failed mutations return `inactive_or_invalid_update`; malformed requests and unknown versions/operations have distinct errors. Inspect `ok` before using `value`.

```csharp
if (!Main.dedServ && ModLoader.TryGetMod("Luxcinder", out Mod lux)) {
    var capabilities = (IDictionary<string, object>)lux.Call("LuxVfx", 1, "Capabilities");
    if ((bool)capabilities["ok"]) {
        var reply = (IDictionary<string, object>)lux.Call("LuxVfx", 1, "Start", "charge",
            projectile.Center, new Dictionary<string, object> { ["primary"] = Color.Cyan });
        if ((bool)reply["ok"]) {
            long token = (long)reply["value"]; // Store with this local visual owner.
            lux.Call("LuxVfx", 1, "Update", token,
                new Dictionary<string, object> { ["position"] = projectile.Center, ["intensity"] = 0.8f });
            // On owner completion: lux.Call("LuxVfx", 1, "Stop", token, 8);
        }
    }
}
```

Operation signatures after the route/version:

- `Capabilities`: returns protocol version, recipe schema, preset names, operation names and `localOnly = true`.
- `Emit` / `Start`, preset name, `Vector2 position`, optional `IDictionary<string, object> options`: finite/sustained built-in playback. Sustained playback supports charge/rift/curve/fork/barrier/sigil.
- `EmitRecipe`, recipe JSON, `Vector2 position`, optional `bool sustained`: portable custom playback.
- `EmitBeam`, `"beam"` or `"fork"`, world `Vector2 from`, `control`, `to`, optional options: width/spread are optional top-level numeric keys. Radius and local path derive from the world points; passing a radius/local beam/source/sprite-size override here is rejected. Spread applies to forks.
- `UpdateBeam`, token, world `from`, `control`, `to`, optional width/spread dictionary: changes origin, path and radius atomically without restarting playback.
- `Dissolve` / `Reassemble`, borrowed `Texture2D`, `Vector2 position`, `Vector2 size`, optional options: forward/reverse sprite transition with source rectangle and material controls. Size comes from the positional argument; `spriteSize` in this operation's options is rejected.
- `Update`, `long token`, patch dictionary: atomically changes baseline parameters, geometry or tracks without resetting lifetime.
- `Move`, token, position; `Stop`, token, optional integer fade ticks (default 8); `IsActive`, token; `GetState`, token. State returns position/progress/kind/radius/scale/intensity/sustained/stopping.

Patch keys are `position` (Vector2), `radius`, `scale`, `intensity`, `rotation`, `glow`, `distortion`, `screenDistortion`, `noiseScale`, `flowSpeed` (finite int/float/double), `primary`/`secondary` (Color), `layer` (enum name string), `source` (Rectangle), `spriteSize` (Vector2), `mask`, `beam`, and `animation`. Spawn options additionally accept `durationTicks` (int); position is a separate spawn argument. The masks/beams/animations below are nested `IDictionary<string, object>` values, not Luxcinder objects. Unknown keys/types are rejected.

- Mask: `shape` (None/Ellipse/Rectangle), `halfSize` (Vector2), optional `feather` (float).
- Local beam: `start`, `control`, `end` (Vector2 offsets), optional `width`/`spread`. Use this with built-in `Emit`/`Start` or `Update`; use world points with `EmitBeam` instead.
- Animation: optional `scale`, `intensity`, `rotation`, `glow`, `distortion`, `screenDistortion` curve maps, and integer `loopTicks`. A curve map has optional `ease` (Linear/Smooth/Hold, default Smooth) and `keys` (`float[] {time0,value0,time1,value1,...}`). An empty animation map clears tracks.

`Tools/VfxConsumerSample` compiles an optional caller against BCL/FNA only, without a Luxcinder reference. Local invocation remains the receiving client's responsibility; this protocol supplies no packets, event routing, deduplication or persistent handle IDs.

## Layers, local masks and postprocessing

`VfxOptions.Layer` selects `AfterTiles` (after tiles, before later world layers) or `OverWorld` (after the engine's dust pass, before scene filters and UI). Foreground rendering uses the world draw lifecycle and is independent of HUD visibility.

```csharp
LuxVfx.Emit(VfxPresets.SpatialRift, position, new VfxOptions {
    Layer = VfxLayer.OverWorld,
    Mask = new VfxMask(VfxMaskShape.Ellipse, new Vector2(0.8f, 0.5f), Feather: 0.06f),
    ScreenDistortion = 0.8f
});
```

Mask half extents are normalized to the preset radius and rotate/scale with the instance. Masks clip local emission; they are not arbitrary scene textures or world occlusion masks. Bloom can spread light beyond the clipped emission boundary. `ScreenDistortion` defaults to zero and explicitly opts the instance into a shared low-quality refraction mask, regardless of its emission layer. The screen filter displaces scene pixels through that mask, reconciles late camera movement and uses the engine's filter chain. Disabling refraction or distortion bypasses mask preparation. This does not introduce a private scene capture pipeline.

Bloom extracts bright emission and performs two separable blur passes on reusable half-size targets for each occupied emission layer. Low quality bypasses it. Zero bloom/glow bypasses extra passes; previously allocated targets remain reusable until resize/unload. Unoccupied layers and unused refraction allocate no targets. Bloom and refraction cost additional draws and memory; use them selectively for important effects.

## Materials and draw ownership

`VfxMaterials.TryConfigureBeam` accepts a `BeamMaterial`; `TryConfigureShockwave` accepts a `ShockwaveMaterial`. Both configure frame uniforms, select a technique, bind typed parameters, and apply integrated brightness settings. They return false for a disposed/incompatible effect or invalid inputs. Parameter handles are cached per `Effect` instance, so resource replacement gets fresh bindings.

The same contract layer now covers primitive trails (`MaliceTrail`, `RingTrail`, `FilthArrow`, `MuzzleSpark`), flow, orbit/burst sprite fields, ice/Dazed portals, frozen/metallic text, brightness, pixelation, Aquarius light walls/shards, poison gas and the restored ice-crack shader. Existing reusable callers use these bindings. `SpriteFieldMaterial`, `TextFieldMaterial`, `LightWallMaterial` and `LightShardMaterial` describe those contracts. Validate the full contract before mutating uniforms; callers keep their original draw/texture ownership. Samplers are not ordinary effect parameters: portal/text noise textures bind to device slot one after applying the pass. The ice-crack backend now returns its calculated colored, edge-masked output instead of unconditional white; it has no active gameplay caller at present. Purpose-built backends such as `AncientPortalTear` retain their own lifecycle/rendering pipeline.

These adapters do not own `SpriteBatch.Begin/End`. Configure and draw in an immediate batch owned by the caller. Beam endpoints and shockwave centers use screen pixels; shockwave radius remains in world pixels, converted by the supplied zoom.

`LuxVfx.DrawTrail(projectile, texture, new FlowTrailMaterial(color, Width: 1.2f))` is for an existing primitive-compatible trail draw hook. It preserves the shared trail geometry's gap detection and tapered tail. It does not start or end a batch.

Preset playback owns its own batches. It prepares reusable layer surfaces in `Main.OnPreDraw` and culls offscreen instances before allocating. Camera changes before composition are reconciled. Target bindings, viewport, scissor, blend/depth/raster states, sampler/texture slots zero and one and primitive vertex/index buffers are restored. Preparation skips a frame when another hook has an active `DiscardContents` render target, because rebinding it would erase the caller's content. Composition does not switch the active world target. Surfaces are reused until their size/device/adaptive resolution changes and released on world/mod unload.

## Quality and settings

Use **Luxcinder Visual Effects** in the mod configuration menu. Low uses a half-resolution surface, one noise octave/detail layer and up to 24 instances. Balanced uses 0.75 resolution, two layers and up to 48. High uses full resolution, three layers and up to 96. Cinematic uses full resolution, four noise/detail layers and up to 128. The user instance limit can reduce these budgets further; all surfaces are capped at 4096 pixels per dimension. Lower trail quality reduces samples while retaining endpoints and checking every source sample for invalid positions and teleports.

Intensity applies to library presets, integrated ritual beams/shockwaves/shared projectile trails, and integrated primitive trails, light walls/shards and gas. Glow controls procedural soft emission. Bloom controls the separate emission blur/composite stage. Distortion controls local energy deformation and ritual/opted-in library refraction. The refraction toggle controls screen filters; local deformation is controlled separately. Reduced flashes attenuates integrated emission. Legacy UI text/brightness/pixelation preserve their original appearance controls. These controls do not alter every specialized visual effect in the mod.

Large or overlapping instances also consume a clipped pixel-coverage budget: Low 2 million, Balanced 5 million, High 10 million, Cinematic 16 million weighted quad pixels per occupied layer per frame. Curve beams weigh 2.5 times ordinary effects; forks weigh `1 + 1.5 * DetailLayers` to account for repeated curve sampling. The shared surface reduces resolution in fixed tiers, down to 0.125 scale, while retaining the instance count. The minimum tier may exceed the nominal pixel budget under extreme coverage. Resolution recovers after 120 consecutive lower-pressure render frames; quality/viewport changes apply immediately. This limits heavy fill cost at the expense of surface detail under stress; thin beams keep a small antialiasing footprint. Each layer/mask has its own budget; combined layers and scene filters add cost beyond any single surface budget.

When full, the pool first chooses the lowest-priority instance, then an old burst. Equal-priority bursts cannot displace a sustained effect. Lowering quality can evict instances to meet the new budget, including sustained effects; owners should tolerate an inactive handle. `ActiveCount` and `RejectedCount` expose local diagnostics.

## Development preview

After loading a Development package, use `/luxvfx` or `/luxvfx all` in a world. This places three previews above the player. Individual `impact`, `charge`, and `rift` commands preview at the mouse position. Charge and rift previews remain active until `/luxvfx stop`.

`/luxvfx beam`, `fork`, `dissolve` and `reassemble` preview the new finite effects. `layers` places two sustained rifts on different world layers; `mask` previews a rectangle-clipped rift; `post` opts a sustained rift into the screen refraction field. Stop sustained previews with `/luxvfx stop`. `/luxvfx tune bloom 0.35` adjusts bloom alongside the other temporary overrides.

Use `/luxvfx tune quality Low`, `/luxvfx tune glow 0.5`, `/luxvfx tune distortion 0`, `/luxvfx tune intensity 1.2`, `/luxvfx tune limit 24`, `/luxvfx tune flash true`, or `/luxvfx tune refraction false`. Overrides apply immediately and are not saved. `/luxvfx reset` returns to the player's config; `/luxvfx status` reports capacity and prepared surface size. Overrides also reset on world unload. Production builds exclude the preview command and preserve public API names through obfuscation.

`/luxvfx stress 96` creates a local sustained stress scene; add `large` for radius-4096 instances. Capacity follows the current quality/config limit. Stop with `/luxvfx stop`. Status includes visible count, allocation count, adaptive resolution and a rolling 240-frame CPU submission p95; this CPU statistic does not measure GPU completion. Preview commands and settings are local and do not synchronize to other players. Call the local facade once on each intended receiving client from an existing synchronized gameplay event; calling only on a dedicated server intentionally renders nothing. The library introduces no new packet protocol and does not deduplicate repeated gameplay callbacks.

## Validation

An FX source can have a sibling `.fxbuild.json` file with `{"NoPreshaders": true}`. Both `Tools/fxc/rebuild-xnb.ps1` and development hot reload read this profile and pass `/Op` to FXC. The explicit `-NoPreshaders` script switch remains supported. Invalid profile properties/types fail validation; changing a profile queues shader recompilation. `AncientPortalTear` uses this profile to keep its lifecycle uniforms out of the FNA preshader path.

From the repository root, pass `-p:TmlInstall=your/tModLoader/install` to the relevant `dotnet run --project` command:

- `Tools/VfxTests/VfxTests.csproj`: lifecycle, cancellation, priorities, budgets and invalid inputs. An optional assembly path after `--` checks obfuscated public API names and development-command exclusion.
- `Tools/VfxRenderTests/VfxRenderTests.csproj -- <source> <tModLoader install> <output folder>`: Windows hidden-window FNA GPU checks using the original MagicPixel and packaged XNBs. It uses production material/renderer sources; only Terraria's config lookup is substituted. Checks include state restoration, resolution/reuse, camera offsets, edge/zoom geometry, parameter controls and replacement-effect bindings.
- `Tools/GraphicsTests/GraphicsTests.csproj` and `Tools/RitualTests/RitualTests.csproj`: existing trail and encounter regressions.
- `Tools/VfxRuntimeTests/VfxRuntimeTests.csproj`: production facade against substituted engine boundaries; dedicated-server/menu/thread guards and independent client lifetimes. This is not a network transport test.
- `Tools/VfxEditorRenderTests/VfxEditorRenderTests.csproj -- <source> <install> <Development DLL> <isolated output>`: actual compiled editor drawing, slider/button interaction and save/load using real engine fonts in a hidden FNA window. It sets up isolated engine state and saves under the supplied output folder; it does not load a client world or test OS IME integration.
- `Tools/LuxcinderDevTools/Tools/HotReloadRuntimeTests`: verifies real Development/obfuscated Production `Mod.Call` routing, production animated JSON serialization and existing development-bridge isolation. Pass production DLL, optional development DLL/tool DLL, animated recipe JSON and scratch folder after the source/install arguments.
- `Tools/VfxTests/Test-ScreenFilterContract.ps1 -TmlInstall <install> -AssemblyPath <unobfuscated.dll>`: inspects compiled engine/mod IL for auxiliary-image slot mapping and foreground/filter/UI order. This guards integration contracts and does not execute a client world.
- Append `--benchmark` to the GPU harness arguments for 1080p/1440p/4K, four quality profiles and ordinary/oversized maximum-count scenes. CSV timings include CPU submission, GPU completion and synchronous one-pixel readback; six warmups and forty samples per case. The harness clears its destination target, so numbers are not GPU-exclusive shader timings or total game frame times.
- Append `--benchmark2` for 1080p/4K, High/Cinematic maximum-count rift/curve/fork/dissolve scenes with bloom enabled. This measures the weighted coverage policy and blur/composite cost, excluding engine scene filters. New GPU checks also exercise atlas isolation, transition endpoints, rotating/reduced-resolution bounds, local masks, layer separation, actual scene displacement and bloom state restoration/reuse.
- Append `--benchmark3` for the same sixteen cases with all six animation channels populated by sixteen-key curves. This includes sampling/bounds/material work but does not measure external caller serialization, file IO or the editor.
- Append `--benchmark4` for maximum-count barrier/sigil surfaces at 1080p/4K and High/Cinematic with bloom. `HotReloadTests ... <source> <output> --shader LuxVfxProcedural` isolates source/XNB/profile validation for this shader when unrelated shaders are being edited.
- `Tools/VfxTests/Run-ServerProbe.ps1 -TmlInstall <install> -World <existing.wld> -StructureHelper <dependency.tmod> -ScratchRoot <scratch>`: stages an existing Development package into a new isolated save directory, copies the world and optional `.twld`, starts a real dedicated server with `-luxvfxverify`, checks the VFX guard, then stops the probe. It requests `exit-nosave`; builds that ignore redirected console input require termination of the owned probe process. Only the temporary world copy is loaded. Production builds exclude the opt-in probe.

Rebuild and load C# changes before previewing. Resource refresh cannot install new C# types or commands. Actual client world integration, two-client event delivery, graphics-mod combinations and combat timing still require in-game testing. Hidden-window GPU tests, engine-boundary tests and a dedicated-server smoke check establish only their respective scopes.

## Ground rings

`BloodImpact.fx` (2026-12-13) is the ground impact for the WickedBloodDagger pounce, replacing the earlier single-purpose `BloodGroundRing.fx`. It is one sprite-field material (`MatrixTransform / uTime / uProgress / uSpriteSize / uColorMain / uColorSecondary`, noise in slot one) with two passes: `Launch` presses a dark disc into the ground and pushes a thin ring only into the lower half (so takeoff never reads as a landing), and `Land` spreads an irregular blood pool with a bright rim, crown spikes and droplets. The quad is pre-squashed and kept at a fixed size; all expansion happens in the shader. This effect is deliberately drawn with `BlendState.NonPremultiplied` and returns `float4(rgb, alpha)` so the pool can darken the ground; additive would only glow. Author new effect shaders according to `Documents/SHADER_CONVENTIONS.md`: baked AE flow/noise maps, screen-style light compositing, per-element `Inside()` gating and premultiplied alpha.

Precedent: no dedicated landing-impact shader exists in the local CalamityMod/ExampleMod sources, so the skeleton reuses two verified Luxcinder pieces — `RadialPulse.fx` for the pixel-accurate band width and shrink-toward-center read (borrowed for the launch press), and `ManaAftermathBurst.fx` for the sprite-field expansion cadence. Changed: the launch pass masks out the upper half instead of ringing 360°, and the landing pass trades the glow ring for a dark wet pool so the two moments read as different events rather than the same effect at two sizes.

## Arsonist boomerang and fire patches

`ArsonistBoomerang` (2026-12-13, simplified 2026-12-14) has **no tail/trail at all**. Instead it draws an edge glow: the bow item texture is stamped additively eight times around a 3px ring plus eight times around a 6px ring (deeper orange when ignited, pulsing), then the normal alpha-blended bow body is drawn on top. This creates a flame-colored rim hugging the bow's silhouette (including the transparent `.` gaps) with no ribbon geometry to misalign. `ArsonistFirePatch` opens with `FireBurst.fx` for the first 14 frames — a sprite-field fire burst with an orange-to-ember fireball, a pixel-constant expanding ring, noise tongues and embers, deliberately never mixing toward white — then settles into a low additive bloom with rising ember dust. Small patches left by arrows skip `FireBurst` entirely (they only fade in as ground fire); only the boomerang-triggered big patch on an `ArsonistBurn` enemy plays the burst.

Precedent: `FireBurst.fx` borrows the sprite-field skeleton and "core + ring + sparks" rhythm from `BombardBurst.fx`, but replaces its 0.90/1.00 white-hot core with a `uColorMain -> uColorSecondary` orange/red ramp so the arsonist burst does not show a white core (the boss `BombardBurst` stays untouched). The bow edge glow follows the project's existing layered additive silhouette approach (same idea as `WickedDaggerHandLayer` / `SourceSpiritBowInspectDrawLayer`, but with additive offsets around the silhouette).

## Alloy Ripper heavy cleave

`AlloySlashTrail.fx` (2026-12-14, reworked) is the primitive crescent trail for the Alloy Ripper greatsword (`AlloyRipperSwing`, 48-frame heavy cleave). Contract matches `BloodSlashTrail.fx` (`uNoise` slot one / `uWorldViewProjection` / `uTime` / `Technique1`, cross-section normalized in VS). Since the sweep is clockwise, the ribbon's `across = 0` is the hilt-side inner edge and `across = 1` is the tip-side outer edge: the shader fades the inner edge, keeps a narrow silver-blue cutting line near the outer edge, and mixes vertex-color molten gold into the inner half. Noise comes from the shared `ProceduralNoises.FractalNoise` texture (2026-12-20): R=fBm drives the two-layer molten flow, B=turbulence drives the churning fire tongue and sparse outer sparks, G=ridged fBm drives the alloy veins, horizontal metal streak and diagonal sheen bands. The swing timeline is windup 0–34% (pull back 20%, then hold/tremble), slash 34–56% with an accelerating curve, impact settle 56–68% (12° overshoot), recovery 68–100% back to rest. Trail samples are generated analytically each frame: 48 points from `ComputeTheta` between slash start and current progress along the blade-mid path (58% of reach), so there are no polygon corners; the crescent fades by vertex alpha after the slash. Blade smears are rotational history ghosts rather than positional copies. The blade itself is drawn in `PreDraw` like Calamity's `BaseSwordHoldoutProjectile` (no `hide`/custom layer); the bridge's vertex order puts `across=0` on the outer/tip side for a clockwise sweep, so the shader flips it with `outerness = 1 - across`. Facing left mirrors `ComputeTheta` by `spriteDirection` (same top-to-bottom cleave) and sets optional `uFlip=1` on the effect so the crescent's inner/outer edges stay correct for the counterclockwise sweep. Spin-slash overlap fix (2026-12-22): the 3rd jump spin sweeps a full 360° plus a 0.30 rad follow-through, so the analytic trail head used to sweep back over its tail at the endpoint and additively double the colour; `DrawTrail` now binary-searches the sample start so the trail keeps at most `TwoPi - 0.22` rad (≈12.6° gap at the seam) and slides like a snake through the follow-through, and `TrailSamples` rose 48→96. `AlloySlashTrail.fx` hard `pow` thresholds were also replaced with wide `smoothstep` masks for softer edges. Audit of other melee trails: `NightmareContractSwing` two-phase horizontal→vertical also reverses along the same arc, so it now fades the first trail over the last 0.08 of the horizontal slash and clears it at `TwoHorizEnd` (`FlagClearSecondTrail`); `BloodthirstySwing` fade+clear was added earlier; `WickedDaggerSwing`, `RotfangExecutionSlash`, `WickedDaggerThrown`, `SwordContractSwing`/`ReverseSwordContractSwing` are single-direction arcs / projectile trails and do not self-overlap, but their resample counts were raised (WickedDaggerSwing 48→72, RotfangExecutionSlash / WickedDaggerThrown 40→64) for smoother curves; the same XNA `MathHelper.SmoothStep(0.9x, 1, completion)` head-taper misuse in those three trails was replaced with shared `TrailSmoothing.HeadEase(edge, completion)`, restoring their intended near-head widths instead of squeezing the whole ribbon to ~50%. AlloyRipper shader redo (2026-12-22, after @infernum-study): source precedent InfernumMode-master `Assets/Effects/Primitives/AresEnergySlashShader.fx` (sin cross-section edgeTaper, opposing dual-noise interplay, inner brightness boost) and `SideStreakTrail.fx` (high-exponent cos cutting line getting sharper toward the head, noise-driven opaque inner blotches + head bloom, additive fade). What changed in `AlloySlashTrail.fx`: mapped onto `uNoise(s1)` FractalNoise RGB + `uFlip`, kept AlloyRipper's crescent and dark-copper→molten-gold palette, added an icy outer cutting line + cool outer rim, inner molten tongue, noisy inner blotches, etched flow modulation and warm sparks; colors are layered with internal `ScreenAdd` instead of raw channel addition so orange+blue no longer washes to grey-green and red no longer clips first. Why: old shader was generic thresholded noise without the heavy-greatsword read of a crisp cutting edge and boiling molten interior. GPU preview: `AlloySlashTrail_Infernum_preview.png` on Desktop (no white clipping). Spin-slash color stacking root cause (2026-12-22, after in-game screenshot): the 3rd slash still double-added brightness near the blade even with the seam gap. Numeric replay of `ComputeSpinHand` showed the trail centerline folds into a cusp at the end-of-slash dwell because the sweep decelerates to zero (`SmoothStep` end derivative) while the historical jump `hop` is already descending, so the path reverses by ~9px; with ~20px half-width the ribbon offset edges self-intersect and additive triangles stack (bright wedge bounded by a straight triangle edge). Fix: `DrawTrail` now projects the whole spin ellipse with the current frame's `hop`/`yaw` (`ComputeSpinHandAt(player, st, dirSign, trailHop, trailYaw, ...)`) instead of per-sample historical pose, keeping the centerline a monotonic clean ellipse while the head still coincides with the blade midpoint at `endT`; replay over all t and both directions reports 0 edge self-intersections/edge crossings. Wobble/geometry-change fix (2026-12-22, DxP: blade jitters each swing, trail geometry changes and stacks): three causes were fixed. (1) `PreDraw`/`GetHandPosition` used `CurrentPhaseT() = localAI[0] / (duration - 1)` while `AI()` increments first and uses `t = (localAI[0] - 1) / (duration - 1)`, so the blade hand was evaluated one frame ahead of `Projectile.rotation` (spin) and trail opacity/endT were one frame ahead of the blade (non-spin); `CurrentPhaseT()` now subtracts 1 to match AI. (2) Non-spin `GetHandPosition` used `GetFrontHandPosition`, whose hilt orbits `MountedCenter` on a ~10px circle as the blade rotates, translating the whole analytic arc each frame; it now uses the player-local fixed pivot `GetSwingPivot` (`MountedCenter + gfxOffY + (-4*dir, -2)`), so player movement only translates the ribbon rigidly (replay: 0 self-intersections, 0 ribbon crossings). (3) Both trails resampled uniformly in parameter `st`, but `ComputeTheta`/`SpinAngleAt` use `MathHelper.SmoothStep` with zero derivative at endpoints, piling samples at the slash end while width grew (inner-edge fold -> additive stack; old non-spin 90/198 frames, spin 14/240 frames). Non-spin now samples uniformly in blade angle (equal arc length on its circle); spin samples a 384-point dense ellipse then runs `TrailSmoothing.ResampleByArcLength` to 96 points with lead. Replay over all ages/directions/base rotations: 0 crossings for both modes. No shader/`AlloySlashTrail.xnb` change needed; `Dev.ps1 -CompileOnly` 0 errors.

## Melee swing trail smoothing (2026-12-14)

Common/Graphics/TrailSmoothing.Resample applies Catmull-Rom interpolation to sparse per-frame swing buffers (plus a leading tangent point because LuxTrailBatch drops the last vertex pair). Wired into NightmareContractSwing, BloodthirstySwing, WickedDaggerSwing, WickedDaggerThrown, RotfangExecutionSlash and AlloyRipperSwing spin mode (`ResampleByArcLength` on a 384-point dense ellipse); AlloyRipperSwing non-spin uses analytic uniform-angle sampling around its fixed pivot. SwordContract/ReverseSwordContract already subdivide each segment 8x linearly.
## Nightmare Contract & Bloodthirsty Blade gorgeous slash trails (2026-12-14)

Both weapons previously shared the plain BloodSlashTrail.fx ribbon. They now get dedicated crescent shaders (same primitive contract as AlloySlashTrail.fx: uNoise(s1)/uWorldViewProjection/uTime/Technique1, cross-section normalized in VS) plus a wider, dimmer halo ribbon behind the main ribbon (two LuxPrimitiveTrail draws with a shared SpriteBatch.End/Begin bracket). Since 2026-12-20 both sample the shared `ProceduralNoises.FractalNoise` texture (R=fBm flow, G=ridged veins/fissures, B=turbulence churn/clots/sparks) instead of `SoftCloudNoise` alpha; fallback `BloodSlashTrail.fx` still receives the old `SoftNoise` texture.
- NightmareContractSlashTrail.fx (NightmareContractSwing, visual redesign 2026-12-20 "abyssal rift / twin-arc nightmare"): symmetric crescent (the two-phase back-sweep reverses direction, so inner/outer cannot be hard-coded). R=fBm + B=turbulence carve a ragged silhouette and drive cloud flow; a darker void mask hollows the center while a noise-jittered spine stays bright; both moon rims are broken into segments by flow noise; two G=ridged fBm layers warped by flow form branched lightning fissures; thin traveling dream-tide rings plus a fainter echo; sparse B-threshold star specks biased toward the sides. Vertex gradient deep indigo -> bright violet.
- BloodthirstySlashTrail.fx (BloodthirstySwing, visual redesign 2026-12-20 "boiling blood moon"): symmetric crimson crescent. R=fBm + B=turbulence chew the ribbon edge and swell it unevenly along the arc; B low-frequency clots darken the body; G=ridged fBm stretched along the arc gives branching blood strands plus a brighter strand core; broken segmented blood rims; B high-frequency edges add splash mist and elongated edge droplets; a noise-jittered ember spine pulses with a heartbeat; diagonal wet glint is gated by flow. Vertex gradient dark red -> bright red, kept away from white.
- Registered in Assets\Register\Shader.cs with BloodSlashTrail fallback, and added to the Tools\VfxRenderTests\Batch2Checks.cs primitive contract list.

## VFExtra texture-driven slash trails redesign (2026-12-22)

After reverting the AE baked-map experiment, both trails were redesigned as **asymmetric fan-blade slash shaders** driven by three-channel VFExtra texture packs (still the `LuxPrimitiveTrail` / `uNoise(s1)` / `uWorldViewProjection` / `uTime` / `Technique1` additive contract). Source of textures: [VFExtra by Niels Dewitte](https://www.nielsdewitte.be/VFExtra/), licensed **CC BY 4.0** (https://creativecommons.org/licenses/by/4.0/); `Tools/Art/GenerateVFExtraTrailPack.ps1` packs them into 1024x1024 RGB data textures (A=255, data in RGB only because FNA/tML premultiply RGB by alpha):
- `Assets/Textures/Trails/NightmareVF.png`: R=`SmearNoise/T_SmearNoise005.png` (ink/smoke flow), G=`SmearNoise/T_SmearVoronoise010.png` (coiling filament fade map), B=`DisplaceNoise/T_DisplacePatternBlur010.png` (torn ink wisps); extra layer `Assets/Textures/Trails/NightmareVFExtra.png` = `Noise/T_GradientNoise009.png` bound to `uNoise2`/s2 (drifting ink-mist veil).
- `Assets/Textures/Trails/BloodthirstyVF.png`: R=`SmearNoise/T_SmearNoise002.png` (dark blood flow), G=`SmearNoise/T_SmearVoronoise011.png` (coiling blood-ripple fade map), B=`DisplaceNoise/T_DisplaceVoronoiseBlur003.png` (soft puffs for clots/spray); extra layer `Assets/Textures/Trails/BloodthirstyVFExtra.png` = `Noise/T_VoronoiNoise002.png` bound to `uNoise2`/s2 (blood-cell/clot cluster highlights).
- Extra-texture binding uses a second sampler (`uNoise2 : register(s2)`) bound via the local `LuxTrailBridge.DrawFallback` path (`device.Textures[2]`, saved/restored alongside slot 1); `LuxPrimitiveTrail.Draw` gained a dual-texture overload, and the two-trail call bypasses the LuxSR batch (its batch currently binds only s1) while single-texture callers keep the existing path.

Design references (Infernum/Calamity precedents read from local sources, not the old symmetric crescent):
- `InfernumMode-master/Assets/Effects/Primitives/ExobladeSlashShader.fx`: asymmetric cross-section (dark inner / hot outer edge), white-hot cutting edge, travelling sweep band;
- `InfernumMode-master/Assets/Effects/Primitives/SideStreakTrail.fx`, `HeavenlyGaleTrailShader.fx`: razor-thin bright core + exponential falloff;
- `InfernumMode-master/Assets/Effects/Primitives/Shadowflame.fx`, `BloodGeyser.fx`: fade map rotated 90° (`outer→U`, `along→V`) so texture flows sideways across the blade instead of running parallel to the arc;
- `CalamityModPublic-1.4.4/Effects/FadingSolidTrail.fx`, `SlashEffects/NanoblackSlash.fx`: soft fade-map masks/noise-driven masks instead of high-power hard thresholds.

What changed in the shaders (`NightmareContractSlashTrail.fx` / `BloodthirstySlashTrail.fx`): old symmetric double-rim crescent + central bright spine removed. Both now use a `uFlip` uniform (computed in the swing hosts from the smoothed trail's cross product, clockwise vs counter-clockwise) so `outer=1` always means the blade-tip outer edge even when the swing reverses or faces left. Nightmare Contract = cool **eclipse-blade fan**: razor moon-white cutting edge at outer≈0.79, indigo ink body densest at outer side and torn into drifting ink wisps toward the hilt side, sideways-scrolling filament fade map, travelling violet→moon sweep band and sparse soft stardust. Bloodthirsty Blade = **boiling liquid blade fan**: gently waving hot liquid edge, deep crimson blood body with rotated ripple fade map (liquid fibres), torn blood tendrils on the inner side, outer-edge spray + drifting ember sparks, wet sheen band and heartbeat pulse. Smoothness fixes: explicit `edgeSoft` cross-section fade at `across=0/1` (old masks could stay non-zero at the geometry borders and expose hard cut edges), wide two-sided `smoothstep` masks / no `pow(saturate(...))` thresholds, 1024 texture pack, and vertex resample raised 56→96. Bloodthirsty reversal fix: the first trail fades out during the 3-tick link phase and is cleared with the previously-unused `FlagClearSecondTrail` at second-slash start, so the fold point no longer draws two additive ribbons on top of each other. Hosts also restored the `HeadEase` width helper (old XNA `MathHelper.SmoothStep(0.94f,1f,completion)` misuse squeezed the ribbon to ~40% width). Verified via temporary additive GPU check (both clockwise/counter-clockwise arcs, real packed textures): readable asymmetric trails and zero white-clipped pixels; `Dev.ps1 -CompileOnly` 0 errors. Exact blade-tip point (2026-12-22): the trail is dragged from one point, so swing hosts now compute `Projectile.Center` (and therefore every trail control point and the final `DrawTrail` head point) from the real texture blade tip using the same origin/rotation/flip/drawScale transform as `DrawBlade`. Nightmare Contract: texture 58x62, center origin (29,31), tip offset (25,-29) = pixel (54,2), hilt (7,56); Bloodthirsty Blade: texture 58x72, center origin (29,36), tip offset (25,-32) = pixel (54,4), hilt (7,65). Trail point at enlarged glow tip (2026-12-22, DxP): both swings draw their enlarged bottom glow (`DrawBlade` bottom glow uses `drawScale * (1.12 + 0.08 * near)`); the trail's cutting edge radius matches that enlarged afterimage, so ending the trail at the real blade tip (1.0x) forced the edge to snap inward at the head ("sucked into the point"). Swing hosts now keep `Projectile.Center` at the real blade tip for collision/CutTiles/dust, but record the trail points and final trail head from `GetGlowTip(...)` = same hilt/rotation/flip transform at `scale * BladeScale * (1.12 + 0.08 * near)` (the bottom-glow tip). Just moving the ribbon centerline out enlarged the whole trail radius and still left the cutting edge (`outer≈0.79`, i.e. `0.58 × halfWidth` outside the centerline) diving inward at the head. Geometry shift attempt (inward by `0.58 * TrailWidth`) was removed because it folded the ribbon at the end of the slash: `TrailSmoothing.Resample` samples uniformly in control-point parameter, and `SmoothStep` end deceleration bunches controls near the tip, so completion-based taper/offset compressed into a few pixels (simulation: max centerline turn ~107°, 9 inverted quads at slash end); on top of that, the width-dependent inward shift rotated the ribbon's side normals sharply in the taper. Final fix (2026-12-22): (1) `TrailSmoothing.ResampleByArcLength` re-samples the Catmull-Rom polyline uniformly by arc length (`Resample(..., 0f)` then arc-length pass with 2px lead), so completion maps linearly to distance and head taper/pattern stay spatially uniform; (2) no geometry shift — the trail centerline is the `_trailTip` glow-tip path itself (unshifted ribbon is fold-free in replay for both swings, 0 inverted quads at all ages), and the shader remaps its cross-section so design `outer≈0.79` (hot cutting edge) sits on physical centerline `outerGeo=0.5`: `outer = outerGeo<=0.5 ? outerGeo*1.58 : saturate(0.79+(outerGeo-0.5))`, outer excess beyond `outerGeo≈0.71` fades via `outerTrim = 1 - smoothstep(0.71,0.80,outerGeo)`. Inner edge cleanup (2026-12-22, DxP): the fan's inner rim is now a clean smooth edge driven only by `outer` (`fan = smoothstep(0.10, 0.32, outer)`), dropping the noise-modulated `fanRaw` boundary and the torn inner `tatter` highlights (`innerZone`/`tatter` removed in both shaders); body texture noise still multiplies `fan` so it vanishes cleanly at the inner edge, while outer cutting edge / spray / sparks stay unchanged. Previously `Projectile.Center` used the approximate `sample.Offset`/`offset` radius (`Reach=71/72 × BladeScale`) which left the trail head off the real blade tip (especially Bloodthirsty ~16px off after its rotation offset). Head taper fix (2026-12-22, from pause screenshot): old `headTaper` stopped at 40% width, leaving a flat wide cap at the blade that looked like a paper cut when paused; head must collapse to a real point at the blade. First attempt tapered over completion 0.78→1.0 and shader fade `1 - smoothstep(0.88,1.0,along)`, but these weapons sweep ~200° (`SwingStartDegrees=-100 → +100`), so a completion-ratio taper stretched over ~44° made the whole cutting edge look sucked into the blade-tip point. Final fix: the taper span is now a fixed short arc length (`~0.8 × max head half-width`, ≈ `24~30 px × scale`) converted into `headFraction = clamp(taperLength / trailLength, 0.025, 0.20)`, and the shader receives that same fraction as `uHead` (`head = 1 - smoothstep(1 - max(uHead,0.02), 1, along)`) so geometry taper and alpha fade share the same short, length-independent tip. Source precedent for crescent taper: Infernum `AresEnergySlash.cs` / `ShadowSlash.cs` width functions, but adapted to fixed length because our swing sweep is much wider than their fixed Bezier arcs. Pseudo-3D sync: both swings now scale trail geometry width by the real `Projectile.scale` (`0.70~1.32`, matching the blade's depth scale instead of the old `0.85+0.15*scale` damped factor) and pass `uScale` + normalized `uNear` to the shaders; the shaders apply a subtle `patternZoom` (near slightly larger VF pattern, far slightly smaller), scale the hot cutting-edge width / body brightness with `uNear`, and multiply final opacity by a `depthFade` (`0.70..1.06`) matching `DrawBlade`'s depth lighting. Attribution: VFExtra by Niels Dewitte, CC BY 4.0 — must stay credited if these packed textures are kept. Player-movement invariance (2026-12-22, DxP): every player-driven slash trail now records control points relative to the player anchor (`player.Bottom + (0, gfxOffY)`) and re-adds the current anchor at draw time, so moving/jumping/leaning the player rigidly translates the whole ribbon instead of shearing old world-space points against the new blade tip; applied to NightmareContractSwing, BloodthirstySwing, WickedDaggerSwing, and RotfangExecutionSlash now locks its crescent `baseAngle` at spawn (was recomputed from `owner.Center` every frame, rotating the arc when the owner slid away); AlloyRipperSwing already samples analytically from the current player pose. Upward-slash trail width fix (2026-12-22, DxP: bottom-to-top trail not smooth because down-slash is small-to-large and upward slash is large-to-small): both swings now store the per-frame pseudo-3D depth `scale` alongside each trail point (`_trailScales`), map it onto the arc-length-uniform resampled points via new `TrailSmoothing.SampleScalarByArcFraction`, and compute `TrailWidth(completion)` from that local historical scale (`Lerp(16,27,completion)` Nightmare / `Lerp(15,25,completion)` Bloodthirsty, with head taper) instead of multiplying the whole ribbon by the current frame's `Projectile.scale`. Local depth brightness (`depthFade` ratio 0.70..1.06) is baked into vertex alpha per point; `uScale`/`uNear` are passed neutral (1 / 0.5) so the ribbon no longer breathes/pulses globally as scale changes. Result: both directions follow true perspective (down: small→large, up: large→small) with stable history geometry.
