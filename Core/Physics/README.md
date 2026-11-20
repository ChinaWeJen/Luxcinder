# Physics Core

The core is an opt-in set of 2D motion primitives for bosses, attacks, projectiles, and custom particles. It does not replace Terraria's NPC or projectile update loop; adapters apply one movement step and leave entity ownership, authority, and drawing to their existing systems.

`PhysicsMotion2D` provides acceleration-limited velocity changes, exponential drag, optional speed caps (`MaxSpeed = 0` means uncapped), lateral grip, angle approach, and bounce response. `PhysicsTrajectory2D` solves moving-target interception and fixed-time ballistic launches. `DampedSpring2D` analytically integrates underdamped, critically damped, and overdamped motion, so it stays stable when frame intervals vary.

`PhysicsCollision2D.MoveAabb` takes the AABB center and pixel size, then sweeps it through an injected collision query using bounded spatial steps. The query receives a top-left corner and proposed displacement, and returns the allowed displacement. Results report contact axes and any unprocessed time when the substep limit is reached. Use this for custom-simulated effects or detached bodies; normal `ModProjectile` instances should continue using Terraria's projectile movement and `OnTileCollide` lifecycle. `PhysicsParticle.Move` uses the sweep for optional tile collision while the default particle movement remains unchanged.

All adapter values use Terraria world units: positions and velocities are pixels and pixels per tick, acceleration is pixels per tick squared, and `deltaTicks` is the number of simulation ticks. Spring frequency uses cycles per the same time unit as the delta passed to `Update`.

`PhysicsProjectile2D` can be called from an existing `ModProjectile.AI` and `OnTileCollide`; `PhysicsParticle` is an optional `BaseParticle` subclass supported by the current particle manager's overridable movement hook. Boss-specific profiles and attack phases remain owned by their existing AI.

## Flight dynamics

`PhysicsSteering2D` retains acceleration and limits its change (jerk) when target velocity changes. Rates are pixels per tick, pixels per tick squared and pixels per tick cubed. Keep one instance per body. Network snapshots must restore `Acceleration` through `Reset` alongside the entity velocity; normal changes of attack target should retain it. `UpdateVelocity` splits updates into steps of at most one tick, with a 64-tick caller limit.

`PhysicsPath2D` evaluates cubic Hermite motion with explicit entry/exit velocities. Capture its start after the windup ends. For a Terraria entity, use consecutive path samples to compute velocity and let Terraria advance the position once. `LightEclipseEye.FollowMotionPath` demonstrates a bounded correction for network position error.

`PhysicsPose2D` uses `DampedSpring2D` for angular inertia, acceleration-driven visual lag and area-preserving sprite stretch. Recoil impulses change spring velocity immediately and then decay. Apply its `Offset` and `Scale` only in drawing; gameplay hitboxes and projectile spawn positions stay under the existing AI. `lockRotation` follows a beam/telegraph exactly while retaining visual translation and stretch. Frequency uses cycles per tick (for example `0.045` is 2.7 cycles per second at 60 ticks per second). Call `Reset` before applying an initial impulse.

Light Eclipse Eye is the first integration sample. It is enabled in development builds and can be spawned with `/luxeye`; the command runs on world authority in multiplayer. Production builds keep the unfinished encounter disabled.

`PhysicsPose2D.WriteSnapshot` / `ReadSnapshot` preserve the complete spring state for gameplay attachments such as a carried blade. Purely cosmetic users can keep their pose local. Goddess Dim Light uses this snapshot together with retained steering for its floating humanoid pose; `/luxgoddess` summons the development sample.

`PhysicsDistanceTrail2D` records a bounded path and samples it by arc length for articulated bodies. Reset it with an initial heading/length, record the head after each movement decision, then place trailing segments by their accumulated spacing. Snapshot methods preserve curved-body state and can limit serialized history by distance. Frost Biting Giant Worm demonstrates this model (`/luxgoddess worm`) alongside a velocity-continuous dive path.

The optional `dangerous` flag on `PhysicsDistanceTrail2D.Record` belongs to the traveled edge. The corresponding `Sample` overload returns that flag with position and tangent, letting an articulated body's contact window propagate along its length rather than switching every segment at once. Snapshots include those flags. `PhysicsSweep2D.IntersectsAabb` tests a moving AABB against a target rectangle using a slab intersection, for entity contact that must not skip a target between game ticks. It does not move entities or replace Terraria's world collision.

For long articulated bodies, `minimumRecordDistance` controls spatial history density instead of spending a point on every slow frame. Account for the short unrecorded head-to-history edge when sampling; Frost Biting Giant Worm's `GetSegmentPosition` demonstrates this. Its 512-point, four-pixel history covers the corrected full-length body during both fast passes and slow windup.

`PhysicsTurn2D` preserves angular velocity, limits its change per tick and brakes near the target heading. Keep `Heading` and `AngularVelocity` in authoritative snapshots when they drive movement. Frost Biting Giant Worm uses a speed-dependent turning target and bounded longitudinal acceleration to turn the actual velocity vector, including while following desired curves.

`PhysicsPath2D.GetSerpentinePosition` overlays an S bend and arch with zero added endpoint displacement/velocity. `PhysicsChainLink2D.Solve` projects a preferred segment point to a fixed-length link and limits its bend relative to the parent. The worm combines these with a traveling tail wave and damped angular recoil; the resulting articulated pose is used by both rendering and entity collision.
