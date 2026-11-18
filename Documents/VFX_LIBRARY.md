# Local visual effects library

The library provides typed materials for reusable legacy effects, shared projectile trails, procedural impacts/charges/rifts, quadratic beams, branching lightning, and sprite dissolve/reassembly. All playback is client-local and visual. It does not create projectiles, change damage, or send packets.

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

`Emit` returns a handle too. `Start` supports charge/rift presets and beams with an explicitly configured `VfxBeamPath`; impacts and sprite transitions are finite bursts. A default handle is inactive. Server calls, calls outside a world, background-thread calls, invalid parameters and rejected budget requests return an inactive handle. Check `IsActive` if playback is optional. A stale handle never refers to a different instance after a world is cleared.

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

`VfxCatalog.TryGet` returns a fresh immutable built-in recipe for `impact`, `charge`, `rift`, `beam`, `fork`, `dissolve` or `reassemble`. The two sprite examples use a static vanilla pickaxe. Presets do not override a player's global quality/bloom/refraction preferences.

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
- `Emit` / `Start`, preset name, `Vector2 position`, optional `IDictionary<string, object> options`: finite/sustained built-in playback. Sustained playback supports charge/rift/curve/fork only.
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
- `Tools/VfxTests/Run-ServerProbe.ps1 -TmlInstall <install> -World <existing.wld> -StructureHelper <dependency.tmod> -ScratchRoot <scratch>`: stages an existing Development package into a new isolated save directory, copies the world and optional `.twld`, starts a real dedicated server with `-luxvfxverify`, checks the VFX guard, then stops the probe. It requests `exit-nosave`; builds that ignore redirected console input require termination of the owned probe process. Only the temporary world copy is loaded. Production builds exclude the opt-in probe.

Rebuild and load C# changes before previewing. Resource refresh cannot install new C# types or commands. Actual client world integration, two-client event delivery, graphics-mod combinations and combat timing still require in-game testing. Hidden-window GPU tests, engine-boundary tests and a dedicated-server smoke check establish only their respective scopes.
