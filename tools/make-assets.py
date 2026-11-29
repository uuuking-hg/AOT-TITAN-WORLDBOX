"""Generate code-native pixel sprites and UI symbols. No external game art."""
from pathlib import Path
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[1] / "src/AOT_TITAN_GRAPPLE/GameResources/aot"
SKIN, SHADE, LIGHT = "#cc9674", "#8f534b", "#edc2a0"
OUTLINE, HAIR, MUSCLE = "#382b30", "#4a3531", "#aa6156"

def titan(frame):
    im = Image.new("RGBA", (24, 32))
    d = ImageDraw.Draw(im)
    stride = [0, 1, 0, -1][frame]
    # Strong silhouette and muscle blocks remain legible at the WorldBox zoom level.
    d.rectangle((8 + stride, 21, 11 + stride, 29), fill=OUTLINE)
    d.rectangle((13 - stride, 21, 16 - stride, 29), fill=OUTLINE)
    d.rectangle((9 + stride, 22, 10 + stride, 28), fill=SKIN)
    d.rectangle((14 - stride, 22, 15 - stride, 28), fill=SKIN)
    d.rectangle((7 + stride, 29, 11 + stride, 30), fill=SHADE)
    d.rectangle((13 - stride, 29, 17 - stride, 30), fill=SHADE)
    d.polygon([(7, 10), (16, 10), (18, 14), (15, 21), (8, 21), (5, 14)], fill=OUTLINE)
    d.polygon([(8, 11), (15, 11), (17, 14), (14, 21), (9, 21), (6, 14)], fill=SKIN)
    d.rectangle((8, 12, 11, 14), fill=LIGHT)
    d.rectangle((13, 12, 15, 14), fill=LIGHT)
    d.line((12, 12, 12, 20), fill=SHADE)
    d.line((9, 16, 15, 16), fill=MUSCLE)
    d.line((10, 18, 14, 18), fill=SHADE)
    for x, dy in [(3, stride), (18, -stride)]:
        d.rectangle((x, 12 + dy, x + 3, 22 + dy), fill=OUTLINE)
        d.rectangle((x + 1, 13 + dy, x + 2, 21 + dy), fill=SKIN)
        d.point((x + 1, 18 + dy), fill=LIGHT)
    d.rectangle((8, 2, 15, 9), fill=OUTLINE)
    d.rectangle((9, 3, 14, 9), fill=SKIN)
    d.rectangle((8, 2, 15, 4), fill=HAIR)
    d.point((10, 5), fill="#f4eee0")
    d.point((14, 5), fill="#f4eee0")
    d.rectangle((10, 7, 14, 8), fill="#602e36")
    d.line((10, 7, 14, 7), fill="#f4eee0")
    return im

def icon(kind):
    if kind == "wings":
        import runpy
        return runpy.run_path(str(Path(__file__).with_name("make-wings-emblem.py")))["emblem"]()
    im = Image.new("RGBA", (32, 32))
    d = ImageDraw.Draw(im)
    d.rounded_rectangle((1, 1, 30, 30), 5, fill="#243832", outline="#dac58e", width=1)
    if kind == "wings":
        for i in range(5):
            d.line((15, 25 - i * 2, 5 + i, 7 + i * 2), fill="#e0e6d9", width=2)
            d.line((17, 25 - i * 2, 27 - i, 7 + i * 2), fill="#72a9c7", width=2)
        d.line((16, 7, 16, 26), fill="#dac58e", width=1)
    elif kind == "titan":
        art = titan(0).crop((2, 0, 22, 25))
        im.alpha_composite(art, (6, 4))
    else:
        d.line((7, 6, 24, 24), fill="#dce5e9", width=3)
        d.line((25, 6, 8, 24), fill="#83b3c8", width=3)
        d.line((5, 22, 13, 29), fill="#c6a563", width=2)
        d.line((27, 22, 19, 29), fill="#c6a563", width=2)
    return im

if __name__ == "__main__":
    (ROOT / "titan/main").mkdir(parents=True, exist_ok=True)
    (ROOT / "icons").mkdir(parents=True, exist_ok=True)
    for frame in range(4): titan(frame).save(ROOT / f"titan/main/walk_{frame}.png")
    for kind in ["wings", "titan", "blades"]: icon(kind).save(ROOT / f"icons/{kind}.png")
    sheet = Image.new("RGBA", (24 * 4, 32))
    for frame in range(4): sheet.alpha_composite(titan(frame), (frame * 24, 0))
    evidence = ROOT.parents[3] / "artifacts"
    evidence.mkdir(exist_ok=True)
    sheet.resize((576, 192), Image.Resampling.NEAREST).save(evidence / "titan-sprite-preview.png")
    print(ROOT)
