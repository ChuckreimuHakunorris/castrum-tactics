"""Extract painted dry-ground borders and verify their modular production atlases."""

import argparse
import hashlib
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw

BOARD = Path(__file__).resolve().parents[2] / "Assets/Sprites/Board"
SOURCES = {
    "grass": ((1254, 1254), "96903adad48dda1f744a7bedbfa6d58e1ad02808700eb74d8aad58c55f8ecc9a"),
    "snow": ((1774, 887), "883879eeb45d2317703e7bf20cb2a52d795a48d535bd756aa9d5cd9674931d3c"),
}
BASES = ("grass_base_01", "grass_base_02", "grass_base_03", "grass_base_04", "snow_base_01", "snow_base_02")
OBJECTS = ("forest-single", "forest-cluster", "bush-plain", "bush-berries", "house-plain", "town-plain", "ruin-plain")
ALONG, ACROSS, PAD, COLUMNS = 128, 64, 1, 8
EXTENT = 0.28
# Each entry gives the source row range and directional shear in source pixels, in N/E/S/W order.
GRASS_SIDE = ((0, 1253, 0), (89, 762, 0), (391, 1086, 0), (581, 1232, 0))
SNOW_SIDE = ((0, 886, 0), (112, 658, 0), (257, 832, 0), (34, 544, 0))
SCANS = {
    "grass": (
        ((72, 719, 75), (388, 1031, 70), (523, 1158, 82), (194, 827, 56)),
        GRASS_SIDE,
        ((252, 893, -68), (526, 1218, -84), (100, 724, -60), (415, 1055, -78)),
        GRASS_SIDE,
    ),
    "snow": (
        ((40, 515, 22), (108, 586, 17), (335, 806, 22), (435, 858, 14)),
        SNOW_SIDE,
        ((304, 787, -16), (19, 445, -19), (408, 865, -20), (152, 645, -25)),
        SNOW_SIDE,
    ),
}


def ramp(low, high, value):
    weight = np.clip((value - low) / (high - low), 0, 1)
    return weight * weight * (3 - 2 * weight)


def byte(values):
    return np.rint(values).clip(0, 255).astype(np.uint8)


def extract(image, family):
    rgb = np.asarray(image.convert("RGB"), dtype=np.float32)
    red, green, blue = np.moveaxis(rgb, -1, 0)
    rows = np.arange(image.height)[:, None]
    columns = np.arange(image.width)[None, :]
    if family == "snow":
        chroma = blue - green
        clean = np.maximum.accumulate(np.where(chroma < -156, columns, 0), axis=1)
        background = rgb[rows, np.maximum(clean - 8, 0)]
        lower = background[..., 2] - background[..., 1]
        alpha = (chroma - lower) / (23 - lower)
        opaque = (chroma >= 8) | (columns >= 892)
    else:
        chroma = green - red
        clean = np.minimum.accumulate(np.where(chroma < -34, columns, image.width - 1)[:, ::-1], axis=1)[:, ::-1]
        background = rgb[rows, np.minimum(clean + 12, image.width - 1)]
        lower = background[..., 1] - background[..., 0]
        alpha = (chroma - lower) / np.maximum(66 - lower, 40)
        opaque = (chroma >= 53) | (columns <= 480)

    # Keep disconnected snow paint and individual grass blades. Unmix the local receiving color before resampling.
    alpha = np.where(opaque, 1, np.clip((alpha - 0.035) / 0.89, 0, 1))
    isolated = (rgb - (1 - alpha[..., None]) * background) / np.maximum(alpha[..., None], 0.08)
    if family == "grass":
        # Match the approved grass palette while retaining local blade shading and color variation.
        isolated -= (12, 1, 12)
    return np.dstack((np.clip(isolated, 0, 255) * alpha[..., None], alpha * 255)).astype(np.float32)


def bilinear(image, x, y):
    x = np.broadcast_to(np.clip(x, 0, image.shape[1] - 1), y.shape)
    y = np.clip(y, 0, image.shape[0] - 1)
    left = x.astype(int)
    top = y.astype(int)
    right = np.minimum(left + 1, image.shape[1] - 1)
    bottom = np.minimum(top + 1, image.shape[0] - 1)
    u = (x - left)[..., None]
    v = (y - top)[..., None]
    return (image[top, left] * (1 - u) + image[top, right] * u) * (1 - v) + (
        image[bottom, left] * (1 - u) + image[bottom, right] * u) * v


def strip(paint, family, direction, variant):
    start, end, shear = SCANS[family][direction][variant]
    along = np.linspace(0, 1, ALONG * 4)[None, :]
    across = np.linspace(0, EXTENT, ACROSS * 4)[:, None]
    # The approved native directions are east for snow and west for grass.
    # North and south use independently selected paint with opposite tangential shears.
    y = start + (end - start) * along + shear * across / EXTENT
    x = 953 - 1240 * across if family == "snow" else 368 + 1550 * across
    result = bilinear(paint, x, y) * (1 - ramp(0.269, EXTENT, across))[..., None]
    # Resample each premultiplied plane as data to avoid multiplying alpha twice.
    return np.stack([
        np.asarray(Image.fromarray(byte(result[..., channel])).resize((ALONG, ACROSS), Image.Resampling.LANCZOS))
        for channel in range(4)
    ], axis=-1)


def lip_depth(component):
    alpha = component[..., 3].astype(float)
    column = np.arange(ALONG)
    outside = np.argmax(alpha < 128, axis=0)
    inside_alpha = alpha[outside - 1, column]
    outside_alpha = alpha[outside, column]
    return outside - 1 + (inside_alpha - 127.5) / np.maximum(inside_alpha - outside_alpha, 1)


def register_ends(component, shared, attachment):
    positions = np.arange(ACROSS)
    depths = lip_depth(component)
    result = component.astype(float)
    # Align the main lip before mixing RGBA. Cross-fading two displaced silhouettes leaves a seam-shaped prong.
    for i, weight in enumerate((1 + np.cos(np.linspace(0, np.pi, 16))) / 2):
        for column in (i, -1 - i):
            ratio = 1 + (depths[column] / attachment - 1) * weight
            for channel in range(4):
                result[:, column, channel] = np.interp(positions * ratio, positions, component[:, column, channel], right=0)
            shade_mix = 1 - ramp(0, 7, i)
            result[:, column, :] = result[:, column, :] * (1 - shade_mix) + shared * shade_mix
    return result


def strips(paint, family):
    native = 1 if family == "snow" else 3
    reference = strip(paint, family, native, 0)
    depths = lip_depth(reference)
    # Prefer a typical point of the original lip with clear space beyond it. Satellites remain within each scan.
    outside_lip = np.arange(ACROSS)[:, None] > depths[None, :] + 6
    disconnected = np.any(outside_lip & (reference[..., 3] > 45), axis=0)
    endpoint = int(np.argmin(np.abs(depths - np.median(depths)) + disconnected * ACROSS))
    shared = reference[:, endpoint, :].astype(float)
    components = []
    for direction in range(4):
        for variant in range(4):
            component = byte(register_ends(strip(paint, family, direction, variant), shared, depths[endpoint]))
            component[-1] = 0
            component[..., :3] = np.minimum(component[..., :3], component[..., 3, None])
            if not np.all(component[0, :, 3] == 255) or not np.any((component[..., 3] > 0) & (component[..., 3] < 255)):
                raise ValueError(f"{family}: expected an opaque attachment and a transparent painted edge")
            lip = lip_depth(component)
            if max(abs(lip[1] - lip[0]), abs(lip[-1] - lip[-2])) > 1:
                raise ValueError(f"{family}: a painted endpoint has a visible change of depth")
            components.append(component)
    reference = components[0][:, 0]
    for component in components:
        if not (np.array_equal(component[:, 0], reference) and np.array_equal(component[:, -1], reference)):
            raise ValueError(f"{family}: straight or corner endpoints disagree")
    if family == "snow":
        # The approved east strip has isolated paint fragments outside its connected lip.
        foreground = Image.fromarray(byte((components[native * 4][..., 3] >= 100) * 255))
        ImageDraw.floodfill(foreground, (0, 0), 128)
        if np.count_nonzero(np.asarray(foreground) == 255) < 12:
            raise ValueError("snow: detached paint was lost from the native direction")
    return components


def foreground(path):
    pixels = np.asarray(Image.open(path).convert("RGB"), dtype=np.uint8)
    # These legacy objects share a baked floor gradient. The first column is its clean reference.
    floor = pixels[:, :1, :].astype(np.int16)
    distance = np.max(np.abs(pixels.astype(np.int16) - floor), axis=-1)
    alpha = np.rint(np.clip((distance - 2) / 8, 0, 1) * 255).astype(np.uint8)
    return np.dstack((pixels, alpha))


def prepare(directory):
    atlas_rows = []
    for family, (size, digest) in SOURCES.items():
        path = directory / f"{family}_overflow.png"
        with Image.open(path) as image:
            if image.size != size or hashlib.sha256(path.read_bytes()).hexdigest() != digest:
                raise ValueError(f"{family}: approved overflow source differs")
            components = strips(extract(image, family), family)
            padded = [np.pad(c, ((PAD, PAD), (PAD, PAD), (0, 0)), mode="edge") for c in components]
            for start in range(0, len(padded), COLUMNS):
                atlas_rows.append(np.concatenate(padded[start:start + COLUMNS], axis=1))
    atlas = Image.new("RGB", (130 * len(BASES), 130))
    bases = []
    for offset, name in enumerate(BASES):
        with Image.open(BOARD / f"{name}.png") as source:
            pixels = np.asarray(source.convert("RGB"))
        if pixels.shape != (128, 128, 3):
            raise ValueError(f"{name}: expected a 128 × 128 surface")
        bases.append(pixels)
        atlas.paste(Image.fromarray(np.pad(pixels, ((1, 1), (1, 1), (0, 0)), mode="edge")), (offset * 130, 0))
    for family in (bases[:4], bases[4:]):
        for first in family:
            for second in family:
                if not np.array_equal(first[-1], second[0]) or not np.array_equal(first[:, -1], second[:, 0]):
                    raise ValueError("Overflow donor textures disagree at an attachment edge")
    objects = np.concatenate([foreground(BOARD / f"{name}.png") for name in OBJECTS], axis=1)
    return {
        "terrain-overflow-paint": Image.fromarray(np.concatenate(atlas_rows, axis=0)),
        "terrain-overflow-surfaces": atlas,
        "terrain-overflow-objects": Image.fromarray(objects),
    }


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("sources", type=Path)
    mode = parser.add_mutually_exclusive_group(required=True)
    mode.add_argument("--output", type=Path)
    mode.add_argument("--check", action="store_true")
    args = parser.parse_args()
    if args.output:
        args.output.mkdir(parents=True, exist_ok=True)
    for name, image in prepare(args.sources).items():
        filename = f"{name}.png"
        if args.check:
            with Image.open(BOARD / filename) as existing:
                if (existing.mode, existing.size, existing.tobytes()) != (image.mode, image.size, image.tobytes()):
                    raise ValueError(f"{filename}: production image differs")
            settings = (BOARD / f"{filename}.import").read_text().splitlines()
            if "compress/mode=0" not in settings or "mipmaps/generate=false" not in settings:
                raise ValueError(f"{filename}: expected a lossless import without mipmaps")
            if name == "terrain-overflow-paint" and (
                "process/fix_alpha_border=false" not in settings or "process/premult_alpha=false" not in settings
            ):
                raise ValueError(f"{filename}: Godot must preserve the premultiplied atlas bytes")
        else:
            image.save(args.output / filename, optimize=True)
        print(f"{filename}: {image.width} × {image.height}")


if __name__ == "__main__":
    main()
