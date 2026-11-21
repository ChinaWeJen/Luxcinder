# Rania facial avatar

Blink animation, editable poses and live inspection commands are documented in [BLINK.md](BLINK.md).
Dialogue focus, idle glances and pointer attention are documented in [ATTENTION.md](ATTENTION.md).

The facial avatar uses a 184×240 source canvas. Every supplied part follows a 2×2 source-pixel grid. `FaceLayout.json` owns part placement, eye crops, movement limits, and expression combinations. `RaniaAvatar01.png` in the parent folder is the full-image fallback and neutral-reference image.

## Replace a default part

- Replace `Rania_Eyebrow.png` (94×10) to change the default eyebrows.
- Replace `Rania_Mouth.png` (16×6) to change the default mouth.
- Preserve the transparent canvas and the position of the artwork within it. If a replacement needs a different canvas, update its `X` and `Y` in `FaceLayout.json` too.
- Rebuild and reload the mod after changing textures or JSON. The renderer caches source pixels and does not reread them every frame.

Both eyes remain in their existing paired textures. `WhiteSource` and `IrisSource` split them internally into separate eye regions. Only the alpha silhouette of the authored eye-white cutout defines the visible opening. The iris is always clipped to that fixed opening, including the neutral pose; iris pixels must never expand it or cause extra white fill. Eyelashes and the foreground detail are drawn above it.

## Add an expression

For example, add an eyebrow texture named `Rania_Eyebrow_Angry.png` and a mouth texture named `Rania_Mouth_Open.png`. Add these entries to the existing dictionaries in `FaceLayout.json`:

```json
"Eyebrows": {
  "Default": { "Texture": "Rania_Eyebrow", "X": 56, "Y": 88 },
  "Angry": { "Texture": "Rania_Eyebrow_Angry", "X": 56, "Y": 88 }
},
"Mouths": {
  "Default": { "Texture": "Rania_Mouth", "X": 100, "Y": 144 },
  "Open": { "Texture": "Rania_Mouth_Open", "X": 100, "Y": 144 }
},
"Expressions": {
  "Default": { "Eyebrow": "Default", "Mouth": "Default" },
  "Angry": { "Eyebrow": "Angry", "Mouth": "Open" }
}
```

Then select that combination in a `.luxscript2` paragraph:

```text
avatar Face.Angry
say
  zh: 你在做什么！
  en: What are you doing!
```

`avatar Face.Default`, `avatar FullBody`, and `avatar Stranger` select the default combination. Unknown `Face.*` expressions fall back to `Default`. Other avatar keys keep the existing full-image expression behavior.

## Gaze behavior

The UI supplies mouse coordinates only while the pointer is inside the visible dialogue panel and the entry animation has finished. Transparent corners, the nameplate, portrait, and option buttons do not enable tracking. With Attention enabled, speaking takes priority and centers the gaze. After text and glyph animation finish, a neutral delay precedes one weighted eight-way fixation, followed by a complete return and rest. Cursor attention also selects a locked eight-way target, with a dead zone and angular hysteresis; a stationary pointer does not block idle behavior forever. Losing focus or closing dialogue returns gaze to neutral.

Each eye has its own center and horizontal/vertical limits. Motion follows faster than it returns, uses real elapsed time, and snaps its output to `PixelStep` with hysteresis. The entire avatar is composed at source resolution before it receives the common UI transform. Text animation speed and dialogue completion are independent of eye motion.

The default base and eyebrow were repaired against the reference image during assembly. `Rania_Foreground.png` preserves the small foreground hair detail. Reference tests preserve every RGBA pixel except the explicit right-inner-eye contour correction, where the supplied iris extended beyond the eye-white cutout. Boundary tests independently compare both masks with the authored alpha and check the inner corner at every extreme gaze position.
