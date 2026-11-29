"""Locally draw the supplied blue/white Wings emblem on a 32 px WorldBox grid."""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / "src/AOT_TITAN_GRAPPLE/GameResources/aot/icons/wings.png"
DARK = "#29353b"
STONE = "#8b958e"
LIGHT_STONE = "#afb4a2"
BLUE = "#345c9a"
BLUE_LIGHT = "#6389ba"
BLUE_DARK = "#25436e"
IVORY = "#eee9d2"
IVORY_SHADE = "#b2bdba"


def emblem():
    im = Image.new("RGBA", (32, 32))
    d = ImageDraw.Draw(im)
    d.polygon([(5, 6), (26, 6), (26, 24), (16, 30), (5, 24)], fill=DARK)
    d.polygon([(6, 7), (25, 7), (25, 23), (16, 28), (6, 23)], fill=STONE)
    d.line((7, 7, 24, 7), fill=LIGHT_STONE)
    d.line((16, 8, 16, 27), fill=DARK)
    d.line((7, 17, 24, 17), fill=DARK)

    # Blue wing sits behind the white wing, as in the user's reference.
    blue = [
        [(3, 1), (6, 2), (13, 9), (12, 13), (7, 8), (4, 4)],
        [(3, 6), (6, 7), (11, 12), (12, 16), (7, 12), (4, 9)],
        [(3, 11), (6, 12), (12, 16), (13, 20), (7, 17), (4, 14)],
        [(4, 16), (7, 17), (13, 21), (15, 24), (9, 22), (5, 19)],
        [(6, 21), (10, 22), (15, 25), (18, 27), (12, 26), (8, 24)],
    ]
    for points in blue:
        d.polygon(points, fill=BLUE, outline=DARK)
    d.line((4, 2, 10, 8), fill=BLUE_LIGHT)
    d.line((4, 7, 9, 12), fill=BLUE_LIGHT)
    d.line((4, 12, 10, 16), fill=BLUE_LIGHT)
    d.polygon([(12, 11), (15, 14), (19, 24), (27, 30), (23, 29), (16, 25), (12, 17)], fill=DARK)
    d.line((13, 13, 18, 24, 25, 29), fill=BLUE_DARK, width=2)

    white = [
        [(28, 1), (28, 4), (25, 9), (21, 13), (21, 9), (24, 4)],
        [(29, 6), (28, 10), (24, 14), (19, 17), (20, 13), (25, 9)],
        [(28, 12), (27, 16), (23, 19), (17, 22), (18, 18), (23, 15)],
        [(27, 18), (25, 22), (21, 25), (14, 27), (16, 23), (22, 21)],
        [(24, 24), (22, 27), (17, 29), (10, 30), (13, 27), (19, 26)],
    ]
    for points in white:
        d.polygon(points, fill=IVORY, outline=DARK)
        # A single cool shadow along the lower edge, no smooth gradients.
        d.line((points[2][0], points[2][1], points[3][0], points[3][1]), fill=IVORY_SHADE)
    d.polygon([(21, 10), (22, 12), (18, 23), (11, 28), (5, 31), (10, 26), (15, 20)], fill=DARK)
    d.line((21, 12, 17, 22, 10, 27, 7, 29), fill=IVORY, width=2)
    return im


if __name__ == "__main__":
    icon = emblem()
    OUT.parent.mkdir(parents=True, exist_ok=True)
    icon.save(OUT)
    preview = Image.new("RGB", (640, 320), "#1e2926")
    preview.paste(icon.resize((256, 256), Image.Resampling.NEAREST), (28, 28),
                  icon.resize((256, 256), Image.Resampling.NEAREST))
    d = ImageDraw.Draw(preview)
    d.rectangle((350, 40, 586, 276), fill="#5c7546")
    for i, size in enumerate((32, 48, 64)):
        sprite = icon.resize((size, size), Image.Resampling.NEAREST)
        preview.paste(sprite, (370 + i * 66, 114 - size // 2), sprite)
    f = ImageFont.truetype("C:/Windows/Fonts/msyh.ttc", 17)
    d.text((355, 215), "原生 32 px · 蓝白自由之翼", font=f, fill="#eee9d2")
    target = ROOT / "artifacts/wings-emblem-preview.png"
    preview.save(target)
    print(OUT)
    print(target)
