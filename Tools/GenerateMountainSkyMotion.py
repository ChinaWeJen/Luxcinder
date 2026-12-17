"""Separate painted stars, gold filaments and the red sun from MenuBackground1.

Requires Pillow, NumPy and SciPy. Reference coordinates are in the 960×540
wallpaper space. The atlases store emission and the signed solar color change.
"""

from pathlib import Path

import numpy as np
from PIL import Image
from scipy import ndimage as ndi


MENU = Path(__file__).resolve().parents[1] / "Content" / "Menu"
MOTION = MENU / "WallpaperMotion"
SCALE = 2


def smooth(low, high, value):
    t = np.clip((value - low) / (high - low), 0, 1)
    return t * t * (3 - 2 * t)


def rgb_bytes(value):
    return np.rint(np.clip(value, 0, 255)).astype(np.uint8)


def save(name, value):
    Image.fromarray(rgb_bytes(value)).save(MOTION / name, optimize=True)


def sample(image, x, y):
    coordinates = np.broadcast_arrays(y * SCALE - 0.5, x * SCALE - 0.5)
    return np.stack([ndi.map_coordinates(channel, coordinates, order=1, mode="nearest")
                     for channel in np.moveaxis(image, -1, 0)], axis=-1)


def extract_stars(art, sky):
    field = art[:440]
    luma = field @ np.array([0.2126, 0.7152, 0.0722], dtype=np.float32)
    base = ndi.median_filter(luma, size=11)
    contrast = ndi.gaussian_filter(luma - base, 0.55)
    x, y = np.meshgrid((np.arange(field.shape[1]) + 0.5) / SCALE,
                       (np.arange(field.shape[0]) + 0.5) / SCALE)
    planet_clearance = np.hypot(x - 268, y - 91)
    sun_clearance = np.hypot(x - 481, y - 163)
    eligible = (sky[:440] > 0.99) & (planet_clearance > 51) & (sun_clearance > 103)
    eligible &= field[:, :, 0] < field[:, :, 2] * 1.22 + 12
    eligible &= (y > 2) & (y < 217) & (x > 2) & (x < 958)
    peaks = (contrast == ndi.maximum_filter(contrast, size=9)) & (contrast > 6) & eligible
    stars = np.zeros_like(field)
    rng = np.random.default_rng(7302)
    count = 0
    for cy, cx in np.argwhere(peaks):
        outer = contrast[cy - 4:cy + 5, cx - 4:cx + 5].copy()
        outer[2:7, 2:7] = 0
        if outer.max() > contrast[cy, cx] * 0.58:
            continue
        box = np.s_[cy - 2:cy + 3, cx - 2:cx + 3]
        # Use only light already present in the local footprint of each painted star.
        footprint = np.maximum(0, luma[box] - base[cy, cx] - 2.5) * eligible[box]
        cell = stars[box]
        weight = footprint > cell[:, :, 0]
        cell[weight] = np.stack([footprint, np.full_like(footprint, rng.integers(0, 256)),
                                 np.full_like(footprint, rng.integers(3, 10) * 25.5)], -1)[weight]
        count += 1

    # Preserve the original hand-selected stars and their phases where they overlap.
    original = np.asarray(Image.open(MOTION / "Stars.png").convert("RGB"))
    original_region = stars[:original.shape[0]]
    existing = original[:, :, 0] > 0
    original_region[existing] = original[existing]
    _, previous = ndi.label(original[:, :, 0] > 0)
    _, total = ndi.label(stars[:, :, 0] > 0)
    print(f"Painted star footprints: {total} (previous map: {previous}, detected peaks: {count})")
    save("MountainStarMotion.png", stars)


def extract_lights(art, sky):
    # Include padding on both maps so displaced light fades back into clear sky.
    width, height = 632, 292
    x, y = np.meshgrid((np.arange(width * SCALE) + 0.5) / SCALE,
                       (np.arange(height * SCALE) + 0.5) / SCALE)
    source = art[:height * SCALE, :width * SCALE]
    sky = sky[:height * SCALE, :width * SCALE]
    dx, dy = x - 481.0, y - 163.0
    radius = np.hypot(dx, dy)
    angle = np.arctan2(dy, dx)

    # Retouch the beam bed across its axis with nearby original sky color.
    axis = np.interp(x, [0, 55, 130, 228, 299, 345, 367, 400, 435, 460],
                     [-13, 7, 35, 77, 105, 125, 136, 152, 165, 174])
    half_width = np.interp(x, [0, 160, 235, 300, 345, 366, 401, 460], [17, 23, 24, 20, 23, 29, 21, 25])
    off_axis = y - axis
    upper = sample(art, x, axis - half_width - 4)
    lower = sample(art, x, axis + half_width + 5)
    blend = smooth(-half_width, half_width, off_axis)[:, :, None]
    gold_bed = upper * (1 - blend) + lower * blend

    # Continue the Sun's paint into the overlap from the same radii on the exposed side.
    opposite = np.maximum(0.04, np.minimum(0.82, np.abs(angle + np.pi) * 0.50 + 0.15))
    along_sun = (sample(art, 481 + radius * np.cos(opposite), 163 - radius * np.sin(opposite)) * 0.55
                 + sample(art, 481 + radius * np.cos(opposite + 0.32),
                          163 - radius * np.sin(opposite + 0.32)) * 0.45)
    use_sun = (smooth(362, 430, x) * (1 - smooth(74, 129, radius)))[:, :, None]
    gold_bed = gold_bed * (1 - use_sun) + along_sun * use_sun
    gold_bed = ndi.gaussian_filter(gold_bed, (2, 2, 0))
    gold_region = (1 - smooth(0.52, 1.10, np.abs(off_axis) / half_width))
    gold_region *= smooth(32, 40, np.hypot(x - 268, y - 91)) * (1 - smooth(454, 470, x))
    warm_light = source[:, :, 1] - gold_bed[:, :, 1]
    gold = np.maximum(0, source - gold_bed) * (gold_region * smooth(1, 10, warm_light) * sky)[:, :, None]
    without_gold = source - gold

    # Reconstruct the cool sky behind the Sun from its outer annulus. The residual
    # retains the painted disk, rim and corona including their original hue shifts.
    sky_radius = 128 + 10 * np.cos(angle + 1.0)
    sky_x = 481 + sky_radius * np.cos(angle)
    sky_y = 163 - sky_radius * (0.30 + 0.50 * np.abs(np.sin(angle)))
    night = ndi.gaussian_filter(sample(art, sky_x, sky_y), (5, 5, 0))
    sun_region = (1 - smooth(72, 137, radius)) * sky
    solar = (without_gold - night) * sun_region[:, :, None]
    save("MountainLightMotion.png", np.concatenate((gold, 128 + solar * 0.5), axis=0))


def main():
    def image(path, size):
        with Image.open(path) as source:
            return np.asarray(source.convert("RGB").resize(size, Image.Resampling.LANCZOS), dtype=np.float32)

    art = image(MENU / "MenuBackground1.png", (960 * SCALE, 540 * SCALE))
    with Image.open(MOTION / "MountainLayerMask.png") as masks:
        half = masks.height // 2
        foreground = masks.crop((0, 0, masks.width, half))
        land = masks.crop((0, half, masks.width, masks.height))
        coverage = np.asarray(foreground, dtype=np.float32).sum(axis=2)
        coverage += np.asarray(land, dtype=np.float32)[:, :, :2].sum(axis=2)
        sky = Image.fromarray(rgb_bytes(255 - coverage)).resize((960 * SCALE, 540 * SCALE), Image.Resampling.BILINEAR)
    sky = np.asarray(sky, dtype=np.float32) / 255
    extract_stars(art, sky)
    extract_lights(art, sky)


if __name__ == "__main__":
    main()
