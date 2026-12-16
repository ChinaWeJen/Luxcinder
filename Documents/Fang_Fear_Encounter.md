# Fang fear encounter — development implementation

The low-health phase uses a real, temporary SubworldLibrary world. It currently supports single-player softcore and mediumcore characters. Multiplayer and hardcore keep the existing encounter; neither path starts an unverified world transfer. Production builds still respect `BossContentAvailability.FleshSacrificedFang`.

## Play loop

- Once a living fighting boss reaches 30% HP and finishes its committed attack, enter the fear world with its remaining HP. A lethal hit can finish the normal encounter before this transition.
- The 43-tile shaft has eleven obstacle chambers leading into a terminal room with side ledges and a solid floor. Alternating ribs and cartilage shelves require lateral movement. The spider starts with an 80-tile lead measured from its mouth to the player and crawls down the central axis at 4.2 pixels per tick until it reaches its terminal position.
- Each blood membrane has four independently breakable sections. Natural openings save time. Opening the first section in a row exposes one shared-life nerve for 132 ticks. Breaches leave the spider's movement unchanged. Hold the configured Tear key (default V) for 84 ticks against a membrane to open it without weapons.
- Active jets warn for 44 ticks before a 40-tick burst. The layouts retain at least one route around each firing jet. The terminal room provides clear fighting space.
- The front legs close after a readable tell. A physical hit starts a downward rush at 12 pixels per tick for up to 18 ticks and deals damage once. Terrain, an intact membrane or the course end can cut the rush short and release the player at a valid position.
- A stationary player in the central lane triggers a separate crush tell. If the player stays in the lane, the spider continues crawling and the forequarters deal one hit with lateral knockback. The two attacks share a three-second post-hit control protection window.
- The boss remains attackable throughout. Reaching the bottom opens a final fighting space. Only defeating the boss completes the encounter.

## Skill ownership

`FangFearEncounter` owns attack state, capture and crush geometry, foreleg poses and snapshots. `FangFearPlayer` owns the short capture lease and the swept position checks used for safe release.

The low-health handoff reads whether the ordinary encounter has committed an attack before entering the child world. After entry the new boss does not advance or serialize the ordinary controller. Network snapshots select one controller with an explicit discriminator. Rendering, attack effects, contact hurt hooks and hit feedback likewise select the active controller; fear never borrows the ordinary attack warning or injury bookkeeping.

Shared infrastructure includes the rig/IK solver, art bindings, planted walking gait and body articulation. The fear root moves along the shaft axis, and the planted gait follows that motion. Changes to normal-world pounces, kicks, grab timings or tactics do not retune fear skills.

## Lighting

The shaft backdrop samples vanilla lighting in tile-sized patches. Wall edges, exposed ledges and a local light around the player keep the next route visible. Vent telegraphs still mark the damaging bounds.

`FangFearFog` applies a scene shader behind the spider. Its front is anchored to the spider's back and converted to the current camera transform. A flowing dark-red rim fades into near-black behind it, with a small visibility area around a player caught in the fog.

## World lifetime and persistence

The 640×2400 physical world is temporary. The finite floor closes the chase above the legacy recenter threshold.

The character stores the parent world UUID, return position, live combat state, encounter receipt, unclaimed rewards and death-item escrow. On victory, the parent world rolls the existing NPC loot once and stores unclaimed items on the character. Replaying a completed return does not roll again. Overflow remains claimable rather than being discarded.

Death remains death. Softcore coin stacks and special death items are captured after vanilla finalizes their quantities. Mediumcore equipment and inventories are escrowed using `ItemIO`, returned with their exact stack data, and claimed after respawn. Hardcore stays in the ordinary encounter because Terraria destroys its active player-file handle on death; this implementation does not override permadeath or reconstruct that handle.

The temporary world prohibits tile placement, mining and explosions, and suppresses natural enemy spawns. This affects only the active fear world.

Because that world is rebuilt on every entry while its terrain is immutable, `FangFearSubworld` caches the shaft tiles (including `WorldGen.TileFrame` output) on the first generation and writes the snapshot back on later entries; `FangFearSystem.Unload` drops the template. `StarflightSubworld.PostReadFile` skips the library's full-map liquid settle when a scan finds no liquid, while retaining the non-liquid post-load state (genVars water line, weather, clouds, fireflies, world monsters, slime rain).

## Controls and art

- `/luxfangfear`: enter a real fear-world preview. Preview kills grant neither loot nor progression.
- `/luxfangfear exit`: return to the parent world.
- `/luxfangfear recover`: reclaim escrowed death drops after respawning. Inventory overflow remains stored.
- `/luxfang fight`: existing normal boss combat command; the normal 30% transition is active.

Replace the three PNGs under `Assets/Textures/FangFear/` according to its README. No boss source art is overwritten. The placeholder generator refuses to overwrite existing artwork unless explicitly passed `--force`.

All fear artwork draws at `scale = 1.0f`. `FangFearSprites` crops and repeats native-pixel membrane/nerve interiors while preserving their end caps; the backdrop uses native 16-pixel patches. Procedural lines explicitly select `new Rectangle(0, 0, 1, 1)` from MagicPixel. Geometry dimensions belong to line drawing and never scale an entire artwork texture.

## Source map

- `FangPursuitRules`: geometry, membrane partitioning and fixed descent and course limits.
- `FangFearTerrain`: periodic rib and cartilage layouts, natural membrane slits and jet timing.
- `FangFearSubworld`: actual subworld generation and copy callbacks.
- `FangFearSystem`: session, gate streaming, recenter, shared immunity, return and reward receipts.
- `FangFearEncounter`: independent fear skill phases, capture geometry and limb choreography.
- `FangFearPlayer`: swept membrane collision, movement limits, emergency tearing, death escrow and recovery.
- `FangBloodGate`: damageable membranes and shared-life nerve NPCs.
- `FangFearFog`: world-anchored red-black scene filter.
- `FangFearArt`: backdrop before actors and localized HUD.
- `FangFearLighting`: sprite readability without background illumination.
- `FleshSacrificedFang.Fear`: low-health entry and the restrained pursuit/capture phase.

## Verification

`Tools/FangFearTests` exercises production geometry, membrane sweeps, constant cruise, attack snapshots, physical capture and once-per-pass crush damage. Existing boss and arena regression suites remain applicable. `NativeProbe` is a separate test mod, excluded from Luxcinder packaging, that runs the complete real client lifecycle against disposable fixtures. See its parent README for isolation requirements and assertions. It never belongs in the player's enabled mod list.

SubworldLibrary 2.3.0.1 is a mod dependency, not an embedded runtime DLL. The local compile reference has `Private=false` and is excluded from the `.tmod` package.
