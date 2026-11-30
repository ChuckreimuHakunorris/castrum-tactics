"""Prepare the eight approved winter textures and verify the production pixels."""

import argparse
import hashlib
from pathlib import Path

import numpy as np
from PIL import Image

BOARD = Path(__file__).resolve().parents[2] / "Assets/Sprites/Board"
SIZE = 128
FEATHER = 6
LANCZOS = Image.Resampling.LANCZOS
SOURCES = {
    "snow_base_01": ((1254, 1254), "fa2239e7e28ae8df0002df9eb6f7664c3246627a6815fa96221f3806c33e1719"),
    "snow_base_02": ((1254, 1254), "f8fe6f7b176f9d4f1c1e2496362b583831a5b0980ff40de595923cd9ddb06b51"),
    "accent_snow_pebbles": ((1536, 1024), "62d0936e3e0a0db35014fed5138ec6493480f5e5b9a5eccf48b048bb253f1e9d"),
    "accent_dry_grass": ((1536, 1024), "0567ab358766358cb1c7cb5c3594370ef4cec8e84a20627279221da0ef5f2ad0"),
    "accent_ice": ((1254, 1254), "8f47f2194c63a5c6c7495feca0e5b356f929ebf185dfdb9609eb773155c5b60c"),
    "accent_snow_branch": ((1254, 1254), "1c6d436934de47103b3fd96a4e4415bbaea60aac310f5441b6c8d599d1900840"),
    "mountain_snow_01": ((1254, 1254), "f0b9587472833bdfc5e245ce6ac5160e05e333cf6e86f0f8cc95ea86447fe16c"),
    "tree_snow_01": ((1254, 1254), "09b0e3c4844fa6418e1a46a849d661290e6c18ccf08772a878273d7d7d7b370b"),
}


def ground_tiles(sources):
    originals = [np.asarray(image.convert("RGB").resize((SIZE, SIZE), LANCZOS)) for image in sources]
    shared = np.mean(originals, axis=0)
    horizontal = (shared[0] + shared[-1]) / 2
    vertical = (shared[:, 0] + shared[:, -1]) / 2
    horizontal[0] = horizontal[-1] = vertical[0] = vertical[-1] = (horizontal[0] + horizontal[-1]) / 2
    fade = ((1 + np.cos(np.linspace(0, np.pi, FEATHER))) / 2)[:, None, None]
    output = []
    for original in originals:
        pixels = original.astype(float)
        # Use the grass edge offsets, with one profile for every snow edge on each axis.
        for axis, profile in enumerate((horizontal, vertical)):
            rows = np.swapaxes(pixels, 0, axis)
            rows[:FEATHER] += fade * (profile - rows[0])
            rows[-FEATHER:] += fade[::-1] * (profile - rows[-1])
        pixels = np.rint(pixels).clip(0, 255).astype(np.uint8)
        interior = np.s_[FEATHER:-FEATHER, FEATHER:-FEATHER]
        if not np.array_equal(pixels[interior], original[interior]):
            raise ValueError("Snow harmonization changed the interior")
        output.append(pixels)
    for first in output:
        for second in output:
            if not np.array_equal(first[-1], second[0]) or not np.array_equal(first[:, -1], second[:, 0]):
                raise ValueError("Snow boundary pixels differ")
    return [Image.fromarray(pixels) for pixels in output]


def prepare(directory):
    sources = {}
    for name, (size, digest) in SOURCES.items():
        path = directory / f"{name}.png"
        with Image.open(path) as image:
            if image.size != size or hashlib.sha256(path.read_bytes()).hexdigest() != digest:
                raise ValueError(f"{name}: source differs from the approved original")
            sources[name] = image.convert("RGBA")
    grounds = ["snow_base_01", "snow_base_02"]
    assets = dict(zip(grounds, ground_tiles([sources[name] for name in grounds])))
    mountain = sources["mountain_snow_01"]
    if any(sources[name].getchannel("A").getextrema() != (255, 255) for name in [*grounds, "mountain_snow_01"]):
        raise ValueError("Snow ground and mountain artwork must cover the whole tile")
    assets["mountain_snow_01"] = mountain.convert("RGB").resize((SIZE, SIZE), LANCZOS)
    for name, image in sources.items():
        if name in assets:
            continue
        alpha = image.getchannel("A").point(lambda value: value if value >= 8 else 0)
        image.putalpha(alpha)
        trimmed = image.crop(alpha.getbbox())
        trimmed.thumbnail((SIZE, SIZE), LANCZOS)
        trimmed.putalpha(trimmed.getchannel("A").point(lambda value: value if value >= 4 else 0))
        assets[name] = trimmed
    return assets


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("sources", type=Path)
    target = parser.add_mutually_exclusive_group(required=True)
    target.add_argument("--output", type=Path)
    target.add_argument("--check", action="store_true")
    args = parser.parse_args()
    if args.output:
        args.output.mkdir(parents=True, exist_ok=True)
    for name, image in prepare(args.sources).items():
        filename = f"{name}.png"
        if args.check:
            with Image.open(BOARD / filename) as existing:
                if (existing.mode, existing.size, existing.tobytes()) != (image.mode, image.size, image.tobytes()):
                    raise ValueError(f"{name}: production artwork differs")
            settings = (BOARD / f"{filename}.import").read_text().splitlines()
            if "compress/mode=0" not in settings or "mipmaps/generate=false" not in settings:
                raise ValueError(f"{name}: expected lossless textures without mipmaps")
        else:
            image.save(args.output / filename, optimize=True)
        print(f"{filename}: {image.width} × {image.height}")


if __name__ == "__main__":
    main()
