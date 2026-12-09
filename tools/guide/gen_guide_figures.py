"""Draw the user guide's figures as draw.io files.

Usage: python3 gen_guide_figures.py <output folder>
Writes workflow.drawio, controls.drawio, planner-window.drawio and compact-view.drawio. The colours are the mod's own
(MachineGridPlanner.Mod/UI/Palette.cs); module names and numbers are made up for the illustration.
"""
import os
import sys
from xml.sax.saxutils import escape

FONT = "Helvetica"
WIN = "#443944"
FRAME = "#A36F60"
FRAME_OUT = "#381E22"
PANEL = "#3B323A"
ROW = "#4D424F"
TEXT = "#E0DAD5"
DIM = "#B3CBC2"
WARN = "#C47959"
SEL = "#3E544F"
MINT = "#9FC2B5"
BTN = "#A8AEA5"
BTN_EDGE = "#2E2A2E"
BTN_TEXT = "#2B2629"
EMPTY = "#2E262E"
LOCKED = "#171217"
EDGE = "#76646F"
BADGE = "#E8A33D"
PAGE = "#FFFFFF"
INK = "#2B2629"
COLORS = {"red": ("#E08068", "#7A3A2C"), "yellow": ("#D9B44A", "#6E5A1C"), "green": ("#86B85A", "#3D5E22"),
          "purple": ("#9A78C0", "#4E3A66"), "grey": ("#8E8A8E", "#4A464A")}


class Figure:
    def __init__(self):
        self.cells = []

    def _add(self, x, y, w, h, label, style):
        i = f"c{len(self.cells) + 2}"
        value = escape(label, {'"': "&quot;", "\n": "&#10;"})
        self.cells.append(f'<mxCell id="{i}" value="{value}" style="{style}" vertex="1" parent="1">'
                          f'<mxGeometry x="{x}" y="{y}" width="{w}" height="{h}" as="geometry"/></mxCell>')
        return i

    def text(self, x, y, w, h, label, size=13, color=TEXT, bold=False, align="left", valign="middle", wrap=False):
        return self._add(x, y, w, h, label,
                         f"text;html=0;whiteSpace={'wrap' if wrap else 'nowrap'};align={align};verticalAlign={valign};"
                         f"fontSize={size};fontFamily={FONT};fontColor={color};fontStyle={1 if bold else 0};spacing=0;")

    def rect(self, x, y, w, h, fill, stroke="none", label="", size=12, color=TEXT, bold=False, sw=1, rounded=0,
             dashed=False, opacity=100, align="center"):
        return self._add(x, y, w, h, label,
                         f"rounded={1 if rounded else 0};arcSize={rounded};absoluteArcSize=1;whiteSpace=wrap;html=0;"
                         f"fillColor={fill};strokeColor={stroke};strokeWidth={sw};fontSize={size};fontColor={color};"
                         f"fontStyle={1 if bold else 0};fontFamily={FONT};align={align};opacity={opacity};"
                         f"{'dashed=1;dashPattern=6 4;' if dashed else ''}")

    def ellipse(self, x, y, w, h, fill, stroke="none", label="", size=12, color=TEXT, bold=False):
        return self._add(x, y, w, h, label,
                         f"ellipse;whiteSpace=wrap;html=0;fillColor={fill};strokeColor={stroke};fontSize={size};"
                         f"fontColor={color};fontStyle={1 if bold else 0};fontFamily={FONT};")

    def arrow(self, x1, y1, x2, y2, color=INK, width=2):
        i = f"c{len(self.cells) + 2}"
        self.cells.append(f'<mxCell id="{i}" style="endArrow=block;endFill=1;html=1;strokeColor={color};'
                          f'strokeWidth={width};" edge="1" parent="1"><mxGeometry relative="1" as="geometry">'
                          f'<mxPoint x="{x1}" y="{y1}" as="sourcePoint"/><mxPoint x="{x2}" y="{y2}" as="targetPoint"/>'
                          f'</mxGeometry></mxCell>')

    def button(self, x, y, w, h, label, size=13, disabled=False):
        self.rect(x, y, w, h, BTN_EDGE)
        self.rect(x + 2, y + 2, w - 4, h - 4, "#6E6A6C" if disabled else BTN, "#D2D6CE", label, size,
                  "#4A4548" if disabled else BTN_TEXT)

    def tab(self, x, y, w, h, label, selected, size=13):
        if selected:
            self.rect(x, y, w, h, SEL, MINT, label, size, TEXT, sw=2)
        else:
            self.button(x, y, w, h, label, size)

    def badge(self, x, y, n):
        self.ellipse(x, y, 28, 28, BADGE, "#FFFFFF", str(n), 15, "#FFFFFF", bold=True)

    def window(self, x, y, w, h, title, icons=True, title_size=20):
        self.rect(x - 4, y - 4, w + 8, h + 8, FRAME_OUT)
        self.rect(x - 2, y - 2, w + 4, h + 4, FRAME)
        self.rect(x, y, w, h, WIN)
        self.text(x + 14, y + 8, w - 120, 30, title, title_size)
        if icons:
            self.button(x + w - 74, y + 8, 30, 28, "─", 14)
            self.button(x + w - 40, y + 8, 30, 28, "✕", 14)

    def mouse(self, x, y, scale=1.0):
        """A mouse seen from above with its wheel highlighted."""
        w, h = 46 * scale, 70 * scale
        self.rect(x, y, w, h, "#F4F1EE", INK, sw=2, rounded=int(22 * scale))
        self.rect(x + w / 2 - 1, y + 2, 2, h * 0.42, INK)
        self.rect(x + w / 2 - 6 * scale, y + 10 * scale, 12 * scale, 20 * scale, BADGE, INK, sw=1.5,
                  rounded=int(6 * scale))

    def pointer(self, x, y):
        """A white arrow cursor whose tip is at (x, y)."""
        self._add(x - 2, y, 18, 26, "", "shape=mxgraph.basic.acute_triangle;html=1;fillColor=#FFFFFF;"
                  "strokeColor=#000000;strokeWidth=1.5;rotation=-28;dx=0.0;")

    def grid(self, x, y, cols, rows, cell, locked=(), fill=EMPTY, line="#4A3E49"):
        for r in range(rows):
            for c in range(cols):
                self.rect(x + c * cell, y + r * cell, cell, cell, LOCKED if (c, r) in locked else fill, line)

    def piece(self, x, y, cell, cells, color, label="", outline=None, label_size=16, opacity=100):
        fill, dark = COLORS[color]
        for c, r in cells:
            self.rect(x + c * cell + 3, y + r * cell + 3, cell - 6, cell - 6, fill, outline or dark,
                      sw=3 if outline else 1, opacity=opacity)
        if label:
            c, r = cells[0]
            self.text(x + c * cell, y + r * cell, cell, cell, label, label_size, BTN_TEXT, True, "center")

    def icon(self, x, y, cells, color, size=8):
        fill, _ = COLORS[color]
        for c, r in cells:
            self.rect(x + c * size, y + r * size, size - 1, size - 1, fill)

    def save(self, path, name):
        body = "".join(self.cells)
        xml = (f'<mxfile host="drawio"><diagram id="{name}" name="{name}"><mxGraphModel dx="1400" dy="900" grid="0" '
               f'gridSize="10" guides="1" tooltips="1" connect="1" arrows="1" fold="1" page="0" pageScale="1" '
               f'pageWidth="1200" pageHeight="800" background="{PAGE}" math="0" shadow="0"><root><mxCell id="0"/>'
               f'<mxCell id="1" parent="0"/>{body}</root></mxGraphModel></diagram></mxfile>')
        with open(path, "w", encoding="utf-8") as f:
            f.write(xml)


# Board used by the window and the compact view: 7 x 5, some cells locked by the machine
BOARD_LOCKED = {(0, 0), (6, 0), (3, 1), (2, 2), (4, 2), (3, 3), (0, 4), (6, 4)}
BOARD_PIECES = [
    ([(0, 1), (1, 1), (2, 1), (1, 2)], "red", "#1", None),
    ([(4, 0), (5, 0), (5, 1), (5, 2)], "yellow", "#2", None),
    ([(1, 4), (2, 4), (3, 4), (4, 4)], "grey", "M1", MINT),
    ([(6, 2), (6, 3), (5, 3)], "green", "#3", None),
    ([(0, 2), (0, 3), (1, 3)], "purple", "#4", None),
]


def board(fig, x, y, cell, opacity=100):
    fig.grid(x, y, 7, 5, cell, BOARD_LOCKED)
    for cells, color, label, outline in BOARD_PIECES:
        fig.piece(x, y, cell, cells, color, label, outline, int(cell * 0.27), opacity)


def workflow(out):
    fig = Figure()
    steps = [
        ("1", "Collect", "Hover each module you want\nto use and click the wheel.\nIt goes on your shortlist."),
        ("2", "Open", "Hover the machine and\nclick the wheel. The planner\nopens for that machine."),
        ("3", "Optimize", "Choose which stats count\nand press Optimize. The best\nlayout appears on the board."),
        ("4", "Place", "Shrink the window over the\nmachine and move the modules\nin by hand."),
    ]
    w, h, gap = 230, 150, 50
    for k, (n, title, body) in enumerate(steps):
        x = 20 + k * (w + gap)
        fig.rect(x, 20, w, h, WIN, FRAME, sw=3, rounded=10)
        fig.badge(x + 14, 34, n)
        fig.text(x + 52, 34, w - 60, 28, title, 18, TEXT, True)
        fig.text(x + 16, 76, w - 28, 84, body, 14, DIM, valign="top", wrap=True)
        if k < len(steps) - 1:
            fig.arrow(x + w + 6, 20 + h / 2, x + w + gap - 6, 20 + h / 2, INK, 3)
    fig.save(out, "workflow")


def inventory(fig, x, y, title):
    """A small game-like storage window with a few items."""
    fig.rect(x, y, 300, 210, "#3A3238", FRAME, sw=2)
    fig.text(x + 12, y + 6, 200, 24, title, 14)
    fig.grid(x + 12, y + 36, 7, 4, 38, fill="#2E262E")


def controls(out):
    fig = Figure()
    panels = [
        (20, "Add one module", "Hover a module, click the wheel"),
        (370, "Add many at once", "Box-select, then click the wheel"),
        (720, "Open the planner", "Hover a machine, click the wheel"),
    ]
    for x, title, sub in panels:
        fig.text(x, 10, 320, 28, title, 18, INK, True)
        fig.text(x, 38, 320, 22, sub, 14, "#5A5257")

    # Panel 1: one module
    x, y = 20, 72
    inventory(fig, x, y, "Storage")
    gx, gy, c = x + 12, y + 36, 38
    fig.piece(gx, gy, c, [(1, 0), (2, 0), (3, 0), (2, 1)], "red")
    fig.piece(gx, gy, c, [(5, 1), (5, 2), (6, 2)], "yellow")
    fig.piece(gx, gy, c, [(0, 2), (1, 2), (0, 3), (1, 3)], "green")
    fig.pointer(gx + 2.5 * c, gy + 0.5 * c)
    fig.mouse(x + 250, y + 228)
    fig.rect(x, y + 228, 230, 40, PANEL, EDGE, "Added to the shortlist as #3", 15, TEXT)

    # Panel 2: box selection
    x = 370
    inventory(fig, x, y, "Storage")
    gx = x + 12
    fig.piece(gx, gy, c, [(0, 0), (1, 0)], "purple")
    fig.piece(gx, gy, c, [(3, 0), (3, 1), (4, 1)], "red")
    fig.piece(gx, gy, c, [(1, 2), (2, 2), (2, 3)], "yellow")
    fig.piece(gx, gy, c, [(4, 3), (5, 3)], "green")
    fig.rect(gx + 6 * c + 4, gy + 4, c - 8, c - 8, "#C9B48A", "#6B5A3A", "ore", 10, BTN_TEXT)
    fig.rect(gx - 6, gy - 6, 6 * c + 12 + c, 4 * c + 12, "none", "#FFFFFF", sw=2, dashed=True)
    fig.pointer(gx + 7 * c, gy + 4 * c)
    fig.mouse(x + 250, y + 228)
    fig.rect(x, y + 228, 230, 58, PANEL, EDGE, "Added 4 modules,\nskipped 1 non-modules", 14, TEXT)

    # Panel 3: machine
    x = 720
    fig.rect(x + 30, y + 20, 140, 150, "#5C5A60", "#2A2628", sw=2, rounded=8)
    fig.rect(x + 50, y + 44, 100, 60, "#E08068", "#7A3A2C", sw=2, rounded=4)
    fig.text(x + 30, y + 120, 140, 30, "Furnace", 16, TEXT, True, "center")
    fig.pointer(x + 120, y + 74)
    fig.mouse(x + 250, y + 228)
    fig.arrow(x + 180, y + 95, x + 210, y + 95, INK, 3)
    fig.window(x + 210, y + 40, 90, 110, "", icons=False)
    fig.text(x + 214, y + 46, 84, 20, "Planner", 12, TEXT, True)
    fig.grid(x + 218, y + 72, 4, 3, 16)
    fig.rect(x, y + 228, 230, 40, PANEL, EDGE, "Opens Machine Grid Planner", 13, TEXT)
    fig.save(out, "controls")


def planner_window(out):
    fig = Figure()
    X, Y, W, H = 50, 30, 1280, 720
    fig.window(X, Y, W, H, "Machine Grid Planner · Furnace")
    fig.text(X + 14, Y + 42, 700, 24, "Hyper-tech Storage > Furnace · upgrade level 2 · 9 candidate modules", 14, DIM)
    fig.tab(X + 14, Y + 74, 100, 30, "Optimized", True)
    fig.tab(X + 120, Y + 74, 90, 30, "Current", False)
    fig.text(X + 222, Y + 74, 230, 30, "Click a module to lock it", 14)

    bx, by, cell = X + 14, Y + 114, 62
    board(fig, bx, by, cell)

    ty = by + 5 * cell + 12
    heads = [("Stat", 0), ("Now", 62), ("Best", 128), ("Scoring", 196), ("Target", 352), ("Rank", 412)]
    for label, dx in heads:
        fig.text(bx + dx, ty, 80, 24, label, 14, DIM)
    rows = [("Perf.", "12%", "64%", "Target", "60", "1"), ("Qual.", "0%", "31%", "Auto", "", "2"),
            ("Eff.", "-40%", "-8%", "Off", "", "")]
    for k, (stat, now, best, mode, target, rank) in enumerate(rows):
        ry = ty + 30 + k * 36
        fig.text(bx, ry, 60, 30, stat, 14)
        fig.text(bx + 62, ry, 60, 30, now, 14)
        fig.text(bx + 128, ry, 60, 30, best, 14)
        for j, m in enumerate(("Auto", "Target", "Off")):
            fig.tab(bx + 196 + j * 52, ry + 2, 50, 26, m, m == mode, 12)
        fig.rect(bx + 352, ry + 2, 54, 26, "#2B242B" if target else LOCKED, EDGE if target else "none", target, 13)
        fig.rect(bx + 412, ry + 2, 46, 26, "#2B242B" if rank else LOCKED, EDGE if rank else "none", rank, 13)

    rx = X + 500
    fig.tab(rx, Y + 74, 120, 30, "Shortlist (6)", True)
    fig.tab(rx + 126, Y + 74, 170, 30, "In this machine (1)", False)
    fig.text(rx, Y + 112, 560, 24, "Wheel-click a module to shortlist it · saved when you sleep", 14, DIM)
    for label, dx, w in [("All", 0, 44), ("Performance", 50, 110), ("Quality", 166, 76), ("Efficiency", 248, 92),
                         ("Special", 346, 76), ("Placed", 428, 70)]:
        fig.tab(rx + dx, Y + 144, w, 28, label, label == "All", 13)
    fig.tab(rx + 526, Y + 144, 210, 28, "From other machines (1): on", True, 13)
    ly = Y + 182
    fig.rect(rx, ly, 736, 372, PANEL, EDGE)
    items = [("#1", "Performance Module", "In Storage", "+16 / 0 / 0", "red", [(0, 0), (1, 0), (2, 0), (1, 1)], False),
             ("#2", "Refining Module", "In Storage", "-10 / +31 / -18", "yellow", [(0, 0), (1, 0), (1, 1), (1, 2)],
              False),
             ("#3", "Efficiency Module", "In Furnace 2", "0 / 0 / +22", "green", [(1, 0), (1, 1), (0, 1)], False),
             ("#4", "Quality Module", "In Storage", "0 / +20 / 0", "purple", [(0, 0), (0, 1), (1, 1)], False),
             ("#5", "Performance Module", "Stuck in another machine", "+19 / 0 / 0", "red",
              [(0, 0), (1, 0), (2, 0), (1, 1)], True)]
    for k, (num, name, where, stats, color, shape, warn) in enumerate(items):
        iy = ly + 6 + k * 65
        fig.rect(rx + 6, iy, 712, 60, ROW, EDGE)
        fig.icon(rx + 18, iy + 17, shape, color, 9)
        fig.text(rx + 60, iy + 15, 40, 30, num, 15)
        fig.text(rx + 110, iy + 5, 220, 26, name, 15)
        fig.text(rx + 110, iy + 31, 220, 22, where, 12, WARN if warn else DIM)
        fig.text(rx + 290, iy + 15, 120, 30, stats, 14)
        if not warn:
            fig.button(rx + 534, iy + 14, 84, 32, "Require", 13)
        fig.button(rx + 624, iy + 14, 84, 32, "Remove", 13)
    fig.rect(rx + 722, ly + 6, 8, 120, "#C9C4C0", rounded=4)

    # The stats in the machine's own units: a Furnace has only its energy (8 - 8 x E / 100)
    fig.text(X + 14, ty + 140, 460, 28, "Energy 11 → 8 /day", 14)
    sy = Y + 630
    fig.text(X + 14, sy, 480, 26, "Searching: 48,210 layouts checked · 3 searches in the background", 13)
    fig.rect(X + 500, sy + 4, 736, 16, LOCKED, EDGE)
    fig.rect(X + 502, sy + 6, 360, 12, MINT)
    fig.text(X + 500, sy + 22, 300, 20, "Stops by itself when this bar fills", 11, DIM)
    fig.button(X + 14, Y + 670, 110, 34, "Restart", 14)
    fig.button(X + 132, Y + 670, 80, 34, "Stop", 14)
    fig.button(X + W - 144, Y + 670, 130, 34, "Clear shortlist…", 14)

    # Numbered callouts, explained in the guide
    fig.badge(X - 40, Y + 8, 1)
    fig.badge(X + W - 110, Y - 18, 2)
    fig.badge(X - 40, Y + 76, 3)
    fig.badge(X - 40, by + 2 * cell + 16, 4)
    fig.badge(X - 40, ty + 60, 5)
    fig.badge(rx + 300, Y + 76, 6)
    fig.badge(rx + 744, Y + 144, 7)
    fig.badge(X + W + 12, ly + 24, 8)
    fig.badge(X + W + 12, ly + 6 + 4 * 65 + 14, 9)
    fig.badge(X + W + 12, sy, 10)
    fig.badge(X - 40, Y + 673, 11)
    fig.badge(X + W + 12, Y + 673, 12)
    fig.save(out, "planner-window")


def compact_view(out):
    fig = Figure()
    gx, gy, cell = 60, 150, 62
    # The machine's own window in the game, underneath
    fig.rect(gx - 30, gy - 130, 7 * cell + 60, 5 * cell + 230, "#3A3238", FRAME, sw=3)
    fig.text(gx - 16, gy - 124, 300, 30, "Furnace", 18, TEXT)
    fig.text(gx - 16, gy - 96, 300, 22, "(the machine's own window)", 13, DIM)
    fig.grid(gx, gy, 7, 5, cell, BOARD_LOCKED, fill="#2E262E")
    fig.piece(gx, gy, cell, [(1, 4), (2, 4), (3, 4), (4, 4)], "grey", "M1")

    # The shrunk planner laid over it, see-through
    ox, oy, ow, oh = gx - 14, gy - 52, 7 * cell + 28, 5 * cell + 104
    fig.rect(ox, oy, ow, oh, WIN, MINT, sw=2, opacity=55)
    fig.text(ox + 12, oy + 8, 220, 28, "Layout · Furnace", 15, TEXT)
    fig.button(ox + ow - 68, oy + 8, 28, 26, "⤢", 12)
    fig.button(ox + ow - 36, oy + 8, 28, 26, "✕", 12)
    for cells, color, label, outline in BOARD_PIECES:
        fig.piece(gx, gy, cell, cells, color, label, outline, 16, opacity=75)
    sy = gy + 5 * cell + 18
    fig.text(ox + 12, sy, 70, 24, "Opacity", 13, TEXT)
    fig.rect(ox + 90, sy + 10, 250, 4, EDGE)
    fig.ellipse(ox + 236, sy + 3, 18, 18, MINT, "#2B2629")

    # Numbered notes
    nx = gx + 7 * cell + 70
    notes = [(1, oy + 6, "The button next to ✕ switches between the full window and this small board."),
             (2, gy + 20, "Drag it over the machine's grid. The board is see-through, so the machine shows below."),
             (3, gy + 130, "Clicks pass through the board to the game: move the modules in as usual."),
             (4, sy - 4, "Opacity sets how see-through the board is.")]
    for n, ny, body in notes:
        fig.badge(nx, ny, n)
        fig.text(nx + 40, ny, 330, 80, body, 15, INK, valign="top", wrap=True)
    fig.badge(ox + ow - 82, oy - 18, 1)
    fig.badge(ox - 18, sy - 2, 4)
    fig.save(out, "compact-view")


if __name__ == "__main__":
    folder = sys.argv[1]
    os.makedirs(folder, exist_ok=True)
    workflow(os.path.join(folder, "workflow.drawio"))
    controls(os.path.join(folder, "controls.drawio"))
    planner_window(os.path.join(folder, "planner-window.drawio"))
    compact_view(os.path.join(folder, "compact-view.drawio"))
