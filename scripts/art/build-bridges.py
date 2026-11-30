"""Register the approved bridge sheet and bake full-tile decks and separate railings."""

import argparse
import hashlib
from pathlib import Path

import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
OUTPUT = ROOT / "Assets/Sprites/Board/Water"
SOURCE_SHA = "92f4e8c8e368f8464c498a4e360f62bb44a84ab9c13522cef9281defc423e194"
# Bolt center offsets from the intact stage. All rows share the same vertical registration.
DECK_X = (17, 459, 899, 1340)
DECK_Y, FOOTPRINT = 348, 418
RAILS = ((0, 28, 887, 295), (887, 28, 1774, 295))
SIZE = 128


def clean(image):
    pixels = np.array(image)
    # Clear low-alpha residue from the black preview areas and restore the opaque wood interior.
    alpha = np.rint(np.clip((pixels[..., 3].astype(float) - 8) / 240, 0, 1) * 255).astype(np.uint8)
    pixels[alpha == 0, :3] = 0
    pixels[..., 3] = alpha
    return Image.fromarray(pixels)


def resize(art, size):
    # Pillow resamples RGBA in premultiplied color, keeping hole edges free of black halos.
    pixels = np.array(art.resize(size, Image.Resampling.LANCZOS))
    pixels[pixels[..., 3] < 4] = 0
    return Image.fromarray(pixels)


def check_bolts(crop, stage):
    expected = (46, 110, 176, 243, 310, 376)
    if stage == 3:
        expected = (expected[0], expected[-1])
    for top in (30, 359):
        strip = np.asarray(crop)[top:top + 22].astype(int)
        rgb = strip[..., :3]
        silver = (np.ptp(rgb, axis=-1) < 34) & (rgb[..., 0] > 125) & (strip[..., 3] > 200)
        columns = np.flatnonzero(silver.sum(axis=0) > 2)
        runs = np.split(columns, np.flatnonzero(np.diff(columns) > 1) + 1)
        centers = [(run[0] + run[-1]) / 2 for run in runs if len(run) > 2]
        if len(centers) != len(expected) or any(abs(x - x0) > 3 for x, x0 in zip(centers, expected)):
            raise ValueError(f"Deck stage {stage} is misregistered at bolt row {top}: {centers}")


def build(source):
    if hashlib.sha256(source.read_bytes()).hexdigest() != SOURCE_SHA:
        raise ValueError("The bridge sheet differs from the approved original")
    with Image.open(source) as original:
        if original.mode != "RGBA" or original.size != (1774, 887):
            raise ValueError("Expected the original RGBA bridge sheet")
        sheet = original.copy()
    result = {}
    holes = []
    for stage, x in enumerate(DECK_X):
        crop = sheet.crop((x, DECK_Y, x + FOOTPRINT, DECK_Y + FOOTPRINT))
        check_bolts(crop, stage)
        deck = resize(clean(crop), (SIZE, SIZE))
        holes.append(np.count_nonzero(np.asarray(deck)[5:-5, 5:-5, 3] == 0))
        suffix = f"-{stage}" if stage else ""
        result[f"bridge-ew{suffix}.png"] = deck
        result[f"bridge-ns{suffix}.png"] = deck.transpose(Image.Transpose.ROTATE_270)

    if holes[0] != 0 or not (holes[0] < holes[1] < holes[2] < holes[3]) or holes[3] < 0.5 * 118**2:
        raise ValueError(f"Unexpected transparent interior at one or more damage stages: {holes}")
    if result["bridge-ew-3.png"].getpixel((64, 64))[3] != 0:
        raise ValueError("The destroyed deck must expose the water at its center")

    for direction, box in zip(("horizontal", "vertical"), RAILS):
        rail = clean(sheet.crop(box))
        rail = rail.crop(rail.getbbox())
        rail = resize(rail, (256, round(256 * rail.height / rail.width)))
        if direction == "vertical":
            rail = rail.transpose(Image.Transpose.ROTATE_270)
        else:
            for x in (52, 127, 202):
                if rail.getpixel((x, 27))[3] != 0:
                    raise ValueError("The horizontal railing openings must remain transparent")
        result[f"bridge-railing-{direction}.png"] = rail
    print(f"Verified four registered deck stages, two orientations and two railings. Transparent interior texels: {holes}.")
    return result


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source", type=Path)
    parser.add_argument("--output", type=Path, default=OUTPUT)
    parser.add_argument("--check", action="store_true")
    args = parser.parse_args()
    assets = build(args.source)
    if not args.check:
        args.output.mkdir(parents=True, exist_ok=True)
    for name, expected in assets.items():
        path = args.output / name
        if args.check:
            with Image.open(path) as actual:
                if (actual.mode, actual.size, actual.tobytes()) != (expected.mode, expected.size, expected.tobytes()):
                    raise ValueError(f"{path}: decoded artwork differs")
            settings = path.with_suffix(".png.import").read_text().splitlines()
            if "compress/mode=0" not in settings or "mipmaps/generate=false" not in settings:
                raise ValueError(f"{path}: expected lossless import without mipmaps")
        else:
            expected.save(path, optimize=True)


if __name__ == "__main__":
    main()
