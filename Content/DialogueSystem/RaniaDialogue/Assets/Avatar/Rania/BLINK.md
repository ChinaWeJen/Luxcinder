# Pixel-art blink animation

The blink system separates artwork, scheduling and diagnostics. It never squashes the portrait, changes eyebrow/mouth textures, consumes gameplay RNG, or changes dialogue/text playback speed.

## Artwork and compositing

The built-in Open pose preserves the normal eye-white cutouts and lashes. EyePoses in FaceLayout.json add named alternatives. Each pose contains:

- Mask: a positioned texture whose alpha restricts the visible eye-white and iris area. RGB is ignored. This mask is always intersected with the original eye-white alpha, so it cannot reopen the previous inner-corner leak.
- Eyelash: a positioned texture replacing the entire normal lash layer for that pose.
- EyebrowOffsetY: vertical movement of the selected eyebrow texture in source pixels. Positive values move down. The value must follow PixelStep and leave every eyebrow variant inside the portrait.

Default eyebrow motion follows the lid poses: Open=0, Half=2, Narrow=4 and Closed=6 source pixels, then reverses on reopening. This changes only the eyebrow position; replacement eyebrow textures retain their own anchors, and the normal background is restored behind them so no old eyebrow pixels remain.

Half, Narrow and Closed are supplied as six editable 106x30 PNGs at source position (50, 96). All artwork follows the original 2x2 source-pixel grid. Closed has an empty opening mask, so neither iris nor white can remain visible at any gaze offset.

The base is restored behind the closing lids; skin and hair are not stretched. White and iris use the same per-pose clip, then the selected lash layer, eyebrows, mouth and foreground are composed above them. Backgrounds and masks are cached once, and the GPU texture updates only when a quantized gaze offset, pose or expression changes.

The starter art can be regenerated with:

    python Tools/Art/GenerateRaniaBlinkAssets.py

This explicitly replaces the six generated starter PNGs. Preserve hand-painted variants under new names before regenerating.

## Timing and expression profiles

Blinks in FaceLayout.json maps profile names to timing definitions:

- Enabled controls automatic scheduling. Manual inspection remains available when disabled.
- MinimumIntervalSeconds and MaximumIntervalSeconds bound the randomized open interval after a sequence.
- DoubleBlinkChance and DoubleBlinkGapSeconds control occasional paired blinks.
- Frames is an ordered sequence of Pose and Seconds values. Poses can repeat; reopening is authored explicitly.

Default closes in 70ms, holds Closed for 60ms, and reopens over 115ms. Open intervals range from 2.8 to 5.8 seconds, with a 12% double-blink chance and a 140ms gap. Blink timing uses real elapsed seconds and remains independent of UI speed presets and text speed. A long stalled frame is capped to prevent replaying a burst of missed blinks.

Expressions can optionally specify EyePose, BlinkProfile and AllowBlink. For example:

    "Rest": {
      "Eyebrow": "Default",
      "Mouth": "Default",
      "EyePose": "Closed",
      "AllowBlink": false
    }

Select that expression with avatar Face.Rest after adding it to Expressions. Default values are EyePose=Open, BlinkProfile=Default and AllowBlink=true. Define additional named profiles to give expressions different timing or custom sequences, including asymmetric/winking poses.

Changing expression without changing its blink profile does not restart the open interval on every line. Automatic animation begins after portrait entry, freezes when unfocused/exiting, and resets when a dialogue session resets. Gaze continues beneath the eyelids; reopening reveals the current tracked gaze without changing its movement limits.

Layouts without EyePoses or Blinks remain compatible and keep their original open-eye rendering. Invalid pose/profile references and invalid durations fail at resource loading with the existing full-portrait fallback.

## Development commands

Open a dialogue using the layered Rania portrait, then enter these client chat commands:

    /raniaface status
    /raniaface once
    /raniaface double
    /raniaface pause
    /raniaface resume
    /raniaface step
    /raniaface pose Half
    /raniaface pose Closed
    /raniaface speed 0.25
    /raniaface seed 17
    /raniaface masks on
    /raniaface masks off

Step advances one sequence frame and pauses there. Pose holds any named eye pose. Resume clears a held pose and unpauses the clock; auto is an alias. Speed accepts 0.1 to 4 and affects only blinking. Seed resets the local generator and schedule for a reproducible replay. A zero seed is normalized to one.

Status reports the expression, effective pose, phase, frame index, remaining time, pause/speed state, RNG state, completed blink count, active mask texture and eyebrow offset. Masks displays the actual intersected opening in cyan. Diagnostics reset on the next dialogue session and do not modify saved configuration. This command is excluded from production builds.

Edit JSON/art, rebuild and reload the mod to persist changes. Live inspection commands require no rebuild.
