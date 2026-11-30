"""Extract experimental shore banks without writing to production assets."""

import argparse
import hashlib
import importlib.util
import json
import sys
from pathlib import Path

sys.dont_write_bytecode = True
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

spec = importlib.util.spec_from_file_location("production_water", Path(__file__).with_name("build-water.py"))
water = importlib.util.module_from_spec(spec)
spec.loader.exec_module(water)

BOARD = water.BOARD
SIZE, PAD, STRIDE, COLS = water.SIZE, water.PAD, water.STRIDE, water.COLS
SOURCES = {
    **water.SOURCES,
    "grass_base_01.png": ((1254, 1254), "b39ccb4246f771151ecd89641c35af4c790b092b6138dd8593047cd848d97a1b"),
    "snow_base_01.png": ((1254, 1254), "fa2239e7e28ae8df0002df9eb6f7664c3246627a6815fa96221f3806c33e1719"),
}
LIMITS = {
    "shore_edge.png": (120, 156),
    "shore_corner_outer_NE.png": (123, 174),
    "shore_corner_inner_NE.png": (106, 150),
}
PARAMETERS = {
    "spatial_fade_source_pixels": LIMITS,
    "hue_ramp": [30, 41],
    "saturation_ramp": [78, 141],
    "coverage_ramp": [220, 246],
    "connected_candidate_threshold": .13,
    "detached_leaf_threshold": .84,
    "connectivity_dilation": 9,
    "feather_radius": 1.6,
    "soil_green_fraction": .64,
    "decontamination_ramp": [.02, .32],
}


def read_sources(directory):
    images = {}
    for name, (size, expected) in SOURCES.items():
        path = directory / name
        if name == "waterbed_base.png" and not path.exists():
            path = directory / ".png"
        if hashlib.sha256(path.read_bytes()).hexdigest() != expected:
            raise ValueError(f"{name}: differs from the approved source")
        with Image.open(path) as image:
            if image.size != size:
                raise ValueError(f"{name}: dimensions differ")
            images[name] = image.convert("RGBA")
    return images


def ramp(low, high, value):
    t = np.clip((value - low) / (high - low), 0, 1)
    return t * t * (3 - 2 * t)


def byte(values):
    return np.rint(values).clip(0, 255).astype(np.uint8)


def extract(name, image):
    rgba = np.asarray(image)
    alpha = rgba[..., 3]
    rgb = rgba[..., :3].astype(float)
    hue, saturation, _ = np.moveaxis(np.asarray(image.convert("HSV")).astype(float), -1, 0)
    y, x = np.ogrid[:image.height, :image.width]
    right = image.width - 1 - x
    distance = y if name == "shore_edge.png" else (
        np.minimum(y, right) if name == "shore_corner_outer_NE.png" else np.maximum(y, right))
    allowed = (1 - ramp(*LIMITS[name], distance)) * ramp(*PARAMETERS["coverage_ramp"], alpha)
    score = allowed * ramp(*PARAMETERS["hue_ramp"], hue) * ramp(*PARAMETERS["saturation_ramp"], saturation)

    # Flood candidates connected to the dry border, bridging a few dark gaps between leaves.
    candidates = Image.fromarray(byte((score > PARAMETERS["connected_candidate_threshold"]) * 255))
    candidates = candidates.filter(ImageFilter.MaxFilter(PARAMETERS["connectivity_dilation"]))
    connected = Image.new("L", (image.width + 2, image.height + 2))
    connected.paste(candidates, (1, 1))
    ImageDraw.Draw(connected).line((0, 0, image.width + 1, 0), fill=255)
    if name != "shore_edge.png":
        ImageDraw.Draw(connected).line((image.width + 1, 0, image.width + 1, image.height + 1), fill=255)
    ImageDraw.floodfill(connected, (0, 0), 128)
    reaches_land = np.asarray(connected)[1:-1, 1:-1] == 128
    selected = score * (reaches_land | (score >= PARAMETERS["detached_leaf_threshold"]))
    softened = Image.fromarray(byte(selected * 255)).filter(ImageFilter.GaussianBlur(PARAMETERS["feather_radius"]))
    mask = np.minimum(np.asarray(softened, dtype=float) / 255, allowed)

    # Remove only excess green around a partially retained leaf edge. Keep the red/blue soil variation.
    ceiling = rgb[..., 2] + PARAMETERS["soil_green_fraction"] * (rgb[..., 0] - rgb[..., 2])
    rgb[..., 1] -= np.maximum(rgb[..., 1] - ceiling, 0) * ramp(*PARAMETERS["decontamination_ramp"], mask)
    preview = Image.fromarray(np.dstack((byte(rgb), byte(alpha * (1 - mask)))))

    # Encode both fields under the original alpha so the production resampler preserves its support and crop.
    retained = Image.fromarray(np.dstack((byte(rgb * (1 - mask[..., None])), alpha)))
    replacement = Image.fromarray(np.dstack((np.repeat(byte(255 * mask)[..., None], 3, axis=-1), alpha)))
    return Image.fromarray(byte(255 * mask)), preview, retained, replacement


def tiles_from_sources(original, retained, replacement, original_atlas=None, static_atlas=None):
    bed, _, original_parts, original_profile = water.components(original)
    _, _, retained_parts, retained_profile = water.components(retained)
    _, _, mask_parts, mask_profile = water.components(replacement)
    keys = list(water.configurations())
    base = np.asarray(original_atlas if original_atlas is not None else Image.open(BOARD / "Water/water-atlas.png").convert("RGBA"))
    static = np.asarray(static_atlas if static_atlas is not None else Image.open(BOARD / "Water/water-static.png").convert("RGB"))
    if len(keys) != 47 or base.shape != (6 * STRIDE, COLS * STRIDE, 4):
        raise ValueError("Unexpected production atlas layout")
    mask_atlas = np.zeros(base.shape[:2], dtype=np.uint8)
    bank_atlas = np.zeros_like(base)
    masks, banks, baselines = {}, {}, {}
    for index, key in enumerate(keys):
        original_bank = water.assemble(*key, original_parts, original_profile)
        retained_bank = water.assemble(*key, retained_parts, retained_profile)
        replace_bank = water.assemble(*key, mask_parts, mask_profile)
        if not (np.array_equal(retained_bank[..., 3], original_bank[..., 3])
                and np.array_equal(replace_bank[..., 3], original_bank[..., 3])):
            raise ValueError(f"Component projection changed coverage for {key}")
        y, x = (index // COLS) * STRIDE, (index % COLS) * STRIDE
        slot = np.s_[y:y + STRIDE, x:x + STRIDE]
        core = np.s_[y + PAD:y + PAD + SIZE, x + PAD:x + PAD + SIZE]
        art, fallback = water.draw_tile(bed, original_bank)
        if not np.array_equal(art, base[core]) or not np.array_equal(fallback, static[core]):
            raise ValueError(f"Supplied art no longer reproduces the production tile {key}")
        coverage = original_bank[..., 3]
        fraction = np.divide(replace_bank[..., 0], coverage, where=coverage > 0, out=np.zeros_like(coverage))
        mask = byte(np.where(art[..., 3] > 0, np.clip(fraction, 0, 1), 0) * 255)
        retained_rgb = np.minimum(retained_bank[..., :3], (coverage * (1 - mask / 255))[..., None])
        bank = np.dstack((byte(retained_rgb * 255), art[..., 3]))
        masks[key], banks[key], baselines[key] = mask, bank, fallback
        mask_atlas[slot] = np.pad(mask, PAD, mode="edge")
        bank_atlas[slot] = np.pad(bank, ((PAD, PAD), (PAD, PAD), (0, 0)), mode="edge")
    if not np.array_equal(bank_atlas[..., 3], base[..., 3]):
        raise ValueError("Experimental water coverage differs from the production atlas")
    water.verify_joins(masks)
    water.verify_joins(banks)
    return bed, masks, banks, baselines, Image.fromarray(mask_atlas), Image.fromarray(bank_atlas)


def composite(bed, bank, mask, ground, baseline):
    coverage = bank[..., 3:] / 255
    replacement = mask[..., None] / 255
    # Ground uses unrotated local tile coordinates. Preserve the bed beneath the surviving bank.
    rgb = bank[..., :3] + bed * (1 - coverage) * (1 - replacement) + ground * replacement
    water_tint = .49 * (1 - coverage) * (1 - replacement)
    result = byte(rgb * (1 - water_tint) + np.array([42, 178, 197]) * water_tint)
    # Preserve the shipped static water and bank wherever the extraction has no weight.
    return np.where(replacement > 0, result, baseline)


def read_ground():
    return {
        family: [
            np.asarray(Image.open(BOARD / f"{family}_base_{i:02}.png").convert("RGB"))
            for i in range(1, count + 1)
        ]
        for family, count in (("grass", 4), ("snow", 2))
    }


def verify_filtering(atlas, tiles):
    data = np.asarray(atlas)
    for index, tile in enumerate(tiles):
        y, x = (index // COLS) * STRIDE + PAD, (index % COLS) * STRIDE + PAD
        for patch, edge in (
            (data[y - PAD:y + 1, x:x + SIZE], tile[0]),
            (data[y + SIZE - 1:y + SIZE + PAD, x:x + SIZE], tile[-1]),
            (data[y:y + SIZE, x - PAD:x + 1].swapaxes(0, 1), tile[:, 0]),
            (data[y:y + SIZE, x + SIZE - 1:x + SIZE + PAD].swapaxes(0, 1), tile[:, -1]),
        ):
            # Any bilinear blend across the tile boundary samples identical extended edge texels.
            if not np.all(patch == edge):
                raise ValueError(f"Invalid edge padding in slot {index}")
        for dy in (-1, SIZE):
            for dx in (-1, SIZE):
                expected = tile[np.clip(dy, 0, SIZE - 1), np.clip(dx, 0, SIZE - 1)]
                if not np.array_equal(data[y + dy, x + dx], expected):
                    raise ValueError(f"Invalid corner padding in slot {index}")


def verify_composites(bed, banks, masks, baselines, grounds):
    dry_samples = 0
    for (shore, inner), mask in masks.items():
        for side in range(4):
            if shore & (1 << side):
                edge = np.rot90(mask, side)[0]
                if not np.all(edge == 255):
                    raise ValueError(f"Replacement falls short of the land-facing edge for {(shore, inner)}")
                dry_samples += len(edge)
    for family, variants in grounds.items():
        for a in variants:
            for b in variants:
                if not np.array_equal(a[-1], b[0]) or not np.array_equal(a[:, -1], b[:, 0]):
                    raise ValueError(f"{family} production ground texture join differs")
        for ground in variants:
            composed = {key: composite(bed, bank, masks[key], ground, baselines[key]) for key, bank in banks.items()}
            water.verify_joins(composed)
            verify_intersections(composed, ground)
            for key, tile in composed.items():
                full_ground = masks[key] == 255
                open_water = banks[key][..., 3] == 0
                if not np.array_equal(tile[full_ground], ground[full_ground]):
                    raise ValueError(f"{family} ground changed local tile coordinates for {key}")
                if not np.array_equal(tile[open_water], baselines[key][open_water]):
                    raise ValueError(f"Open riverbed changed for {key}")
    return dry_samples


def verify_intersections(composed, ground):
    neighbors = [(x, y) for y in range(3) for x in range(3) if (x, y) != (1, 1)]
    for bits in range(256):
        wet = {(1, 1), *(point for i, point in enumerate(neighbors) if bits & (1 << i))}
        for y in range(2):
            for x in range(2):
                corners = []
                for dy in range(2):
                    for dx in range(2):
                        point = x + dx, y + dy
                        tile = composed[topology(wet, *point)] if point in wet else ground
                        corners.append(tile[0 if dy else -1, 0 if dx else -1])
                if not np.all(np.asarray(corners) == corners[0]):
                    raise ValueError(f"Four-tile intersection differs for neighborhood {bits}, junction {(x, y)}")


def checker(size, cell=16):
    y, x = np.ogrid[:size[1], :size[0]]
    pixels = np.where((x // cell + y // cell) % 2 == 0, 198, 229).astype(np.uint8)
    return Image.fromarray(pixels).convert("RGBA")


def sheet(labels, rows, panel_size, row_labels=None):
    width, _ = panel_size
    margin, header, between = 14, 32, 26
    prepared = []
    for row in rows:
        panels = [panel.copy() for panel in row]
        for panel in panels:
            panel.thumbnail(panel_size, water.LANCZOS)
        prepared.append(panels)
    heights = [max(panel.height for panel in panels) for panels in prepared]
    document = Image.new("RGB", (margin + len(labels) * (width + margin),
                                  margin + header + sum(row + between for row in heights)), "#16273a")
    draw = ImageDraw.Draw(document)
    for i, label in enumerate(labels):
        draw.text((margin + i * (width + margin), margin), label, fill="#edf5ff")
    y = margin + header
    for row_index, row in enumerate(prepared):
        if row_labels:
            draw.text((margin, y - 15), row_labels[row_index], fill="#a9c9e7")
        for i, image in enumerate(row):
            x = margin + i * (width + margin) + (width - image.width) // 2
            document.paste(image.convert("RGB"), (x, y + (heights[row_index] - image.height) // 2))
        y += heights[row_index] + between
    return document


def component_panels(original, mask, bank):
    bbox = original.getchannel("A").getbbox()
    original, mask, bank = [layer.crop(bbox) for layer in (original, mask, bank)]
    preview_size = tuple(round(dimension * 240 / max(original.size)) for dimension in original.size)
    original, mask, bank = [layer.resize(preview_size, water.LANCZOS) for layer in (original, mask, bank)]
    transparency = checker(preview_size, 12)
    return [Image.alpha_composite(transparency, original), mask, Image.alpha_composite(transparency, bank)]


def topology(wet, x, y):
    # Same dry-side and diagonal normalization as build-water.verify_joins and WaterLayout.
    cardinals = ((x, y - 1), (x + 1, y), (x, y + 1), (x - 1, y))
    diagonals = ((x + 1, y - 1), (x + 1, y + 1), (x - 1, y + 1), (x - 1, y - 1))
    dry = [cell not in wet for cell in cardinals]
    return (sum(1 << i for i in range(4) if dry[i]),
            sum(1 << i for i in range(4) if not dry[i] and not dry[(i + 1) % 4] and diagonals[i] not in wet))


def battlefield(rows, tiles, family):
    width, height = len(rows[0]), len(rows)
    image = Image.new("RGBA", (width * SIZE, height * SIZE))
    ground = Image.open(BOARD / f"{family}_base_01.png").convert("RGBA")
    # Preserve the appearance of PR #40's historical comparison after the bridge art milestone.
    legacy = water.ROOT / "Documentation/assets/10b/bridge-reference/bridge-ew.png"
    deck = Image.new("RGBA", (SIZE, SIZE))
    with Image.open(legacy) as source:
        deck.paste(source.convert("RGBA").crop((0, 29, SIZE, 99)), (0, 29))
    mountain_name = "mountain_snow_01.png" if family == "snow" else "mountain-plain.png"
    mountain = Image.open(BOARD / mountain_name).convert("RGBA")
    tree_name = "tree_snow_01.png" if family == "snow" else "tree_base_01.png"
    tree = Image.open(BOARD / tree_name).convert("RGBA")
    tree.thumbnail((122, 122), water.LANCZOS)
    wet = {(x, y) for y, row in enumerate(rows) for x, char in enumerate(row) if char in "~="}
    for y, row in enumerate(rows):
        for x, char in enumerate(row):
            origin = (x * SIZE, y * SIZE)
            tile = Image.fromarray(tiles[topology(wet, x, y)]) if (x, y) in wet else ground
            if char == "^":
                tile = mountain
            image.paste(tile, origin)
            if char == "=":
                image.alpha_composite(deck, origin)
            if char == "T":
                image.alpha_composite(tree, (origin[0] + (SIZE - tree.width) // 2, origin[1] + (SIZE - tree.height) // 2))
    return image


PATTERNS = {
    "rivers": [
        ("Straight river", ("........", "........", "~~~~~~~~", "~~~~~~~~", "........", "........")),
        ("River bend", ("........", "~~......", ".~~~~...", "....~...", "....~~~~", "........")),
        ("Narrow river", ("...~....", "...~....", "...~....", "...~....", "...~....", "...~....")),
        ("Wider river", ("..~~~...", "..~~~...", "..~~~...", "..~~~...", "..~~~...", "..~~~...")),
    ],
    "lakes": [
        ("Small lake", ("........", "........", "..~~~...", "..~~~...", "........", "........")),
        ("Large lake with an inlet", ("........", ".~~~~~~.", ".~~..~~.", ".~~.~~~.", ".~~~~~~.", "........")),
        ("Irregular shoreline", ("........", ".~~.....", ".~~~~.~.", "..~~~~~.", "..~.~~..", "........")),
    ],
    "crossings": [
        ("Water beneath a bridge", ("...~....", "...~....", "...=....", "...~....", "...~....", "...~....")),
        ("Water beside forest and mountain", ("...T~...", ".T..~^..", "...~~^..", "..~~^...", "..~T....", "..~.....")),
    ],
}


def build(directory):
    approved = read_sources(directory)
    retained = dict(approved)
    replacement = dict(approved)
    output = {}
    panels = []
    for name in LIMITS:
        mask, bank, retained[name], replacement[name] = extract(name, approved[name])
        stem = Path(name).stem
        output[f"{stem}_ground_mask.png"] = mask
        output[f"{stem}_bank.png"] = bank
        panels.append(component_panels(approved[name], mask, bank))
    bed, masks, banks, baselines, mask_atlas, bank_atlas = tiles_from_sources(approved, retained, replacement)
    grounds = read_ground()
    verify_filtering(mask_atlas, list(masks.values()))
    verify_filtering(bank_atlas, list(banks.values()))
    dry_samples = verify_composites(bed, banks, masks, baselines, grounds)
    output["shore-ground-mask-atlas.png"] = mask_atlas
    output["shore-bank-atlas.png"] = bank_atlas
    composites = {family: {key: composite(bed, bank, masks[key], variants[0], baselines[key]) for key, bank in banks.items()}
                  for family, variants in grounds.items()}
    neighborhoods = [((water.N, 0), (0, 0, 128, 36)), ((water.N | water.E, 0), (64, 0, 128, 64)),
                     ((0, 1), (96, 0, 128, 32))]
    for row, (key, box) in zip(panels, neighborhoods):
        for tiles in (baselines, composites["grass"], composites["snow"]):
            crop = Image.fromarray(tiles[key]).crop(box)
            row.append(crop.resize(tuple(round(d * 240 / max(crop.size)) for d in crop.size), water.LANCZOS))
    output["components.png"] = sheet(
        ["Approved source crop", "Source replacement mask", "Extracted source bank",
         "Current assembly", "Assembled over grass", "Assembled over snow"],
        panels, (240, 240), ["Straight north strip", "Outer northeast corner", "Inner northeast corner"])
    for name, patterns in PATTERNS.items():
        rows = [[battlefield(pattern, tiles, family)
                 for family in ("grass", "snow") for tiles in (baselines, composites[family])]
                for _, pattern in patterns]
        output[f"{name}.png"] = sheet(["Current on grass", "Extracted on grass", "Current on snow", "Extracted on snow"],
                                       rows, (320, 240), [label for label, _ in patterns])
    return output, dry_samples


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("sources", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--check", action="store_true")
    args = parser.parse_args()
    output_dir = args.output.resolve()
    assets = water.ROOT / "Assets"
    if output_dir == assets or assets in output_dir.parents:
        raise ValueError("Experimental shoreline files belong outside production assets")
    images, dry_samples = build(args.sources)
    parameters = {
        "sources": SOURCES,
        "parameters": PARAMETERS,
        "water_shape_count": 47,
        "tile_texels": SIZE,
        "atlas_padding_texels": PAD,
        "verified_neighborhoods_per_field": 256,
        "verified_intersections_per_ground_texture": 1024,
        "fully_replaced_dry_edge_samples": dry_samples,
        "outputs": {name: {"size": image.size, "mode": image.mode,
                            "pixel_sha256": hashlib.sha256(image.tobytes()).hexdigest()}
                    for name, image in images.items()},
    }
    metadata = json.dumps(parameters, indent=2) + "\n"
    manifest = output_dir / "extraction.json"
    if args.check:
        for name, expected in images.items():
            with Image.open(output_dir / name) as actual:
                if (actual.size, actual.mode, actual.tobytes()) != (expected.size, expected.mode, expected.tobytes()):
                    raise ValueError(f"{name}: committed pixels differ")
        if manifest.read_text(encoding="utf-8") != metadata:
            raise ValueError("Extraction manifest differs")
    else:
        output_dir.mkdir(parents=True, exist_ok=True)
        for name, image in images.items():
            image.save(output_dir / name, optimize=True)
        manifest.write_text(metadata, encoding="utf-8", newline="\n")
    print("Verified production RGBA and fallback pixels, 47 shapes, padding, and 256 neighborhoods per field.")
    print(f"Verified {dry_samples} dry-side edge samples and 1,024 four-tile intersections per ground texture.")


if __name__ == "__main__":
    main()
