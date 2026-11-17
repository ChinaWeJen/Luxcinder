# Arrival pose slots

The arrival works with the existing `Rania.png` first frame. These eight optional
PNG files replace individual recovery poses when supplied:

| File | Pose | Playback |
| --- | --- | --- |
| `00_Lying.png` | Lying horizontally, head to the left | Impact, pause, first part of recovery |
| `01_Brace.png` | Hand braced against the ground | Recovery |
| `02_LiftTorso.png` | Torso raised | Recovery |
| `03_Kneel.png` | Half kneeling | Recovery |
| `04_Crouch.png` | Preparing to stand | Recovery |
| `05_Stand.png` | Standing up | Recovery |
| `06_Settle.png` | Nearly upright | End of recovery |
| `07_Idle.png` | Standing steadily | Final short hold |

## Art requirements

- Each file is one transparent PNG, not a sprite sheet. Match the character's
  current in-world pixel size; the existing standing frame is 64 x 66 pixels.
- Draw the posture directly, with the ground along the bottom. Custom poses are
  drawn without rotation. Transparent margins are automatically trimmed for
  alignment; avoid disconnected pixels below the feet or body.
- Keep the body's horizontal center consistent between frames. The visible
  bottom is anchored to the NPC's ground contact; the gameplay hitbox stays upright.
- Files may be added individually. A missing slot falls back to the original
  standing sprite rotated to the current recovery angle. A complete sequence
  gives the smoothest result.
- Add files using these exact names, then rebuild/reload the mod. No code changes
  are needed. No blank PNGs are required for unused slots.

## Timing and implementation

`Systems/RaniaArrivalTimeline.cs` defines an 8-tick impact, 42-tick lying pause,
108-tick recovery and 18-tick standing hold (60 ticks per second). Flight ends on
server-confirmed ground contact, with a 210-tick timeout. A timeout restores
ordinary falling without playing a fake ground impact.

`Rania.Arrival.cs` owns movement and synchronized phases.
`Rania.ArrivalDrawing.cs` loads the optional files and draws the fallback.
The camera follows the NPC after launch and returns after recovery.
