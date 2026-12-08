"""Generate the in-game optimizer window wireframe as draw.io XML.

Usage: python3 gen_wireframe.py <output.drawio>
"""
import sys
from xml.sax.saxutils import escape

cells = []
_next = [2]


def nid():
    _next[0] += 1
    return f"c{_next[0]}"


def box(x, y, w, h, label="", style=""):
    i = nid()
    cells.append(
        f'<mxCell id="{i}" value="{escape(label, {chr(34): "&quot;"})}" style="{style}" vertex="1" parent="1">'
        f'<mxGeometry x="{x}" y="{y}" width="{w}" height="{h}" as="geometry"/></mxCell>'
    )
    return i


def text(x, y, w, h, label, size=12, color="#EEEEEE", bold=False, align="left", valign="middle"):
    style = (
        f"text;html=0;whiteSpace=nowrap;align={align};verticalAlign={valign};fontSize={size};"
        f"fontColor={color};fontStyle={1 if bold else 0};spacing=0;"
    )
    return box(x, y, w, h, label, style)


def rect(x, y, w, h, fill, stroke="none", label="", size=11, color="#111111", rounded=0, bold=False, dashed=False, sw=1):
    style = (
        f"rounded={1 if rounded else 0};arcSize={rounded};whiteSpace=wrap;html=0;fillColor={fill};strokeColor={stroke};"
        f"fontSize={size};fontColor={color};fontStyle={1 if bold else 0};strokeWidth={sw};"
        f"{'dashed=1;' if dashed else ''}"
    )
    return box(x, y, w, h, label, style)


def note_dot(x, y, n):
    rect(x, y, 22, 22, "#E8590C", "none", str(n), 12, "#FFFFFF", rounded=50, bold=True)


RED, YEL, GRN, WHT, LOCK = "#FF4D4D", "#FFD400", "#3CB043", "#E0E0E0", "#555555"
BG, PANEL, CARD, LINE, DIM = "#1B1B1B", "#262626", "#303030", "#4A4A4A", "#9A9A9A"

# ---------------------------------------------------------------- title + legend
text(20, 14, 900, 30, "In-game optimizer window: wireframe (for review)", 20, "#222222", True)
text(20, 44, 900, 20, "Opened from a machine in the game · Layout only shows the result, the player places by hand · My Bag is stored locally (per save)", 12, "#555555")
lx = 1250
for k, (c, name) in enumerate([(RED, "Performance (red)"), (YEL, "Quality (yellow)"), (GRN, "Efficiency (green)"), (WHT, "Node / special"), (LOCK, "Blocked cell")]):
    rect(lx + (k % 3) * 115, 16 + (k // 3) * 24, 16, 16, c, "#333333")
    text(lx + 22 + (k % 3) * 115, 16 + (k // 3) * 24, 90, 16, name, 11, "#333333")
rect(lx + 2 * 115, 16 + 24, 16, 16, "#FFFFFF", "#E8590C", sw=2, dashed=True)
text(lx + 22 + 2 * 115, 16 + 24, 120, 16, "Placed in Layout", 11, "#333333")

# ---------------------------------------------------------------- frame A: in game
ax, ay, aw, ah = 20, 80, 440, 700
rect(ax, ay, aw, ah, "#F4F1EA", "#8C7B5A", rounded=2)
text(ax + 14, ay + 10, 400, 22, "A. Game screen (sketch)", 14, "#3A2F1A", True)

# toast
rect(ax + 60, ay + 44, 320, 30, "#203A20", "#3CB043", "✓ Added to Bag: Quality Module (Premium)  #12", 11, "#D8FFD8", rounded=8)
note_dot(ax + 30, ay + 48, 2)

# inventory grid
text(ax + 20, ay + 90, 300, 20, "Main backpack", 12, "#3A2F1A", True)
gx, gy, cs = ax + 20, ay + 114, 40
for r in range(5):
    for c in range(10):
        rect(gx + c * cs, gy + r * cs, cs, cs, "#D9D2C3", "#B8AD96")
# some module items
rect(gx + 0 * cs + 3, gy + 0 * cs + 3, 2 * cs - 6, 2 * cs - 6, YEL, "#7A6400")
rect(gx + 3 * cs + 3, gy + 0 * cs + 3, 3 * cs - 6, cs - 6, RED, "#7A0000")
rect(gx + 7 * cs + 3, gy + 1 * cs + 3, cs - 6, 2 * cs - 6, WHT, "#777777")
rect(gx + 1 * cs + 3, gy + 3 * cs + 3, 2 * cs - 6, cs - 6, GRN, "#1D5E1D")
rect(gx + 4 * cs + 3, gy + 2 * cs + 3, 2 * cs - 6, 2 * cs - 6, YEL, "#7A6400", sw=3)
# cursor + tooltip
text(gx + 5 * cs - 22, gy + 3 * cs + 4, 30, 30, "🖱", 22, "#000000")
rect(gx + 5 * cs + 4, gy + 3 * cs + 14, 190, 96, "#1E1E1E", "#777777", rounded=4)
text(gx + 5 * cs + 14, gy + 3 * cs + 22, 170, 18, "Quality Module (Premium)", 11, "#FFD400", True)
text(gx + 5 * cs + 14, gy + 3 * cs + 42, 170, 16, "Quality +8", 11, "#DDDDDD")
text(gx + 5 * cs + 14, gy + 3 * cs + 60, 170, 16, "Affix: Side Mount", 11, "#DDDDDD")
text(gx + 5 * cs + 14, gy + 3 * cs + 84, 170, 16, "Wheel-click: add / remove", 11, "#FFB070", True)
note_dot(gx + 4 * cs - 16, gy + 2 * cs - 8, 1)

# machine bay
text(ax + 20, ay + 340, 300, 20, "Machine Bay 1", 12, "#3A2F1A", True)
for k, (nm, hl) in enumerate([("Furnace 1", False), ("Furnace 2", True), ("AgeWell 1", False)]):
    mx = ax + 20 + k * 130
    rect(mx, ay + 366, 118, 118, "#CFC6B3", "#E8590C" if hl else "#8C7B5A", sw=3 if hl else 1)
    rect(mx + 34, ay + 380, 50, 50, "#8A8F99", "#555555")
    text(mx, ay + 440, 118, 30, nm, 12, "#3A2F1A", True, "center")
text(ax + 165, ay + 470, 40, 30, "🖱", 22, "#000000")
rect(ax + 150, ay + 500, 230, 74, "#1E1E1E", "#777777", rounded=4)
text(ax + 160, ay + 508, 210, 18, "Furnace 2", 11, "#EEEEEE", True)
text(ax + 160, ay + 528, 210, 16, "Inv. > Machine Bay 1 > Furnace 2", 10, "#AAAAAA")
text(ax + 160, ay + 550, 210, 16, "Wheel-click: open the optimizer", 11, "#FFB070", True)
note_dot(ax + 120, ay + 504, 3)

text(ax + 20, ay + 600, 400, 18, "* No wheel button? Use the backup key M (rebindable in Options).", 11, "#6B5D40")
text(ax + 20, ay + 620, 400, 18, "* Adding records the module's shape, colour, affix, Learning progress and uid.", 11, "#6B5D40")
text(ax + 20, ay + 640, 400, 18, "* Each save has its own Bag, stored in the mod's local data.", 11, "#6B5D40")

# ---------------------------------------------------------------- frame B: optimizer window
bx, by, bw, bh = 490, 80, 1120, 700
rect(bx, by, bw, bh, BG, "#000000", rounded=1)
rect(bx, by, bw, 38, "#111111", "none")
text(bx + 16, by + 4, 600, 30, "Machine Grid Planner — Furnace 2", 15, "#FFFFFF", True)
text(bx + 300, by + 4, 400, 30, "Inv. > Machine Bay 1 > Furnace 2", 11, DIM)
rect(bx + bw - 36, by + 7, 24, 24, "#3A3A3A", "none", "✕", 12, "#FFFFFF", rounded=4)
text(bx + bw - 210, by + 4, 160, 30, "Esc closes · drag the title bar to move", 10, DIM, align="right")
text(bx + bw - 210, by + 4, 160, 30, "", 10, DIM)

# --- B1 layout panel
px, py, pw, ph = bx + 16, by + 52, 500, 632
rect(px, py, pw, ph, PANEL, LINE, rounded=2)
text(px + 14, py + 10, 200, 20, "Layout", 13, "#FFFFFF", True)
note_dot(px + 74, py + 9, 4)
rect(px + 14, py + 38, 44, 44, "#8A8F99", "#555555")
text(px + 68, py + 38, 220, 22, "Furnace 2", 15, "#FFFFFF", True)
rect(px + 68, py + 62, 150, 20, "#3A3A3A", "none", "Upgraded once · 31 cells", 10, "#DDDDDD", rounded=8)
# tabs
rect(px + 290, py + 44, 96, 30, "#3A3A3A", LINE, "Current", 11, "#BBBBBB", rounded=6)
rect(px + 388, py + 44, 96, 30, "#2F4F2F", "#3CB043", "Optimized", 11, "#FFFFFF", rounded=6, bold=True)

# grid 7x5
g = 52
gx0 = px + (pw - 7 * g) // 2
gy0 = py + 96
rect(gx0 - 8, gy0 - 8, 7 * g + 16, 5 * g + 16, "#151515", "#3A3A3A", rounded=2)
locked = {(0, 0), (6, 0), (0, 4), (6, 4)}
for r in range(5):
    for c in range(7):
        if (c, r) in locked:
            rect(gx0 + c * g + 1, gy0 + r * g + 1, g - 2, g - 2, LOCK, "none", "🔒", 12, "#DDDDDD")
        else:
            rect(gx0 + c * g + 1, gy0 + r * g + 1, g - 2, g - 2, "#2B2B2B", "#3A3A3A")
pieces = [
    # (col, row, w, h, color, label)
    (1, 0, 3, 1, RED, "#5"),
    (4, 0, 2, 2, YEL, "#12"),
    (0, 1, 1, 3, GRN, "#2"),
    (1, 1, 2, 2, YEL, "#7"),
    (3, 1, 1, 2, WHT, "#9"),
    (6, 1, 1, 3, RED, "#3"),
    (1, 3, 3, 1, RED, "#11"),
    (4, 2, 2, 2, GRN, "#4"),
    (1, 4, 2, 1, YEL, "#8"),
    (3, 4, 3, 1, RED, "#1"),
]
for c, r, w, h, col, lab in pieces:
    rect(gx0 + c * g + 2, gy0 + r * g + 2, w * g - 4, h * g - 4, col, "#111111", lab, 12, "#111111", bold=True, sw=2)
text(gx0, gy0 + 5 * g + 12, 7 * g, 16, "A #number on a cell = the same module in the Bag on the right", 10, DIM, align="center")

# stat cards
sy = gy0 + 5 * g + 40
for k, (name, before, after, mode) in enumerate([
    ("PERFORMANCE", "+12", "+36", "Auto"),
    ("QUALITY", "+8", "+25", "Target"),
    ("EFFICIENCY", "+16", "+3", "Off"),
]):
    cx = px + 14 + k * 160
    rect(cx, sy, 152, 118, CARD, LINE, rounded=4)
    text(cx, sy + 6, 152, 16, name, 9, DIM, align="center")
    text(cx, sy + 24, 152, 24, f"{before}  →  {after}", 15, "#FFFFFF", True, "center")
    for j, seg in enumerate(["Auto", "Target", "Off"]):
        on = seg == mode
        rect(cx + 6 + j * 47, sy + 56, 46, 22, "#2F4F2F" if on else "#3A3A3A", "#3CB043" if on else "none", seg, 10,
             "#FFFFFF" if on else "#AAAAAA", rounded=4)
    if mode == "Target":
        text(cx + 8, sy + 86, 60, 22, "Target", 10, DIM)
        rect(cx + 50, sy + 86, 60, 22, "#1E1E1E", "#777777", "20 %", 11, "#FFFFFF", rounded=3)
    else:
        text(cx, sy + 86, 152, 22, "Maximize" if mode == "Auto" else "Not scored", 10, DIM, align="center")
note_dot(px + 470, sy - 6, 5)
# priority row
pry = sy + 128
text(px + 14, pry, 70, 24, "Rank", 11, DIM)
for k, nm in enumerate(["Perf.", "Qual.", "Eff."]):
    rect(px + 80 + k * 86, pry, 76, 24, "#3A3A3A", LINE, f"⋮⋮ {nm}", 11, "#EEEEEE", rounded=4)
    if k < 2:
        text(px + 157 + k * 86, pry, 10, 24, "›", 12, DIM)
text(px + 340, pry, 150, 24, "drag to reorder", 10, DIM)

# --- B2 bag panel
qx, qy, qw, qh = bx + 532, by + 52, 572, 632
rect(qx, qy, qw, qh, PANEL, LINE, rounded=2)
text(qx + 14, qy + 10, 300, 20, "My Bag", 13, "#FFFFFF", True)
text(qx + 100, qy + 10, 300, 20, "save_7 · 18 modules · 10 placed", 11, DIM)
note_dot(qx + qw - 34, qy + 9, 6)
text(qx + 14, qy + 34, 540, 18, "Wheel-click a module in the game to add it; ✕ on a card removes it.", 11, "#FFB070")
for k, (lab, on) in enumerate([("All", True), ("Perf.", False), ("Qual.", False), ("Eff.", False), ("Special", False), ("Placed", False)]):
    rect(qx + 14 + k * 70, qy + 60, 64, 24, "#2F4F2F" if on else "#3A3A3A", "#3CB043" if on else "none", lab, 10,
         "#FFFFFF" if on else "#BBBBBB", rounded=10)

tiles = [
    ("#1", "Overclock", "+36 / 0 / −44", RED, (3, 1), True),
    ("#2", "Efficiency", "0 / 0 / +16", GRN, (1, 3), True),
    ("#3", "Performance", "+16 / 0 / 0", RED, (1, 3), True),
    ("#4", "Eco", "−16 / 0 / +32", GRN, (2, 2), True),
    ("#5", "Performance", "+16 / 0 / 0", RED, (3, 1), True),
    ("#6", "Refinement", "−8 / +25 / −15", YEL, (2, 2), False),
    ("#7", "Quality", "0 / +8 / 0", YEL, (2, 2), True),
    ("#8", "Quality", "0 / +6 / 0", YEL, (2, 1), True),
    ("#9", "Node (Medium)", "Adjacent +", WHT, (1, 2), True),
    ("#10", "Overclock 5-cell", "+45 / 0 / −55", RED, (3, 2), False),
    ("#11", "Performance", "+16 / 0 / 0", RED, (3, 1), True),
    ("#12", "Quality ✦Side", "0 / +8 / 0", YEL, (2, 2), True),
]
tw, th = 128, 112
for k, (num, nm, st, col, (sw_, sh_), placed) in enumerate(tiles):
    tx = qx + 14 + (k % 4) * (tw + 10)
    ty = qy + 96 + (k // 4) * (th + 10)
    rect(tx, ty, tw, th, CARD, "#E8590C" if placed else LINE, rounded=4, sw=2 if placed else 1, dashed=placed)
    text(tx + 8, ty + 6, 40, 16, num, 11, "#FFFFFF", True)
    rect(tx + tw - 22, ty + 5, 16, 16, "#444444", "none", "✕", 9, "#DDDDDD", rounded=3)
    m = 12
    ox = tx + (tw - sw_ * m) // 2
    for i in range(sw_):
        for j in range(sh_):
            rect(ox + i * m, ty + 26 + j * m, m - 1, m - 1, col, "#111111")
    text(tx, ty + 66, tw, 16, nm, 10, "#EEEEEE", True, "center")
    text(tx, ty + 84, tw, 16, st, 10, DIM, align="center")
text(qx + 14, qy + 96 + 3 * (th + 10) - 4, 540, 16, "⋯ Scroll down for 6 more", 10, DIM)

# machine's own modules section
my = qy + 96 + 3 * (th + 10) + 18
rect(qx + 14, my, 544, 56, "#2A2A2A", LINE, rounded=3, dashed=True)
text(qx + 26, my + 6, 520, 18, "Modules in this machine (4): included as candidates automatically, no need to add them", 11, "#DDDDDD")
for k, col in enumerate([RED, YEL, GRN, RED]):
    rect(qx + 26 + k * 34, my + 30, 26, 18, col, "#111111")
note_dot(qx + qw - 34, my + 6, 7)

# run row
ry = qy + qh - 52
rect(qx + 14, ry, 120, 36, "#2E7D32", "none", "▶ Optimize", 12, "#FFFFFF", rounded=6, bold=True)
rect(qx + 142, ry, 80, 36, "#C62828", "none", "■ Stop", 12, "#FFFFFF", rounded=6, bold=True)
rect(qx + 236, ry + 4, 200, 10, "#3A3A3A", "none", rounded=50)
rect(qx + 236, ry + 4, 130, 10, "#3CB043", "none", rounded=50)
text(qx + 236, ry + 18, 320, 16, "Solving 2.4 s · best 0.8 s ago · stops on stall", 10, DIM)
rect(qx + 466, ry, 92, 36, "#3A3A3A", LINE, "Clear Bag", 11, "#DDDDDD", rounded=6)
note_dot(qx + 14 - 11, ry - 11, 8)

# ---------------------------------------------------------------- notes
ny = 800
text(20, ny, 600, 22, "Notes", 14, "#222222", True)
notes = [
    "1  In the backpack or a machine, hover a real module and wheel-click (or M): it joins My Bag; if already in the Bag, it's removed.",
    "2  After adding or removing, the result shows briefly at the top; a non-module shows “Only modules can go in the Bag” and nothing happens.",
    "3  Hover a machine and wheel-click (or M): opens this machine's optimizer; machine type and upgrade stage are filled in.",
    "4  Layout: shows Current by default and switches to Optimized after solving. Display only: nothing moves, the player places by hand.",
    "5  Stat cards as on the website: Auto maximizes, Target is a hard minimum, Off isn't scored; shows Current → Optimized. Settings are stored locally per machine type.",
    "6  My Bag: stored locally (one per save), holding the module data read when added; the same #number appears on Layout cells.",
    "7  Modules already in the machine are candidates automatically, so only modules outside it need to go in the Bag.",
    "8  Solving runs in short slices so the screen never freezes; it ends on stall or Stop and keeps the best result.",
]
for k, n in enumerate(notes):
    text(20 + (k // 4) * 800, ny + 30 + (k % 4) * 24, 790, 20, n, 12, "#333333")

xml = (
    '<mxfile host="drawio"><diagram id="wf" name="In-game optimizer window">'
    '<mxGraphModel dx="1600" dy="1000" grid="0" gridSize="10" guides="1" tooltips="1" connect="1" arrows="1" '
    'fold="1" page="0" pageScale="1" pageWidth="1640" pageHeight="940" background="#FFFFFF" math="0" shadow="0">'
    '<root><mxCell id="0"/><mxCell id="1" parent="0"/>' + "".join(cells) + "</root></mxGraphModel></diagram></mxfile>"
)
with open(sys.argv[1], "w", encoding="utf-8") as f:
    f.write(xml)
print(f"wrote {len(cells)} cells to {sys.argv[1]}")
