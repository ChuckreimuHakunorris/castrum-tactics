"""Derive terrain edge profiles and pack unrotated overflow surface artwork."""

import argparse
import hashlib
from pathlib import Path

import numpy as np
from PIL import Image

BOARD = Path(__file__).resolve().parents[2] / "Assets/Sprites/Board"
SOURCES = {
    "grass": ((1254, 1254), "96903adad48dda1f744a7bedbfa6d58e1ad02808700eb74d8aad58c55f8ecc9a"),
    "snow": ((1774, 887), "883879eeb45d2317703e7bf20cb2a52d795a48d535bd756aa9d5cd9674931d3c"),
}
BASES = ("grass_base_01", "grass_base_02", "grass_base_03", "grass_base_04", "snow_base_01", "snow_base_02")
OBJECTS = ("forest-single", "forest-cluster", "bush-plain", "bush-berries", "house-plain", "town-plain", "ruin-plain")


def profile(image, family):
    pixels = np.asarray(image.convert("RGB"), dtype=np.int16)
    if family == "snow":
        segmented = (pixels[:, :, 2] > 145) & (pixels[:, :, 2] > pixels[:, :, 1] + 8)
        edge = segmented.shape[1] - np.argmax(~segmented[:, ::-1], axis=1)
    else:
        segmented = pixels[:, :, 1] > pixels[:, :, 0] + 12
        edge = np.argmax(~segmented, axis=1)
    if np.min(edge) < 0.2 * image.width or np.max(edge) > 0.8 * image.width:
        raise ValueError(f"{family}: contour escaped the reference transition band")
    # Normalize both silhouettes without rotating the artwork that will fill them.
    low, high = np.percentile(edge, (2, 98))
    values = np.clip((edge - low) / (high - low), 0, 1)
    if family == "snow":
        values = 1 - values
    result = Image.fromarray(np.rint(values * 255).astype(np.uint8)[:, None]).resize((1, 256), Image.Resampling.LANCZOS)
    line = np.asarray(result).ravel().copy()
    # Equal endpoints and a short cosine feather keep repeated profile samples continuous.
    join = (int(line[0]) + int(line[-1])) / 2
    for i, weight in enumerate((1 + np.cos(np.linspace(0, np.pi, 16))) / 2):
        for index in (i, -1 - i):
            line[index] = round(line[index] * (1 - weight) + join * weight)
    if line[0] != line[-1] or int(np.ptp(line)) < 100:
        raise ValueError(f"{family}: expected a connected, varied edge profile")
    return line


def foreground(path):
    pixels = np.asarray(Image.open(path).convert("RGB"), dtype=np.uint8)
    # These legacy objects share a baked floor gradient. The first column is its clean reference.
    floor = pixels[:, :1, :].astype(np.int16)
    distance = np.max(np.abs(pixels.astype(np.int16) - floor), axis=-1)
    alpha = np.rint(np.clip((distance - 2) / 8, 0, 1) * 255).astype(np.uint8)
    return np.dstack((pixels, alpha))


def prepare(directory):
    profiles = []
    for family, (size, digest) in SOURCES.items():
        path = directory / f"{family}_overflow.png"
        with Image.open(path) as image:
            if image.size != size or hashlib.sha256(path.read_bytes()).hexdigest() != digest:
                raise ValueError(f"{family}: approved overflow source differs")
            profiles.append(profile(image, family))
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
        "terrain-overflow-profiles": Image.fromarray(np.vstack(profiles)),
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
        else:
            image.save(args.output / filename, optimize=True)
        print(f"{filename}: {image.width} × {image.height}")


if __name__ == "__main__":
    main()
