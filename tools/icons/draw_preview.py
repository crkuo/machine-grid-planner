"""Draws the Workshop preview image MachineGridPlanner.Mod/preview.png (640 x 360, under 1 MB).

A 7 x 5 board in the mod's own colours with a few modules on it, and the mod's name beside it. Original art: no game
screenshot, no game sprite. Run from the repo root: python3 tools/icons/draw_preview.py
"""
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

OUT = Path("MachineGridPlanner.Mod/preview.png")
W, H = 640, 360

BACKGROUND = (0x3A, 0x30, 0x3A)
FRAME = (0x76, 0x64, 0x6F)
EMPTY = (0x2E, 0x26, 0x2E)
BLOCKED = (0x17, 0x12, 0x17)
OUTLINE = (0x23, 0x1C, 0x23)
TEXT = (0xE0, 0xDA, 0xD5)
DIM = (0xB3, 0xCB, 0xC2)
MINT = (0x9F, 0xC2, 0xB5)
RED, YELLOW, GREEN, PURPLE, GREY = (0xE0, 0x80, 0x68), (0xD9, 0xB4, 0x4A), (0x86, 0xB8, 0x5A), (0x9A, 0x78, 0xC0), (0x8E, 0x8A, 0x8E)

COLS, ROWS, CELL = 7, 5, 40
BOARD_X, BOARD_Y = 28, 80

BLOCKED_CELLS = {(0, 0), (6, 0), (0, 4), (6, 4)}
# (colour, cells, label, locked): cells are (column, row)
MODULES = [
    (RED, [(1, 0), (2, 0), (1, 1), (2, 1)], "M1", False),
    (YELLOW, [(3, 0), (4, 0), (5, 0), (3, 1)], "#2", False),
    (GREEN, [(0, 1), (0, 2), (0, 3)], "#3", False),
    (PURPLE, [(4, 1), (5, 1), (5, 2), (6, 1)], "M2", True),
    (RED, [(1, 2), (2, 2), (3, 2), (2, 3)], "#4", False),
    (GREY, [(6, 2), (6, 3)], "M3", False),
    (YELLOW, [(1, 3), (1, 4), (2, 4)], "#5", False),
    (GREEN, [(3, 3), (4, 3), (4, 2), (3, 4), (4, 4)], "#6", False),
    (RED, [(5, 3), (5, 4)], "#7", False),
]


def font(size, bold=False):
    name = "DejaVuSans-Bold.ttf" if bold else "DejaVuSans.ttf"
    return ImageFont.truetype(f"/usr/share/fonts/truetype/dejavu/{name}", size)


def cell_box(col, row):
    x, y = BOARD_X + col * CELL, BOARD_Y + row * CELL
    return x, y, x + CELL, y + CELL


def draw_board(d):
    d.rectangle((BOARD_X - 6, BOARD_Y - 6, BOARD_X + COLS * CELL + 5, BOARD_Y + ROWS * CELL + 5), fill=FRAME)
    for col in range(COLS):
        for row in range(ROWS):
            x0, y0, x1, y1 = cell_box(col, row)
            d.rectangle((x0, y0, x1 - 1, y1 - 1), fill=BLOCKED if (col, row) in BLOCKED_CELLS else EMPTY)
    label_font = font(15, bold=True)
    for colour, cells, label, locked in MODULES:
        cell_set = set(cells)
        for col, row in cells:
            x0, y0, x1, y1 = cell_box(col, row)
            d.rectangle((x0, y0, x1 - 1, y1 - 1), fill=colour)
        edge = MINT if locked else OUTLINE
        width = 3 if locked else 2
        # Outline only the sides that face outside the module, so it reads as one piece
        for col, row in cells:
            x0, y0, x1, y1 = cell_box(col, row)
            if (col, row - 1) not in cell_set:
                d.rectangle((x0, y0, x1 - 1, y0 + width - 1), fill=edge)
            if (col, row + 1) not in cell_set:
                d.rectangle((x0, y1 - width, x1 - 1, y1 - 1), fill=edge)
            if (col - 1, row) not in cell_set:
                d.rectangle((x0, y0, x0 + width - 1, y1 - 1), fill=edge)
            if (col + 1, row) not in cell_set:
                d.rectangle((x1 - width, y0, x1 - 1, y1 - 1), fill=edge)
        col, row = cells[0]
        x0, y0, x1, y1 = cell_box(col, row)
        d.text(((x0 + x1) / 2, (y0 + y1) / 2), label, font=label_font, fill=OUTLINE, anchor="mm")


def draw_text(d):
    x = BOARD_X + COLS * CELL + 36
    d.text((x, 84), "Machine Grid", font=font(34, bold=True), fill=TEXT)
    d.text((x, 130), "Planner", font=font(34, bold=True), fill=TEXT)
    d.rectangle((x, 188, x + 60, 191), fill=MINT)
    lines = ["Best layout for one machine", "from your Bag of modules.", "", "Wheel-click to add  ·  Optimize", "Display only, never moves items"]
    small = font(15)
    for i, line in enumerate(lines):
        d.text((x, 206 + i * 22), line, font=small, fill=DIM)


def main():
    image = Image.new("RGB", (W, H), BACKGROUND)
    d = ImageDraw.Draw(image)
    draw_board(d)
    draw_text(d)
    image.save(OUT, optimize=True)
    print(f"{OUT}: {OUT.stat().st_size} bytes")


if __name__ == "__main__":
    main()
