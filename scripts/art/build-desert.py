"""Extract and verify the owner-approved desert terrain textures."""

import argparse
import hashlib
from pathlib import Path
import runpy

from PIL import Image

BOARD = Path(__file__).resolve().parents[2] / "Assets/Sprites/Board"
SOURCES = {
    "sand_base_sheet": ((1774, 887), "7a8352cd141ba1434c438ac123e435a3c537a2bd3ce3c1ad17c6cb1c42d1745d"),
    "accent_sandstone_pebbles": ((1312, 1199), "89dc6177f4f7735810fca20a6fb7edb619d91605f200bfde9259bf91a6cde9a0"),
    "accent_cacti": ((1254, 1254), "8c4275be3bf3a72e52dc8511431ab1ad299d513c75b22de893d0702c294533a3"),
    "accent_weathered_bones": ((1536, 1024), "789fec39505aa58f778843a3ffd9a19d1df2d1d6855f9f57ede5da18064d20fd"),
    "accent_dry_grass_desert": ((1536, 1024), "0c443c070b0a493521be3ec530756ae3080c2a10bdd3ad002d383675e349af3b"),
    "pyramid_base_02": ((1254, 1254), "4d6e294334bd01bc862f01c765a8aa8acf8d7f78e7e84ac1d52cbf15b8950877"),
}
SAND_REGIONS = ((63, 23, 842, 802), (933, 23, 1712, 802))
ACCENTS = ("accent_sandstone_pebbles", "accent_cacti", "accent_weathered_bones", "accent_dry_grass_desert")


def prepare(directory):
    sources = {}
    for name, (size, digest) in SOURCES.items():
        path = directory / f"{name}.png"
        with Image.open(path) as image:
            if image.size != size or hashlib.sha256(path.read_bytes()).hexdigest() != digest:
                raise ValueError(f"{name}: source differs from the approved original")
            sources[name] = image.convert("RGBA")

    ground_tiles = runpy.run_path(str(Path(__file__).with_name("build-snow.py")))["ground_tiles"]
    sand = sources["sand_base_sheet"]
    output = dict(zip(("sand_base_01", "sand_base_02"), ground_tiles([sand.crop(r) for r in SAND_REGIONS])))
    pyramid = sources["pyramid_base_02"]
    if pyramid.getchannel("A").getextrema() != (255, 255):
        raise ValueError("Pyramid artwork must fill the square")
    output["pyramid_base_01"] = pyramid.convert("RGB").resize((128, 128), Image.Resampling.LANCZOS)
    for name in ACCENTS:
        image = sources[name]
        # The bones' diffuse residue is below alpha 8. The dark outlines are opaque.
        alpha = image.getchannel("A").point(lambda value: value if value >= 8 else 0)
        image.putalpha(alpha)
        trimmed = image.crop(alpha.getbbox())
        trimmed.thumbnail((128, 128), Image.Resampling.LANCZOS)
        trimmed.putalpha(trimmed.getchannel("A").point(lambda value: value if value >= 4 else 0))
        if trimmed.getchannel("A").getextrema()[0] != 0:
            raise ValueError(f"{name}: transparent details were lost")
        output[name] = trimmed
    return output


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
                    raise ValueError(f"{filename}: production artwork differs")
            settings = (BOARD / f"{filename}.import").read_text().splitlines()
            if "compress/mode=0" not in settings or "mipmaps/generate=false" not in settings:
                raise ValueError(f"{filename}: expected lossless textures with mipmaps disabled")
        else:
            image.save(args.output / filename, optimize=True)
        print(f"{filename}: {image.width} × {image.height}")


if __name__ == "__main__":
    main()
