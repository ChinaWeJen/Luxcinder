"""Bake portal surface data from the shipped tile atlas, without changing it.

Run: python Tools/Art/GeneratePortalSurface.py [--check]
Requires Pillow, NumPy and SciPy. Runtime uses only the generated PNGs.
Numeric maps have opaque alpha to survive tModLoader's premultiplied loader.
"""
from pathlib import Path
import argparse
import numpy as np
from PIL import Image, ImageDraw
from scipy.ndimage import distance_transform_edt, gaussian_filter
from scipy.interpolate import CubicSpline
from scipy.spatial import cKDTree

ROOT = Path(__file__).resolve().parents[2]
ART = ROOT / "Content/Tiles/Building/AncientDeepLightPortal"
DEST = ROOT / "Assets/Textures/Procedural"
ORIGIN = np.array([438, 55])
PADDING = np.array([160, 96])
SIZE = np.array([198, 282])
CANVAS = SIZE + PADDING * 2
COS_YAW = np.cos(np.deg2rad(28))  # The opening faces about 28 degrees to screen-left.


def rgba_data(rgb):
    a = np.full((*rgb.shape[:2], 1), 255, dtype=np.uint8)
    return Image.fromarray(np.concatenate([np.clip(np.rint(rgb), 0, 255).astype(np.uint8), a], axis=2))


def bake():
    atlas = Image.open(ART / "AncientDeepLightPortal.png").convert("RGBA")
    structure = Image.new("RGBA", (768, 400))
    for y in range(25):
        for x in range(48):
            structure.paste(atlas.crop((x * 18, y * 18, x * 18 + 16, y * 18 + 16)), (x * 16, y * 16))
    offset = ORIGIN - PADDING
    albedo = structure.crop((*offset, *(offset + CANVAS)))
    pixel = np.asarray(albedo).astype(np.float32) / 255
    solid = pixel[:, :, 3] > .5

    opening = Image.new("L", tuple(CANVAS))
    mask = Image.open(ART / "SpaceBasicGreenScreen.png").convert("RGBA").getchannel("A")
    assert mask.size == tuple(SIZE)
    opening.paste(mask, tuple(PADDING))
    inside = np.asarray(opening) > 127
    inner_distance = distance_transform_edt(~inside, sampling=(1, 1 / COS_YAW)) - distance_transform_edt(inside, sampling=(1, 1 / COS_YAW))

    # The outer stone envelope, independent of the vines and detached leaves.
    # Coordinates refer to the assembled 768x400 structure, before cropping.
    anchors = np.array([(420, 304), (406, 278), (407, 193), (395, 173),
        (397, 153), (409, 145), (420, 91), (415, 67), (450, 43),
        (469, 26), (494, 17), (507, 3), (524, 10), (540, 5),
        (554, 17), (575, 14), (608, 32), (622, 51), (643, 63),
        (652, 81), (650, 94), (657, 137), (658, 150), (674, 154),
        (676, 168), (661, 178), (666, 217), (666, 257), (654, 285), (642, 305)], dtype=float)
    arc = np.r_[0, np.cumsum(np.linalg.norm(np.diff(anchors, axis=0) / [COS_YAW, 1], axis=1))]
    sample_arc = np.linspace(0, arc[-1], int(arc[-1] * 3))
    path = CubicSpline(arc, anchors, bc_type="natural")(sample_arc) - offset
    yy, xx = np.mgrid[:CANVAS[1], :CANVAS[0]]
    distance, nearest = cKDTree(path / [COS_YAW, 1]).query(np.c_[xx.ravel() / COS_YAW, yy.ravel()])
    envelope = Image.new("L", tuple(CANVAS))
    ImageDraw.Draw(envelope).polygon([tuple(p) for p in path], fill=255)
    sign = np.where(np.asarray(envelope).ravel() > 0, -1, 1)
    outer_distance = (distance * sign).reshape(inside.shape)
    parameter = (sample_arc[nearest] / arc[-1]).reshape(inside.shape)
    boundary = rgba_data(np.stack([(.5 + inner_distance / 64) * 255,
        (.5 + outer_distance / 80) * 255, parameter * 255], axis=2))

    # Stone edges and mortar retain the hand-drawn relief; smoothing removes
    # single-pixel normal flips while preserving broad bevels and cracks.
    luminance = pixel[:, :, :3] @ np.array([.2126, .7152, .0722])
    bevel = np.minimum(distance_transform_edt(solid), 5)
    height = gaussian_filter(bevel * .75 + luminance * solid * 5, .8)
    dy, dx = np.gradient(height)
    nx, ny = -dx * COS_YAW * .8, -dy * .8
    length = np.sqrt(1 + nx * nx + ny * ny)
    surface = rgba_data(np.stack([(nx / length * .5 + .5) * 255,
        (ny / length * .5 + .5) * 255, np.clip(height / 7, 0, 1) * 255], axis=2))
    assert inner_distance[PADDING[1] + SIZE[1] // 2, PADDING[0] + SIZE[0] // 2] < -30
    assert not inside[0, 0]
    return {"PortalBoundaryField.png": boundary, "PortalSurfaceField.png": surface,
        "PortalArchitectureAlbedo.png": albedo}


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true")
    args = parser.parse_args()
    for name, image in bake().items():
        path = DEST / name
        if args.check:
            assert path.exists() and np.array_equal(np.asarray(image), np.asarray(Image.open(path))), f"Stale portal data: {path}"
        else:
            image.save(path, optimize=True)
        print(f"{'Checked' if args.check else 'Baked'} {name}: {image.size}")
