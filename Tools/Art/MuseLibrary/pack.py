"""Pack the artist's individual Muse Library PNGs into tModLoader's textures."""
import argparse
import json
import os
import sys
import tempfile
from pathlib import Path

try:
    from PIL import Image, ImageChops
except ModuleNotFoundError as error:
    if error.name != "PIL":
        raise
    raise SystemExit("Pillow is required. Install it with: python -m pip install Pillow")


KIT = Path(__file__).resolve().parent


def default_output(kit):
    for parent in kit.parents:
        if (parent / "Luxcinder.csproj").is_file():
            return parent / "Content/World/MuseLibrary"
    return kit / "游戏贴图"


def refresh_index(kit):
    """Keep the local HTML browsable under file://, including when shared as a ZIP."""
    with (kit / "layout.json").open(encoding="utf-8") as file:
        layout = json.load(file)
    rows = [[part["file"], target, *part["size"], *part["at"], part.get("op", "over")]
            for target, spec in layout.items() for part in spec["parts"]]
    data = json.dumps(rows, ensure_ascii=False, separators=(",", ":")).replace("<", "\\u003c")
    path = kit / "素材索引.html"
    page = path.read_text(encoding="utf-8")
    marker = '<script type="application/json" id="assets">'
    start = page.index(marker) + len(marker)
    end = page.index("</script>", start)
    if page[start:end] != data:
        path.write_text(page[:start] + data + page[end:], encoding="utf-8")


def paste_tiles(atlas, sprite, at):
    """Terraria stores each 16-pixel tile on an 18-pixel stride."""
    x, y = at
    w, h = sprite.size
    if w % 16 or h % 16:
        raise ValueError(f"Invalid tile sprite size {w}x{h}")
    if x + w // 16 * 18 - 2 > atlas.width or y + h // 16 * 18 - 2 > atlas.height:
        raise ValueError(f"Tile sprite at {at} exceeds atlas bounds")
    for sy in range(0, h, 16):
        for sx in range(0, w, 16):
            tile = sprite.crop((sx, sy, sx + 16, sy + 16))
            atlas.paste(tile, (x + sx // 16 * 18, y + sy // 16 * 18))


def compose(spec, art, previous):
    size = tuple(spec["size"])
    canvas = Image.new("RGBA", size)
    view = None
    if "view" in spec:
        ref = spec["view"]
        view = previous[ref["texture"]].crop(ref["box"]).resize(size, Image.Resampling.NEAREST)
        if ref.get("background"):
            canvas.paste(view)

    for entry in spec["parts"]:
        path = art / entry["file"]
        with Image.open(path) as image:
            source = image.convert("RGBA")
        if list(source.size) != entry["size"]:
            raise ValueError(f"{path}: expected {entry['size']}, got {list(source.size)}")
        x, y = entry["at"]
        if x < 0 or y < 0 or x + source.width > size[0] or y + source.height > size[1]:
            raise ValueError(f"{path}: placement outside {size}")
        op = entry.get("op", "over")
        if op == "tiles":
            paste_tiles(canvas, source, (x, y))
        elif op == "copy":
            canvas.paste(source, (x, y))
        elif op == "over":
            canvas.alpha_composite(source, (x, y))
        elif op == "window":
            if view is None:
                raise ValueError(f"{path}: missing exterior view")
            exterior = view.crop((x, y, x + source.width, y + source.height))
            canvas.paste(exterior, (x, y), source.getchannel("A"))
        elif op == "add":
            area = canvas.crop((x, y, x + source.width, y + source.height))
            bright = ImageChops.add(area.convert("RGB"), source.convert("RGB"))
            bright.putalpha(area.getchannel("A"))
            canvas.paste(bright, (x, y), source.getchannel("A"))
        else:
            raise ValueError(f"{path}: unknown layer operation {op}")
    return canvas


def pack(kit, output, check=False):
    with (kit / "layout.json").open(encoding="utf-8") as file:
        layout = json.load(file)
    art = kit / "原画"
    rendered = {}
    inputs = set()
    for name, spec in layout.items():
        rendered[name] = compose(spec, art, rendered)
        inputs.update(part["file"] for part in spec["parts"])

    changed = []
    for name, image in rendered.items():
        path = output / (name + ".png")
        if path.is_file():
            with Image.open(path) as current:
                if current.size == image.size and current.convert("RGBA").tobytes() == image.tobytes():
                    continue
        changed.append(name)
    if check:
        if changed:
            raise ValueError("Runtime textures differ: " + ", ".join(changed))
    elif changed:
        output.mkdir(parents=True, exist_ok=True)
        # Encode all changed files before replacing any runtime texture.
        with tempfile.TemporaryDirectory(dir=output) as temporary:
            for name in changed:
                image = rendered[name]
                if layout[name].get("opaque") and image.getchannel("A").getextrema() == (255, 255):
                    image = image.convert("RGB")
                image.save(Path(temporary) / (name + ".png"))
            for name in changed:
                filename = name + ".png"
                os.replace(Path(temporary) / filename, output / filename)
    return len(inputs), len(rendered), changed


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument("--check", action="store_true", help="verify all decoded RGBA pixels without writing")
    mode.add_argument("--index", action="store_true", help="refresh the local browser index after editing layout.json")
    parser.add_argument("--output", type=Path, default=default_output(KIT), help="write or check a different output folder")
    args = parser.parse_args()
    try:
        if args.index:
            refresh_index(KIT)
            print("Updated the local artwork index.")
            return 0
        inputs, textures, changed = pack(KIT, args.output, args.check)
    except (OSError, ValueError, KeyError) as error:
        print(error, file=sys.stderr)
        return 1
    status = "All pixels match." if args.check else "Already up to date."
    if changed:
        status = "Updated " + ", ".join(changed) + "."
    print(f"{inputs} source PNGs, {textures} runtime textures. {status}")
    print(args.output.resolve())
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
