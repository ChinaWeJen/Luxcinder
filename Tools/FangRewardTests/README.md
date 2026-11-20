# Flesh Sacrifice Fang rewards

Run `dotnet run --project Tools/FangRewardTests -p:TmlInstall="<tModLoader install>"` from the mod repository.

The deterministic host executes the actual reward, crafting, accessory, summon and projectile-marker sources. Checks cover normal versus expert routing, guaranteed materials and weapons, equipment accessibility, pre-hardmode recipes, combined accessory costs, summoning damage baselines, target priority, blocked targets, owner authority, teleport recovery, dismissal/death, buff cleanup and preserving ordinary vanilla thorns. Localization is parsed with the installed Hjson library.

These checks do not load a Terraria world or simulate the engine's loot RNG, native buff update ordering, minion-slot replacement or multiplayer latency. Compile and package the mod with the installed tModLoader to check real API signatures and assets. Combat balance and actual multiplayer remain in-game acceptance checks.
