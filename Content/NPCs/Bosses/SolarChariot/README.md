# Solar Chariot

Solar Chariot is enabled in development builds together with its precursor and three escort types. Production builds disable the encounter. `/luxchariot [1|2|3]` summons one encounter on world authority; the optional phase sets starting health to exercise the later patterns after arrival.

## Motion and presentation

The existing single front-view sprite is retained. The boss, its glow and its afterimages draw at scale 1.0, including arrival; the entrance fades in without resizing the airframe. Warning lines explicitly sample a single pixel from `MagicPixel`. Neither the boss nor its escorts flip toward their velocity or target. `ChariotFlight` composes `PhysicsSteering2D` and `DampedSpring2D`: acceleration changes are bounded to 0.085 pixels/tick cubed; stopping-distance and arrival-radius limits control desired speed without clamping existing velocity. Terraria integrates position once after AI.

Horizontal acceleration drives rigid-body bank, with a small velocity contribution. The bank spring uses 0.025 cycles/tick and damping ratio 0.85; the final angle is limited to 0.16 radians. Acceleration, spring position and spring velocity are included in Extra AI snapshots. Cosmetic recoil is local, bounded to three pixels, and does not change damage geometry. Engine particles respond to acceleration and speed.

Authored cannon and engine coordinates are in source-texture pixels around the image center. Boss projectiles and muzzle flashes use the same cannon coordinates. The escorts draw at their logical width rather than displaying the large source textures at unit scale.

## Attack readability

- Every second completed attack changes the hover side. The movement clock persists across state changes, so hover oscillation does not restart each cycle.
- Barrage charges for 42 ticks, then fires at ticks 1 and 19, with another volley at tick 37 in phase three. Opening shots use the central mount; subsequent volleys alternate wing mounts.
- Charge windup lasts 58 ticks. Tick 30 locks an intercept direction and endpoint; the remaining 28 ticks brake and show the committed corridor. The windup remains on the current side instead of crossing through the player.
- Charge accelerates toward 27 pixels/tick in phase two and 30 in phase three. Only the charge can deal contact damage, after tick 8 and once speed reaches 18 pixels/tick. The bright airframe marks this window. Recovery releases speed continuously.
- Escorts enter formation at their actual formation slots, then use staggered windups. They hold fire during charge windup, charge and recovery. Destroyed escorts are not automatically resurrected after a complete formation was spawned.

## Collision and ownership

The 820 by 400 NPC rectangle is a broad-phase envelope. Actual melee and contact geometry consists of a central rotated rectangle and two main-wing rectangles in `ChariotHull`. Decorative blade tips and energy outlines are excluded. Charge contact sweeps only the current tick's translation, rather than expanding the entire NPC rectangle into a damage corridor. A network correction never creates a sweep from the previous remote position.

Projectile hits query each rotated region's enclosing rectangle through `Projectile.Colliding`, preserving custom beam and projectile collision behavior. These rectangles are a conservative approximation at rotated corners; collision is not pixel-perfect. Cosmetic recoil does not move them.

All boss and escort solar projectiles store the boss index plus one in `ai[0]`. Solar Pulse stores its weave age in `ai[2]` so joining clients continue the same trajectory. Defeat or loss of all living targets removes owned escorts and projectiles without removing unrelated shots. State decisions and projectile spawning remain authoritative. Motion snapshots are also sent periodically during long states.

## Validation

`Tools/BossFlightTests/SolarChariotRuntimeTests.cs` runs real boss, escort and projectile AI against the existing headless host. It covers all phases, bounded motion and single position integration, side changes, formation initialization, fixed charge aim, continuous recovery, join snapshots, weapon geometry, swept contact, coordinated firing and cleanup. The full mod must also compile against the installed tModLoader to check actual hook signatures.

In-game acceptance: summon each phase, dodge after the corridor locks, hit both main wings, check that the outer blade tips are harmless, and join a server during arrival, windup, charge and recovery. Check sprite alignment, warning visibility over bright terrain, audio timing and frame rate with all escorts firing. Headless tests do not verify GPU rendering, balance or real network latency.
