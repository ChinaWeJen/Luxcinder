# Fang fear regression checks

Run the engine-independent production-rule checks:

```powershell
dotnet run --project Tools/FangFearTests/FangFearTests.csproj '-p:TmlInstall=G:/SteamLibrary/steamapps/common/tModLoader'
```

The checks cover membrane seams and sweeps, terrain topology, fixed crawl speed, the exact terminal stop, a moving foreleg capture, bounded charge, once-per-pass crush damage, the safe side lanes and attack snapshots. The executable links the production fear controller and shared rig without the normal-world attack controller.

## Native client probe

`NativeProbe/FangFearNativeProbe.csproj` builds a separate development-only test mod against the full Luxcinder assembly, the installed tML references and SubworldLibrary. Package it separately as `FangFearNativeProbe`, alongside Luxcinder and SubworldLibrary. Never enable it in ordinary play.

Required disposable fixture setup:

1. Create a separate `-tmlsavedirectory` outside all real player and world folders.
2. Put a disposable vanilla parent world at `Worlds/FearFixture.wld`. This file will be modified during the test. Do not point to or reuse a player-owned save.
3. Place a marker file named `FANG_FEAR_ISOLATED_TEST` in that save directory. The probe refuses to run without it.
4. Enable only `Luxcinder`, `SubworldLibrary`, and `FangFearNativeProbe` there.
5. Launch the installed native client with that isolated `-tmlsavedirectory`, `-fangfearprobe` and `-nosteam`. The probe rejects `-skipselect`.

The probe creates its own local character and does not use Steam Cloud saves. It starts actual SubworldLibrary transitions rather than replacing its current-world field. Only this marker-guarded test client sets the FNA active flag before updates, allowing the disposable fixture to run when another desktop window has focus; production gameplay and pause behavior are unchanged. It exports screenshots from the game's graphics backbuffer, production actor samples, assertions and failures to the isolated `Probe` directory, then exits its own client.

Assertions cover native membrane damage, shared-life nerves and projectile immunity, the initial gap, constant cruise while crushing, a one-hit foreleg charge, protected release, the terminal stop, automatic 30% entry, return to the parent world, reward deduplication and death escrow for softcore and mediumcore.

Only `results.json` with `success: true` confirms the complete client run. A screenshot, loaded world or intermediate progress file alone does not establish a successful lifecycle.
