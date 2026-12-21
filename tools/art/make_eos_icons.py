"""Draw the 13 Epic Online Services achievement icons, locked and unlocked.

The owner asked for these without SpriteCook (2026-12-21). Each icon is drawn on a 64x64 grid and enlarged
to 512x512 with nearest-neighbour scaling, so it stays pixel art and fits Epic's upload limits. The locked
version is a darkened greyscale copy with a padlock. Run from the repository root:

    python tools/art/make_eos_icons.py

Output goes to store/eos_achievements/ (portal uploads only; Godot ignores the folder).
"""

from pathlib import Path

from PIL import Image, ImageDraw, ImageOps

GRID = 64
SIZE = 512
OUT = Path("store/eos_achievements")

BG = (16, 18, 38)
CYAN = (0, 240, 255)
MAGENTA = (255, 60, 172)
GOLD = (255, 200, 60)
WHITE = (238, 244, 255)
STEEL = (120, 134, 170)
DARK = (44, 50, 86)
RED = (230, 60, 70)


def star(d, cx, cy, r, fill):
    """Draw a five-pointed star of radius r centred on (cx, cy)."""
    import math

    points = []
    for i in range(10):
        radius = r if i % 2 == 0 else r * 0.45
        angle = math.pi * i / 5 - math.pi / 2
        points.append((cx + radius * math.cos(angle), cy + radius * math.sin(angle)))
    d.polygon(points, fill=fill)


def frame(d, rim):
    """Draw the shared badge background: a cut-corner plate with a coloured rim."""
    plate = [(10, 2), (53, 2), (61, 10), (61, 53), (53, 61), (10, 61), (2, 53), (2, 10)]
    d.polygon(plate, fill=BG, outline=rim)
    inner = [(11, 4), (52, 4), (59, 11), (59, 52), (52, 59), (11, 59), (4, 52), (4, 11)]
    d.polygon(inner, outline=DARK)


def sword(d, x0, y0, x1, y1, blade=WHITE):
    """Draw a diagonal blade from the hilt (x0, y0) to the tip (x1, y1) with a cross guard."""
    d.line([(x0, y0), (x1, y1)], fill=blade, width=4)
    sx, sy = (1 if x1 > x0 else -1), (1 if y1 > y0 else -1)
    gx, gy = x0 + 9 * sx, y0 + 9 * sy
    d.line([(gx - 6 * sx, gy + 6 * sy), (gx + 6 * sx, gy - 6 * sy)], fill=GOLD, width=3)
    d.line([(x0, y0), (gx, gy)], fill=MAGENTA, width=4)


def first_blood(d):
    """A katana with a red slash across it."""
    sword(d, 14, 50, 50, 14)
    d.polygon([(12, 20), (20, 17), (52, 44), (50, 47)], fill=RED)


def act_shield(d, bars, with_star=False):
    """A shield carrying one bar per finished act, and a star for the last one."""
    d.polygon([(16, 14), (47, 14), (47, 34), (31, 53), (16, 34)], fill=DARK, outline=CYAN)
    top = 30 - bars * 3 if not with_star else 27
    for i in range(bars):
        d.rectangle([22, top + i * 6, 41, top + i * 6 + 3], fill=GOLD)
    if with_star:
        star(d, 32, 20, 6, WHITE)


def act_1_clear(d):
    """Shield with one bar."""
    act_shield(d, 1)


def act_2_clear(d):
    """Shield with two bars."""
    act_shield(d, 2)


def act_3_clear(d):
    """Shield with three bars and a star."""
    act_shield(d, 3, True)


def vanguard_x_down(d):
    """A mech head split by a crack."""
    d.polygon([(18, 20), (45, 20), (50, 32), (45, 47), (18, 47), (13, 32)], fill=STEEL, outline=WHITE)
    d.rectangle([20, 29, 43, 34], fill=RED)
    d.rectangle([24, 40, 39, 42], fill=DARK)
    d.line([(36, 12), (30, 24), (36, 30), (28, 40), (33, 52)], fill=BG, width=4)
    d.line([(22, 20), (17, 11)], fill=STEEL, width=3)
    d.line([(42, 20), (47, 11)], fill=STEEL, width=3)


def all_bosses(d):
    """A crown above seven pips."""
    d.polygon([(14, 40), (12, 18), (23, 28), (32, 12), (41, 28), (52, 18), (50, 40)], fill=GOLD)
    d.rectangle([14, 40, 50, 45], fill=GOLD, outline=WHITE)
    for x in (32, 23, 41):
        d.rectangle([x - 1, 41, x + 1, 43], fill=MAGENTA)
    for i in range(7):
        d.rectangle([12 + i * 6, 50, 15 + i * 6, 53], fill=RED)


def squad_complete(d):
    """Six operative silhouettes in two rows, each in its own colour."""
    colours = [CYAN, GOLD, (60, 150, 255), MAGENTA, (120, 230, 110), (180, 120, 255)]
    for i, colour in enumerate(colours):
        x = 17 + (i % 3) * 15
        y = 15 + (i // 3) * 23
        d.ellipse([x - 4, y - 3, x + 4, y + 5], fill=colour)
        d.polygon([(x - 6, y + 17), (x - 4, y + 8), (x + 4, y + 8), (x + 6, y + 17)], fill=colour)


def open_world(d):
    """A city skyline with the sun rising behind it."""
    d.pieslice([17, 19, 47, 49], 180, 360, fill=GOLD)
    for x, top, width in ((9, 32, 8), (18, 23, 9), (28, 36, 7), (36, 17, 9), (46, 29, 9)):
        d.rectangle([x, top, x + width - 1, 52], fill=DARK, outline=CYAN)
        for wy in range(top + 4, 49, 5):
            d.point([(x + 2, wy), (x + 4, wy)], fill=WHITE)
    d.line([(8, 53), (55, 53)], fill=MAGENTA, width=2)


def skyport_open(d):
    """An airship climbing away from a landing pad."""
    d.ellipse([16, 12, 52, 30], fill=STEEL, outline=WHITE)
    d.rectangle([27, 31, 41, 37], fill=CYAN)
    d.line([(24, 24), (30, 31)], fill=WHITE)
    d.line([(44, 24), (38, 31)], fill=WHITE)
    for i, y in enumerate((36, 41, 46)):
        d.line([(10 + i * 2, y), (21 + i, y)], fill=MAGENTA, width=2)
    d.rectangle([14, 52, 50, 55], fill=GOLD)


def far_cities(d):
    """A globe circled by a dashed flight path."""
    d.ellipse([15, 15, 48, 48], fill=(30, 90, 170), outline=CYAN)
    d.polygon([(21, 22), (30, 19), (33, 27), (25, 33), (19, 29)], fill=(80, 200, 120))
    d.polygon([(35, 32), (44, 30), (42, 41), (36, 44)], fill=(80, 200, 120))
    for start in range(0, 360, 30):
        d.arc([8, 22, 56, 42], start, start + 16, fill=GOLD, width=2)
    star(d, 50, 18, 6, WHITE)


def flawless_mission(d):
    """An unbroken crystal with sparkles."""
    d.polygon([(32, 9), (46, 24), (32, 55), (18, 24)], fill=CYAN, outline=WHITE)
    d.polygon([(32, 9), (39, 24), (32, 55)], fill=(0, 150, 200))
    d.line([(18, 24), (46, 24)], fill=WHITE)
    for x, y in ((13, 14), (50, 40), (49, 12)):
        d.line([(x - 3, y), (x + 3, y)], fill=GOLD)
        d.line([(x, y - 3), (x, y + 3)], fill=GOLD)


def parry_master(d):
    """A blade turning aside an incoming bolt."""
    sword(d, 14, 52, 40, 16)
    d.line([(55, 24), (38, 28)], fill=MAGENTA, width=3)
    d.line([(34, 25), (48, 46)], fill=CYAN, width=3)
    star(d, 36, 27, 8, GOLD)


def mirage_blade_dash(d):
    """Twin daggers with fading afterimages behind them."""
    for offset, colour in ((-12, DARK), (-6, (90, 60, 140))):
        d.line([(26 + offset, 44), (44 + offset, 18)], fill=colour, width=3)
    sword(d, 26, 50, 46, 14)
    sword(d, 52, 50, 32, 14, CYAN)


ICONS = [
    (first_blood, RED), (act_1_clear, CYAN), (act_2_clear, CYAN), (act_3_clear, GOLD),
    (vanguard_x_down, RED), (all_bosses, GOLD), (squad_complete, CYAN), (open_world, MAGENTA),
    (skyport_open, CYAN), (far_cities, GOLD), (flawless_mission, CYAN), (parry_master, MAGENTA),
    (mirage_blade_dash, MAGENTA),
]


def padlock(image):
    """Stamp a small padlock in the lower right corner of a locked icon."""
    d = ImageDraw.Draw(image)
    d.arc([46, 38, 56, 50], 180, 360, fill=WHITE, width=2)
    d.line([(46, 44), (46, 47)], fill=WHITE, width=2)
    d.line([(55, 44), (55, 47)], fill=WHITE, width=2)
    d.rectangle([43, 46, 59, 58], fill=STEEL, outline=WHITE)
    d.rectangle([50, 50, 52, 54], fill=BG)


def main():
    """Write every unlocked and locked icon plus a contact sheet for review."""
    OUT.mkdir(parents=True, exist_ok=True)
    (OUT.parent / ".gdignore").touch()
    sheet = Image.new("RGB", (7 * 136, 4 * 136), (90, 90, 90))
    for index, (painter, rim) in enumerate(ICONS):
        small = Image.new("RGB", (GRID, GRID), (0, 0, 0))
        draw = ImageDraw.Draw(small)
        frame(draw, rim)
        painter(draw)
        locked = ImageOps.grayscale(small).point(lambda v: int(v * 0.5)).convert("RGB")
        padlock(locked)
        for row, (suffix, image) in enumerate((("", small), ("_locked", locked))):
            big = image.resize((SIZE, SIZE), Image.NEAREST)
            big.save(OUT / f"{painter.__name__}{suffix}.png", optimize=True)
            column, line = index % 7, index // 7 * 2 + row
            sheet.paste(big.resize((128, 128), Image.NEAREST), (column * 136 + 4, line * 136 + 4))
    sheet.save(OUT / "_contact_sheet.png")
    print(f"wrote {len(ICONS) * 2} icons to {OUT}")


if __name__ == "__main__":
    main()
