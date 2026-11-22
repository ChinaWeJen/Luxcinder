"""Render exported runtime bindings and C# pose samples with Pillow. No source artwork is resampled on disk."""
import json
import math
from pathlib import Path
import sys

from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[2]
ART = ROOT / "Content/NPCs/Bosses/FleshSacrificedFang"
BACKGROUND = (55, 57, 69, 255)
TEXTURES = {}


def texture(name):
    if name not in TEXTURES:
        TEXTURES[name] = Image.open(ART / (name + ".png")).convert("RGBA")
    return TEXTURES[name]


def render(sample, size, center, art_scale=1.0, grid=False, skeleton=False):
    canvas = Image.new("RGBA", size, BACKGROUND)
    world_factor = art_scale / sample["scale"]
    if grid:
        draw = ImageDraw.Draw(canvas)
        spacing = 64
        offset = [int(center[i] - sample["center"][i] * world_factor) for i in (0, 1)]
        for x in range(offset[0] % spacing, size[0], spacing):
            draw.line((x, 0, x, size[1]), fill=(64, 66, 78))
        for y in range(offset[1] % spacing, size[1], spacing):
            draw.line((0, y, size[0], y), fill=(64, 66, 78))

    def screen(point):
        return tuple(center[i] + (point[i] - sample["center"][i]) * world_factor for i in (0, 1))

    def draw_sprite(name, point, origin, rotation, flip=False):
        tex = texture(name)
        position = screen(point)
        c, s = math.cos(rotation), math.sin(rotation)
        sign = -1 if flip else 1
        a, b, d, e = sign * c / art_scale, sign * s / art_scale, -s / art_scale, c / art_scale
        # XNA SpriteEffects flips UVs inside the texture rectangle. The supplied origin is in geometry coordinates.
        source_x = tex.width - origin[0] if flip else origin[0]
        inverse = (a, b, source_x - a * position[0] - b * position[1],
                   d, e, origin[1] - d * position[0] - e * position[1])
        canvas.alpha_composite(tex.transform(size, Image.Transform.AFFINE, inverse, Image.Resampling.NEAREST))

    for part in sample["drawOrder"]:
        if part["leg"] < 0:
            for body_part in sample.get("bodyParts", []):
                draw_sprite(body_part["texture"], body_part["position"], body_part["origin"], body_part["rotation"])
        else:
            skin = sample["legs"][part["leg"]]["segments"][part["segment"]]
            draw_sprite(skin["texture"], skin["position"], skin["origin"], skin["rotation"], skin["flip"])
    if skeleton:
        draw = ImageDraw.Draw(canvas)
        for leg in sample["legs"]:
            joints = [screen(p) for p in leg["joints"]]
            color = (244, 186, 87) if leg["stepping"] else (134, 171, 244) if leg["queued"] else (104, 227, 202)
            draw.line(joints, fill=color, width=2)
            for point in joints:
                draw.ellipse((point[0] - 3, point[1] - 3, point[0] + 3, point[1] + 3), fill=color)
    combat = sample.get("combat")
    if combat:
        draw = ImageDraw.Draw(canvas)
        if sample.get("target"):
            p = screen(sample["target"])
            draw.rectangle((p[0] - 5, p[1] - 10, p[0] + 5, p[1] + 10), outline=(130, 210, 250), width=2)
        if combat["phase"] == "Windup":
            direction = (-math.sin(combat["heading"]), math.cos(combat["heading"]))
            for offset in range(0, 360, 30):
                points = [screen([sample["center"][i] + direction[i] * (207 * sample["scale"] + end) for i in (0, 1)])
                          for end in (offset, offset + 18)]
                draw.line(points, fill=(255, 110, 80), width=2)
        draw.text((16, 38), f'{combat["phase"]} / contact damage {"ON" if combat["damage"] else "OFF"}', fill="white")
    return canvas.convert("RGB")


def hunting_preview(samples, output):
    frames = []
    for sample in samples:
        if not sample["name"].startswith("hunt-"):
            continue
        frame = render(sample, (900, 900), (450, 450), art_scale=sample["scale"], grid=True)
        draw = ImageDraw.Draw(frame)
        draw.text((16, 16), "Hunting / actual ModNPC AI / offline rendering / native pixel scale", fill="white")
        stage = sample["combat"]["huntStage"]
        distance = math.dist(sample["center"], sample["target"])
        draw.text((16, 58), f"{stage} / target distance {distance:.0f}px / camera follows thorax", fill="white")
        frames.append(frame.quantize(colors=256, dither=Image.Dither.NONE))
    if frames:
        frames[0].save(output / "FleshSacrificedFang-hunting.gif", save_all=True,
                       append_images=frames[1:], duration=[60 if i % 3 == 0 else 70 for i in range(len(frames))],
                       loop=0, disposal=2)


def reference_board(samples):
    """Place supplied pose references above three body-normalized C# poses; no timing correspondence is implied."""
    board = Image.new("RGB", (1260, 980), BACKGROUND[:3])
    draw = ImageDraw.Draw(board)
    draw.text((20, 16), "Supplied 3D pose references (top) / derived eight-leg C# poses (bottom)", fill="white")
    selected = [samples[0], next(s for s in samples if s["name"] == "crawl-120"),
                next(s for s in samples if s["name"] == "crawl-950")]
    titles = ("Rest fan", "Forward wave", "Turning wave")
    colors = ((228, 102, 86), (80, 171, 180), (228, 102, 86), (80, 171, 180))
    for column, sample in enumerate(selected):
        x = column * 420
        ref = Image.open(Path(__file__).parent / "References8Legs" / f"Reference{column + 1}.png").convert("RGB")
        ref.thumbnail((390, 325), Image.Resampling.NEAREST)
        board.paste(ref, (x + (420 - ref.width) // 2, 52))
        draw.text((x + 16, 400), titles[column] + " / head faces down", fill="white")
        center = (x + 210, 690)
        factor = 0.55 / sample["scale"]
        c, s = math.cos(sample["rotation"]), math.sin(sample["rotation"])
        for leg in sample["legs"]:
            points = []
            for p in leg["joints"]:
                dx, dy = p[0] - sample["center"][0], p[1] - sample["center"][1]
                points.append((center[0] + (dx * c + dy * s) * factor,
                               center[1] + (-dx * s + dy * c) * factor))
            color = colors[leg["pair"]]
            draw.line(points, fill=color, width=3)
            for point in points[:-1]:
                draw.ellipse((point[0] - 2, point[1] - 2, point[0] + 2, point[1] + 2), fill=color)
            tip = points[-1]
            marker = (246, 196, 94) if leg["stepping"] else (218, 229, 231)
            draw.ellipse((tip[0] - 4, tip[1] - 4, tip[0] + 4, tip[1] + 4), outline=marker, width=2)
            draw.text((tip[0] + (7 if leg["right"] else -20), tip[1]), str(leg["pair"] + 1), fill=color)
        draw.line((center[0], 665, center[0], 725), fill=(135, 145, 160), width=2)
        draw.polygon(((center[0], 733), (center[0] - 4, 723), (center[0] + 4, 723)), fill=(135, 145, 160))
    draw.text((20, 945), "Numbering: 1=front, 4=rear. Gold tip markers indicate swing. Inputs are pose samples, not measured animation keyframes.", fill="white")
    return board


if __name__ == "__main__":
    samples = json.loads(Path(sys.argv[1]).read_text())
    output = Path(sys.argv[2])
    output.mkdir(parents=True, exist_ok=True)
    bind = samples[0]
    pose = render(bind, (1500, 1500), (750, 750), art_scale=2)
    ImageDraw.Draw(pose).text((24, 24), "Eight legs / 2x artwork / C# pose and occlusion / offline preview", fill="white")
    pose.save(output / "FleshSacrificedFang-eight-leg-preview.png")
    skeleton = render(bind, (1500, 1500), (750, 750), art_scale=2, skeleton=True)
    skeleton.save(output / "FleshSacrificedFang-eight-leg-skeleton.png")
    reference_board(samples).save(output / "FleshSacrificedFang-eight-leg-reference.png")
    frames = []
    for sample in samples:
        if not sample["name"].startswith("animation-"):
            continue
        frame = render(sample, (900, 900), (450, 450), art_scale=1, grid=True)
        ImageDraw.Draw(frame).text((16, 16), "Eight legs / staggered four-foot waves / C# simulation", fill="white")
        frames.append(frame.quantize(colors=256, dither=Image.Dither.NONE))
    if frames:
        frames[0].save(output / "FleshSacrificedFang-eight-leg-crawl.gif", save_all=True,
                       append_images=frames[1:], duration=67, loop=0, disposal=2)
    combat_frames = []
    for sample in samples:
        if not sample["name"].startswith("combat-"):
            continue
        frame = render(sample, (1000, 1000), (500, 430), art_scale=1, grid=True)
        ImageDraw.Draw(frame).text((16, 16), "Actual ModNPC melee cycle / offline rendering", fill="white")
        combat_frames.append(frame.quantize(colors=256, dither=Image.Dither.NONE))
    if combat_frames:
        combat_frames[0].save(output / "FleshSacrificedFang-melee-cycle.gif", save_all=True,
                              append_images=combat_frames[1:], duration=67, loop=0, disposal=2)
    hunting_preview(samples, output)
    print(f"Rendered bind pose, joint overlay and {len(frames)} animation frames to {output}")
