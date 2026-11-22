"""Generate editable, grid-aligned starter blink poses from the supplied Rania eye art."""
from pathlib import Path
import math
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
ASSETS = ROOT / "Content/DialogueSystem/RaniaDialogue/Assets/Avatar/Rania"
CANVAS = (184, 240)
GRID = 2
PATCH = (50, 96, 156, 126)


def placed(name, position):
    out = Image.new("RGBA", CANVAS)
    out.alpha_composite(Image.open(ASSETS / name).convert("RGBA"), position)
    return out.resize((92, 120), Image.Resampling.NEAREST)


white = placed("Rania_EyeWhite.png", (60, 102))
lashes = placed("Rania_Eyelash.png", (50, 96))
black, blue, purple = (0, 0, 0, 255), (33, 72, 135, 255), (51, 53, 135, 255)


def save(image, filename):
    image.resize(CANVAS, Image.Resampling.NEAREST).crop(PATCH).save(ASSETS / filename)


for name, amount in (("Half", 0.45), ("Narrow", 0.78), ("Closed", 1.0)):
    mask = Image.new("RGBA", white.size)
    eyelash = lashes.copy()
    # The original brow, face and hair stay in their own independent layers.
    for bounds in ((30, 48, 49, 63), (62, 50, 73, 63)):
        for y in range(bounds[1], bounds[3]):
            for x in range(bounds[0], bounds[2]):
                if amount < 1 and y == 62:
                    continue
                eyelash.putpixel((x, y), (0, 0, 0, 0))
    for first, last, corner, depth, outer_left in ((30, 46, 56, 4, True), (62, 71, 57, 3, False)):
        for x in range(first, last + 1):
            rows = [y for y in range(48, 63) if white.getpixel((x, y))[3]]
            if not rows:
                continue
            t = (x - first) / (last - first)
            closed = round(corner + depth * math.sin(math.pi * t))
            cutoff = round(rows[0] + (closed - rows[0]) * amount)
            if amount < 1:
                for y in rows:
                    if y >= cutoff:
                        mask.putpixel((x, y), (255, 255, 255, 255))
            lid_y = closed if amount == 1 else cutoff - 1
            primary = blue if (x < first + 4 if outer_left else x > last - 3) else black
            eyelash.putpixel((x, lid_y), primary)
            if (outer_left and x < first + 2) or (not outer_left and x > last - 2):
                eyelash.putpixel((x, lid_y + 1), purple)
    save(mask, f"Rania_Blink{name}_Mask.png")
    save(eyelash, f"Rania_Blink{name}_Eyelash.png")

print("Generated Half, Narrow and Closed masks/lashes on the original 2x2 source-pixel grid.")
