# Aquarius Mirus: mechanism-first encounter

The encounter can be completed without weapon damage. Weapons retain five percent effectiveness as auxiliary damage, but cannot skip the mandatory sixty-percent and ten-percent seals.

## Small trials

- Guide: the circle, diamond, triangle and square remain bound to pillar slots. Three emitters aim at the player; a highlighted fourth pillar receives the ray. Stand beyond that receiver, let the aim lock, then dodge. The spectral guide ray passes through terrain to avoid an impossible receiver behind a ruin wall. Success removes ten percent maximum life, once per trial.
- Safety: two fence formations per cast. The server selects a reachable marker at least seventy-six pixels from both diagonals. Hold within thirty-six pixels of the marker for the last twenty-four frames of the round. Any living nearby player can satisfy it. Each solved round removes five percent maximum life. An invalid arena disables damage and grants no reward.
- Trident: bait the leading tip through the golden seal. The eighty-pixel acceptance radius is swept between frames. Success removes five percent maximum life and primes the next guide reward to fifteen percent. A successful strike skips the slam follow-up. A missed strike retains that follow-up. Return, projection and rift variants remain available in source but are not selected by the normal encounter.
- Side laser remains an occasional movement interlude, with no puzzle reward.

## Order and pacing

Before the trident: guide, safety, guide, side laser. After the trident: trident seal, guide, safety, guide, side laser, guide. Each completed attack has a two-second recovery. Missing/dead companions are replaced by guide trials.

At sixty percent the ruin cinematic plays once. The first main seal then demonstrates the fixed four-symbol route. The final ten-percent seal uses a five-step route. Main seals retain the twenty-percent maximum-life success reward; the last reward ends the encounter.

A main threshold is consumed only on success. Failure keeps it queued despite healing and retries after three seconds. The first wrong input resets that player's route; a second mistake or the fifteen-second input timeout starts the failure presentation. Any teammate completing the route solves the shared seal. Failure retains ten-percent boss healing, but player damage is now fifteen percent of that player's maximum life, clamped to fifteen through sixty. It no longer scales with boss difficulty or multiplayer health.

## Presentation and authority

All mechanism marks use AquariusPuzzle.fx: persistent shape identities, highlighted receiver, green safe-region marker, golden trident seal, and shell feedback. Beam rendering reuses AquariusPrismBeam. A localized HUD explains the active rule. Mouse dragging is reserved for main connection puzzles; it is never required while simultaneous attacks are active.

NPC extra AI carries trial identity, chosen targets, successful seals, guide geometry and safe-region positions. Guide projectiles carry the trial serial and receiver slot, so stale rays cannot award a new trial. All rewards, safe-region dwell checks and threshold consumption are server-authoritative.

## Verification

Run Tools/AquariusPuzzleTests/PuzzleTests.csproj with TmlInstall set to the installed tModLoader directory. Ritual, trident and laser rule regressions are in their existing Tools projects. Runtime probes and GPU snapshots used during development live in the task workspace rather than the shipped mod.
