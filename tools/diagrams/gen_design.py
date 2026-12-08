"""Generate the in-game optimizer layout design as draw.io XML (v2).

Palette and controls follow the reference screenshot the user picked (assets/image.png): plum-grey window, copper frame,
teal selected tabs with a mint underline, light-grey bevelled buttons, rust checkboxes, comparison table.
Usage: python3 gen_design.py <output.drawio>
"""
import sys
from xml.sax.saxutils import escape

cells = []
_next = [2]

# ---- palette (sampled from assets/image.png)
WIN = "#443944"         # window body
FRAME_OUT = "#381E22"   # outer frame line
FRAME_IN = "#A36F60"    # copper frame
STRIP = "#4D424F"       # header strips, unselected tabs, group headers
LIST = "#3F353D"        # list / card background
TEXT = "#E0DAD5"        # main text
MINT = "#B3CBC2"        # secondary text, selected-tab text
SEL = "#3E544F"         # selected tab / selected row
SEL_LINE = "#9FC2B5"    # selected tab underline
BTN = "#A8AEA5"         # bevelled button
BTN_EDGE = "#2E2A2E"
BTN_TEXT = "#2B2629"
RUST = "#9A4A3E"        # checkbox / layout frame
RUST_DARK = "#4A292D"
SLOT = "#2E262E"        # grid slot
SLOT_LINE = "#4A3E49"
DIM = "#9C9096"
WALL = "#2A333A"        # station wall (scene background)
# module PCB colours (muted, game-like)
RED, RED_D = "#DC8166", "#7A3A2C"
YEL, YEL_D = "#D8B54A", "#6E5A1C"
GRN, GRN_D = "#82BA4F", "#3D5E22"
WHT, WHT_D = "#E0DAD5", "#6C6D64"
LOCK = "#55484F"
BORDER = "#76646F"      # light inner edge of panels, tabs, tiles
BORDER_DK = "#2A2228"   # dark outer edge of panels
ROW_LINE = "#5A4B56"    # table / list separators
PANEL = "#3B323A"       # inset panel fill
FONT = "Helvetica"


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


def text(x, y, w, h, label, size=13, color=TEXT, bold=False, align="left", valign="middle"):
    style = (
        f"text;html=0;whiteSpace=nowrap;align={align};verticalAlign={valign};fontSize={size};fontFamily={FONT};"
        f"fontColor={color};fontStyle={1 if bold else 0};spacing=0;"
    )
    return box(x, y, w, h, label, style)


def rect(x, y, w, h, fill, stroke="none", label="", size=12, color=TEXT, rounded=0, bold=False, dashed=False, sw=1,
         align="center", spl=0):
    style = (
        f"rounded={1 if rounded else 0};arcSize={rounded};absoluteArcSize=1;whiteSpace=wrap;html=0;fillColor={fill};"
        f"strokeColor={stroke};fontSize={size};fontColor={color};fontStyle={1 if bold else 0};strokeWidth={sw};"
        f"fontFamily={FONT};align={align};spacingLeft={spl};{'dashed=1;' if dashed else ''}"
    )
    return box(x, y, w, h, label, style)


def button(x, y, w, h, label, size=13, bold=False):
    """Light-grey bevelled button: dark outer edge, light top/left highlight."""
    rect(x, y, w, h, BTN_EDGE, "none")
    rect(x + 2, y + 2, w - 4, h - 4, BTN, "#D2D6CE", label, size, BTN_TEXT, bold=bold)


def tab(x, y, w, h, label, selected, size=14):
    if selected:
        rect(x, y, w, h, SEL, BORDER, label, size, MINT)
        rect(x + 1, y + h - 3, w - 2, 2, SEL_LINE, "none")
    else:
        rect(x, y, w, h, STRIP, BORDER, label, size, TEXT)


def strip(x, y, w, label, h=24, size=13):
    rect(x, y, w, h, STRIP, BORDER, label, size, TEXT, align="left", spl=8)


def panel(x, y, w, h, fill=None):
    """Inset panel: dark outer line + light inner edge, so every region has a visible boundary."""
    rect(x, y, w, h, fill or PANEL, BORDER_DK, sw=2)
    rect(x + 2, y + 2, w - 4, h - 4, "none", BORDER)


def hline(x, y, w):
    rect(x, y, w, 1, ROW_LINE, "none")


def vline(x, y, h):
    rect(x, y, 1, h, ROW_LINE, "none")


def checkbox(x, y, on):
    rect(x, y, 18, 18, RUST if on else WIN, "#C9A096" if on else DIM, "✓" if on else "", 11, TEXT, bold=True)


def window(x, y, w, h, title):
    rect(x - 3, y - 3, w + 6, h + 6, FRAME_OUT, "none")
    rect(x, y, w, h, WIN, FRAME_IN, sw=3)
    text(x + 12, y + 8, 600, 26, title, 19, TEXT)
    rect(x + w - 34, y + 8, 26, 20, "#767676", "none")
    rect(x + w - 33, y + 9, 24, 18, "#ACAAA6", "none", "✕", 12, "#3A3A3A", bold=True)


def piece(x, y, w, h, fill, dark, label=""):
    rect(x, y, w, h, fill, dark, label, 13, "#1A1A1A", rounded=3, bold=True, sw=2)


# ================================================================ scene background
SW, SH = 1680, 1000
rect(0, 0, SW, SH, WALL, "none")
rect(0, 0, SW, 70, "#22292E", "none")
text(24, 12, 900, 28, "In-game module optimizer: layout design v4", 20, TEXT, True)
text(24, 40, 1200, 20, "Palette and controls follow the reference screenshot: plum-grey window, copper frame, teal selected tabs, light-grey bevel buttons, rust checkboxes, comparison table; every region has an inset border · layout follows the wireframe", 12, DIM)

# ================================================================ A. in-game context (left)
ax, ay, aw, ah = 24, 100, 420, 400
window(ax, ay, aw, ah, "Machine Bay 1")
cs = 44
gx, gy = ax + 22, ay + 46
panel(gx - 8, gy - 8, 8 * cs + 14, 7 * cs + 14, LIST)
for r in range(7):
    for c in range(8):
        rect(gx + c * cs, gy + r * cs, cs - 2, cs - 2, SLOT, SLOT_LINE)
for k, (nm, hl) in enumerate([("Furnace 1", False), ("Furnace 2", True), ("AgeWell 1", False)]):
    mx = gx + k * 2 * cs
    rect(mx + 2, gy + 2, 2 * cs - 6, 2 * cs - 6, "#5F6868", SEL_LINE if hl else "#2C2C2C", rounded=3, sw=3 if hl else 1)
    rect(mx + 16, gy + 12, 2 * cs - 34, 2 * cs - 46, "#80929B", "#303A41")
    text(mx, gy + 2 * cs - 28, 2 * cs - 4, 16, nm, 10, TEXT, True, "center")
piece(gx + 0 * cs + 3, gy + 3 * cs + 3, 2 * cs - 8, 2 * cs - 8, YEL, YEL_D)
piece(gx + 2 * cs + 3, gy + 3 * cs + 3, 3 * cs - 8, cs - 8, RED, RED_D)
piece(gx + 6 * cs + 3, gy + 2 * cs + 3, cs - 8, 2 * cs - 8, WHT, WHT_D)
piece(gx + 3 * cs + 3, gy + 4 * cs + 3, 2 * cs - 8, 2 * cs - 8, YEL, YEL_D)
rect(gx + 3 * cs + 1, gy + 4 * cs + 1, 2 * cs - 4, 2 * cs - 4, "none", SEL_LINE, sw=3, rounded=3)
piece(gx + 0 * cs + 3, gy + 6 * cs + 3, 2 * cs - 8, cs - 8, GRN, GRN_D)
text(gx + 4 * cs + 4, gy + 5 * cs + 8, 30, 30, "🖱", 22, "#FFFFFF")
tx, ty = gx + 4 * cs - 14, gy + 5 * cs + 40
rect(tx, ty, 206, 84, WIN, FRAME_IN, sw=2)
text(tx + 10, ty + 8, 186, 18, "Quality Module (Premium)", 12, YEL, True)
text(tx + 10, ty + 28, 186, 16, "Quality +8 · Side Mount", 12, TEXT)
rect(tx + 10, ty + 52, 186, 24, SEL, "none", "Wheel-click: add to My Bag", 12, MINT)
# toast + hint
rect(ax, ay + ah + 22, aw, 34, SEL, SEL_LINE, "✓ Added to Bag: Quality Module #12", 13, MINT, sw=2)
rect(ax, ay + ah + 70, aw, 36, WIN, FRAME_IN, "Furnace 2 · wheel-click to open the optimizer", 13, TEXT, sw=2, align="left", spl=12)

# ================================================================ B. optimizer window
bx, by, bw, bh = 470, 100, 1186, 720
window(bx, by, bw, bh, "Machine Grid Planner · Furnace 2")
text(bx + 330, by + 10, 400, 24, "Inv. > Machine Bay 1 > Furnace 2", 12, DIM)
# top-right controls (reference: checkbox + bevel buttons)
checkbox(bx + bw - 380, by + 12, True)
text(bx + bw - 356, by + 10, 100, 22, "Always on top", 13, TEXT)
button(bx + bw - 270, by + 8, 112, 28, "Backup key: M", 13)
button(bx + bw - 154, by + 8, 112, 28, "Options…", 13)

sy = by + bh - 84
# ---- B1 left: layout
px, py, pw = bx + 12, by + 46, 580
panel(px - 4, py + 34, pw + 8, sy - py - 42)
tab(px, py, 120, 30, "Optimized", True)
tab(px + 124, py, 120, 30, "Current", False)
text(px + 260, py, 300, 30, "Furnace 2 · upgraded once · 31 cells", 13, MINT)

g = 52
gx0 = px + 12
gy0 = py + 52
rect(gx0 - 8, gy0 - 8, 7 * g + 16, 5 * g + 16, RUST_DARK, RUST, sw=3)
locked = {(0, 0), (6, 0), (0, 4), (6, 4)}
for r in range(5):
    for c in range(7):
        if (c, r) in locked:
            rect(gx0 + c * g + 1, gy0 + r * g + 1, g - 2, g - 2, LOCK, "none", "🔒", 12, "#999999")
        else:
            rect(gx0 + c * g + 1, gy0 + r * g + 1, g - 2, g - 2, SLOT, SLOT_LINE)
pieces = [
    (1, 0, 3, 1, RED, RED_D, "#5"), (4, 0, 2, 2, YEL, YEL_D, "#12"), (0, 1, 1, 3, GRN, GRN_D, "#2"),
    (1, 1, 2, 2, YEL, YEL_D, "#7"), (3, 1, 1, 2, WHT, WHT_D, "#9"), (6, 1, 1, 3, RED, RED_D, "#3"),
    (1, 3, 3, 1, RED, RED_D, "#11"), (4, 2, 2, 2, GRN, GRN_D, "#4"), (1, 4, 2, 1, YEL, YEL_D, "#8"),
    (3, 4, 3, 1, RED, RED_D, "#1"),
]
for c, r, w, h, col, dk, lab in pieces:
    piece(gx0 + c * g + 3, gy0 + r * g + 3, w * g - 6, h * g - 6, col, dk, lab)
# right of grid: piece list (like the reference's item list with positions)
lx = gx0 + 7 * g + 20
lw = px + pw - lx - 8
panel(lx, gy0 - 8, lw, 5 * g + 16, LIST)
strip(lx + 3, gy0 - 5, lw - 6, "Placement order (10)")
for k in range(8):
    hline(lx + 3, gy0 + 20 + (k + 1) * 28 - 1, lw - 6)
for k, (num, nm, pos) in enumerate([("#5", "Performance", "(1,0)"), ("#12", "Quality ✦Side", "(4,0)"),
                                     ("#2", "Efficiency", "(0,1)"), ("#7", "Quality", "(1,1)"),
                                     ("#9", "Node (M)", "(3,1)"), ("#3", "Performance", "(6,1)"),
                                     ("#11", "Performance", "(1,3)"), ("#4", "Eco", "(4,2)")]):
    yy = gy0 + 22 + k * 28
    text(lx + 6, yy, 40, 24, num, 12, MINT, True)
    text(lx + 42, yy, lw - 90, 24, nm, 12, TEXT)
    text(lx + lw - 46, yy, 40, 24, pos, 11, DIM, align="right")
text(lx + 8, gy0 + 22 + 8 * 28, lw, 20, "⋯ 2 more", 11, DIM)

# comparison table (bordered, with row and column lines)
ty0 = gy0 + 5 * g + 22
tbl_x, tbl_w = px + 4, pw - 8
tbl_h = 24 + 28 + 3 * 36 + 4
panel(tbl_x, ty0, tbl_w, tbl_h, LIST)
strip(tbl_x + 3, ty0 + 3, tbl_w - 6, "Comparison")
hline(tbl_x + 3, ty0 + 54, tbl_w - 6)
for k in range(1, 3):
    hline(tbl_x + 3, ty0 + 56 + k * 36, tbl_w - 6)
for off in (116, 196, 296, 484):
    vline(px + off, ty0 + 28, tbl_h - 31)
cols = [("Stat", 0), ("Now", 120), ("Best", 200), ("Scoring", 300), ("Target", 488)]
for lab, off in cols:
    text(px + 8 + off, ty0 + 30, 120, 22, lab, 13, MINT)
rows = [("Performance", "+12%", "+36%", "Auto", None), ("Quality", "+8%", "+25%", "Target", "20 %"), ("Efficiency", "+16%", "+3%", "Off", None)]
for k, (nm, cur, new, mode, tgt) in enumerate(rows):
    yy = ty0 + 58 + k * 36
    text(px + 8, yy, 110, 28, nm, 14, TEXT)
    text(px + 128, yy, 80, 28, cur, 14, TEXT)
    text(px + 208, yy, 90, 28, new, 14, TEXT, True)
    for j, seg in enumerate(["Auto", "Target", "Off"]):
        on = seg == mode
        sx = px + 308 + j * 60
        tab(sx, yy + 1, 58, 26, seg, on, 12)
    if tgt:
        rect(px + 494, yy + 1, 70, 26, SLOT, BORDER, tgt, 12, TEXT)
    else:
        text(px + 494, yy, 70, 28, "—", 13, DIM, align="center")
ry0 = ty0 + tbl_h + 12
text(px + 8, ry0, 140, 26, "Rank", 13, MINT)
for k, nm in enumerate(["Perf.", "Qual.", "Eff."]):
    button(px + 120 + k * 104, ry0, 96, 26, f"⋮⋮ {k + 1}. {nm}", 12)
text(px + 440, ry0, 120, 26, "drag to reorder", 11, DIM, align="right")
text(px + 8, ry0 + 34, pw, 22, "Targets met: Quality ≥ 20%", 13, MINT)

# ---- B2 right: my bag
qx, qy, qw = bx + 620, by + 46, bw - 632
panel(qx - 4, qy + 34, qw + 8, sy - qy - 42)
tab(qx, qy, 110, 30, "My Bag", True)
tab(qx + 114, qy, 150, 30, "In this machine (4)", False)
text(qx + 280, qy, 300, 30, "save_7 · 18 modules · 10 placed", 13, MINT)
text(qx + 8, qy + 40, qw, 20, "Wheel-click a module in the game to add it; ✕ on a card removes it", 12, DIM)
for k, (lab, on) in enumerate([("All", True), ("Perf.", False), ("Qual.", False), ("Eff.", False), ("Special", False), ("Placed", False)]):
    tab(qx + 8 + k * 78, qy + 64, 74, 26, lab, on, 12)

tiles = [
    ("#1", "Overclock", "+36 / 0 / −44", RED, RED_D, (3, 1), True),
    ("#2", "Efficiency", "0 / 0 / +16", GRN, GRN_D, (1, 3), True),
    ("#3", "Performance", "+16 / 0 / 0", RED, RED_D, (1, 3), True),
    ("#4", "Eco", "−16 / 0 / +32", GRN, GRN_D, (2, 2), True),
    ("#5", "Performance", "+16 / 0 / 0", RED, RED_D, (3, 1), True),
    ("#6", "Refinement", "−8 / +25 / −15", YEL, YEL_D, (2, 2), False),
    ("#7", "Quality", "0 / +8 / 0", YEL, YEL_D, (2, 2), True),
    ("#8", "Quality", "0 / +6 / 0", YEL, YEL_D, (2, 1), True),
    ("#9", "Node (M)", "Adjacency", WHT, WHT_D, (1, 2), True),
    ("#10", "Overclock 5", "+45 / 0 / −55", RED, RED_D, (3, 2), False),
    ("#11", "Performance", "+16 / 0 / 0", RED, RED_D, (3, 1), True),
    ("#12", "Quality ✦Side", "0 / +8 / 0", YEL, YEL_D, (2, 2), True),
]
tw, th = 124, 118
tile_area = (qx + 4, qy + 98, 4 * (tw + 8) + 4, 3 * (th + 8) + 4)
panel(*tile_area, SLOT)
for k, (num, nm, st, col, dk, (sw_, sh_), placed) in enumerate(tiles):
    tx = qx + 8 + (k % 4) * (tw + 8)
    ty = qy + 102 + (k // 4) * (th + 8)
    rect(tx, ty, tw, th, SEL if placed else LIST, SEL_LINE if placed else BORDER, sw=2 if placed else 1)
    if placed:
        rect(tx + 1, ty + th - 4, tw - 2, 3, SEL_LINE, "none")
    text(tx + 8, ty + 6, 40, 18, num, 12, MINT if placed else TEXT, True)
    rect(tx + tw - 24, ty + 6, 18, 16, "#767676", "none")
    rect(tx + tw - 23, ty + 7, 16, 14, "#ACAAA6", "none", "✕", 9, "#3A3A3A", bold=True)
    m = 13
    ox = tx + (tw - sw_ * m) // 2
    for i in range(sw_):
        for j in range(sh_):
            rect(ox + i * m, ty + 28 + j * m, m - 1, m - 1, col, dk)
    text(tx, ty + 72, tw, 18, nm, 12, TEXT, True, "center")
    text(tx, ty + 92, tw, 18, st, 11, MINT if placed else DIM, align="center")
# a Bag module that sits in another machine: tagged with where it is
rect(qx + 8 + 1 * (tw + 8) + 32, qy + 102 + 1 * (th + 8) + 6, 64, 16, RUST, "#C9A096", "In Furnace 1", 9, TEXT)
sbx = tile_area[0] + tile_area[2] + 4
rect(sbx, qy + 98, 10, tile_area[3], STRIP, BORDER)
rect(sbx + 1, qy + 100, 8, 140, BTN, BTN_EDGE)
text(qx + 8, qy + 98 + tile_area[3] + 8, 400, 18, "▼ Scroll down for 6 more", 11, DIM)

# ---- status bar + bottom buttons (reference: status text bottom-left, bevel buttons at the corners)
panel(bx + 8, sy, bw - 16, 34, LIST)
text(bx + 18, sy + 5, 700, 24, "134,305 layouts checked · 4 searches in the background · best found 0.8 s ago", 14, TEXT)
text(bx + bw - 440, sy + 5, 180, 24, "Stall 1.6 / 3.0 s, then stops", 12, MINT, align="right")
rect(bx + bw - 250, sy + 12, 220, 10, SLOT, BORDER)
rect(bx + bw - 249, sy + 13, 117, 8, SEL_LINE, "none")
button(bx + 14, sy + 40, 150, 34, "▶ Optimize", 14, True)
button(bx + 172, sy + 40, 100, 34, "■ Stop", 14)
button(bx + bw - 136, sy + 40, 120, 34, "Clear Bag…", 14)

# ================================================================ palette strip
py0 = 850
text(24, py0, 600, 22, "PALETTE (from the reference screenshot)", 13, TEXT, True)
swatches = [
    (WIN, "Window", WIN), (FRAME_IN, "Copper frame", FRAME_IN), (STRIP, "Title strip / tab", STRIP),
    (SEL, "Selected tab / row", SEL), (SEL_LINE, "Selected underline", SEL_LINE), (BTN, "Bevel button", BTN),
    (RUST, "Checkbox / board", RUST), (TEXT, "Main text", TEXT), (MINT, "Secondary text", MINT), (SLOT, "Cell", SLOT),
]
for k, (c, nm, hx) in enumerate(swatches):
    sx = 24 + k * 164
    rect(sx, py0 + 30, 40, 40, c, "#1A1A1A")
    text(sx + 48, py0 + 32, 116, 18, nm, 12, TEXT, True)
    text(sx + 48, py0 + 52, 116, 16, hx, 11, DIM)
text(24, py0 + 86, 1600, 18, "* The reference screenshot is another in-game mod (Module Assembler): only its palette and control style are reused; the layout follows our wireframe (Layout + My Bag).", 12, DIM)
text(24, py0 + 108, 1600, 18, "* Module cells use muted red / yellow / green blocks for now; the implementation could draw the game's circuit-board module icons instead (the reference screenshot's board uses the game's icons).", 12, DIM)

xml = (
    '<mxfile host="drawio"><diagram id="design" name="Layout design v4">'
    f'<mxGraphModel dx="{SW}" dy="{SH}" grid="0" gridSize="10" guides="1" tooltips="1" connect="1" arrows="1" '
    f'fold="1" page="0" pageScale="1" pageWidth="{SW}" pageHeight="{SH}" background="{WALL}" math="0" shadow="0">'
    '<root><mxCell id="0"/><mxCell id="1" parent="0"/>' + "".join(cells) + "</root></mxGraphModel></diagram></mxfile>"
)
with open(sys.argv[1], "w", encoding="utf-8") as f:
    f.write(xml)
print(f"wrote {len(cells)} cells to {sys.argv[1]}")
