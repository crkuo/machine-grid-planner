"""Draws the window's shrink / expand title-bar icons as 20x20 pixel art, in the style of the game's close button
(grey plate, light top edge, shaded sides, dark outline, dark-red glyph with dark top pixels).

Usage: python3 tools/icons/draw_title_icons.py <output folder>
"""
import sys
from pathlib import Path

from PIL import Image

OUTLINE = (0x29, 0x22, 0x34, 255)
HIGHLIGHT = (0xD5, 0xD2, 0xB8, 255)
SHADE = (0x79, 0x74, 0x6E, 255)
PLATE = (0xA8, 0xAE, 0xA5, 255)
GLYPH = (0x64, 0x34, 0x3B, 255)
SIZE = 20


def plate() -> Image.Image:
    im = Image.new("RGBA", (SIZE, SIZE), OUTLINE)
    for y in range(1, SIZE - 1):
        for x in range(1, SIZE - 1):
            im.putpixel((x, y), PLATE)
    for x in range(1, SIZE - 1):
        im.putpixel((x, 1), HIGHLIGHT)
        im.putpixel((x, SIZE - 2), SHADE)
    for y in range(2, SIZE - 1):
        im.putpixel((1, y), SHADE)
        im.putpixel((SIZE - 2, y), SHADE)
    return im


def fill(im: Image.Image, x0: int, y0: int, x1: int, y1: int, color) -> None:
    for y in range(y0, y1 + 1):
        for x in range(x0, x1 + 1):
            im.putpixel((x, y), color)


def minimize() -> Image.Image:
    im = plate()
    fill(im, 5, 11, 14, 11, OUTLINE)  # dark top edge, like the close glyph's
    fill(im, 5, 12, 14, 14, GLYPH)
    return im


def maximize() -> Image.Image:
    im = plate()
    fill(im, 5, 4, 14, 4, OUTLINE)
    fill(im, 5, 5, 14, 7, GLYPH)      # thick top bar, a window's title
    fill(im, 5, 8, 6, 15, GLYPH)
    fill(im, 13, 8, 14, 15, GLYPH)
    fill(im, 5, 14, 14, 15, GLYPH)
    return im


if __name__ == "__main__":
    out = Path(sys.argv[1])
    out.mkdir(parents=True, exist_ok=True)
    minimize().save(out / "title_minimize.png")
    maximize().save(out / "title_maximize.png")
