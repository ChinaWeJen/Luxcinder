# Fang fear encounter — development implementation

The low-health phase uses a real, temporary SubworldLibrary world. It currently supports single-player softcore and mediumcore characters. Multiplayer and hardcore keep the existing encounter; neither path starts an unverified world transfer. Production builds still respect `BossContentAvailability.FleshSacrificedFang`.

## Play loop

- Once a living fighting boss reaches 30% HP and finishes its committed attack, enter the fear world with its remaining HP. A lethal hit can finish the normal encounter before this transition.
- The 43-tile shaft repeats a 15-chamber course. Alternating rib ledges require lateral movement, cartilage islands split the route, and opposing jaws constrict the descent. Staggered shelves and offset islands offer differently aligned routes. Three landing chambers provide a break from vent hazards. The boss pursues down the central axis at native sprite size.
- Blood membranes divide each chamber into four sections, each 10/11 tiles wide and 3 tiles thick. Eight chambers have an offset pre-existing opening. Taking it saves the time spent breaking a section, while breaking a membrane can expose a nerve and interrupt pursuit. Damage states remain visible. Sections do not drop loot or count as boss damage.
- Twelve chambers contain blood jets. The orange bounds warn for 44 ticks before the jet deals damage for 40 ticks. Jets are staggered by logical chamber index and can be bypassed using the available clear passage while firing. Solid ribs also intercept silk needles.
- The first opening in each row exposes one 320-pixel blood nerve for 132 ticks. If the membrane is connected to the nearby mouth (up to 448 pixels below it), this interrupts an unlaunched warning and triggers recoil. A distant opening preserves pursuit instead of repeatedly stunning an offscreen boss. A committed strike finishes before the queued recoil; opening more sections in the same row does not stack recoil or nerves. The nerve is a real shared-life extension of the boss with a damage multiplier, providing a reachable counterattack for melee weapons. Shared projectile immunity prevents multiplying beam damage through overlapping proxies.
- Normal downward velocity is capped at 6 pixels per tick, and holding Down permits 8.5. The boss starts at 4.8 pixels per tick and climbs steadily to 5.6 at 20 seconds. It accelerates faster after 20 seconds and holds 9 from 45 seconds onward. It brakes near the player and observes attack and recoil stops. The wall gait follows the actual descent speed.
- The director selects one independent attack: a 48-tick single-foot thrust tell at a blocked membrane, a 54-tick silk needle tell while continuing to crawl, or a 54-tick physical pincer tell after prolonged close-range stopping. Aim locks for the final 18 ticks. Only the active foreleg sweep damages during a thrust; ordinary support feet remain harmless.
- Silk pulls horizontally for 24 ticks and grants a 72-tick capture exclusion window. Capture releases after one damaging bite and grants a three-second protection period. Closed membranes obstruct the capture path.
- Rows alternate preferred central openings and use a relief row every third membrane. An intact residual membrane visibly crumbles when the boss reaches it. A visible web ceiling behind the mouth stops upward passage and clears hooks above it without adding damage; a large upward teleport exits to the parent world.
- Hold the configurable Tear key (default V) against a membrane for 84 ticks if weapon resources are unavailable.

## Skill ownership

`FangFearEncounter` owns fear-only pursuit/warning/striking/closing/holding/recovery/recoil phases, per-skill cooldowns, locked world-space aim, breach interruptions, physical capture sector, limb targets and snapshots. `FangFearPlayer` owns the corresponding short capture lease, pose and safe release. Neither calls `FangEncounter`, `FangAttack` nor `FangCapturePlayer`.

The low-health handoff reads whether the ordinary encounter has committed an attack before entering the child world. After entry the new boss does not advance or serialize the ordinary controller. Network snapshots select one controller with an explicit discriminator. Rendering, attack effects, contact hurt hooks and hit feedback likewise select the active controller; fear never borrows the ordinary attack warning or injury bookkeeping.

Shared infrastructure includes the rig/IK solver, art bindings, planted walking gait and body articulation. The fear pursuit motor drives the root along the shaft axis, and the fear gait adapts to that motion. Changes to normal-world pounces, kicks, grab timings or tactics do not retune fear skills.

## Lighting

The backdrop is opaque and tinted in tile-sized patches using vanilla `Lighting.GetColor`. The two side-wall columns and the exposed tops of solid ledges emit faint red light so the route can be read in the dark. Vent telegraphs are drawn at their actual damage bounds. Torches and projectiles continue to illuminate their local area normally.

The fear renderer gives the boss's head/body and required weapon targets a minimum sprite tint. This is a material/readability floor, not a world light source: the shaft behind the boss remains dark. Walking limbs remain darker; active forelegs retain their short attack cue.

## World lifetime and persistence

The 640×2400 physical world is temporary and does not roll back the player save. At the recenter threshold, player, boss, planted feet, membrane proxies, projectiles, trails and items translate together by 960 tiles. Terrain repeats at that exact interval. Gate sequences and jet phases use logical coordinates and stay aligned during the shift. Recenter waits until the capture/tell is over.

The character stores the parent world UUID, return position, live combat state, encounter receipt, unclaimed rewards and death-item escrow. On victory, the parent world rolls the existing NPC loot once and stores unclaimed items on the character. Replaying a completed return does not roll again. Overflow remains claimable rather than being discarded.

Death remains death. Softcore coin stacks and special death items are captured after vanilla finalizes their quantities. Mediumcore equipment and inventories are escrowed using `ItemIO`, returned with their exact stack data, and claimed after respawn. Hardcore stays in the ordinary encounter because Terraria destroys its active player-file handle on death; this implementation does not override permadeath or reconstruct that handle.

The temporary world prohibits tile placement, mining and explosions, and suppresses natural enemy spawns. This affects only the active fear world.

## Controls and art

- `/luxfangfear`: enter a real fear-world preview. Preview kills grant neither loot nor progression.
- `/luxfangfear exit`: return to the parent world.
- `/luxfangfear recover`: reclaim escrowed death drops after respawning. Inventory overflow remains stored.
- `/luxfang fight`: existing normal boss combat command; the normal 30% transition is active.

Replace the three PNGs under `Assets/Textures/FangFear/` according to its README. No boss source art is overwritten. The placeholder generator refuses to overwrite existing artwork unless explicitly passed `--force`. Silk currently reuses Terraria's web-spit texture.

All fear artwork draws at `scale = 1.0f`. `FangFearSprites` crops and repeats native-pixel membrane/nerve interiors while preserving their end caps; the backdrop uses native 16-pixel patches. Procedural lines explicitly select `new Rectangle(0, 0, 1, 1)` from MagicPixel. Geometry dimensions belong to line drawing and never scale an entire artwork texture.

## Source map

- `FangPursuitRules`: geometry, membrane partitioning and deterministic chase motor.
- `FangFearTerrain`: periodic rib and cartilage layouts, natural membrane slits and jet timing.
- `FangFearSubworld`: actual subworld generation and copy callbacks.
- `FangFearSystem`: session, gate streaming, recenter, shared immunity, return and reward receipts.
- `FangFearEncounter`: independent fear skill phases, capture geometry and limb choreography.
- `FangFearPlayer`: swept membrane collision, movement limits, emergency tearing, death escrow and recovery.
- `FangBloodGate`: damageable membranes and shared-life nerve NPCs.
- `FangFearSilk`: dodgeable silk projectile.
- `FangFearArt`: backdrop before actors and localized HUD.
- `FangFearLighting`: sprite readability without background illumination.
- `FleshSacrificedFang.Fear`: low-health entry and the restrained pursuit/capture phase.

## Verification

`Tools/FangFearTests` exercises production geometry, sweep collision, recenter continuity, motor snapshots and sustained wall-clear pacing. Existing boss and arena regression suites remain applicable. `NativeProbe` is a separate test mod, excluded from Luxcinder packaging, that runs the complete real client lifecycle against disposable fixtures. See its parent README for isolation requirements and assertions. It never belongs in the player's enabled mod list.

SubworldLibrary 2.3.0.1 is a mod dependency, not an embedded runtime DLL. The local compile reference has `Private=false` and is excluded from the `.tmod` package.
