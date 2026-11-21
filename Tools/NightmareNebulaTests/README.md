# Continuous nightmare nebula

Run the transport checks from the repository root:

```powershell
dotnet run --project Tools/NightmareNebulaTests/NightmareNebulaTests.csproj
```

The host links the production density/velocity field. It checks stationary displacement, density piled around a clearing, gradual recovery, conservative transport, impermeable solid cells, multiple players, teleport isolation, local laser visibility, quality inheritance, seed variation and stability at all supported grid sizes. Replenishment is disabled only for the mass conservation checks, because atmospheric sources intentionally add/remove density in normal use.

On Windows, append the mod source path, tModLoader installation path and an output directory to run a hidden FNA/D3D graphics harness:

```powershell
dotnet run --project Tools/NightmareNebulaTests/NightmareNebulaTests.csproj -- "<mod source>" "<tModLoader install>" "<capture directory>"
```

The optional fourth argument is a tile JSON from the terrain generation probe, containing `rows`, `origin` and `arena` arrays. It supplies physical silhouettes for illustrative captures. The renderer, field, shader and compositing are production code. The sample eye/player and platforms in those captures are schematic geometry, not the full game's NPC/player renderers.

GPU checks cover all quality levels, nonempty premultiplied pixels, texture/render target reuse, device state restoration, camera shifts and zoom, use within an already open world batch, external discard target preservation and repeatable disposal. Captures include an untouched bank, a stationary clearing, a moving wake, recovery and laser-local fading. `frames/` contains a six-second sequence sampled every 0.1 second for an animation.

Build the shader after edits with:

```powershell
Tools/fxc/rebuild-xnb.ps1 -FxPath "<mod source>/Assets/Shaders/NightmareNebula.fx" -WorkDir "<scratch directory>"
```

The `.fxbuild.json` selects `/Op` to avoid unsupported preshaders. Keep the compiled `.xnb` alongside the source. Timings from the harness measure isolated CPU simulation and graphics submission; they do not establish in-game GPU frame time or multiplayer performance. Full client playtesting remains necessary for final scene lighting, interactions with other filters and player movement feel.

The system is client-only, keeps its state outside saves/network packets and activates for existing V3 terrain metadata. It does not modify the arena geometry, older terrain versions, collision or the separate poison damage band.

The living wall checks parse the production `Backdrop/Composition.json` and load each enabled PNG independently. They verify texture placement/reflection in tile units, custom PNG resolution and bounds, layer disable switches, path/version validation, the default layer alignment, base visibility with VFX disabled, optional pulse attenuation and background contrast. Captures compose the production layers before the production fog. The old flattened wall textures are no longer loaded. See `Documents/Nightmare_Backdrop_Replacement.md` for artist instructions.

`LightingChecks` exercises the final environment pass with production wall/fog inputs: zero light yields zero RGB, a local warm light reveals only its vicinity, a cavity mask has soft inward coverage, and rectangle/rock corners remain transparent. It also checks a foreground platform marker across direct/cached tile paths and restores the extra texture slot. `07-09` captures use synthetic lighting to isolate those regressions; they are not in-game screenshots. Runtime lighting is supplied by `Lighting.GetColor` and the actual tile cavity.
