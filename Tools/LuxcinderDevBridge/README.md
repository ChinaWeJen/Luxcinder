# Luxcinder development bridge

Bridge sources live in `Common/DevelopmentBridge` and are included by default in both in-game and MSBuild builds. The independent tool Mod connects automatically after loading. Production builds use `LuxcinderDevelopment=false` and `LUXCINDER_PRODUCTION` to exclude the bridge and its call sites. Development builds skip obfuscation by default.

Call `Mod.Call("Luxcinder.Dev.v1", command, optionalJsonString)` from the game thread. Every response is a JSON string with `{ "ok": bool, "message": string, "data": object|null }`. No gameplay object is returned. `hello` is read-only and can run before game-thread command dispatch; all other commands require the game thread.

Commands:

- `hello`: version 1, local source root, supported capability names.
- `snapshot`: boss health, ritual state, current tuning, world and multiplayer flags.
- `source.enable`: allow existing files in the source root to override script and NPC definition reads in single-player.
- `tuning.apply`: JSON tuning object, maximum 16,384 characters; validate the entire candidate before replacement. Multiplayer preserves authoritative gameplay values.
- `resources.before`, `resources.after`: stop Aquarius loop audio and refresh registered shader caches around a native repository update.
- `detach`: remove live source overrides and reset runtime tuning and loop audio.
- `boss.spawn`, `boss.ritual`, `boss.cancel`, `boss.reset`, `player.restore`: whitelisted test operations, single-player world and living local player required. Reset restores boss health and automatic ritual flags; it does not reconstruct its entire AI or replay its entrance.

The client checks protocol version and required capabilities before attaching. Unknown commands, bad payloads, thread violations and invalid states return `ok=false`. No network RPC, arbitrary reflection command, C# execution or file-write endpoint is exposed. Source overrides reject paths outside the negotiated local root.
