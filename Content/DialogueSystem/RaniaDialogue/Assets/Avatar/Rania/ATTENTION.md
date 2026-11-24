# Dialogue gaze and attention

FacialAvatarAttention selects pointer targets and schedules idle looks. FacialAvatarGaze smooths movement and outputs source-grid pixels. FacialAvatarComposer retains the same eye-opening mask for every gaze source. Blink timing, eyebrow motion and expression textures remain independent.

## Priority and transitions

Automatic mode resolves the following presentation rules:

1. Inactive presentation (entry, focus loss or exit) stays neutral and clears the idle sequence.
2. Speaking or an expression with FocusGaze=true centers both eyes at their original neutral position. Speaking uses the existing IsTypingComplete rule, including individual glyph entrance completion; text pauses do not incorrectly start idle glances.
3. Track the pointer while it remains within the portrait bounds or the surrounding margin. The margin is 25% of the rendered portrait width. The gaze dead zone around the eyes keeps the target centered.
4. When the pointer leaves, return to center and wait for the idle delay. Then select a weighted direction, move there, fixate, return completely to center, and rest before selecting the next direction.

Rania's idle delay is 1.2 seconds. Moving takes 0.12 to 0.22 seconds, regular fixation takes 0.8 to 1.8 seconds, returning takes 0.28 to 0.36 seconds, and resting takes 2.2 to 4.8 seconds. A small proportion of shorter and longer holds adds variation. Speech returns gaze to center over 0.30 seconds. Pointer tracking uses a 0.18-second response time. Leaving the portrait zone returns gaze to center over 0.32 seconds.

Directions are Up, UpRight, Right, DownRight, Down, DownLeft, Left and UpLeft; Center is the neutral state. Weights favor horizontal looks slightly, and recent directions are downweighted. Amplitudes range from 55% to 100%, biased toward smaller looks with occasional larger transfers. Final targets are quantized before movement, exclude zero displacement, and obey each eye's configured limits. Diagonals use the common axis range so X/Y move together. Unsupported directions are filtered from selection.

Both axes and both eyes share a minimum-jerk progress during idle transfers and returns. At the configured endpoint the target is exact and remains still throughout fixation. Pointer tracking uses damped motion along both axes.

For larger idle looks, a 16% optional blink request can accompany the transfer. This request is consumed once, skips an already-running/paused/disabled blink, and does not queue a second blink or change the fixed gaze target. Closed lids continue to hide gaze normally.

Starting a new spoken line selects the neutral target immediately. When the line finishes, tracking resumes if the pointer is still near the portrait. Otherwise a new idle delay begins. Dragging the dialogue suspends pointer tracking.

## Configuration and expressions

Attention in FaceLayout.json configures idle and return timing, gaze amplitudes, blink coordination, and pointer smoothing. MouseDeadZone centers the target near the eyes. MouseDirectionHysteresisDegrees stabilizes the reported direction. The compositor clips the iris to each eye opening. Layouts with Attention disabled use legacy pointer behavior and MouseResponse.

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

Status includes mode, selected direction, normalized X/Y target, move duration/progress, remaining phase time, glance ID, and debug mode alongside blink state and eyebrow offset. Seed resets both local generators and centers gaze for repeatable combined previews. The gaze generator has a distinct state from the blink generator and does not consume Terraria gameplay RNG.

Changing JSON requires rebuilding/reloading the mod. Live inspection overrides do not persist in player configuration. Blink speed commands affect only blinking.
