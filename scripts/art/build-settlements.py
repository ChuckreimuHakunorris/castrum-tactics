"""Reproduce the approved settlement sprites, roof palettes and whole-stone paving."""

import argparse
import hashlib
import json
import random
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

BOARD = Path(__file__).resolve().parents[2] / "Assets/Sprites/Board"
SOURCES = {
    "bush_base_01": "0c36764cc3a77dd541fa2a4007f47d6d7e642704fbc55233b2800e654200b223",
    "accent_berries": "9758f928c66fcf5f5e41b551a18507e9b08b48c332034127cdd10ab421976686",
    "ruin_base_01": "2858a96b0630c4f57a5e6174758f746c4c84e0cdc214ca81fa6308fdbb1a664b",
    "ruin_base_02": "35a5a23b2f9ae4d4f10972519c1ce609141dbb551c6505f88e0fed4c055d1a0a",
    "ruin_base_03": "305eca98126192979c943159b234798af3d79b36b6b9dec6bd9653efa3485be7",
    "house_timber_01": "70ba69c37fea376ab6ac8517f954868462ed7bd291b216ae16888d3c051cd118",
    "house_stone_01": "0d0790e55f5dde225ae2bd8ad01a235cf937d8ae6db8bd0bc473c86ccd48a014",
    "house_thatched_01": "e21c979831e45bba55b02100816413c4c1a8d6502fe232869b43d372d33ab81c",
    "accent_cobblestone": "dbd4647b1450aab3370d3493f9f72ceee3be2d57005d78bed9dbf16ff7bb561d",
}
PALETTES = {
    "terracotta": "#BB4934", "slate": "#496D98", "green": "#527D42",
    "ochre": "#B58B36", "brown": "#79543C", "purple": "#785B89",
}
LANCZOS = Image.Resampling.LANCZOS
SIZE = 128
# These opacity-ranked stones had visible pixels across a tile edge in the original paving layout.
CUT_STONES = frozenset({0, 1, 2, 3, 4, 14, 19, 23, 39})


def byte(values):
    return np.rint(values).clip(0, 255).astype(np.uint8)


def load(directory, name):
    path = directory / (name + ".png")
    if hashlib.sha256(path.read_bytes()).hexdigest() != SOURCES[name]:
        raise ValueError(f"{name}: approved source checksum differs")
    with Image.open(path) as image:
        if image.size != (1254, 1254):
            raise ValueError(f"{name}: approved source size differs")
        return image.convert("RGBA")


def clean(image):
    image.putalpha(image.getchannel("A").point([0] * 10 + list(range(10, 256))))
    return image.getchannel("A").getbbox()


def fit(image, width, height):
    scale = min(width / image.width, height / image.height)
    return image.resize((round(image.width * scale), round(image.height * scale)), LANCZOS)


def isolate(image):
    bounds = clean(image)
    sprite = fit(image.crop(bounds), SIZE, SIZE)
    sprite.putalpha(sprite.getchannel("A").point([0] * 4 + list(range(4, 256))))
    return sprite, bounds


def berries(base, source):
    bounds = clean(source)
    pattern = fit(source.crop(bounds), 78, 64)
    overlay = Image.new("RGBA", base.size)
    overlay.alpha_composite(pattern, ((base.width - pattern.width) // 2, 26))
    selected = np.asarray(overlay)[..., 3] > 4
    if not np.all(np.asarray(base)[..., 3][selected] > 235):
        raise ValueError("Berry clusters extend outside the bush foliage")
    return Image.alpha_composite(base, overlay), overlay, bounds


def roof_mask(image, bounds, size, design):
    red, green, blue, alpha = np.moveaxis(np.asarray(image, dtype=float), -1, 0)
    spatial = Image.new("L", image.size)
    # Trace the timber roof perimeter and both sides of the timber gable. Chroma excludes chimneys and supports.
    outline = (
        [(18, 188), (83, 87), (101, 57), (200, 51), (259, 75), (311, 171),
         (312, 194), (218, 210), (195, 199), (119, 88), (41, 207), (22, 205)]
        if design == "timber" else
        [(22, 202), (95, 64), (165, 55), (248, 56), (304, 171), (305, 187),
         (251, 207), (34, 210)]
    )
    ImageDraw.Draw(spatial).polygon([(round(x * 1254 / 320), round(y * 1254 / 320)) for x, y in outline], fill=255)
    if design == "timber":
        chroma = np.minimum(red - green - 21, .87 * red - green - .42 * blue + 15)
    else:
        chroma = np.minimum(blue - red - 12, blue - green - 6)
    strength = np.clip(chroma / 15, 0, 1)
    mask = Image.fromarray(byte(strength * (np.asarray(spatial) / 255) * alpha))
    return mask.crop(bounds).resize(size, LANCZOS)


def recolor(sprite, mask, palette):
    pixels = np.array(sprite)
    values = pixels[..., :3].astype(float)
    luma = values @ np.array([.2126, .7152, .0722])
    strength = np.asarray(mask, dtype=float) / 255
    core = strength > .85
    if np.count_nonzero(core) < 600 or np.count_nonzero(core) > 7000:
        raise ValueError("Roof mask has an unexpected area")
    target = np.array([int(palette[i:i + 2], 16) for i in (1, 3, 5)], dtype=float)
    offset = luma - np.median(luma[core])
    tinted = target + offset[..., None] * np.array([.92, .91, .88])
    pixels[..., :3] = byte(values * (1 - strength[..., None]) + tinted.clip(0, 255) * strength[..., None])
    if not np.array_equal(pixels[strength == 0], np.asarray(sprite)[strength == 0]):
        raise ValueError("Recoloring modified unmasked artwork")
    return Image.fromarray(pixels)


def stones(source):
    image = source.resize((418, 418), LANCZOS)
    data = np.asarray(image, dtype=float)
    red, green, blue, alpha = np.moveaxis(data, -1, 0)
    neutral = (green <= red + 4) | (blue >= green + 3)
    bright = neutral & (np.mean(data[..., :3], axis=-1) > 78) & (alpha > 20)
    remaining = Image.fromarray(byte(bright * 255))
    result = []
    while remaining.getbbox() is not None:
        rows = np.argwhere(np.asarray(remaining) == 255)
        y, x = rows[0]
        ImageDraw.floodfill(remaining, (int(x), int(y)), 128)
        core = np.asarray(remaining) == 128
        remaining.paste(0, mask=Image.fromarray(byte(core * 255)))
        if np.count_nonzero(core) < 85:
            continue
        # Grow a narrow neutral outline around each isolated stone and preserve its original shaded faces.
        expanded = Image.fromarray(byte(core * 255)).filter(ImageFilter.MaxFilter(5)).filter(ImageFilter.GaussianBlur(.65))
        clean_alpha = byte(np.asarray(expanded) * neutral * (alpha > 20))
        object_image = image.copy()
        object_image.putalpha(Image.fromarray(clean_alpha))
        result.append(object_image.crop(object_image.getchannel("A").getbbox()))
    if len(result) < 25:
        raise ValueError(f"Too few individually isolated paving stones ({len(result)})")
    return sorted(result, key=lambda tile: -int(np.asarray(tile.getchannel("A")).sum()))


def paving(source):
    extracted = stones(source)
    if len(extracted) != 42:
        raise ValueError("The paving extraction changed since the cut stones were identified")
    large = [stone for i, stone in enumerate(extracted[:25]) if i not in CUT_STONES]
    small = [stone for i, stone in enumerate(extracted[25:], start=25) if i not in CUT_STONES]
    extent = SIZE * 3
    margin = 3
    tile = Image.new("RGBA", (extent, extent))
    occupancy = np.zeros((extent, extent), dtype=bool)
    rng = random.Random(67501)

    def place(patch, core, blocked, x, y):
        left, top = x - patch.width // 2, y - patch.height // 2
        right, bottom = left + patch.width, top + patch.height
        if min(left, top) < margin or max(right, bottom) > extent - margin:
            return False
        view = np.s_[top:bottom, left:right]
        if np.any(blocked[view] & core):
            return False
        occupancy[view] |= core
        tile.alpha_composite(patch, (left, top))
        return True

    # Offset the rows and keep the edge stones close enough to break up straight gaps across repeated tiles.
    centers = [
        (35, 0), (111, 0), (184, 0), (252, 0), (343, 0),
        (50, 155), (148, 106), (245, 149), (347, 103),
        (39, 221), (139, 207), (224, 240), (341, 227),
        (46, extent), (144, extent), (230, extent), (332, extent),
    ]
    north_insets = (0, 5, 3, 0, 2)
    south_insets = (1, 3, 4, 2)
    for i, (stone, (x, y)) in enumerate(zip(large, centers, strict=True)):
        width = 64 if i < 5 else rng.randrange(79, 91)
        height = rng.randrange(75, 87)
        for reduction in (0, 5, 10):
            patch = fit(stone, width - reduction, height - reduction)
            center_x = min(max(x, margin + patch.width // 2), extent - margin - (patch.width + 1) // 2)
            center_y = min(max(y, margin + patch.height // 2), extent - margin - (patch.height + 1) // 2)
            if y == 0:
                center_y += north_insets[i]
            elif y == extent:
                center_y -= south_insets[i - len(centers)]
            if place(patch, np.asarray(patch)[..., 3] > 64, occupancy, center_x, center_y):
                break
        else:
            raise ValueError(f"Large paving stone {i + 1} could not be placed inside the tile")

    coordinates = np.arange(margin, extent - margin, 4)
    halves = coordinates // (extent // 2)
    blur_radius = 24
    padding = 3 * blur_radius
    density_samples = np.ix_(coordinates + padding, coordinates + padding)
    for stone in small:
        mask = Image.fromarray(byte(occupancy * 255))
        blocked = np.asarray(mask.filter(ImageFilter.MaxFilter(5))) > 0
        # Score open space across repeated tile joins while keeping each stone itself inside the tile.
        repeated_mask = Image.fromarray(np.pad(np.asarray(mask), padding, mode="wrap"))
        density = np.asarray(repeated_mask.filter(ImageFilter.GaussianBlur(blur_radius)))[density_samples]
        quadrants = occupancy.reshape(2, extent // 2, 2, extent // 2).mean(axis=(1, 3))
        balanced = density + 2.2 * 255 * quadrants[np.ix_(halves, halves)]
        candidates = np.argsort(balanced.ravel(), kind="stable")
        for span in (rng.randrange(36, 48), 32, 27):
            patch = fit(stone, span, span)
            core = np.asarray(patch)[..., 3] > 64
            if any(place(patch, core, blocked, int(coordinates[i % len(coordinates)]),
                         int(coordinates[i // len(coordinates)])) for i in candidates):
                break
        else:
            raise ValueError("A remaining paving stone could not be placed inside the tile")

    pixels = np.array(tile.resize((SIZE, SIZE), LANCZOS))
    pixels[..., 3][pixels[..., 3] < 4] = 0
    alpha = pixels[..., 3]
    footprint = np.asarray(tile.getchannel("A").resize((SIZE, SIZE), Image.Resampling.BOX))
    if footprint[[0, -1]].any() or footprint[:, [0, -1]].any():
        raise ValueError("Paving has visible pixels at the tile boundary")
    # Lanczos can leave a faint ring outside a stone's footprint at the final sampling scale.
    alpha[[0, -1]] = 0
    alpha[:, [0, -1]] = 0
    if not .13 < np.mean(pixels[..., 3] < 20) < .67:
        raise ValueError("Paving lost its genuine gaps or stone density")
    coverage = (alpha > 127).reshape(2, SIZE // 2, 2, SIZE // 2).mean(axis=(1, 3))
    if np.ptp(coverage) > .10:
        raise ValueError("Paving coverage is uneven across the tile")
    # Remove excess green at filtered outlines without changing the neutral gray or warm beige faces.
    rgb = pixels[..., :3].astype(int)
    pixels[..., 1] = np.minimum(rgb[..., 1], np.maximum(rgb[..., 0], rgb[..., 2]) + 3)
    return Image.fromarray(pixels), len(large) + len(small)


def produce(directory):
    images = {name: load(directory, name) for name in SOURCES}
    files, review, manifest = {}, {}, {}
    for name, source in (
        ("bush", "bush_base_01"), ("wall", "ruin_base_01"), ("arch", "ruin_base_02"), ("tower", "ruin_base_03"),
        ("timber", "house_timber_01"), ("stone", "house_stone_01"), ("thatched", "house_thatched_01"),
    ):
        base, bounds = isolate(images[source])
        manifest[source] = {"crop": bounds, "production": base.size, "sha256": SOURCES[source]}
        if name == "arch" and base.getpixel((base.width // 2, base.height * 2 // 3))[3] != 0:
            raise ValueError("The ruin opening is no longer transparent")
        if name in ("timber", "stone"):
            mask = roof_mask(images[source], bounds, base.size, name)
            review[f"{name}-roof-mask"] = mask
            for palette, color in PALETTES.items():
                original = (name, palette) in (("timber", "terracotta"), ("stone", "slate"))
                files[f"{name}-{palette}"] = base if original else recolor(base, mask, color)
        else:
            files[name] = base
    files["berries"], review["registered-berries"], bounds = berries(files["bush"], images["accent_berries"])
    manifest["accent_berries"] = {"crop": bounds, "production": files["berries"].size, "sha256": SOURCES["accent_berries"]}
    files["cobblestone"], count = paving(images["accent_cobblestone"])
    review["cobblestone-alpha"] = files["cobblestone"].getchannel("A")
    manifest["accent_cobblestone"] = {"crop": (0, 0, 1254, 1254), "production": (128, 128),
                                     "stones": count, "sha256": SOURCES["accent_cobblestone"]}
    return files, review, manifest


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("sources", type=Path)
    mode = parser.add_mutually_exclusive_group(required=True)
    mode.add_argument("--output", type=Path)
    mode.add_argument("--check", action="store_true")
    args = parser.parse_args()
    files, review, manifest = produce(args.sources)
    for name, image in files.items():
        filename = f"settlement-{name}.png"
        if args.check:
            with Image.open(BOARD / filename) as existing:
                if (existing.mode, existing.size, existing.tobytes()) != (image.mode, image.size, image.tobytes()):
                    raise ValueError(f"{filename}: production image differs")
            settings = (BOARD / (filename + ".import")).read_text().splitlines()
            if "compress/mode=0" not in settings or "mipmaps/generate=false" not in settings:
                raise ValueError(f"{filename}: expected lossless import without mipmaps")
        else:
            args.output.mkdir(parents=True, exist_ok=True)
            image.save(args.output / filename, optimize=True)
    if args.output:
        for name, image in review.items():
            image.save(args.output / f"{name}.png")
        (args.output / "settlement-sources.json").write_text(json.dumps(manifest, indent=2) + "\n")
    print(f"Verified/generated {len(files)} settlement textures from {len(SOURCES)} approved images.")


if __name__ == "__main__":
    main()
