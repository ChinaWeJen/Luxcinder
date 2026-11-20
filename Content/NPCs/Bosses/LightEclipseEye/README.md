# Flight physics sample

Light Eclipse Eye demonstrates the shared steering, Hermite path and spring pose modules from `Core/Physics`. Development builds register the boss and provide the `/luxeye` world command; multiplayer execution is on the server. Production builds keep the unfinished encounter disabled.

## Motion and presentation

- Orbital pursuit retains acceleration across attack changes, with limited jerk and a small deterministic hover offset.
- Reposition Trail and Rift Dash capture their entry position and velocity after windup. They use velocity-driven Hermite paths, with zero exit velocity and a bounded correction for network position error.
- Windup compresses the sprite along its facing axis; the dash stretches it, followed by spring recovery. Sprite area is preserved, visual offset is limited to five pixels, and longitudinal scale remains between 0.9 and 1.1.
- Volleys, prisms, crowns and laser activation inject visual recoil. Recoil never changes the NPC collision box, damage, projectile origin or attack timing.
- The body follows a damped angular spring while pursuing and dashing. An existing laser overrides rotation to follow the beam direction exactly. Fast movement draws a short trail using historical position, rotation and scale.
- Extra AI synchronizes dash entry velocity and steering acceleration along with the existing attack state. Visual spring state stays local; a joining client initializes it from the received body pose.
- Crown orbit direction uses a synchronized field instead of an invalid fourth projectile AI slot. Crown and laser Extra AI also carry their presentation age for joining clients.

## In-game acceptance

1. Build/reload the development mod, enter a test world, and run `/luxeye` with a living player. A second command must not create a duplicate encounter.
2. Move around during Corona volleys. Check that turning eases in, the eye keeps tracking, firing gives a short backward kick, and the sprite returns to rest.
3. Watch Reposition Trail. Braking must not rewind the boss to its position before windup; it should accelerate through the move and settle near its destination.
4. Reduce health below 66% and then 33%. Check spin transitions, Rift Dash windup compression, dash stretch and recovery. The existing attacks and telegraph durations remain in place.
5. Watch both laser attacks: the eye must face the visible warning/beam, recoil once per laser activation, and avoid repeated activation pulses.
6. Repeat on a multiplayer server, including joining during a dash and during a laser. Check for correction jumps, duplicated projectiles and a trail crossing the arena after a network teleport.

Automated tests cover the math, acceleration snapshot replay, path endpoints/derivatives, angular wrap, recoil decay, bounds and laser rotation lock. These checks do not replace live game and multiplayer acceptance.

`Tools/BossFlightTests` also executes the actual boss and projectile source in a minimal host: all three phases, velocity-driven repositioning, a mid-dash joining-client snapshot and crown/laser Extra AI round trips. The host has no renderer or world collision; production API compatibility is checked by the complete tModLoader builds.
