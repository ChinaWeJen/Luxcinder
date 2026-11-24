# C# hot reload

The development launcher watches the full Luxcinder C# project and the independent LuxcinderDevTools project. Compatible edits are applied as Roslyn deltas on the game thread. Other edits use the same launcher's full build and restart workflow. Production builds exclude the bridge.

## Start

Save and close tModLoader once, then run from the Luxcinder repository:

```powershell
.\Tools\CodeReload\Start.ps1 -TmlInstall 'G:\SteamLibrary\steamapps\common\tModLoader'
```

Use your own tModLoader install path. Keep this terminal running for the entire game session. The script stages the matching baseline and tool packages in a unique session directory, backs up and installs them through the existing installer, and launches tModLoader with a session-local runtime configuration and background delta compiler. It does not modify the Steam runtimeconfig or persist environment changes. Use `-SavePath` with a separate save directory to test with a separate set of local worlds, players and mods.

Enter a single-player world. F10 → 实时调试 shows the latest applied generation and compiler status. After a compatible edit is applied, the next invocation uses the new implementation. Replay an attack or paragraph, re-place the building, or recreate the object that runs the edited initialization code. Existing object values are preserved by a delta.

To enter a test world directly, use an existing test player and world in an isolated save directory. Use display names that are distinct from your Steam Cloud saves, which tModLoader also lists.

```powershell
.\Tools\CodeReload\Start.ps1 -TmlInstall 'G:\SteamLibrary\steamapps\common\tModLoader' -SavePath 'C:\TerrariaTests' -SkipSelect 'ReloadTester:ReloadSmoke'
```

Enable **新差量应用后重演** in the workbench, choose an attack, then save the C# change. The queue belongs to that boss and executes once after the next acknowledged update. A compile error leaves the attack queued for a corrected save. Use **取消排队重演** or **停止并清理攻击** to clear the queue. The normal attack replay checks still apply.

## Apply or rebuild

- Existing ordinary methods, property and indexer accessors, and operator bodies can apply in place when their declarations are unchanged.
- New or removed source files, declarations, fields, constructors, registration and load hooks, lambdas, local functions, iterators, async methods, and edits to LuxcinderDevTools use a full build.
- Compile errors leave the running version in place. Fixing the source retries pending compatible edits.

Choose **重建模组并返回当前世界** in F10 → 实时调试 for structural changes. The launcher builds and packages both projects in the background. Once the package is ready, the client saves and exits, the launcher installs the new packages, and the new client opens the same local player and world by file path. Failed builds appear in the workbench and leave the current world open. The rebuild button is available in local single-player main worlds. For cloud saves and subworlds, return to a local main world or use the regular save, exit, and launch workflow.

If the runtime rejects a delta, rebuild to start a fresh baseline. The running session requires an exact module MVID and sequential acknowledgements for deltas. Closing the launcher terminal stops delta generation.

Logs and compiler status are under `bin/CodeSessions/<session>/`. The compiler coalesces file events from the baseline sources and scans periodically for missed changes. The compiler log reports time from the latest source write to detection and from detection to delta generation. The game log reports time from delta generation to application. For each applied generation, `ack.json` records the game-side application time and the result of the development probe. `-PrepareOnly` checks baseline compilation/packaging without installing or launching the game. Its compiler stops on completion.

## Verification

```powershell
$env:DOTNET_MODIFIABLE_ASSEMBLIES = 'debug'
dotnet run --project Tools/CodeReload -p:TmlInstall='G:/SteamLibrary/steamapps/common/tModLoader' -- probe
.\Tools\CodeReload\Test.ps1 -TmlInstall 'G:\SteamLibrary\steamapps\common\tModLoader'
```

The full test uses the development runtime to verify compilation-error recovery, source inventory changes, and updates to methods, properties, indexers, and operators in the loaded Luxcinder assembly. It uses copied test sources without installing packages or opening a world.
