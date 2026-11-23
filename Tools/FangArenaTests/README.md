# Fang crimson arena regressions

Run `dotnet run --project Tools/FangArenaTests/FangArenaTests.csproj` from the repository root. Override `-p:TmlInstall=...` if necessary.

The host links the production layout, placement, world generator and metadata. Its 192 geometry combinations cover 16 seeds, four depth extensions and three lateral extensions. It checks a platform-free approach, player-sized connectivity, the chamber platform spans and gaps, the central flight lane, mirrored anchors, tile writing, protected structures and objects, late trap handling, reservation rollback, save/load validation and network round trips.

Pass an optional output JSON path to export the blueprint for inspection. A schematic made from that export is not an in-game screenshot.

The lightweight host replaces Terraria framing/world APIs. `NativeProbe` links the same production files into an isolated test mod and checks real generation and basic jumps using the installed engine. See `Documents/Fang_Crimson_Arena.md` for packaging and safety requirements. The probe must never be enabled with Luxcinder or loaded into a player world.
