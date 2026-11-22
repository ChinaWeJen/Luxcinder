"""Validate unchanged 2x limb sources and regenerate only the derived 2x body (Pillow required)."""
from pathlib import Path

from PIL import Image

ART = Path(__file__).resolve().parents[2] / "Content/NPCs/Bosses/FleshSacrificedFang"


def validate_limbs():
    for name in ("Spider appendage segments1", "Spider appendage segments12", "Spider appendage segments3", "SpiderHead", "SpiderThorax", "SpiderAbdomen"):
        image = Image.open(ART / "Limbs" / (name + ".png")).convert("RGBA")
        assert image.width % 2 == 0 and image.height % 2 == 0, name + ": odd 2x canvas"
        pixels = image.load()
        for y in range(0, image.height, 2):
            for x in range(0, image.width, 2):
                pixel = pixels[x, y]
                assert all(pixels[x + dx, y + dy] == pixel for dx in (0, 1) for dy in (0, 1)), name + ": nonuniform 2x block"
                assert pixel[3] in (0, 255), name + ": filtered alpha edge"
        print("PASS original 2x limb:", name, image.size)


if __name__ == "__main__":
    validate_limbs()
    body = Image.open(ART / "FleshSacrificedFang.png").convert("RGBA")
    target = ART / "FleshSacrificedFang_Body2x.png"
    enlarged = body.resize((body.width * 2, body.height * 2), Image.Resampling.NEAREST)
    enlarged.save(target)
    print("Generated derived body:", target.name, enlarged.size)
