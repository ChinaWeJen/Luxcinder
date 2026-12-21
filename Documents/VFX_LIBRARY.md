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

`AlloySlashTrail.fx` (2026-12-14, reworked) is the primitive crescent trail for the Alloy Ripper greatsword (`AlloyRipperSwing`, 48-frame heavy cleave). Contract matches `BloodSlashTrail.fx` (`uNoise` slot one / `uWorldViewProjection` / `uTime` / `Technique1`, cross-section normalized in VS). Since the sweep is clockwise, the ribbon's `across = 0` is the hilt-side inner edge and `across = 1` is the tip-side outer edge: the shader fades the inner edge, keeps a narrow silver-blue cutting line near the outer edge, and mixes vertex-color molten gold into the inner half. Noise comes from the shared `ProceduralNoises.FractalNoise` texture (2026-12-20): R=fBm drives the two-layer molten flow, B=turbulence drives the churning fire tongue and sparse outer sparks, G=ridged fBm drives the alloy veins, horizontal metal streak and diagonal sheen bands. The swing timeline is windup 0–34% (pull back 20%, then hold/tremble), slash 34–56% with an accelerating curve, impact settle 56–68% (12° overshoot), recovery 68–100% back to rest. Trail samples are generated analytically each frame: 48 points from `ComputeTheta` between slash start and current progress along the blade-mid path (58% of reach), so there are no polygon corners; the crescent fades by vertex alpha after the slash. Blade smears are rotational history ghosts rather than positional copies. The blade itself is drawn in `PreDraw` like Calamity's `BaseSwordHoldoutProjectile` (no `hide`/custom layer); the bridge's vertex order puts `across=0` on the outer/tip side for a clockwise sweep, so the shader flips it with `outerness = 1 - across`. Facing left mirrors `ComputeTheta` by `spriteDirection` (same top-to-bottom cleave) and sets optional `uFlip=1` on the effect so the crescent's inner/outer edges stay correct for the counterclockwise sweep.

## Melee swing trail smoothing (2026-12-14)

Common/Graphics/TrailSmoothing.Resample applies Catmull-Rom interpolation to sparse per-frame swing buffers (plus a leading tangent point because LuxTrailBatch drops the last vertex pair). Wired into NightmareContractSwing, BloodthirstySwing, WickedDaggerSwing, WickedDaggerThrown and RotfangExecutionSlash; AlloyRipperSwing uses analytic sampling instead. SwordContract/ReverseSwordContract already subdivide each segment 8x linearly.
## Nightmare Contract & Bloodthirsty Blade gorgeous slash trails (2026-12-14)

Both weapons previously shared the plain BloodSlashTrail.fx ribbon. They now get dedicated crescent shaders (same primitive contract as AlloySlashTrail.fx: uNoise(s1)/uWorldViewProjection/uTime/Technique1, cross-section normalized in VS) plus a wider, dimmer halo ribbon behind the main ribbon (two LuxPrimitiveTrail draws with a shared SpriteBatch.End/Begin bracket). Since 2026-12-20 both sample the shared `ProceduralNoises.FractalNoise` texture (R=fBm flow, G=ridged veins/fissures, B=turbulence churn/clots/sparks) instead of `SoftCloudNoise` alpha; fallback `BloodSlashTrail.fx` still receives the old `SoftNoise` texture.
- NightmareContractSlashTrail.fx (NightmareContractSwing, visual redesign 2026-12-20 "abyssal rift / twin-arc nightmare"): symmetric crescent (the two-phase back-sweep reverses direction, so inner/outer cannot be hard-coded). R=fBm + B=turbulence carve a ragged silhouette and drive cloud flow; a darker void mask hollows the center while a noise-jittered spine stays bright; both moon rims are broken into segments by flow noise; two G=ridged fBm layers warped by flow form branched lightning fissures; thin traveling dream-tide rings plus a fainter echo; sparse B-threshold star specks biased toward the sides. Vertex gradient deep indigo -> bright violet.
- BloodthirstySlashTrail.fx (BloodthirstySwing, visual redesign 2026-12-20 "boiling blood moon"): symmetric crimson crescent. R=fBm + B=turbulence chew the ribbon edge and swell it unevenly along the arc; B low-frequency clots darken the body; G=ridged fBm stretched along the arc gives branching blood strands plus a brighter strand core; broken segmented blood rims; B high-frequency edges add splash mist and elongated edge droplets; a noise-jittered ember spine pulses with a heartbeat; diagonal wet glint is gated by flow. Vertex gradient dark red -> bright red, kept away from white.
- Registered in Assets\Register\Shader.cs with BloodSlashTrail fallback, and added to the Tools\VfxRenderTests\Batch2Checks.cs primitive contract list.

## AE dynamic rework of Nightmare Contract & Bloodthirsty Blade trails (2026-12-21)

Both slash trails are now **AE-style baked layered dynamic shaders** per `Documents/SHADER_CONVENTIONS.md` (same approach as `FrostThunderPillar.fx` / `MainMenuLuxSRHypercube.fx`) instead of runtime procedural UV noise. Source/precedent: no external precedent reused; skeleton follows the project's AE pipeline — `Tools/Art/GenerateSlashTrailBakedMaps.ps1` offline-bakes 8-frame (4x2 atlas, 256x128 cells) layered art maps in ribbon UV space (x = along arc, y = across, symmetric around y=0.5): `...TrailBed.png` (R=shade/flame density, G=void/clot, B=nebula/heat), `...TrailStrokes.png` (R=rim, G=spine/blood strands, B=fissures/ember spine), `...TrailMask.png` (R=coverage, G=stars / splash+droplets, B=1), `...TrailFlow.png` (RG16 arc travel time, B=strand phase), `...TrailGlow.png` (R=near halo, G=wide halo, B=core bloom). **Every map keeps alpha = 255 and stores data only in RGB**: FNA/tML premultiply RGB by alpha when loading PNG, so the initial version's data-in-alpha masks flattened the stroke/flow RGB into a solid-color crescent. Output lives in `Assets/Textures/Trails/{NightmareContractTrail,BloodthirstyTrail}{Bed,Strokes,Mask,Flow,Glow}.png`; previews on Desktop: `NightmareContractSlashTrail_AE_preview.png`, `BloodthirstySlashTrail_AE_preview.png`. What changed: both `.fx` files now sample the 5 baked maps (8-frame loop, adjacent-frame crossfade at 8fps via `frac(uTime)`), emit two RG16 flow-driven energy packets, modulate with `FractalNoise` R/G shimmer, compose with `ScreenAdd`, and return premultiplied alpha where `rgb = light * opacity` and `a = coverage * opacity` (bright strokes are no longer double-attenuated by coverage); a `uHaloPass` switch reuses the glow maps for the wider outer halo ribbon. `Common/Graphics/SlashTrailArtMaps.cs` loads/binds the maps, and `Common/Graphics/AeSlashTrailRenderer.cs` draws the ribbon with `BlendState.AlphaBlend` (raw indexed primitives, same vertex contract as `LuxTrailBridge`) because `LuxTrailBatch` hardcodes `Additive` and cannot do premultiplied AE compositing. Also fixed the width/colour taper in both swings: XNA `MathHelper.SmoothStep(0.94f, 1f, completion)` is smooth interpolation between 0.94 and 1, not GLSL edge-smoothstep, and had been shrinking the whole ribbon to ~40% of its designed width; `HeadEase(edge, completion)` now drives the intended 6..27 / 5..25 (x BladeScale) half-widths, so the baked art maps actually get the full crescent area. Why: the 2026-12-20 procedural-noise redesign lacked the layered art-map depth and hand-drawn motion of the AE approach; baked maps give persistent shape detail, stable crescent silhouettes and continuous energy flow, while `BloodSlashTrail` (and `LuxPrimitiveTrail` Additive) remains the fallback when the shader or any map is missing. Identity kept: Nightmare Contract = symmetric deep-indigo/violet crescent with near-black central void, broken cold-moon rims, jagged bright spine, lightning fissures, star dust and dream-tide rings; Bloodthirsty Blade = symmetric crimson crescent with dark clots, bold wavy blood strands + bright cores, broken rims, heartbeat ember spine, wet flow glint and edge splash/droplets (kept away from white). Shaders rebuilt with `Tools/fxc/rebuild-xnb.ps1` (`.xnb` both regenerated 2026-12-21). GPU check: `Tools/VfxRenderTests` with `--trails` (`SlashTrailAeCheck.cs`, uses HiDef like the real game because Reach caps simultaneous samplers and silently drops late sampler stages) loads the five baked maps per trail, draws a crescent ribbon with `AlphaBlend` like the in-game renderer, and asserts non-empty output, no white clipping and the intended violet/red character.
