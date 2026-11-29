"""Draw a single masonry portal with a rising timber door, for the WorldBox wall layer."""
from pathlib import Path
from PIL import Image, ImageDraw

OUTPUT = Path(__file__).resolve().parents[1] / "src/AOT_TITAN_GRAPPLE/GameResources/aot/walls/portal"
OUTPUT.mkdir(parents=True, exist_ok=True)


def make_frame(lift):
    canvas = Image.new("RGBA", (88, 60))
    pen = ImageDraw.Draw(canvas)
    stone_dark = "#3c3937"
    stone_mid = "#827969"
    stone_top = "#b6a990"
    edge = "#d0c1a4"

    pen.polygon([(0, 52), (6, 49), (82, 49), (87, 52), (87, 57), (0, 57)], fill="#554e43")
    pen.line((5, 55, 82, 55), fill="#9b8a6e")
    offset = round(lift * 31 / 32)
    door = Image.new("RGBA", canvas.size)
    face = ImageDraw.Draw(door)
    top, bottom = 24 - offset, 53 - offset
    face.rectangle((8, top, 79, bottom), fill="#32231d")
    woods = ("#936746", "#79513a", "#8a5e40", "#a97751", "#82583e", "#9c6d48", "#76503a")
    for i in range(10):
        x = 10 + i * 7
        face.rectangle((x, top + 1, x + 5, bottom - 1), fill=woods[i % len(woods)])
        face.line((x + 1, top + 4, x + 1, bottom - 3), fill="#ab7953")
        face.line((x + 4, top + 8 + i % 3, x + 4, bottom - 5), fill="#694530")
    for band in (top + 6, top + 19, bottom - 2):
        face.rectangle((8, band, 79, band + 2), fill="#463f3c")
        face.line((10, band, 77, band), fill="#827368")
        for x in range(12, 80, 7):
            face.point((x, band + 1), fill="#b0a28a")
    face.rectangle((42, top + 12, 45, top + 16), fill="#554c45", outline="#302a27")
    face.point((43, top + 13), fill="#b6a084")
    door.paste((0, 0, 0, 0), (0, 0, 88, 23))
    canvas.alpha_composite(door)

    for x in (0, 80):
        pen.rectangle((x, 16, x + 7, 54), fill=stone_mid, outline=stone_dark)
        pen.line((x + 1, 18, x + 1, 52), fill=edge)
        pen.line((x + 6, 18, x + 6, 52), fill="#5d554b")
        for y in (23, 30, 38, 46, 51):
            pen.line((x + 1, y, x + 6, y), fill=stone_dark)
    pen.polygon([(0, 14), (5, 9), (82, 9), (87, 14), (87, 24),
                 (80, 26), (7, 26), (0, 24)], fill=stone_mid, outline=stone_dark)
    pen.polygon([(3, 14), (7, 10), (80, 10), (85, 14)], fill=stone_top)
    pen.line((5, 15, 83, 15), fill=edge)
    pen.line((7, 23, 80, 23), fill=stone_dark, width=2)
    for x in range(9, 86, 9):
        pen.line((x, 16, x, 22), fill="#655e53")
        pen.line((x + 1, 16, x + 1, 19), fill="#b7a78e")
    pen.polygon([(38, 13), (49, 13), (50, 18), (47, 23), (40, 23), (37, 18)], fill=stone_top, outline=stone_dark)
    pen.line((42, 16, 42, 20), fill="#6e6658")
    pen.line((45, 16, 45, 20), fill="#6e6658")
    return canvas


Image.new("RGBA", (16, 16)).save(OUTPUT / "blank.png")
for i in range(33):
    make_frame(i).save(OUTPUT / f"lift_{i}.png", optimize=True)

