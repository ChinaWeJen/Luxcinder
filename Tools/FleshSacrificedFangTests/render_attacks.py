"""Render captured real PreDraw commands; geometry, ordering, projection and tint all come from C#."""
import json
import math
from pathlib import Path
import sys
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parents[2]
BG = (34, 36, 44, 255)
TEXTURES = {}
FONT = ImageFont.truetype("C:/Windows/Fonts/consola.ttf", 18)
SMALL = ImageFont.truetype("C:/Windows/Fonts/consola.ttf", 14)


def sprite(command):
    name = command["texture"]
    if name == "MagicPixel":
        tex = Image.new("RGBA", (1, 1), "white")
    else:
        if name not in TEXTURES:
            TEXTURES[name] = Image.open(ROOT / (name.removeprefix("Luxcinder/") + ".png")).convert("RGBA")
        tex = TEXTURES[name]
    if command["source"] and name != "MagicPixel":
        x, y, w, h = command["source"]
        tex = tex.crop((x, y, x + w, y + h))
    r, g, b, alpha = command["color"]
    if alpha == 0:
        return None
    # SpriteBatch colors are premultiplied; Pillow expects straight RGB plus alpha.
    factors = [min(1.0, channel / alpha) for channel in (r, g, b)] + [alpha / 255]
    channels = tex.split()
    return Image.merge("RGBA", tuple(ch.point([round(value * factor) for value in range(256)]) for ch, factor in zip(channels, factors)))


def render(frame, following=True, factor=1.0, size=(900, 900)):
    canvas = Image.new("RGBA", size, BG)
    reference = frame["center"] if following else frame["anchor"]
    screen_center = (size[0] / 2, size[1] / 2 if following else 330)

    def point(world):
        return tuple(screen_center[i] + (world[i] - reference[i]) * factor for i in (0, 1))

    grid = ImageDraw.Draw(canvas)
    for axis in (0, 1):
        offset = int(screen_center[axis] - reference[axis] * factor) % 64
        for distance in range(offset, size[axis], 64):
            line = (distance, 0, distance, size[1]) if axis == 0 else (0, distance, size[0], distance)
            grid.line(line, fill=(43, 45, 54))
    for command in frame["commands"]:
        tex = sprite(command)
        if tex is None:
            continue
        px, py = point(command["position"])
        ox, oy = command["origin"]
        sx, sy = (s * factor for s in command["scale"])
        c, s = math.cos(command["rotation"]), math.sin(command["rotation"])
        corners = [(px + c * (x - ox) * sx - s * (y - oy) * sy,
                    py + s * (x - ox) * sx + c * (y - oy) * sy) for x, y in ((0, 0), (tex.width, 0), (0, tex.height), tex.size)]
        left, top = (math.floor(min(p[i] for p in corners)) - 1 for i in (0, 1))
        right, bottom = (math.ceil(max(p[i] for p in corners)) + 1 for i in (0, 1))
        if right <= 0 or bottom <= 0 or left >= size[0] or top >= size[1]:
            continue
        left, top = max(0, left), max(0, top)
        right, bottom = min(size[0], right), min(size[1], bottom)
        sign = -1 if command["flip"] else 1
        a, b, d, e = sign * c / sx, sign * s / sx, -s / sy, c / sy
        source_x = tex.width - ox if command["flip"] else ox
        affine = (a, b, source_x + a * (left - px) + b * (top - py),
                  d, e, oy + d * (left - px) + e * (top - py))
        transformed = tex.transform((right - left, bottom - top), Image.Transform.AFFINE, affine, Image.Resampling.NEAREST)
        canvas.alpha_composite(transformed, (left, top))
    draw = ImageDraw.Draw(canvas)
    target = point(frame["target"])
    angle = frame.get("victimRotation", 0)
    c, s = math.cos(angle), math.sin(angle)
    victim = [(target[0] + (x * c - y * s) * factor, target[1] + (x * s + y * c) * factor)
              for x, y in ((-10, -20), (10, -20), (10, 20), (-10, 20))]
    draw.polygon(victim, outline=(255, 190, 100) if frame.get("held") else (130, 210, 250), width=2)
    compact = size[0] <= 320
    title = f'{frame["kind"]} / {frame["phase"]} {frame["timer"]}t'
    draw.text((12 if compact else 18, 16), title if compact else title + f' / {frame["tick"] / 60:.2f}s', font=SMALL if compact else FONT, fill="white")
    caption = f'{frame["tick"] / 60:.2f}s / offline AI + PreDraw' if compact else "Actual NPC AI + captured PreDraw / offline preview"
    draw.text((12 if compact else 18, 38 if compact else 42), caption, font=SMALL, fill=(180, 185, 198))
    return canvas.convert("RGB")


def main():
    frames = json.loads(Path(sys.argv[1]).read_text(encoding="utf-8-sig"))
    output = Path(sys.argv[2])
    output.mkdir(parents=True, exist_ok=True)
    board = Image.new("RGB", (1920, 2260), BG[:3])
    draw = ImageDraw.Draw(board)
    draw.text((18, 14), "FLESH SACRIFICED FANG / pincer control and five connected attacks / actual draw-command capture", font=FONT, fill="white")
    for row, kind in enumerate(("Grab", "Kick", "SideKick", "Pounce", "Dash")):
        sequence = [f for f in frames if f["kind"] == kind]
        phase_targets = [("Windup", 1), ("Windup", 30 if kind == "Pounce" else 14),
                         ("Airborne" if kind == "Pounce" else "Dash", 18 if kind == "Pounce" else 6),
                         ("Slide", 0), ("Slide", 10), ("Recovery", 1)]
        if kind == "Grab":
            phase_targets = [("Windup", 1), ("Windup", 12), ("GrabHold", 2), ("GrabHold", 18), ("GrabHold", 36), ("Dash", 4)]
        elif kind in ("Kick", "SideKick"):
            phase_targets = [("Windup", 1), ("Windup", 12), ("KickStrike", 2), ("KickStrike", 5), ("Replant", 12), ("Recovery", 1)]
        for column, (phase, timer) in enumerate(phase_targets):
            selected = min((f for f in sequence if f["phase"] == phase), key=lambda f: abs(f["timer"] - timer))
            image = render(selected, factor=0.5, size=(320, 430))
            board.paste(image, (column * 320, 60 + row * 440))
        animation = [render(f, following=False, size=(900, 1500)).quantize(colors=128, dither=Image.Dither.NONE) for f in sequence]
        durations = [40 if i % 3 == 2 else 30 for i in range(len(animation))]
        animation[0].save(output / f"fang-{kind.lower()}.gif", save_all=True, append_images=animation[1:], duration=durations, loop=0, disposal=2)
        apex_phase = "Airborne" if kind == "Pounce" else "GrabHold" if kind == "Grab" else "KickStrike" if kind in ("Kick", "SideKick") else "Dash"
        apex = min((f for f in sequence if f["phase"] == apex_phase), key=lambda f: abs(f["timer"] - (18 if kind == "Pounce" else 6)))
        render(apex).save(output / f"fang-{kind.lower()}-detail.png")
    board.save(output / "fang-attack-poses.png")
    print(f"Rendered {len(frames)} actual draw frames to {output}")


if __name__ == "__main__":
    main()
