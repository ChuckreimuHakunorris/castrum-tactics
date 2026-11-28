"""Prepare approved grass damage textures and centered rock formations."""

import argparse
import hashlib
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[2]
BOARD = ROOT / "Assets/Sprites/Board"
EVIDENCE = ROOT / "Documentation/assets/10c1-damage-rocks"
SIZE = 128
PREVIEW_EXTENT = 122
LANCZOS = Image.Resampling.LANCZOS
SOURCES = {
    "grass_damage_1.png": ((1254, 1254), "456e1f54a852c0bb4473dfc2b5b3db3783e57da93fb1286dfaccf13881592569"),
    "grass_damage_2.png": ((1254, 1254), "d1b35fb8c60787e924de142b2fcc14d8eaaa481d5ce7c2eba5aa3220806a0917"),
    "grass_damage_3.png": ((1254, 1254), "b8ed3ff6ea6b02df6ef43eb69c197e64f8d4a92e8e90310b17845e7c2008fd27"),
    "rock_01.png": ((1536, 1024), "a644d8d7c1dd73051de09352047bae4a6ed39e7311cd678dfaec2639096b31c6"),
    "rock_02.png": ((1536, 1024), "3387cfdce687bb003fce2b2e1b55a34507e8387e26c63702280e831858d2045a"),
    "rock_03.png": ((1536, 1024), "fcbc10d68c152dfd5da93446ed889ded259a19b28bedb3e5bc430f21fad935cb"),
    "rock_04.png": ((1536, 1024), "bcd9e185b2c85212c7914c76c7e821eec9a47ffca74599ad8c2938341c5d9396"),
}


def approved(directory, name):
    size, digest = SOURCES[name]
    path = directory / name
    if hashlib.sha256(path.read_bytes()).hexdigest() != digest:
        raise ValueError(f"{name}: differs from approved original")
    with Image.open(path) as image:
        if image.size != size:
            raise ValueError(f"{name}: expected {size}, got {image.size}")
        return image.convert("RGBA")


def damage_texture(image, level):
    if image.getchannel("A").getextrema() != (255, 255):
        raise ValueError("Damage source must fill the tile")
    if level == 3:
        # Remove the thin dark frame around the illustration before downsampling.
        image = image.crop((8, 8, image.width - 8, image.height - 8))
    original = np.array(image.convert("RGB").resize((SIZE, SIZE), LANCZOS))
    pixels = original.astype(float)
    width = 3 if level == 3 else 5
    fade = (1 + np.cos(np.pi * np.arange(width) / (width - 1))) / 2
    for axis in (0, 1):
        rows = np.swapaxes(pixels, 0, axis)
        seam = (rows[0] + rows[-1]) / 2
        rows[:width] += fade[:, None, None] * (seam - rows[0])
        rows[-width:] += fade[::-1, None, None] * (seam - rows[-1])
    pixels = np.rint(pixels).clip(0, 255).astype(np.uint8)
    if not (np.array_equal(pixels[0], pixels[-1]) and np.array_equal(pixels[:, 0], pixels[:, -1])):
        raise ValueError(f"Damage {level}: opposite edges and corners differ")
    if not np.array_equal(pixels[width:-width, width:-width], original[width:-width, width:-width]):
        raise ValueError(f"Damage {level}: seam processing changed the interior artwork")
    return Image.fromarray(pixels)


def isolate_rock(image):
    # Clear faint disconnected pixels while retaining the original antialiased outline.
    alpha = image.getchannel("A").point([0] * 8 + list(range(8, 256)))
    image.putalpha(alpha)
    image = image.crop(alpha.getbbox())
    size = tuple(round(side * SIZE / max(image.size)) for side in image.size)
    sprite = image.resize(size, LANCZOS)
    sprite.putalpha(sprite.getchannel("A").point([0] * 4 + list(range(4, 256))))
    return sprite.crop(sprite.getchannel("A").getbbox())


def produce(directory):
    files = {}
    composites = []
    grass = Image.open(BOARD / "grass_base_01.png").convert("RGBA")
    for level in range(1, 4):
        key = f"grass_damage_{level}.png"
        files[BOARD / key] = damage_texture(approved(directory, key), level)
    for index in range(1, 5):
        rock = f"rock_{index:02}"
        sprite = isolate_rock(approved(directory, rock + ".png"))
        files[BOARD / f"{rock}-formation.png"] = sprite
        dimensions = tuple(round(side * PREVIEW_EXTENT / max(sprite.size)) for side in sprite.size)
        isolated = Image.new("RGBA", (SIZE, SIZE))
        isolated.alpha_composite(sprite.resize(dimensions, LANCZOS), tuple((SIZE - side) // 2 for side in dimensions))
        composite = Image.alpha_composite(grass, isolated).convert("RGB")
        transparent = np.asarray(isolated)[..., 3] == 0
        if not np.array_equal(np.asarray(composite)[transparent], np.asarray(grass)[..., :3][transparent]):
            raise ValueError(f"{rock}: grass pixels changed outside the visible formation")
        files[EVIDENCE / "isolated" / f"{rock}.png"] = isolated
        composites.append(composite)
        print(f"{rock}: {sprite.width} × {sprite.height} production formation")
    return grass, files, composites


def tint_piece(key):
    base = Image.open(BOARD / f"{key}_base.png").convert("RGBA")
    mask = np.asarray(Image.open(BOARD / f"{key}_mask.png").convert("L"))[..., None] / 255
    pixels = np.array(base)
    pixels[..., :3] = np.rint(pixels[..., :3] * (1 - mask * (1 - np.array([105, 164, 255]) / 255)))
    return Image.fromarray(pixels)


def previews(grass, files, rocks):
    margin = 12
    damage = [grass.convert("RGB"), *(files[BOARD / f"grass_damage_{i}.png"] for i in range(1, 4))]
    pieces = [None, tint_piece("knight"), tint_piece("castle"), Image.open(BOARD / "grave.png").convert("RGBA")]
    sheet = Image.new("RGB", (4 * (SIZE + margin) + margin, 4 * (SIZE + 28) + margin), "#304138")
    draw = ImageDraw.Draw(sheet)
    for row, (label, piece) in enumerate(zip(("Ground", "Knight", "Castle", "Grave"), pieces)):
        for column, tile in enumerate(damage):
            x, y = margin + column * (SIZE + margin), margin + row * (SIZE + 28)
            draw.text((x, y), f"{label} · {3 - column}/3 health", fill="white")
            sheet.paste(tile, (x, y + 17))
            if piece:
                size = round(SIZE * (0.94 if row == 1 else 0.98 if row == 2 else 1))
                sprite = piece.resize((size, size), LANCZOS)
                inset = (SIZE - size) // 2
                sheet.paste(sprite, (x + inset, y + 17 + inset), sprite)
    sheet.save(EVIDENCE / "damage-stages.png")

    pebbles = Image.open(BOARD / "grass-accent-pebbles.png").convert("RGBA").resize((49, 36), LANCZOS)
    pebble_tile = grass.copy()
    pebble_tile.alpha_composite(pebbles, ((SIZE - 49) // 2, (SIZE - 36) // 2))
    tiles = rocks + [grass, pebble_tile]
    sheet = Image.new("RGB", (6 * SIZE + 2 * margin, 4 * SIZE + 60), "#304138")
    draw = ImageDraw.Draw(sheet)
    for index, label in enumerate(("Rock 01", "Rock 02", "Rock 03", "Rock 04", "Plain grass", "Decorative pebbles")):
        x = margin + SIZE * index
        draw.text((x, 8), label, fill="white")
        sheet.paste(tiles[index], (x, 24))
    draw.text((margin, SIZE + 26), "Adjacent formations and playable ground", fill="white")
    for y, row in enumerate(((0, 2, 1, 3, 4, 5), (3, 1, 0, 2, 5, 4), (4, 0, 3, 1, 2, 5))):
        for x, index in enumerate(row):
            sheet.paste(tiles[index], (margin + x * SIZE, SIZE + 48 + y * SIZE))
    sheet.save(EVIDENCE / "rock-assemblies.png")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("sources", type=Path)
    parser.add_argument("--check", action="store_true")
    parser.add_argument("--previews", action="store_true")
    args = parser.parse_args()
    grass, files, composites = produce(args.sources)
    for path, image in files.items():
        if args.check:
            with Image.open(path) as existing:
                if (existing.mode, existing.size, existing.tobytes()) != (image.mode, image.size, image.tobytes()):
                    raise ValueError(f"{path.name}: differs from regenerated artwork")
            if path.parent == BOARD:
                settings = path.with_suffix(".png.import").read_text().splitlines()
                if "compress/mode=0" not in settings or "mipmaps/generate=false" not in settings:
                    raise ValueError(f"{path.name}: expected lossless import without mipmaps")
        else:
            path.parent.mkdir(parents=True, exist_ok=True)
            image.save(path, optimize=True)
    if args.previews:
        previews(grass, files, composites)
    print("Verified source hashes, damage seams and interiors, rock transparency and identical underlying grass.")


if __name__ == "__main__":
    main()
