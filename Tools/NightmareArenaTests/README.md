# Nightmare cavern regressions

Run `dotnet run --project Tools/NightmareArenaTests/NightmareArenaTests.csproj` from the repository root. Override `-p:TmlInstall=...` when tModLoader is installed elsewhere.

The host links the production geometry, placement, tile writer, world metadata and proximity system. It checks 32 layout seeds, a player-sized route in both directions, central flight space, rope-free approach, continuous root slope, the continuous runway, actual ground support for the core and four spores, reflected anchors, corruption cave selection, preservation of shadow orbs and protected sites, legacy/V2/V3 save compatibility, network round trips and authoritative activation.

Terraria's framing/rendering APIs are lightweight substitutes in this host. Native framing and compatibility with vanilla world generation require an actual tModLoader generation run. Combat movement and client visuals still require in-game checks.

An optional positional output path writes the production layout as JSON for a schematic preview. That preview is not a screenshot from the game.

The optional `NativeProbe` is a separate test mod that links the production generator and metadata. Build with `dotnet build Tools/NightmareArenaTests/NativeProbe/NightmareTerrainProbe.csproj -p:BuildMod=false` (override `TmlInstall` as needed). Package with tModLoader's `-server -build <NativeProbe path> -eac <compiled DLL>` using an isolated `-tmlsavedirectory`, then enable only `NightmareTerrainProbe` there and generate a corruption test world. Never enable the probe alongside Luxcinder or use a player world. The JSON report is written under that isolated save directory's `NightmareTerrainProbe` folder.

The native movement graph uses the actual engine jump routine and tile/slope collision with base movement parameters. `routeComplete` verifies the chamber ring and root bridge. The three interior encounter supports are checked separately for ground support in the main regression host; the graph does not exhaust every possible jump/drop strategy to those supports. It does not replace a full Player.Update or manual gameplay.

Entrance treads are no longer generated. The existing-V3 maintenance regression checks mirrored one-time removal of the old generator's purple Ebonwood platforms, preservation of combat pads and unrelated platform styles, saved completion and client authority. It does not claim an unassisted jump return route through the platform-free approach.
