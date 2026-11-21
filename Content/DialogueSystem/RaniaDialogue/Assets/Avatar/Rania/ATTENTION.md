# Dialogue gaze and attention

FacialAvatarAttention chooses one eight-way target and schedules its move, fixation, return and rest. FacialAvatarGaze reaches that target with a finite shared easing curve and outputs source-grid pixels. FacialAvatarComposer retains the same eye-opening mask for every gaze source. Blink timing, eyebrow motion and expression textures remain independent.

## Priority and transitions

Automatic mode resolves the following presentation rules:

1. Inactive presentation (entry, focus loss or exit) stays neutral and clears the idle sequence.
2. Speaking or an expression with FocusGaze=true centers both eyes at their original neutral position. Speaking uses the existing IsTypingComplete rule, including individual glyph entrance completion; text pauses do not incorrectly start idle glances.
3. Recent cursor movement or entry into the actual opaque dialogue panel selects a direction. Transparent corners, portrait, nameplate and choices do not qualify. Targets lock until arrival; clear subsequent movement can select a new direction after that. An angular hysteresis band prevents boundary flicker. The cursor-interest timer expires even if the pointer remains inside.
4. After the idle delay, select one weighted direction, move there, fixate, return completely to center, then rest. Every cycle has exactly one noncentral target. The next direction is selected only after resting; there is no forced opposite-direction partner or ordered eight-way loop.

The default idle delay is 1.2 seconds. Moving takes 0.12 to 0.22 seconds, regular fixation takes 0.8 to 1.8 seconds, returning takes 0.16 to 0.26 seconds, and resting takes 2.2 to 4.8 seconds. A small proportion of shorter/longer holds adds variation. Focus takes 0.16 seconds; pointer targets take 0.18 seconds and retain 0.9 seconds of cursor interest.

Directions are Up, UpRight, Right, DownRight, Down, DownLeft, Left and UpLeft; Center is the neutral state. Weights favor horizontal looks slightly, and recent directions are downweighted. Amplitudes range from 55% to 100%, biased toward smaller looks with occasional larger transfers. Final targets are quantized before movement, exclude zero displacement, and obey each eye's configured limits. Diagonals use the common axis range, so the supplied two-pixel grid moves X/Y together instead of traversing a horizontal leg followed by a vertical leg. Unsupported directions are filtered from selection.

Both axes and both eyes share a minimum-jerk move progress. At the configured endpoint the target is exact and remains still throughout fixation. No overshoot, spring or continuous per-frame random jitter is applied. Speaking may interrupt a move; pointer changes wait until arrival.

For larger idle looks, a 16% optional blink request can accompany the transfer. This request is consumed once, skips an already-running/paused/disabled blink, and does not queue a second blink or change the fixed gaze target. Closed lids continue to hide gaze normally.

Starting a new spoken line interrupts any glance immediately at the target-selection layer; smoothing then returns the eyes to neutral. Idle is reset while speaking, so finishing a line always includes a new neutral delay. Pointer movement is detected from raw screen coordinates, preventing UI breathing or drag movement from simulating user activity.

## Configuration and expressions

Attention in FaceLayout.json contains Enabled, IdleDelaySeconds, MouseAttentionSeconds, look/rest/move/return duration ranges, FocusMoveSeconds, MouseMoveSeconds, amplitude range, DirectionWeights, RecentDirectionPenalty, ShortFixationChance, LongFixationChance, BlinkWithGlanceChance and BlinkGlanceMinimumAmount. MouseDeadZone and MouseDirectionHysteresisDegrees control pointer selection. Distances cannot bypass eye limits or enlarge the mask. MouseResponse remains only for legacy continuous-pointer behavior when Attention is disabled; active eight-way motion uses explicit durations.

Layouts without Attention keep the previous always-in-panel mouse tracking behavior. Rania explicitly enables the new rules in its layout. Enabled=false restores the previous priority.

Expressions can optionally set:

- FocusGaze=true: keep looking at the player even after the line finishes.
- AllowIdleGaze=false: disable automatic wandering for that expression while retaining eligible pointer interaction.

For example, add FocusGaze=true to an existing concentrated expression. These fields do not alter the chosen eyebrow, mouth, eye pose or blink profile.

## Development inspection

Use the existing /raniaface command while the layered portrait is active:

    /raniaface gaze auto
    /raniaface gaze focus
    /raniaface gaze idle
    /raniaface gaze left
    /raniaface gaze right
    /raniaface gaze up
    /raniaface gaze down
    /raniaface gaze upright
    /raniaface gaze upleft
    /raniaface gaze downright
    /raniaface gaze downleft
    /raniaface status
    /raniaface seed 17

Auto restores the normal priorities. Focus or any of the eight direction names holds that target; idle runs the normal single-target idle sequence even when text is speaking or the cursor is moving, for inspection only. Direction names also accept hyphens/underscores, such as up-left. Inactive presentation still prevents activity. Overrides are development-only and reset on the next dialogue session.

Status includes mode, selected direction, normalized X/Y target, move duration/progress, remaining phase time, glance ID, cursor-interest time and debug mode alongside blink state and eyebrow offset. Seed resets both local generators and centers gaze for repeatable combined previews. The gaze generator has a distinct state from the blink generator and does not consume Terraria gameplay RNG.

Changing JSON requires rebuilding/reloading the mod. Live inspection overrides do not persist in player configuration. Blink speed commands affect only blinking.
