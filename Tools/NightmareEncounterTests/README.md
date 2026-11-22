# Nightmare encounter native probe

This opt-in test mod calls the staged Luxcinder NPC and projectile implementations inside the real tModLoader server. It checks reordered parent/child packets, authoritative orphan cleanup, synchronized boss anchors, ghost interaction and radial laser collision at 72 angles with normal and empowered widths.

Build the main development package with `Dev.ps1 -StageOnly`, then build this project and package its DLL using tModLoader `-server -build` and `-eac`. Use a dedicated scratch `-tmlsavedirectory` containing only this probe, the staged Luxcinder package and its SubworldLibrary dependency. Never use player saves or the installed Mods directory. Set `LUXCINDER_NIGHTMARE_PROBE=1` only for that server process and load a disposable test world. Read `nightmare-encounter-checks.json` in its savedirectory.

The probe temporarily reserves five NPC slots during `PostWorldLoad` and restores them in `finally`. It restores `Main.netMode` even on failure. This is an engine integration check; it does not claim a live multiplayer session or visual gameplay validation.

It can load a disposable copy of a `NightmareTerrainProbe` world: if Luxcinder metadata is absent, it imports only that generator probe's `NightmarePlaceCorruptionGen` tag into the production metadata loader and runs its existing one-time maintenance. The world tiles are not re-generated. Checks also cover arena participation, the retreat grace period, poison suppression during death, and the existing native chamber movement graph.
