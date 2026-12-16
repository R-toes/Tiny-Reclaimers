"""Draws the Reclaimers' Intel dossier picker (the channel-dial console) as pixel-art sprites.

Run from the repo root:  python Tools/intel_console_art.py
Writes PNGs to TRASH-TD/Assets/Resources/UI/IntelConsole/ (point filter, no compression; the .meta files are kept).
ReclaimersIntelUI.Choice.cs places the pieces at 4 canvas pixels per art pixel; its layout constants are the
art coordinates printed at the end of this script, so keep the two in step when the layout changes.

The console is one fixed sprite (console_base: chassis, plates, screws, dial plate, meter face, sticker, key wells,
shading, grime) with the moving parts drawn over it: the knob (one sprite per position), the dial lamps (on / off per
colour), the meter needle, the screen glass (one per dossier: the stepped glow behind the name, scan lines, dark
corners and cursor), the keys (up / hover / down, and the ring round a hovered key) and the cable that hangs out of the bottom. All text is drawn by the game.
The Intel monitor (monitor_frame, monitor_steel, monitor_glint) is the console's screen frame drawn round the files screen.
"""
import math
import os
import random
import sys

from PIL import Image, ImageDraw

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'TRASH-TD', 'Assets', 'Resources', 'UI', 'IntelConsole')

# ── The palette: every colour the console uses
INK = (10, 11, 13)
S0, S1, S2, S3, S4 = (28, 31, 36), (42, 46, 53), (56, 61, 69), (76, 82, 91), (104, 110, 120)
KEY0, KEY1, KEY2, KEY3 = (40, 43, 48), (82, 86, 94), (112, 118, 126), (148, 154, 162)
KEY_LIT, KEY_LIT_TOP = (156, 162, 170), (214, 218, 222)    # a hovered cap: the face catches more light
KEY_RING = (236, 236, 222)                                 # the ring round a hovered key
RUBBER = (22, 23, 26)
KNOB0, KNOB1, KNOB2, KNOB_TOP = (18, 19, 22), (28, 29, 33), (44, 46, 51), (32, 33, 37)
PAINT, PAINT_DIM = (198, 198, 188), (112, 116, 114)
BRASS0, BRASS1, BRASS2, BRASS_HI = (88, 84, 70), (120, 116, 98), (152, 148, 128), (176, 172, 150)
RED0, RED1 = (92, 22, 20), (150, 36, 32)
PAPER0, PAPER1, PAPER_RED = (168, 152, 92), (214, 196, 122), (168, 40, 34)
METER, METER_HI, METER_INK = (212, 206, 184), (232, 228, 210), (70, 66, 56)
HAZ = (242, 196, 40)
LAMP_POWER = (90, 230, 120)
SHADOW = (0, 0, 0, 120)
# The dossiers: name, lamp / text colour, and the glass in three steps (dark, the glow's outer step, its inner step)
DOSSIERS = [
    ('operators', 'OPERATORS', (46, 209, 115), [(4, 22, 14), (8, 34, 22), (12, 48, 30)]),
    ('hostiles', 'HOSTILES', (242, 84, 92), [(22, 6, 8), (36, 10, 13), (52, 15, 18)]),
    ('lore', 'LORE', (255, 191, 64), [(20, 14, 4), (32, 23, 7), (46, 33, 10)]),
]
STEEL_DARKER = {S4: S3, S3: S2, S2: S1, S1: S0}
GRIME_DARKER = {**STEEL_DARKER, S0: INK, KEY2: KEY1, KEY1: KEY0}
NAME_CHAR = 12          # art pixels per character of the screen's name (PressStart2P at 48 canvas px)

# ── Layout, in art pixels from the base sprite's top-left
W, H = 360, 190
X0, X1, Y0, Y1 = 24, 330, 1, 184                    # the chassis
TX0, TY0, TX1, TY1 = X0 + 7, Y0 + 7, X1 - 7, Y1 - 7  # the tray the plates sit in
TOP = (TX0 + 3, TY0 + 3, TX1 - 3, TY0 + 25)
LEFT = (TX0 + 3, TY0 + 29, TX0 + 112, TY1 - 32)
RIGHT = (TX0 + 116, TY0 + 29, TX1 - 3, TY1 - 32)
BOTTOM = (TX0 + 3, TY1 - 28, TX1 - 3, TY1 - 3)
NAMEPLATE = (TOP[0] + 10, TOP[1] + 4, TOP[0] + 140, TOP[3] - 4)
GUARD = (TOP[2] - 110, (TOP[1] + TOP[3]) // 2)
CLOSE_KEY = (TOP[2] - 50, TOP[1] + 5, TOP[2] - 9, TOP[3] - 5)
DIAL = ((LEFT[0] + LEFT[2]) // 2, LEFT[1] + 54, 17)  # centre x, centre y, knob radius
DIAL_ANGLES = [-140, -90, -40]                      # each dossier's position (0 is right, -90 is up)
DIAL_LAMP_RADIUS = DIAL[2] + 18
MOUNT = (DIAL[0] - 46, LEFT[1] + 5, DIAL[0] + 46, LEFT[3] - 5)
ARROW_KEYS = [(DIAL[0] - 34, MOUNT[3] - 18, DIAL[0] - 5, MOUNT[3] - 5), (DIAL[0] + 5, MOUNT[3] - 18, DIAL[0] + 34, MOUNT[3] - 5)]
HOOD = (RIGHT[0] + 7, RIGHT[1] + 8, RIGHT[2] - 7, RIGHT[3] - 6)
GLASS = (HOOD[0] + 8, HOOD[1] + 11, HOOD[2] - 8, HOOD[3] - 7)
GLASS_NAME_X = 10                                   # the name's left edge, from the glass's left
MID = (BOTTOM[1] + BOTTOM[3]) // 2
METER_BOX = (BOTTOM[0] + 54, BOTTOM[1] + 5, BOTTOM[0] + 90, BOTTOM[3] - 5)
METER_PIVOT = ((METER_BOX[0] + METER_BOX[2]) // 2, BOTTOM[3] - 6)
NEEDLE_RECT = (METER_BOX[0] + 1, METER_BOX[1] + 1, METER_BOX[2] - 1, METER_BOX[3] - 1)
NEEDLE_ANGLES = [-30, 5, 35]
STICKER = (BOTTOM[0] + 100, BOTTOM[1] + 5)
OPEN_KEY = (BOTTOM[2] - 71, BOTTOM[1] + 5, BOTTOM[2] - 9, BOTTOM[3] - 5)
OPEN_LAMP = (OPEN_KEY[0] - 11, MID)
CABLE_X = X1 - 55
CABLE_RECT = (CABLE_X - 6, Y1, CABLE_X + 26, Y1 + 80)


def blank(w=W, h=H):
    img = Image.new('RGBA', (w, h), (0, 0, 0, 0))
    return img, ImageDraw.Draw(img)


def frame(d, x0, y0, x1, y1, face, hi=S3, lo=S0):
    d.rectangle([x0 - 1, y0 - 1, x1 + 1, y1 + 1], fill=INK)
    d.rectangle([x0, y0, x1, y1], fill=face)
    d.line([x0, y0, x1, y0], fill=hi); d.line([x0, y0, x0, y1], fill=hi)
    d.line([x0, y1, x1, y1], fill=lo); d.line([x1, y0, x1, y1], fill=lo)


def screw(d, x, y):
    d.rectangle([x - 2, y - 1, x + 2, y + 1], fill=INK); d.rectangle([x - 1, y - 2, x + 1, y + 2], fill=INK)
    d.rectangle([x - 1, y - 1, x + 1, y + 1], fill=S4); d.point((x, y), fill=S1); d.point((x + 1, y + 1), fill=S2)


def bolt(d, x, y):
    d.polygon([(x - 1, y - 3), (x + 1, y - 3), (x + 3, y - 1), (x + 3, y + 1), (x + 1, y + 3), (x - 1, y + 3), (x - 3, y + 1), (x - 3, y - 1)],
              fill=S4, outline=INK)
    d.point((x, y), fill=S1)


def wear(d, box, face, seed, grain=0.012, scratches=4):
    rnd = random.Random(seed)
    x0, y0, x1, y1 = box
    for y in range(y0 + 1, y1):
        for x in range(x0 + 1, x1):
            if rnd.random() < grain:
                d.point((x, y), fill=STEEL_DARKER.get(face, face) if rnd.random() < 0.8 else S3)
    for _ in range(scratches):
        x, y = rnd.randint(x0 + 3, x1 - 12), rnd.randint(y0 + 3, y1 - 3)
        d.line([x, y, x + rnd.randint(3, 9), y + rnd.choice((-1, 0, 1))], fill=S3)


def plate(d, box, seed):
    frame(d, *box, S1)
    wear(d, box, S1, seed)
    x0, y0, x1, y1 = box
    for x in (x0 + 4, x1 - 4):
        for y in (y0 + 4, y1 - 4):
            screw(d, x, y)


def key_well(d, box):
    x0, y0, x1, y1 = box
    d.rectangle([x0 - 2, y0 - 2, x1 + 2, y1 + 2], fill=RUBBER)
    d.rectangle([x0 - 1, y0 - 1, x1 + 1, y1 + 1], fill=INK)
    d.rectangle([x0, y0, x1, y1], fill=KEY0)


def key_cap(box, down, lit=False):
    """The cap over its well: up, its face fills all but the bottom two rows; down, it sits one row lower; lit (hovered),
    its face is a step lighter with a bright top edge."""
    x0, y0, x1, y1 = box
    img, d = blank(x1 - x0 + 1, y1 - y0 + 1)
    w, h = x1 - x0, y1 - y0
    o = 1 if down else 0
    d.rectangle([0, 0, w, h], fill=KEY0)
    d.rectangle([0, o, w, h - 2 + o], fill=KEY_LIT if lit else KEY2)
    d.line([0, o, w, o], fill=KEY_LIT_TOP if lit else KEY3 if not down else KEY2)
    d.line([0, h - 2 + o, w, h - 2 + o], fill=KEY1)
    d.line([2, h - 4 + o, 5, h - 4 + o], fill=KEY1)          # a worn grip line
    return img


def key_ring(box):
    """A one-pixel ring just outside a key's cap (over the well's ink edge), shown while the key is hovered."""
    x0, y0, x1, y1 = box
    img, d = blank(x1 - x0 + 3, y1 - y0 + 3)
    d.rectangle([0, 0, x1 - x0 + 2, y1 - y0 + 2], outline=KEY_RING)
    return img


def lamp_bezel(d, x, y):
    d.rectangle([x - 2, y - 1, x + 2, y + 1], fill=S4); d.rectangle([x - 1, y - 2, x + 1, y + 2], fill=S4)


def lamp(colour, lit):
    img, d = blank(3, 3)
    d.rectangle([0, 0, 2, 2], fill=colour if lit else tuple(int(v * 0.2) for v in colour))
    if lit:
        d.point((0, 0), fill=(255, 255, 255))
    return img


def dither_shade(img, box, start, full):
    """Light from above: from `start` every other pixel of bare steel is one shade darker, from `full` all of it."""
    px = img.load()
    x0, y0, x1, y1 = box
    for y in range(y0, y1 + 1):
        for x in range(x0, x1 + 1):
            r, g, b, a = px[x, y]
            if a < 255 or (r, g, b) not in STEEL_DARKER:
                continue
            if y >= full or (y >= start and (x + y) % 2 == 0):
                px[x, y] = STEEL_DARKER[(r, g, b)] + (255,)


def base():
    img, d = blank()
    # the shadow under the whole unit, offset down and right
    d.rectangle([X0 - 18, Y0 + 5, X1 + 22, Y1 + 5], fill=SHADOW)
    # rack ears with slotted bolts, and the carry handles on their standoffs
    for ex0, ex1, hx0, hx1, sx in ((X0 - 13, X0 + 1, X0 - 22, X0 - 16, X0 - 16), (X1 - 1, X1 + 13, X1 + 16, X1 + 22, X1 + 13)):
        frame(d, ex0, Y0 + 7, ex1, Y1 - 7, S1)
        for y in (Y0 + 18, Y1 - 22):
            c = (ex0 + ex1) // 2
            d.rectangle([c - 2, y - 5, c + 2, y + 5], fill=INK); bolt(d, c, y)
        for y in (Y0 + 48, Y1 - 56):
            d.rectangle([min(hx0, sx) - 1, y - 1, max(hx1, sx) + 1, y + 8], fill=INK)
            d.rectangle([min(hx0, sx), y, max(hx1, sx), y + 7], fill=S2)
        d.rectangle([hx0 - 1, Y0 + 48, hx1 + 1, Y1 - 48], fill=INK); d.rectangle([hx0, Y0 + 49, hx1, Y1 - 49], fill=S2)
        d.line([hx0 + 2, Y0 + 51, hx0 + 2, Y1 - 51], fill=S4); d.line([hx1, Y0 + 49, hx1, Y1 - 49], fill=S1)
    # the chassis: chamfered corners, a lit top edge, the dark tray, the four plates
    c = 7
    body = [(X0 + c, Y0), (X1 - c, Y0), (X1, Y0 + c), (X1, Y1 - c), (X1 - c, Y1), (X0 + c, Y1), (X0, Y1 - c), (X0, Y0 + c)]
    d.polygon([(x + (1 if x > (X0 + X1) / 2 else -1), y + (1 if y > (Y0 + Y1) / 2 else -1)) for x, y in body], fill=INK)
    d.polygon(body, fill=S2)
    wear(d, (X0, Y0, X1, Y1), S2, 9, 0.012, 14)
    d.line([X0 + c, Y0, X1 - c, Y0], fill=S4); d.line([X0, Y0 + c, X0 + c, Y0], fill=S3); d.line([X1 - c, Y0, X1, Y0 + c], fill=S3)
    d.rectangle([TX0, TY0, TX1, TY1], fill=INK)
    for i, box in enumerate((TOP, LEFT, RIGHT, BOTTOM)):
        plate(d, box, 20 + i)

    # top plate: the brass name plate (the game writes the name), the guarded power toggle, the power lamp, vents, CLOSE's well
    nx0, ny0, nx1, ny1 = NAMEPLATE
    frame(d, nx0, ny0, nx1, ny1, BRASS2, BRASS_HI, BRASS0)
    d.rectangle([nx0 + 2, ny0 + 2, nx1 - 2, ny1 - 2], outline=BRASS1)
    for rx in (nx0 + 4, nx1 - 4):
        d.point((rx, (ny0 + ny1) // 2), fill=BRASS0)
    gx, gy = GUARD
    d.rectangle([gx - 6, gy - 6, gx + 6, gy + 6], fill=INK); d.rectangle([gx - 5, gy - 5, gx + 5, gy + 5], fill=RED1)
    d.line([gx - 5, gy + 5, gx + 5, gy + 5], fill=RED0); d.rectangle([gx - 3, gy - 3, gx + 3, gy + 3], fill=KNOB1)
    d.rectangle([gx - 1, gy - 1, gx + 1, gy + 1], fill=KEY2); d.line([gx, gy - 1, gx, gy - 5], fill=KEY3)
    lamp_bezel(d, gx + 14, gy); img.paste(lamp(LAMP_POWER, True), (gx + 13, gy - 1))
    for k in range(5):
        d.line([gx + 24 + k * 3, gy - 4, gx + 24 + k * 3, gy + 4], fill=INK)
    key_well(d, CLOSE_KEY)

    # left plate: the selector's bolted mount, its ticks and stop pins, the lamp bezels, the lock ring, the arrow wells
    cx, cy, r = DIAL
    frame(d, *MOUNT, S2)
    wear(d, MOUNT, S2, 31, 0.01, 3)
    for x in (MOUNT[0] + 3, MOUNT[2] - 3):
        for y in (MOUNT[1] + 3, MOUNT[3] - 3):
            screw(d, x, y)
    for k in range(-150, -29, 10):
        a = math.radians(k); big = k in DIAL_ANGLES
        d.line([round(cx + math.cos(a) * (r + 5)), round(cy + math.sin(a) * (r + 5)),
                round(cx + math.cos(a) * (r + (10 if big else 7))), round(cy + math.sin(a) * (r + (10 if big else 7)))],
               fill=PAINT if big else PAINT_DIM)
    for k in (-160, -20):
        a = math.radians(k); x, y = round(cx + math.cos(a) * (r + 7)), round(cy + math.sin(a) * (r + 7))
        d.rectangle([x - 1, y - 1, x + 1, y + 1], fill=KEY3, outline=INK)
    for x, y in dial_lamps():
        lamp_bezel(d, x, y)
    d.ellipse([cx - r - 3, cy - r - 3, cx + r + 3, cy + r + 3], fill=INK)
    d.ellipse([cx - r - 2, cy - r - 2, cx + r + 2, cy + r + 2], fill=S4)
    for box in ARROW_KEYS:
        key_well(d, box)

    # right plate: the hooded CRT's bezel round the glass
    hx0, hy0, hx1, hy1 = HOOD
    d.polygon([(hx0 - 3, hy0 - 1), (hx1 + 3, hy0 - 1), (hx1 - 1, hy0 + 4), (hx0 + 1, hy0 + 4)], fill=S0, outline=INK)
    d.rounded_rectangle([hx0 - 1, hy0 + 3, hx1 + 1, hy1 + 1], 8, fill=INK)
    d.rounded_rectangle([hx0, hy0 + 4, hx1, hy1], 7, fill=(30, 32, 36))
    d.rounded_rectangle([hx0 + 1, hy0 + 5, hx1 - 1, hy1 - 1], 6, outline=S1)
    for x in (hx0 + 4, hx1 - 4):
        for y in (hy0 + 8, hy1 - 4):
            screw(d, x, y)
    gx0, gy0, gx1, gy1 = GLASS
    d.rounded_rectangle([gx0 - 1, gy0 - 1, gx1 + 1, gy1 + 1], 8, fill=INK)

    # bottom plate: speaker grille, meter face, inspection sticker, vents, the OPEN lamp's bezel and OPEN's well
    bx0, by0, bx1, by1 = BOTTOM
    for x in range(bx0 + 10, bx0 + 46, 3):
        for y in range(MID - 6, MID + 7, 3):
            d.point((x, y), fill=INK)
    frame(d, *METER_BOX, METER, METER_HI, PAPER1)
    mcx, mcy = METER_PIVOT
    for k in range(-60, 61, 20):
        a = math.radians(k - 90); d.point((round(mcx + math.cos(a) * 12), round(mcy + math.sin(a) * 12)), fill=METER_INK)
    for k in range(-60, -34, 6):
        a = math.radians(k - 90); d.point((round(mcx + math.cos(a) * 11), round(mcy + math.sin(a) * 11)), fill=PAPER_RED)
    sx0, sy0 = STICKER
    d.polygon([(sx0, sy0), (sx0 + 32, sy0), (sx0 + 32, sy0 + 11), (sx0 + 28, sy0 + 15), (sx0, sy0 + 15)], fill=PAPER1)
    d.polygon([(sx0 + 28, sy0 + 15), (sx0 + 32, sy0 + 11), (sx0 + 29, sy0 + 12)], fill=PAPER0)
    d.rectangle([sx0, sy0, sx0 + 32, sy0 + 3], fill=PAPER_RED)
    for k in range(3):
        d.line([sx0 + 3, sy0 + 6 + k * 3, sx0 + 22 - k * 5, sy0 + 6 + k * 3], fill=PAPER0)
    for k in range(6):
        d.line([sx0 + 46 + k * 3, MID - 5, sx0 + 46 + k * 3, MID + 5], fill=INK)
    lamp_bezel(d, *OPEN_LAMP)
    key_well(d, OPEN_KEY)

    # light from above, the hazard-striped lip, grime in the corners
    dither_shade(img, (X0 - 22, Y0, X1 + 22, Y1), Y0 + int((Y1 - Y0) * 0.62), Y0 + int((Y1 - Y0) * 0.9))
    for x in range(X0 + 12, X1 - 12):
        for y in (Y1 - 3, Y1 - 2):
            d.point((x, y), fill=HAZ if ((x + y) // 3) % 2 == 0 else INK)
    rnd = random.Random(5)
    for gx_, gy_ in ((TX0 + 4, TY1 - 3), (TX1 - 4, TY1 - 3), (LEFT[2], LEFT[1] + 2)):
        for _ in range(40):
            x, y = gx_ + rnd.randint(-8, 8), gy_ + rnd.randint(-5, 2)
            c = img.getpixel((x, y))
            if c[3] == 255 and c[:3] in GRIME_DARKER:
                d.point((x, y), fill=GRIME_DARKER[c[:3]])
    return img


def dial_lamps():
    cx, cy, _ = DIAL
    return [(round(cx + math.cos(math.radians(a)) * DIAL_LAMP_RADIUS), round(cy + math.sin(math.radians(a)) * DIAL_LAMP_RADIUS)) for a in DIAL_ANGLES]


def knob(position):
    """The black pointer knob turned to a dossier: its shadow, knurled edge, a dull highlight, the bar and its white line."""
    cx, cy, r = DIAL
    size = 2 * r + 7
    img, d = blank(size, size)
    ox, oy = cx - r - 3, cy - r - 3
    x, y = cx - ox, cy - oy
    d.ellipse([x - r - 1, y - r + 1, x + r + 1, y + r + 3], fill=KNOB0)
    d.ellipse([x - r, y - r, x + r, y + r], fill=KNOB1, outline=INK)
    for k in range(0, 32, 2):
        a = math.radians(k * 360 / 32)
        d.point((round(x + math.cos(a) * (r - 1)), round(y + math.sin(a) * (r - 1))), fill=KNOB2)
    d.ellipse([x - r + 4, y - r + 4, x + r - 4, y + r - 4], fill=KNOB_TOP)
    d.arc([x - r + 4, y - r + 4, x + r - 4, y + r - 4], 200, 280, fill=KNOB2)
    a = math.radians(DIAL_ANGLES[position]); ux, uy = math.cos(a), math.sin(a); vx, vy = -uy, ux
    bar = [(x + ux * (r + 1) + vx * 3, y + uy * (r + 1) + vy * 3), (x + ux * (r + 1) - vx * 3, y + uy * (r + 1) - vy * 3),
           (x - ux * (r - 6) - vx * 4, y - uy * (r - 6) - vy * 4), (x - ux * (r - 6) + vx * 4, y - uy * (r - 6) + vy * 4)]
    d.polygon([(round(px), round(py)) for px, py in bar], fill=KNOB0, outline=KNOB2)
    d.line([round(x + ux * 2), round(y + uy * 2), round(x + ux * r), round(y + uy * r)], fill=PAINT)
    return img


def needle(position):
    x0, y0, x1, y1 = NEEDLE_RECT
    img, d = blank(x1 - x0 + 1, y1 - y0 + 1)
    mcx, mcy = METER_PIVOT[0] - x0, METER_PIVOT[1] - y0
    a = math.radians(-90 + NEEDLE_ANGLES[position])
    d.line([mcx, mcy, round(mcx + math.cos(a) * 12), round(mcy + math.sin(a) * 12)], fill=INK)
    return img


def glass(name, colour, steps):
    """The screen's glass for a dossier: a stepped glow behind its name, scan lines, dithered dark corners, a glint, the cursor."""
    gx0, gy0, gx1, gy1 = GLASS
    w, h = gx1 - gx0, gy1 - gy0
    img, d = blank(w + 1, h + 1)
    dark, outer, inner = steps
    d.rounded_rectangle([0, 0, w, h], 7, fill=dark)
    m = h // 2
    text_w = len(name) * NAME_CHAR
    d.rounded_rectangle([GLASS_NAME_X - 4, m - 12, GLASS_NAME_X + text_w + 12, m + 12], 5, fill=outer)
    d.rounded_rectangle([GLASS_NAME_X - 1, m - 9, GLASS_NAME_X + text_w + 9, m + 9], 4, fill=inner)
    px = img.load()
    for y in range(1, h + 1, 2):
        for x in range(w + 1):
            c = px[x, y]
            if c[3] and c[:3] in (dark, outer, inner):
                px[x, y] = tuple(max(0, v - 5) for v in c[:3]) + (255,)
    for x in range(w + 1):
        for y in range(h + 1):
            if px[x, y][3] and min(x, w - x) + min(y, h - y) < 14 and (x + y) % 2 == 0:
                px[x, y] = INK + (255,)
    for k in range(6):
        d.point((6 + k, 3), fill=inner); d.point((4, 5 + k), fill=inner)
    cursor = GLASS_NAME_X + text_w + 2
    d.rectangle([cursor, m - 6, cursor + 5, m + 6], fill=colour)
    return img


def cable():
    x0, y0, x1, y1 = CABLE_RECT
    img, d = blank(x1 - x0 + 1, y1 - y0 + 1)
    cx = CABLE_X - x0
    d.rectangle([cx - 5, 0, cx + 5, 6], fill=INK); d.rectangle([cx - 4, 0, cx + 4, 5], fill=S1)
    for k in range(2):
        d.line([cx - 4, 2 + k * 2, cx + 4, 2 + k * 2], fill=S0)
    pts = [(cx, 6), (cx + 2, 22), (cx + 12, 38), (cx + 20, y1 - y0)]
    d.line(pts, fill=INK, width=5); d.line(pts, fill=S1, width=3)
    d.line([(px - 1, py) for px, py in pts[:3]], fill=S3)
    return img


# ── The Intel monitor the files are shown on (ReclaimersIntelUI.Monitor): the picker's screen frame drawn bigger
MW, MH = 480, 270                                  # the frame, in art pixels: 1920 x 1080 on the canvas
MGX0, MGY0, MGX1, MGY1 = 20, 8, 459, 252           # its glass (inclusive): 440 x 245 art = the 1760 x 980 files screen
MHX0, MHY0, MHX1, MHY1 = MGX0 - 6, MGY0 - 7, MGX1 + 6, MGY1 + 6
M_STRIP = (MHY1 + 2, MH - 5)                       # the control strip's rows under the hood
M_MID = sum(M_STRIP) // 2
M_LAMPS = [(MW // 2 - 10 + n * 10, M_MID) for n in range(3)]   # the channel lamps, one per dossier (centres)
M_GLINT = (MGX0 + 4, MGY0 + 3)                     # the glint's top-left


def monitor_frame():
    """Everything round the files screen: steel with bolted side plates, the hood (visor lip, rounded bezel, corner screws),
    the glass's ink rim and dithered dark corners, and the control strip (grille, power lamp, channel lamp bezels, vents)
    over a hazard-striped lip. The glass is cut out; the channel lamps are drawn by the game."""
    img, d = blank(MW, MH)
    d.rectangle([0, 0, MW - 1, MH - 1], fill=S2)
    wear(d, (0, 0, MW - 1, MH - 1), S2, 3, 0.012, 30)
    for x0, x1 in ((1, 11), (MW - 12, MW - 2)):
        frame(d, x0, -2, x1, MH + 2, S1)
        wear(d, (x0, 0, x1, MH - 1), S1, x0, 0.02, 0)
        for y in range(22, MH - 10, 48):
            screw(d, (x0 + x1) // 2, y)
        my = MH // 2
        d.rectangle([x0 + 2, my - 22, x1 - 2, my + 22], fill=INK)
        for y in range(my - 20, my + 21, 3):
            d.line([x0 + 3, y, x1 - 3, y], fill=S0)
    d.polygon([(MHX0 - 3, MHY0 - 1), (MHX1 + 3, MHY0 - 1), (MHX1 - 1, MHY0 + 4), (MHX0 + 1, MHY0 + 4)], fill=S0, outline=INK)
    d.rounded_rectangle([MHX0 - 1, MHY0 + 3, MHX1 + 1, MHY1 + 1], 9, fill=INK)
    d.rounded_rectangle([MHX0, MHY0 + 4, MHX1, MHY1], 8, fill=(30, 32, 36))
    d.rounded_rectangle([MHX0 + 1, MHY0 + 5, MHX1 - 1, MHY1 - 1], 7, outline=S1)
    for x in (MHX0 + 3, MHX1 - 3):
        for y in (MHY0 + 14, MHY1 - 10):
            screw(d, x, y)
    d.rounded_rectangle([MGX0 - 1, MGY0 - 1, MGX1 + 1, MGY1 + 1], 7, fill=INK)
    for x in range(MHX0 + 8, MHX0 + 60, 3):
        for y in (M_MID - 1, M_MID + 2):
            d.point((x, y), fill=INK)
    lamp_bezel(d, MHX0 + 72, M_MID); img.paste(lamp(LAMP_POWER, True), (MHX0 + 71, M_MID - 1))
    for x, y in M_LAMPS:
        lamp_bezel(d, x, y)
    d.rectangle([MW // 2 - 16, M_MID - 4, MW // 2 + 16, M_MID + 4], outline=S1)
    for k in range(8):
        d.line([MHX1 - 60 + k * 3, M_MID - 2, MHX1 - 60 + k * 3, M_MID + 2], fill=INK)
    dither_shade(img, (0, 0, MW - 1, MH - 1), 200, 262)
    for x in range(14, MW - 14):
        for y in (MH - 3, MH - 2):
            d.point((x, y), fill=HAZ if ((x + y) // 3) % 2 == 0 else INK)
    rnd = random.Random(8)
    px = img.load()
    for gx_, gy_ in ((MHX0 + 2, MH - 6), (MHX1 - 2, MH - 6), (MW // 2, MH - 6)):   # grime where the strip meets the lip
        for _ in range(50):
            x, y = gx_ + rnd.randint(-12, 12), gy_ + rnd.randint(-3, 2)
            c = px[x, y]
            if c[3] == 255 and c[:3] in GRIME_DARKER:
                px[x, y] = GRIME_DARKER[c[:3]] + (255,)
    # cut the glass out, keeping its dithered dark corners
    w, h = MGX1 - MGX0, MGY1 - MGY0
    hole = Image.new('L', (MW, MH), 0)
    ImageDraw.Draw(hole).rounded_rectangle([MGX0, MGY0, MGX1, MGY1], 6, fill=255)
    hp = hole.load()
    for x in range(w + 1):
        for y in range(h + 1):
            if min(x, w - x) + min(y, h - y) < 9 and (x + y) % 2 == 0:
                hp[MGX0 + x, MGY0 + y] = 0
                px[MGX0 + x, MGY0 + y] = INK + (255,)
    img.putalpha(Image.composite(Image.new('L', (MW, MH), 0), img.getchannel('A'), hole))
    return img


def monitor_steel():
    """Steel to tile round the frame when the canvas is wider or taller than it."""
    img, d = blank(48, 48)
    d.rectangle([0, 0, 47, 47], fill=S2)
    rnd = random.Random(12)
    for y in range(48):
        for x in range(48):
            if rnd.random() < 0.012:
                d.point((x, y), fill=S1 if rnd.random() < 0.8 else S3)
    return img


def monitor_glint():
    """The glint in the glass's top-left corner, white: the game tints it in the open file's colour."""
    img, d = blank(12, 15)
    for k in range(10):
        d.point((2 + k, 0), fill=(255, 255, 255)); d.point((0, 2 + k), fill=(255, 255, 255))
    return img


def save(img, name):
    img.save(os.path.join(OUT, name + '.png'))


def main():
    os.makedirs(OUT, exist_ok=True)
    save(base(), 'console_base')
    save(cable(), 'console_cable')
    for i, (key, name, colour, steps) in enumerate(DOSSIERS):
        save(knob(i), 'knob_' + key)
        save(needle(i), 'needle_' + key)
        save(glass(name, colour, steps), 'screen_' + key)
        save(lamp(colour, True), 'lamp_' + key + '_on')
        save(lamp(colour, False), 'lamp_' + key + '_off')
    for key, box in (('close', CLOSE_KEY), ('open', OPEN_KEY), ('arrow', ARROW_KEYS[0])):
        save(key_cap(box, False), 'key_' + key + '_up')
        save(key_cap(box, True), 'key_' + key + '_down')
        save(key_cap(box, False, lit=True), 'key_' + key + '_hover')
        save(key_ring(box), 'key_' + key + '_ring')
    save(monitor_frame(), 'monitor_frame')
    save(monitor_steel(), 'monitor_steel')
    save(monitor_glint(), 'monitor_glint')

    if '--layout' in sys.argv:
        cx, cy, r = DIAL
        print('base', W, H, 'chassis', X0, Y0, X1, Y1)
        print('nameplate', NAMEPLATE, 'close', CLOSE_KEY, 'open', OPEN_KEY, 'arrows', ARROW_KEYS)
        print('knob at', cx - r - 3, cy - r - 3, 'lamps', dial_lamps(), 'open lamp', OPEN_LAMP)
        print('glass', GLASS, 'needle', NEEDLE_RECT, 'cable', CABLE_RECT)
        print('monitor', MW, MH, 'glass', (MGX0, MGY0, MGX1, MGY1), 'lamps', M_LAMPS, 'glint', M_GLINT)


if __name__ == '__main__':
    main()
