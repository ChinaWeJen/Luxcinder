# Flow rendering checks

`StandardFlowEffect` owns the material parameter contract used by UI flow and
projectile trails. `FlowTrailGeometry` builds a continuous, distance-tapered
ribbon without touching the graphics device. `FlowTrailRenderer` binds that
geometry to the material; its caller owns the SpriteBatch and render state.

Run the geometry regressions from the repository root:

```powershell
dotnet run --project Tools/GraphicsTests/GraphicsTests.csproj -p:TmlInstall="your tModLoader install"
```

The checks cover uneven history spacing, repeated samples, direction reversal,
teleports, invalid input, curved normals and closure at the tail.

To compile every FX and verify its packaged XNB program, run:

```powershell
dotnet run --project Tools/LuxcinderDevTools/Tools/HotReloadTests/HotReloadTests.csproj -p:TmlInstall="your tModLoader install" -- "absolute Luxcinder source directory" "scratch output directory"
```

Rebuild changed shaders with `Tools/fxc/rebuild-xnb.ps1` before this check. It
normalizes the optional XNA effect envelope when comparing shader programs.
FX source must use UTF-8 without a BOM for the bundled FXC compiler.

Changing the flow parameter contract requires rebuilding and reloading the
gameplay mod as well as its shader assets. Asset refresh alone cannot replace
the C# callers. Check IceDaggerBolt and MaliceMotherBullet in motion, including
sharp turns and overlapping trails, after reloading. Offline geometry and
compiler checks do not establish in-game appearance or frame time.
