#!/usr/bin/env python
# -*- coding: utf-8 -*-
"""
Campaign command-panel UI art for the Attack On Titan mod.

Style contract, taken from the code already shipped in CampaignHud.cs and
from the existing world art (walls, wings crest):
  * hard-edged pixel art, no anti-aliasing, no smooth gradients
  * muted, desaturated palette; every colour here is an existing constant
  * small surfaces (48x48 nine-slice, 32px tabs, 30px buttons)

The palette mirrors the C# constants so the generated PNGs drop straight into
the current layout without a second colour pass:

  Frame      #26271D   Brass  #B39863   Gold   #EBD49F
  Canvas     #27382F   CanvasDark #1C2B24
  PaperTone  #DFCDA3   CardPaper  #EFDEB9
  Ink        #302B20   SoftInk    #514631   Rule   #A68F65
  Red        #75302A   AlertPaper #E1B8A1  AlertInk #5B221E
  CanvasMuted #BDC7B0

Run:  python tools/make-campaign-ui.py
Out:  src/AOT_TITAN_GRAPPLE/GameResources/aot/ui/*.png
"""

import math
import os
import random

from PIL import Image

# ---------------------------------------------------------------- palette ---
FRAME = (0x26, 0x27, 0x1D, 255)
BRASS = (0xB3, 0x98, 0x63, 255)
GOLD = (0xEB, 0xD4, 0x9F, 255)
CANVAS = (0x27, 0x38, 0x2F, 255)
CANVAS_DARK = (0x1C, 0x2B, 0x24, 255)
PAPER_TONE = (0xDF, 0xCD, 0xA3, 255)
CARD_PAPER = (0xEF, 0xDE, 0xB9, 255)
INK = (0x30, 0x2B, 0x20, 255)
SOFT_INK = (0x51, 0x46, 0x31, 255)
RULE = (0xA6, 0x8F, 0x65, 255)
RED = (0x75, 0x30, 0x2A, 255)
ALERT_PAPER = (0xE1, 0xB8, 0xA1, 255)
ALERT_INK = (0x5B, 0x22, 0x1E, 255)
CANVAS_MUTED = (0xBD, 0xC7, 0xB0, 255)
CLEAR = (0, 0, 0, 0)

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "src", "AOT_TITAN_GRAPPLE", "GameResources", "aot", "ui")


def shade(color, delta):
    """Shift a colour's RGB uniformly, keeping alpha. Pixel art only needs
    flat steps, so a single integer delta is enough."""
    r, g, b, a = color
    return (max(0, min(255, r + delta)),
            max(0, min(255, g + delta)),
            max(0, min(255, b + delta)), a)


def canvas(w, h, fill=CLEAR):
    return Image.new("RGBA", (w, h), fill)


def rect(img, x0, y0, x1, y1, color):
    """Filled axis-aligned rectangle, inclusive-exclusive. No AA by design."""
    for y in range(max(0, y0), min(img.height, y1)):
        for x in range(max(0, x0), min(img.width, x1)):
            img.putpixel((x, y), color)


def hline(img, x0, x1, y, color):
    rect(img, x0, y, x1, y + 1, color)


def vline(img, y0, y1, x, color):
    rect(img, x, y0, x + 1, y1, color)


def diamond(img, cx, cy, radius, color, hollow=False):
    """Pixel-art diamond. Filled by default; hollow draws just the rim."""
    for dy in range(-radius, radius + 1):
        span = radius - abs(dy)
        for dx in range(-span, span + 1):
            if hollow and abs(dx) != span:
                continue
            x, y = cx + dx, cy + dy
            if 0 <= x < img.width and 0 <= y < img.height:
                img.putpixel((x, y), color)


# ------------------------------------------------------------ paper grain ---
def periodic_noise(w, h, lattice, seed, octaves=3):
    """Value noise whose lattice wraps, so the result tiles seamlessly on both
    axes. The current inline MakePaper() uses a plain sine/cosine pair, which
    tiles but reads as an obvious plaid; this is closer to real parchment."""
    rng = random.Random(seed)
    grids = []
    base = lattice
    for octave in range(octaves):
        size = base * (2 ** octave)
        values = [[rng.random() for _ in range(size)] for _ in range(size)]
        grids.append((size, values))

    field = [[0.0] * w for _ in range(h)]
    for y in range(h):
        for x in range(w):
            total = 0.0
            weight = 1.0
            acc = 0.0
            for size, values in grids:
                fx = x / float(w) * size
                fy = y / float(h) * size
                x0 = int(fx) % size
                y0 = int(fy) % size
                x1 = (x0 + 1) % size
                y1 = (y0 + 1) % size
                tx, ty = fx - int(fx), fy - int(fy)
                # Smoothstep, but the output is quantised later anyway.
                sx = tx * tx * (3 - 2 * tx)
                sy = ty * ty * (3 - 2 * ty)
                top = values[y0][x0] * (1 - sx) + values[y0][x1] * sx
                bot = values[y1][x0] * (1 - sx) + values[y1][x1] * sx
                acc += (top * (1 - sy) + bot * sy) * weight
                total += weight
                weight *= 0.5
            field[y][x] = acc / total
    return field


def make_paper(size=256, seed=18749):
    """Tileable parchment: paper base, low-frequency clouds, fibre flecks and
    a few darker water stains. Alpha stays fully opaque."""
    img = canvas(size, size, CARD_PAPER)
    cloud = periodic_noise(size, size, 2, seed, octaves=3)
    stain = periodic_noise(size, size, 3, seed + 977, octaves=2)
    rng = random.Random(seed + 31)

    for y in range(size):
        for x in range(size):
            tone = int(round((cloud[y][x] - 0.5) * 10))
            # Stains read as a slightly warmer, darker patch, never blotchy.
            if stain[y][x] > 0.62:
                tone -= int((stain[y][x] - 0.62) * 34)
            r, g, b, _ = CARD_PAPER
            img.putpixel((x, y), (r + tone, g + tone, b + tone - (2 if tone < -3 else 0), 255))

    # Horizontal fibres: short runs of one step darker, the way laid paper
    # shows its grain. Kept sparse so it does not turn into visible banding.
    for _ in range(size * 5):
        y = rng.randrange(size)
        x = rng.randrange(size)
        length = rng.randrange(2, 7)
        for i in range(length):
            px = (x + i) % size
            r, g, b, a = img.getpixel((px, y))
            img.putpixel((px, y), (r - 5, g - 5, b - 4, a))

    # A handful of specks pick up the ink tone without reading as dirt.
    for _ in range(size // 3):
        x, y = rng.randrange(size), rng.randrange(size)
        r, g, b, a = img.getpixel((x, y))
        img.putpixel((x, y), (r - 12, g - 11, b - 9, a))
    return img


# --------------------------------------------------------- nine-slice trim ---
def make_panel_border(edge=8, size=48):
    """Transparent centre, engraved double-rule frame. Drawn on top of the
    existing CardPaper fill, so the middle must stay see-through.

    Keep the ring thin (8 px) and the canvas larger than the sum of two edges:
    a 12 px ring on 48 px leaves only a 24 px hole, which a 350 px-wide card
    would stretch into a heavy picture frame."""
    img = canvas(size, size, CLEAR)

    # Cross-section from the outside in: ink outline, brass bead, then a thin
    # rule as the inner fillet. Four flat steps, no gradient.
    rect(img, 0, 0, size, size, INK)
    rect(img, 1, 1, size - 1, size - 1, BRASS)
    rect(img, 2, 2, size - 2, size - 2, shade(BRASS, -30))
    rect(img, 3, 3, size - 3, size - 3, RULE)
    rect(img, 4, 4, size - 4, size - 4, CARD_PAPER)
    # Punch the field out again: only the frame ring survives.
    rect(img, edge, edge, size - edge, size - edge, CLEAR)

    # Corner scrollwork, confined to each 12x12 corner so nine-slice scaling
    # cannot smear it along an edge.
    corners = [(0, 0, 1, 1), (size - edge, 0, -1, 1),
               (0, size - edge, 1, -1), (size - edge, size - edge, -1, -1)]
    for ox, oy, sx, sy in corners:
        def put(dx, dy, color=BRASS):
            x = ox + (dx if sx > 0 else edge - 1 - dx)
            y = oy + (dy if sy > 0 else edge - 1 - dy)
            if 0 <= x < size and 0 <= y < size:
                img.putpixel((x, y), color)
        # An L of brass sitting just inside the fillet corner.
        for i in range(4, 10):
            put(i, 4, GOLD)
            put(4, i, GOLD)
        put(5, 5, GOLD)
        put(9, 4, BRASS)
        put(4, 9, BRASS)
        # Tiny outward notch so the corner reads as a carved joint.
        put(0, 0, INK)
        put(1, 1, GOLD)
    return img


def make_header(size_w=600, size_h=64):
    """Dark command bar. Horizontal rules top and bottom, faint vertical
    texture, brass rivets near both ends."""
    img = canvas(size_w, size_h, CANVAS)
    rng = random.Random(4412)
    for x in range(size_w):
        tone = rng.randrange(-3, 4)
        for y in range(3, size_h - 3):
            r, g, b, a = CANVAS
            img.putpixel((x, y), (r + tone, g + tone, b + tone, a))

    hline(img, 0, size_w, 0, CANVAS_DARK)
    hline(img, 0, size_w, 1, BRASS)
    hline(img, 0, size_w, 2, shade(BRASS, -34))
    hline(img, 0, size_w, size_h - 3, shade(BRASS, -34))
    hline(img, 0, size_w, size_h - 2, BRASS)
    hline(img, 0, size_w, size_h - 1, CANVAS_DARK)

    # Rivets: a brass diamond with a darker cap, spaced away from the corners
    # so the centre can stretch without dragging them out of proportion.
    for cx in (26, size_w // 2, size_w - 27):
        diamond(img, cx, size_h // 2, 3, shade(BRASS, -26))
        diamond(img, cx, size_h // 2, 2, BRASS)
        diamond(img, cx, size_h // 2, 1, GOLD)
    return img


def make_header_strip(size_w=32, size_h=64):
    """Horizontally tileable header, for panels wider than the riveted header."""
    img = canvas(size_w, size_h, CANVAS)
    rng = random.Random(4412)
    for x in range(size_w):
        tone = rng.randrange(-3, 4)
        for y in range(3, size_h - 3):
            r, g, b, a = CANVAS
            img.putpixel((x, y), (r + tone, g + tone, b + tone, a))
    hline(img, 0, size_w, 0, CANVAS_DARK)
    hline(img, 0, size_w, 1, BRASS)
    hline(img, 0, size_w, 2, shade(BRASS, -34))
    hline(img, 0, size_w, size_h - 3, shade(BRASS, -34))
    hline(img, 0, size_w, size_h - 2, BRASS)
    hline(img, 0, size_w, size_h - 1, CANVAS_DARK)
    return img


def make_tab(active, size_w=120, size_h=32):
    """Tab plate. Active gets a lighter paper face and a gold underline; idle
    stays on the muted tone so the tab row reads as a shelf of dividers."""
    face = CARD_PAPER if active else PAPER_TONE
    img = canvas(size_w, size_h, face)

    hline(img, 0, size_w, 0, INK if active else RULE)
    hline(img, 0, size_w, 1, GOLD if active else shade(PAPER_TONE, -16))
    vline(img, 1, size_h, 0, INK if active else RULE)
    vline(img, 1, size_h, size_w - 1, INK if active else RULE)

    if active:
        # Notched shoulders: two pixels cut from each top corner.
        for i in range(2):
            img.putpixel((i, i), CLEAR)
            img.putpixel((size_w - 1 - i, i), CLEAR)
        hline(img, 2, size_w - 2, size_h - 2, BRASS)
        hline(img, 2, size_w - 2, size_h - 1, GOLD)
    else:
        hline(img, 1, size_w - 1, size_h - 1, RULE)
    return img


def make_divider(size_w=400, size_h=8):
    """Fading rule with a central lozenge; used between header and body."""
    img = canvas(size_w, size_h, CLEAR)
    mid = size_h // 2
    centre = size_w // 2
    for x in range(size_w):
        distance = abs(x - centre)
        # Fade toward the ends in three hard steps rather than a gradient.
        if distance > size_w * 0.42:
            continue
        elif distance > size_w * 0.30:
            color = shade(RULE, 40)
        elif distance > size_w * 0.16:
            color = RULE
        else:
            color = shade(RULE, -18)
        img.putpixel((x, mid), color)
        # Second rule one pixel below, fading faster, so the line has weight
        # without becoming a solid 2 px band at full width.
        if distance <= size_w * 0.22:
            img.putpixel((x, mid + 1), shade(color, -22))
    diamond(img, centre, mid, 3, BRASS)
    diamond(img, centre, mid, 2, GOLD)
    diamond(img, centre, mid, 1, CARD_PAPER)
    return img


def make_meter_track(size_w=200, size_h=7):
    """Sunken channel: dark top edge, lighter floor, dark bottom lip."""
    img = canvas(size_w, size_h, CANVAS_DARK)
    hline(img, 0, size_w, 0, shade(CANVAS_DARK, -8))
    hline(img, 0, size_w, 1, CANVAS)
    rect(img, 0, 2, size_w, size_h - 1, shade(CANVAS, -6))
    hline(img, 0, size_w, size_h - 1, CANVAS_DARK)
    vline(img, 0, size_h, 0, shade(CANVAS_DARK, -8))
    vline(img, 0, size_h, size_w - 1, shade(CANVAS_DARK, -8))
    return img


def make_meter_fill(size_w=200, size_h=7):
    """Raised fill: brass body with a gold highlight along the top."""
    img = canvas(size_w, size_h, BRASS)
    hline(img, 0, size_w, 0, GOLD)
    hline(img, 0, size_w, 1, shade(BRASS, 20))
    hline(img, 0, size_w, size_h - 2, shade(BRASS, -22))
    hline(img, 0, size_w, size_h - 1, shade(BRASS, -38))
    return img


def make_button(face, text_tone, size_w=140, size_h=30, chamfer=3, pressed=False):
    """Chamfered plate. The chamfer is what sells the printed-military look;
    a plain rectangle reads as a modern widget."""
    img = canvas(size_w, size_h, face)
    for y in range(size_h):
        cut = chamfer - min(y, size_h - 1 - y)
        if cut > 0:
            rect(img, 0, y, cut, y + 1, CLEAR)
            rect(img, size_w - cut, y, size_w, y + 1, CLEAR)
    # Body inset by the chamfer so the cut corners stay transparent.
    rect(img, chamfer, 0, size_w - chamfer, size_h, face)

    edge = shade(face, -46) if not pressed else shade(face, -30)
    top = shade(face, 26) if not pressed else shade(face, -14)
    for y in range(size_h):
        cut = chamfer - min(y, size_h - 1 - y)
        if cut <= 0:
            continue
        img.putpixel((cut, y), edge)
        img.putpixel((size_w - 1 - cut, y), edge)
    hline(img, chamfer, size_w - chamfer, 0, top)
    hline(img, chamfer, size_w - chamfer, size_h - 1, edge)
    vline(img, 0, size_h, chamfer, edge)
    vline(img, 0, size_h, size_w - 1 - chamfer, edge)
    # Inner hairline, one step in from the rim.
    hline(img, chamfer + 1, size_w - chamfer - 1, 1, shade(face, 12 if not pressed else -8))
    return img


def make_corner_ornament(size=24):
    """Scroll flourish for panel corners. Drawn in brass with a gold spark so
    it reads at 24px without becoming noise.

    The shape is an L-bracket: a quarter arc sweeping from the top edge into
    the left edge, plus a small inward hook. Every point is generated from the
    arc equation so nothing lands off-canvas."""
    img = canvas(size, size, CLEAR)

    # Outer arc: centre at the bottom-right of the ornament's corner, radius 11.
    cx, cy, radius = size - 1, size - 1, 11
    steps = 40
    for i in range(steps + 1):
        angle = math.pi + (math.pi / 2) * (i / float(steps))
        x = int(round(cx + math.cos(angle) * radius))
        y = int(round(cy + math.sin(angle) * radius))
        if 0 <= x < size and 0 <= y < size:
            img.putpixel((x, y), BRASS)
    # Inner arc, two pixels in, drawn lighter so the scroll reads as layered.
    for i in range(steps + 1):
        angle = math.pi + (math.pi / 2) * (i / float(steps))
        x = int(round(cx + math.cos(angle) * (radius - 3)))
        y = int(round(cy + math.sin(angle) * (radius - 3)))
        if 0 <= x < size and 0 <= y < size:
            img.putpixel((x, y), shade(BRASS, -28))

    # Terminal spurs at both ends of the arc, and a gold highlight where the
    # two arcs are closest.
    for x, y in ((cx - radius, cy), (cx - radius + 1, cy - 1), (cx, cy - radius), (cx - 1, cy - radius + 1)):
        if 0 <= x < size and 0 <= y < size:
            img.putpixel((x, y), GOLD)
    for x, y in ((cx - radius + 2, cy - 2), (cx - 2, cy - radius + 2)):
        if 0 <= x < size and 0 <= y < size:
            img.putpixel((x, y), GOLD)
    # Solid nub in the corner so the ornament anchors instead of floating.
    diamond(img, cx - 2, cy - 2, 1, GOLD)
    return img


def make_crest_plate(size=48):
    """Recessed plate behind the wings crest: dark field, brass bevel, corner
    notches. Sits under the existing wings.png in the header."""
    img = canvas(size, size, CANVAS_DARK)
    rect(img, 0, 0, size, 1, shade(CANVAS_DARK, -10))
    hline(img, 0, size, 0, INK)
    hline(img, 0, size, 1, BRASS)
    hline(img, 0, size, size - 2, shade(BRASS, -40))
    hline(img, 0, size, size - 1, INK)
    vline(img, 0, size, 0, INK)
    vline(img, 0, size, 1, BRASS)
    vline(img, 0, size, size - 2, shade(BRASS, -40))
    vline(img, 0, size, size - 1, INK)
    for cx, cy in ((2, 2), (size - 3, 2), (2, size - 3), (size - 3, size - 3)):
        img.putpixel((cx, cy), GOLD)
    return img


def main():
    os.makedirs(OUT, exist_ok=True)
    assets = {
        "paper_tile.png": make_paper(),
        "panel_border.png": make_panel_border(),
        "header_bar.png": make_header(),
        "header_strip.png": make_header_strip(),
        "tab_active.png": make_tab(True),
        "tab_idle.png": make_tab(False),
        "divider.png": make_divider(),
        "meter_track.png": make_meter_track(),
        "meter_fill.png": make_meter_fill(),
        "button_primary.png": make_button(CANVAS, GOLD),
        "button_secondary.png": make_button(CARD_PAPER, INK),
        "button_hover.png": make_button(shade(CARD_PAPER, 10), INK),
        "button_pressed.png": make_button(CANVAS_DARK, GOLD, pressed=True),
        "button_danger.png": make_button(RED, ALERT_PAPER),
        "corner_ornament.png": make_corner_ornament(),
        "crest_plate.png": make_crest_plate(),
    }
    for name, image in assets.items():
        path = os.path.join(OUT, name)
        image.save(path, "PNG", optimize=True)
        print("%-24s %dx%d  %d bytes" % (name, image.width, image.height,
                                        os.path.getsize(path)))
    print("\n%d assets -> %s" % (len(assets), OUT))


if __name__ == "__main__":
    main()
