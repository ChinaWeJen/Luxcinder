# Fang fear regression checks

Run the engine-independent production-rule checks:

```powershell
dotnet run --project Tools/FangFearTests/FangFearTests.csproj '-p:TmlInstall=G:/SteamLibrary/steamapps/common/tModLoader'
```

The checks cover the 43-tile partition (including all seams), swept membrane blocking, logical/physical recenter continuity, bounded braking/recoil, deterministic serialization, malformed state rejection and three-minute sustained weapon-clear scenarios. Normal and fast fall each run with 24/48/84-tick clear times; distant membrane openings must not accumulate offscreen stuns into an unbounded chase gap.

The executable links `FangFearEncounter` with the shared rig/IK/walking infrastructure and deliberately does not reference the normal-world `FangEncounter` or `FangAttack`. It exercises fear-only warning, single-foot strike sweeps, early breach cancellation, late queued recoil, world-space aim lock, crawling silk, relief rows, physical capture, one damage beat, release, cooldown, protection and limb snapshot continuation. The native probe additionally checks that the ordinary controller remains in its untouched initial state throughout pursuit and capture, and that the ordinary player capture lease stays unused.

## Native client probe

`NativeProbe/FangFearNativeProbe.csproj` builds a separate development-only test mod against the full Luxcinder assembly, the installed tML references and SubworldLibrary. Package it separately as `FangFearNativeProbe`, alongside Luxcinder and SubworldLibrary. Never enable it in ordinary play.

Required disposable fixture setup:

1. Create a separate `-tmlsavedirectory` outside all real player and world folders.
2. Put a disposable vanilla parent world at `Worlds/FearFixture.wld`. This file will be modified during the test. Do not point to or reuse a player-owned save.
3. Place a marker file named `FANG_FEAR_ISOLATED_TEST` in that save directory. The probe refuses to run without it.
4. Enable only `Luxcinder`, `SubworldLibrary`, and `FangFearNativeProbe` there.
5. Launch the installed native client with that isolated `-tmlsavedirectory` and `-fangfearprobe`.

The probe creates its own local character and does not use Steam Cloud saves. It starts actual SubworldLibrary transitions rather than replacing its current-world field. Only this marker-guarded test client sets the FNA active flag before updates, allowing the disposable fixture to run when another desktop window has focus; production gameplay and pause behavior are unchanged. It exports screenshots from the game's graphics backbuffer, production actor samples, assertions and failures to the isolated `Probe` directory, then exits its own client.

Assertions include real membrane projectile damage/opening during a thrust warning; single-row interruption without stacked recoil; reachable melee nerve geometry and real nerve damage; shared local and type-static immunity across overlapping targets; fall cap; center-axis pursuit; live recenter; preview victory return without item rollback; normal 30% entry; native foreleg capture and protected release; normal loot roll; serialized reward receipt; duplicate-return rejection; mediumcore death/respawn and exact item recovery; softcore finalized coin/special-item recovery; and the hardcore entry safeguard.

Only `results.json` with `success: true` confirms the complete client run. A screenshot, loaded world or intermediate progress file alone does not establish a successful lifecycle.
