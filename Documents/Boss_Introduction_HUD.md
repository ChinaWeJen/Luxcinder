# Boss name entrance HUD

The entrance uses neutral black, pointed streams with a thin, irregular wake.
The right stream enters and doubles back; the left stream takes over and rises
into the upper-left name canopy. Dense, advected mist spreads over the title as
irregular glyph fragments coalesce into the name. The mist and accumulated veil
clear, leaving the name readable before a ragged fog front wipes it away.
The standard presentation lasts **4.2 seconds** and never changes encounter AI.

## Art and timing

The silhouette is a continuous swept surface, rather than an extrusion from a
path to the screen perimeter. A dense leading blade, an asymmetric delayed
follower, a relaxing wake and a separate reading canopy have different widths
and lifetimes. Both advancing wake fronts and offscreen ends taper to points.
Old wake cores lose density as they spread. The right wake recedes into thin
fibers as the left blade takes over, and diffuse edges taper before the ends of
their swept domains. Charcoal folds establish the large form, longitudinal
tears establish the intermediate scale, and sparse fibers supply the fine scale.
Highlights are restrained and broken, rather than a continuous glowing outline.

- Right intrusion and return: approximately 0.08–0.83 seconds.
- Left intrusion and canopy handoff: 0.72–1.42 seconds, with a quick upswing at 1.05–1.17 seconds.
- Mist spread: begins at 1.20 seconds.
- Turbulent glyph formation: 1.30–1.94 seconds, with the last strokes drawn in during the final 0.12 seconds.
- Title impact: the letters settle at 1.94 seconds. A highlight travels across their upper edges while a torn sheet of mist and stray strokes lift to the right through 2.16 seconds.
- Foreground mist dispersion: 1.94–2.40 seconds.
- Ordered veil dissolution: 1.94–2.94 seconds.
- Independent name hold, then spatial wipe: 3.40–4.08 seconds.
- Residual mist cleanup: finishes at 4.20 seconds.

The canopy retains its natural fog density across the glyphs. There is no
dedicated reading aperture, empty lane, or rectangular name card. A shared,
domain-warped field drives fog density, formation thresholds, small glyph
advection, and stroke residue. Broad folds, smaller rolls, and stretched shear
detail move at different rates. Irregular pieces of each actual glyph emerge
through the field, rather than a uniform alpha fade or a straight reveal cut.

The late wipe uses a frozen turbulence field and a monotone front, so cleared
letters cannot return as the mist moves. Advected glyph samples leave sparse
stroke residue at the wipe boundary. Full hold and complete wipe are explicit
endpoints for every encounter seed. Reduced flashes preserve all phases while
reducing the highlight, flying stroke residue, and turbulent motion.

Names reuse the existing high-resolution Orange font atlas, independently of
the dialogue font preference. The larger ink height gives the title more weight
without dilating the glyphs or adding a new font asset. The gray-white face uses
a thin contour and a short offset shadow. Title layout starts below
the vanilla buff rows. Soft screen-space player and boss bounds keep actors
readable near the screen edges; neither physics nor the camera is affected.

## Rendering and lifecycle

BossIntroGeometry builds immutable path domains when the viewport or title
layout changes. BossIntroRenderer uploads one vertex buffer per layout revision
and sends the timeline heads, actor bounds and presentation uniforms. Leading
blades, follower delay, width changes, tearing, material motion, mist spread,
glyph formation, spatial erasure and dissolution are shader operations.

VeilMap writes actual premultiplied material RGBA into a single target. Maximum
color/alpha union avoids dark self-overlap spokes where a wide domain turns.
Order and clearing remain per-domain calculations in the shader before union;
they are not quantized into packed color bytes. Composite combines this
material with the separately cached, full-resolution glyph mask. Low quality
halves the material target while preserving full-resolution name composition.
The existing 256×256 PortalVolumeNoise RGB lattice supplies smoothly interpolated
noise values; it carries no portal shape or animation. A local sampler guard
preserves texture and sampler slot 2 around both passes in addition to the
existing VfxDeviceState protection for the other touched device state.

Targets are prepared in Main.OnPreDraw before world rendering. Interface
composition never rebinds a target. Both passes restore graphics state using
VfxDeviceState, and explicitly select their vertex shader. A skipped prepare
invalidates the surface so a previous encounter frame cannot leak into the UI.

BossIntroRegistry discovers loaded Luxcinder boss primaries in PostSetupContent.
It excludes linked entities except the frost worm head and does not resolve
disabled NPC types. Aquarius completes name formation as its ascent ends. The
stone scorpion uses playback rate 1.08. Other profiles default to 1.0. Register a profile with
Register(npcType, new BossIntroProfile(...)) to customize a boss or opt an
external boss into the system.

BossIntroGlobalNPC allocates an encounter token on world authority. Extra AI
carries that token and elapsed ticks; snapshots never rewind an entrance.
Clients deduplicate relevant encounters and skip ended introductions on join.
A short queue retains actual encounter age instead of replaying old events.
The client config **Boss name entrances** enables the feature. The existing VFX
quality and reduced-flash settings apply.

## Development checks

Development builds expose local previews without spawning a boss:

```text
/luxintro
/luxintro AquariusMirus
/luxintro NightmaresNucleus 1.50
/luxintro NightmaresNucleus 1.66
/luxintro NightmaresNucleus 2.14
/luxintro NightmaresNucleus 3.74
/luxintro NightmaresNucleus 4.08
/luxintro stop
```

Optional seconds hold a frame. The command is excluded from production builds.
Rebuild Assets/Shaders/BossIntroVeil.xnb using Tools/fxc/rebuild-xnb.ps1
after changing the FX source; both files belong to the feature.

Run clock, geometry and real FNA/D3D11 rendering checks with:

```powershell
dotnet run --project Tools/BossIntroTests/BossIntroTests.csproj -p:TmlInstall="<tModLoader installation>" -- "<Luxcinder source>" "<tModLoader installation>" "<capture directory>" --sequence
```

The sequence contains 85 samples at 20 frames per second. Add
--backdrop "<clean game background PNG>" to generate bright/dark material
comparisons and another sequence over that static game background. The dark
comparison dims the same image; it is not a live night-time encounter. These
images use the real FNA effect, but do not reproduce the game's later UI layers.
Add --title "<name>" to check a different title length.

Checks cover monotone network age, immutable domains, prompt initial intrusion,
right wake clearance, spatial glyph formation, retained fog behind the name,
progressive erasure, seed-independent hold/wipe endpoints, ordered clearing,
final cleanup, Chinese glyph coverage, actor protection, reduced flashes, low
quality, target reuse and three texture/sampler slots. They do not establish visual quality,
multiplayer latency, encounter balance or in-game frame time; inspect the
rendered silhouettes, text and motion separately.

An opt-in integration probe uses -luxintroprobe. It also requires a
.boss-intro-probe marker in a separate -tmlsavedirectory, with complete local
save copies at Worlds/BossIntroProbe.wld and Players/BossIntroProbe.plr,
including their mod-data companions. It loads only those copies, captures a
clean background, twelve held phases and an automatic Aquarius encounter under
BossIntroCaptures, then exits. ThrottleWhenInactive must be disabled for
unattended execution. Never point it at a normal play directory. The probe is
excluded from production and inert without both explicit opt-ins. While enabled,
it overrides only Terraria's gameplay focus gate so that the isolated world can
advance without activating an OS window. The hook is removed on unload and is
never installed during ordinary play. Progress diagnostics report the actual
window activity state separately from the world simulation.
