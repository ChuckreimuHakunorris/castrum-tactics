#!/usr/bin/env python3
"""Build the RGB deformation weights for the existing 104-pixel knight."""

from pathlib import Path

from PIL import Image, ImageDraw, ImageFilter


ROOT = Path(__file__).resolve().parents[2]
ART = ROOT / "Assets/Sprites/Board"
SIZE = 104

# Include transparent pixels beside the plume and cape for inverse UV sampling.
PLUME = [(33, 24), (35, 10), (44, -3), (64, -6), (81, 3), (87, 17),
         (88, 34), (79, 41), (66, 34), (61, 25), (55, 24), (47, 28), (39, 28)]
CAPE = [(12, 72), (20, 72), (22, 79), (22, 94), (15, 98), (7, 91), (9, 80)]


def smooth(low, high, value):
    fraction = min(1.0, max(0.0, (value - low) / (high - low)))
    return fraction * fraction * (3 - 2 * fraction)


def region(points):
    image = Image.new("L", (SIZE, SIZE))
    ImageDraw.Draw(image).polygon(points, fill=255)
    return image


def weights(x, y, plume, cape):
    # The upper plate rises as a unit. Blend out around the gripping hand and knees.
    # Give the upper shield a mostly uniform lift and taper toward its lower point.
    upper = smooth(24, 37, x) * (
        1 - smooth(72, 92, y) * (1 - smooth(54, 60, x) * (1 - smooth(94, 99, y)))
    )
    upper *= 1 - smooth(87, 95, y)
    # Pin the plume around its gold attachment and fade toward rigid helmet texels.
    attachment = smooth(4, 25, ((x - 51) ** 2 + (y - 25) ** 2) ** 0.5)
    helmet_clearance = max(1 - smooth(20, 27, y), smooth(62, 70, x) * (1 - smooth(35, 41, y)))
    head = plume * attachment * helmet_clearance
    # The exposed red cloth is on the outside of the spear. Its free hem can flex.
    hem = cape * smooth(72, 87, y) * (1 - smooth(17, 22, x)) * (1 - smooth(92, 95, y))
    return tuple(round(255 * value) for value in (head, upper, hem))


def main():
    with Image.open(ART / "knight_base.png") as base:
        if base.size != (SIZE, SIZE):
            raise ValueError(f"Re-author the region coordinates for knight dimensions {base.size}.")
    plume = region(PLUME).filter(ImageFilter.GaussianBlur(2))
    cape = region(CAPE).filter(ImageFilter.GaussianBlur(1.5))
    result = Image.new("RGB", (SIZE, SIZE))
    result.putdata([
        weights(x, y, plume.getpixel((x, y)) / 255, cape.getpixel((x, y)) / 255)
        for y in range(SIZE) for x in range(SIZE)
    ])
    result.save(ART / "knight_idle_weights.png", optimize=True)


if __name__ == "__main__":
    main()
