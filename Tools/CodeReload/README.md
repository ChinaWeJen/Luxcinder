# C# method-body hot reload (experimental)

This development-only workflow compiles Roslyn metadata/IL/PDB deltas and applies them to the already-loaded Luxcinder assembly on the game thread. It does not reload the world or replace the mod DLL in place. Production builds exclude the bridge.

## Start

Save and close tModLoader once, then run from the Luxcinder repository:

```powershell
.\Tools\CodeReload\Start.ps1 -TmlInstall 'G:\SteamLibrary\steamapps\common\tModLoader'
```

Use your own tModLoader install path. Keep this terminal running for the entire game session. The script stages the matching baseline and tool packages in a unique session directory, backs up and installs them through the existing installer, and launches tModLoader with a session-local runtime configuration and background delta compiler. It does not modify the Steam runtimeconfig or persist environment changes. Use `-SavePath` with a separate save directory to test with a separate set of local worlds, players and mods.

Enter a single-player world. F10 → 实时调试 shows C# session status. Edit and save the body of an existing ordinary method. After successful compilation, the next invocation uses the new implementation. Replay the attack/paragraph, re-place the building, or recreate the object when the edited code only runs during initialization. Existing field values, static initialization and SetDefaults are not automatically rerun.

## Supported first-version scope

- Existing non-async method bodies, including block bodies and expression bodies.
- Existing AI, drawing, UI handler and generation methods within that scope.
- Compilation or structural errors preserve the running implementation. The next save retries the pending edits together.
- Exact module MVID and sequential generation acknowledgement are required. A normal mod rebuild invalidates the session baseline.

This version deliberately rejects changed declarations, constructors, properties, fields, type registration, and edits involving lambdas, local functions, async or iterators. New files are not automatically added to the compilation. These changes require restarting the development session or using an IDE debugger's broader Edit and Continue implementation. It is not an arbitrary-C# replacement engine.

If the runtime rejects a delta, stop and restart the session. Do not apply subsequent generations to a partially advanced module. Never use this workflow in multiplayer. Closing the launcher terminal stops delta generation; it does not save or close the game for you.

Logs and compiler status are under `bin/CodeSessions/<session>/`. For each applied generation, `ack.json` and the game log record the result of calling the development probe in the loaded assembly. `-PrepareOnly` checks baseline compilation/packaging without installing or launching the game. Its compiler stops on completion.

## Verification

```powershell
$env:DOTNET_MODIFIABLE_ASSEMBLIES = 'debug'
dotnet run --project Tools/CodeReload -p:TmlInstall='G:/SteamLibrary/steamapps/common/tModLoader' -- probe
.\Tools\CodeReload\Test.ps1 -TmlInstall 'G:\SteamLibrary\steamapps\common\tModLoader'
```

The probe applies real metadata deltas in a collectible AssemblyLoadContext and verifies the same object returns new values. The full test runs with the development runtime configuration and verifies compilation-error recovery, structural rejection, and two updates to a loaded Luxcinder assembly. It edits copied test sources without installing packages or opening a world. Only a real game session can confirm UI and encounter behavior.
