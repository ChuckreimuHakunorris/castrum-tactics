"""Trim and resample the single approved deciduous tree."""

import argparse
import hashlib
from pathlib import Path

from PIL import Image


SHA256 = "66ac0b2f7b9389dd10eeda00ccebb732ce99cfbb554531ad227dae115b83505f"
OUTPUT = Path(__file__).resolve().parents[2] / "Assets/Sprites/Board/tree_base_01.png"


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source", type=Path)
    parser.add_argument("--check", action="store_true")
    args = parser.parse_args()
    if hashlib.sha256(args.source.read_bytes()).hexdigest() != SHA256:
        raise ValueError("Approved tree source checksum changed")

    with Image.open(args.source) as source:
        if source.size != (1254, 1254):
            raise ValueError("Approved tree source has unexpected dimensions")
        artwork = source.convert("RGBA")
    alpha = artwork.getchannel("A").point(lambda value: value if value >= 8 else 0)
    artwork.putalpha(alpha)
    tree = artwork.crop(alpha.getbbox())
    tree.thumbnail((128, 128), Image.Resampling.LANCZOS)
    tree.putalpha(tree.getchannel("A").point(lambda value: value if value >= 4 else 0))

    if args.check:
        with Image.open(OUTPUT) as actual:
            if actual.mode != "RGBA" or actual.size != tree.size or actual.tobytes() != tree.tobytes():
                raise ValueError("Committed tree differs from the reproduced asset")
        settings = OUTPUT.with_suffix(".png.import").read_text().splitlines()
        if "compress/mode=0" not in settings or "mipmaps/generate=false" not in settings:
            raise ValueError("Tree import requires lossless compression with mipmaps off")
    else:
        tree.save(OUTPUT, optimize=True)
    print(f"Verified approved tree source and {tree.width} x {tree.height} production pixels.")


if __name__ == "__main__":
    main()
