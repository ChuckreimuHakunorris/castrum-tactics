"""Assemble the approved waterbed and shoreline components into 47 water tiles."""

import argparse
import hashlib
import importlib.util
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[2]
BOARD = ROOT / "Assets/Sprites/Board"
OUTPUT = BOARD / "Water"
REVIEW = ROOT / "Documentation/assets/10c1g"
SIZE = 128
HALF = SIZE // 2
PAD = 2
STRIDE = SIZE + 2 * PAD
COLS = 8
LANCZOS = Image.Resampling.LANCZOS
SOURCES = {
    "waterbed_base.png": ((1254, 1254), "75addd885a33d903b111894ce4abbbdb3ca02e4e8dbda8164ccf95403377a944"),
    "shore_edge.png": ((812, 812), "c150e25b8c1f99c7d1608c4b8e00079bf770106e560850749a1655a1aa701530"),
    "shore_corner_outer_NE.png": ((810, 810), "bd3d2f11f1021b2e9d04bff347fdff69657d6ac38f33d29a0ef19bd218474d43"),
    "shore_corner_inner_NE.png": ((1254, 1254), "7a1771ac7ed2de3311462d06a176da2602b9327248a42deea5eea1e988f67fc2"),
}
N, E, S, W = 1, 2, 4, 8
CORNERS = ((N, E), (E, S), (S, W), (W, N))


def source_art(path):
    result = {}
    for name, (size, digest) in SOURCES.items():
        file = path / name
        if name == "waterbed_base.png" and not file.exists():
            file = path / ".png"
        if hashlib.sha256(file.read_bytes()).hexdigest() != digest:
            raise ValueError(f"{name}: source checksum changed")
        with Image.open(file) as image:
            if image.size != size:
                raise ValueError(f"{name}: expected {size}")
            result[name] = image.convert("RGBA")
    return result


def periodize(pixels, axis, width):
    rows = np.swapaxes(pixels, 0, axis)
    target = (rows[0] + rows[-1]) / 2
    weights = (1 + np.cos(np.linspace(0, np.pi, width))) / 2
    rows[:width] += weights[:, None, None] * (target - rows[0])
    rows[-width:] += weights[::-1, None, None] * (target - rows[-1])


def as_pixels(image):
    rgba = np.asarray(image).astype(float) / 255
    rgba[..., :3] *= rgba[..., 3:]
    return rgba


def match_grass_hue(rgb, bank_alpha):
    hsv = np.asarray(Image.fromarray(rgb).convert("HSV"), dtype=float)
    hue = hsv[..., 0]
    # The grass occupies yellow-green hues, while sand and stones sit below this band.
    weight = np.clip((hue - 38) / 7, 0, 1) * np.clip((hsv[..., 1] - 45) / 45, 0, 1)
    weight *= (hue < 65) * np.clip((bank_alpha - 0.75) / 0.17, 0, 1)
    target = (hue + 15 * weight) * (6 / 255)

    rgb = rgb.astype(float)
    high = rgb.max(axis=-1)
    chroma = high - rgb.min(axis=-1)
    # Rotate the HSV hue with the same minimum and maximum channels, preserving saturation and value.
    for index, offset in enumerate((5, 3, 1)):
        phase = (target + offset) % 6
        rotated = high - chroma * np.clip(np.minimum(phase, 4 - phase), 0, 1)
        rgb[..., index] = np.where(weight > 0, rotated, rgb[..., index])
    return np.rint(rgb).astype(np.uint8)


def to_image(pixels):
    alpha = pixels[..., 3:]
    rgb = np.divide(pixels[..., :3], alpha, where=alpha > 0, out=np.zeros_like(pixels[..., :3]))
    return Image.fromarray(np.rint(255 * np.dstack((rgb, alpha))).clip(0, 255).astype(np.uint8))


def components(approved):
    bed = np.asarray(approved["waterbed_base.png"].convert("RGB").resize((SIZE, SIZE), LANCZOS)).astype(float)
    original = bed.copy()
    for axis in (0, 1):
        periodize(bed, axis, 6)
    bed = np.rint(bed).clip(0, 255).astype(np.uint8)
    if not (np.array_equal(bed[0], bed[-1]) and np.array_equal(bed[:, 0], bed[:, -1])
            and np.array_equal(bed[6:-6, 6:-6], original[6:-6, 6:-6])):
        raise ValueError("Riverbed edges or interior changed unexpectedly")

    edge = np.zeros((SIZE, SIZE, 4))
    edge[:27] = as_pixels(approved["shore_edge.png"].crop((0, 0, 812, 233)).resize((SIZE, 27), LANCZOS))
    periodize(edge, 1, 9)
    edge = np.clip(edge, 0, 1)
    opaque_width = np.median(np.sum(edge[..., 3] >= 0.9, axis=0))
    if abs(opaque_width / SIZE - 0.15) > 0.025:
        raise ValueError("The opaque shoreline exceeds the tolerance around 15% of a tile")
    strip = edge[:HALF, HALF:].copy()
    east = np.rot90(edge, -1)[:HALF, HALF:].copy()

    outer = as_pixels(approved["shore_corner_outer_NE.png"].crop((450, 0, 810, 510)).resize((HALF, HALF), LANCZOS))
    # Keep the approved bend. At its two legs blend to the same straight components used by adjacent quadrants.
    feather = (1 + np.cos(np.linspace(0, np.pi, 14))) / 2
    outer[:, :14] += feather[None, :, None] * (strip[:, :14] - outer[:, :14])
    outer[-14:] += feather[::-1, None, None] * (east[-14:] - outer[-14:])

    corner = approved["shore_corner_inner_NE.png"]
    inner = np.zeros_like(outer)
    inner[:24, -24:] = as_pixels(corner.crop(corner.getchannel("A").getbbox()).resize((24, 24), LANCZOS))
    # Shore samples at a tile join use the straight edge's terminal profile in either direction.
    return bed, edge, (strip, east, outer, inner), edge[:, 0].copy()


def configurations():
    for shore in range(16):
        allowed = sum(1 << i for i, (a, b) in enumerate(CORNERS) if not shore & (a | b))
        for inner in range(16):
            if inner & ~allowed == 0:
                yield shore, inner


def assemble(shore, inner, patches, profile):
    strip, east, outer, corner = patches
    tile = np.zeros((SIZE, SIZE, 4))
    slices = ((slice(0, HALF), slice(HALF, SIZE)), (slice(HALF, SIZE), slice(HALF, SIZE)),
              (slice(HALF, SIZE), slice(0, HALF)), (slice(0, HALF), slice(0, HALF)))
    for i, ((a, b), quadrant) in enumerate(zip(CORNERS, slices)):
        patch = outer if shore & a and shore & b else strip if shore & a else east if shore & b else corner if inner & (1 << i) else None
        if patch is not None:
            tile[quadrant] = np.rot90(patch, -i)

    # At a water-to-water seam, land next to either end is represented by the same terminal profile
    # on both tiles. Correct only the join band and leave the approved interior contour intact.
    for i, side in enumerate((N, E, S, W)):
        if shore & side:
            continue
        right_land = shore & (1 << ((i + 1) % 4)) or inner & (1 << i)
        left_land = shore & (1 << ((i - 1) % 4)) or inner & (1 << ((i - 1) % 4))
        target = np.zeros_like(profile)
        if left_land:
            target[:HALF] = profile[:HALF]
        if right_land:
            target[-HALF:] = profile[:HALF][::-1]
        top = np.rot90(tile, i)
        # The two wet edges meeting at an inner corner share this endpoint value.
        delta = target - top[0]
        top[:4] += np.array([1, 0.67, 0.25, 0])[:, None, None] * delta
    return np.clip(tile, 0, 1)


def draw_tile(bed, bank):
    rgb = np.rint(255 * bank[..., :3] + bed * (1 - bank[..., 3:])).clip(0, 255).astype(np.uint8)
    rgb = match_grass_hue(rgb, bank[..., 3])
    art = np.dstack((rgb, np.rint(255 * bank[..., 3]).astype(np.uint8)))
    water = (1 - bank[..., 3:]) * 0.49
    fallback = np.rint(rgb * (1 - water) + np.array([42, 178, 197]) * water).clip(0, 255).astype(np.uint8)
    return art, fallback


def verify_joins(tiles):
    # A complete 3x3 neighborhood orients the center and each wet neighbor consistently.
    def shape(wet, x, y):
        dry = [point not in wet for point in ((x, y-1), (x+1, y), (x, y+1), (x-1, y))]
        shore = sum(1 << i for i, value in enumerate(dry) if value)
        inner = sum(1 << i for i, point in enumerate(((x+1, y-1), (x+1, y+1), (x-1, y+1), (x-1, y-1)))
                    if not dry[i] and not dry[(i+1)%4] and point not in wet)
        return shore, inner

    for mask in range(1 << 8):
        positions = [(x, y) for y in range(3) for x in range(3) if (x, y) != (1, 1)]
        wet = {(1, 1), *(p for i, p in enumerate(positions) if mask & (1 << i))}
        a = tiles[shape(wet, 1, 1)]
        for x, y, first, second in ((2, 1, (slice(None), -1), (slice(None), 0)), (1, 2, (-1, slice(None)), (0, slice(None)))):
            if (x, y) in wet and not np.array_equal(a[first], tiles[shape(wet, x, y)][second]):
                raise ValueError(f"Shoreline color or mask seam at neighborhood {mask}, neighbor {(x, y)}")


def build(approved):
    bed, edge, patches, profile = components(approved)
    keys = list(configurations())
    if len(keys) != 47:
        raise ValueError("Expected 47 normalized topologies")
    rows = (len(keys) + COLS - 1) // COLS
    atlas = np.zeros((rows * STRIDE, COLS * STRIDE, 4), dtype=np.uint8)
    fallback = np.zeros((rows * STRIDE, COLS * STRIDE, 3), dtype=np.uint8)
    tiles = {}
    for index, (shore, inner) in enumerate(keys):
        bank = assemble(shore, inner, patches, profile)
        tile, static = draw_tile(bed, bank)
        x, y = index % COLS * STRIDE, index // COLS * STRIDE
        atlas[y:y+STRIDE, x:x+STRIDE] = np.pad(tile, ((PAD, PAD), (PAD, PAD), (0, 0)), mode="edge")
        fallback[y:y+STRIDE, x:x+STRIDE] = np.pad(static, ((PAD, PAD), (PAD, PAD), (0, 0)), mode="edge")
        tiles[shore, inner] = tile
    verify_joins(tiles)
    assets = {"water-atlas.png": Image.fromarray(atlas), "water-static.png": Image.fromarray(fallback)}
    for variant in ("ew", "ns"):
        for damage in range(4):
            suffix = f"-{damage}" if damage else ""
            filename = f"bridge-{variant}{suffix}.png"
            source = Image.open(BOARD / filename).convert("RGBA")
            deck = Image.new("RGBA", (SIZE, SIZE))
            box = (0, 29, SIZE, 99) if variant == "ew" else (29, 0, 99, SIZE)
            deck.paste(source.crop(box), box[:2])
            assets[filename] = deck
    return assets, bed, edge, patches, keys


def add_modular_atlases(approved, assets):
    # Reuse the accepted extraction, including its exact bank and mask quantization.
    sys.dont_write_bytecode = True
    spec = importlib.util.spec_from_file_location("shoreline_extraction", Path(__file__).with_name("extract-shoreline.py"))
    extraction = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(extraction)
    retained, replacement = dict(approved), dict(approved)
    for name in extraction.LIMITS:
        _, _, retained[name], replacement[name] = extraction.extract(name, approved[name])
    original = assets["water-atlas.png"]
    bed, masks, banks, baselines, mask_atlas, _ = extraction.tiles_from_sources(
        approved, retained, replacement, original, assets["water-static.png"])
    atlas = np.array(original)
    color_tiles = {}
    for index, (key, mask) in enumerate(masks.items()):
        x, y = index % COLS * STRIDE, index // COLS * STRIDE
        slot = atlas[y:y+STRIDE, x:x+STRIDE]
        core = slot[PAD:PAD+SIZE, PAD:PAD+SIZE, :3]
        bank = banks[key]
        weight = mask[..., None] / 255
        rgb = bank[..., :3] + bed * (1 - bank[..., 3:] / 255) * (1 - weight)
        changed = np.where(weight > 0, extraction.byte(rgb), core)
        slot[..., :3] = np.pad(changed, ((PAD, PAD), (PAD, PAD), (0, 0)), mode="edge")
        color_tiles[key] = slot[PAD:PAD+SIZE, PAD:PAD+SIZE].copy()
    if not np.array_equal(atlas[..., 3], np.asarray(original)[..., 3]):
        raise ValueError("Modular atlas changed the padded coverage channel")
    verify_joins(color_tiles)
    extraction.verify_filtering(Image.fromarray(atlas), list(color_tiles.values()))
    extraction.verify_filtering(mask_atlas, list(masks.values()))
    grounds = extraction.read_ground()
    extraction.verify_composites(bed, banks, masks, baselines, grounds)
    assets["water-shore-color.png"] = Image.fromarray(atlas)
    assets["water-shore-weight.png"] = mask_atlas


def sheets(approved, assets, bed, edge, patches, keys):
    REVIEW.mkdir(parents=True, exist_ok=True)
    panel = Image.new("RGB", (4 * 184, 390), "#303c46")
    draw = ImageDraw.Draw(panel)
    corrected = [Image.fromarray(bed), to_image(edge), to_image(patches[2]), to_image(patches[3])]
    for i, (name, source) in enumerate(approved.items()):
        x = 184 * i + 10
        draw.text((x, 8), name, fill="white")
        for y, image in ((28, source), (218, corrected[i])):
            image = image.convert("RGBA")
            image.thumbnail((158, 158))
            panel.paste(image, (x, y), image)
        draw.text((x, 199), "Technical integration", fill="white")
    panel.save(REVIEW / "water-source-comparison.png")

    static = assets["water-static.png"]
    sheet = Image.new("RGB", (8 * 118 + 12, 6 * 128 + 12), "#303c46")
    draw = ImageDraw.Draw(sheet)
    for i, (shore, inner) in enumerate(keys):
        x, y = i % COLS * STRIDE + PAD, i // COLS * STRIDE + PAD
        left, top = i % 8 * 118 + 8, i // 8 * 128 + 8
        draw.text((left, top), f"Bank {shore:X} · Inner {inner:X}", fill="white")
        sheet.paste(static.crop((x, y, x + SIZE, y + SIZE)).resize((108, 108), LANCZOS), (left, top + 16))
    sheet.save(REVIEW / "water-topology.png")
    repeat = Image.new("RGB", (3 * SIZE, 3 * SIZE))
    for y in range(3):
        for x in range(3):
            repeat.paste(Image.fromarray(bed), (x * SIZE, y * SIZE))
    repeat.save(REVIEW / "waterbed-repeat.png")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("sources", type=Path)
    parser.add_argument("--check", action="store_true")
    parser.add_argument("--previews", action="store_true")
    args = parser.parse_args()
    approved = source_art(args.sources)
    assets, bed, edge, patches, keys = build(approved)
    if args.previews:
        sheets(approved, assets, bed, edge, patches, keys)
    add_modular_atlases(approved, assets)
    OUTPUT.mkdir(parents=True, exist_ok=True)
    for name, result in assets.items():
        path = OUTPUT / name
        if args.check:
            with Image.open(path) as actual:
                if (actual.mode, actual.size, actual.tobytes()) != (result.mode, result.size, result.tobytes()):
                    raise ValueError(f"{path}: generated pixels differ")
            settings = path.with_suffix(".png.import").read_text().splitlines()
            if "compress/mode=0" not in settings or "mipmaps/generate=false" not in settings:
                raise ValueError(f"{path}: expected lossless import, mipmaps off")
            if name in ("water-atlas.png", "water-shore-color.png") and "process/fix_alpha_border=false" not in settings:
                raise ValueError("The mask alpha channel must leave RGB riverbed texels untouched")
        else:
            result.save(path, optimize=True)
    print("Verified 47 topologies, all 256 neighborhood seam arrangements, riverbed interior, and padded atlas regions.")


if __name__ == "__main__":
    main()
