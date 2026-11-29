"""Draw the mod's low-resolution scout, sentry and commander dialogue portraits."""
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parents[1]
ASSETS = ROOT / "src/AOT_TITAN_GRAPPLE/GameResources/aot/ui/dialogue"

# Each portrait is drawn at its final 24-pixel resolution. Dark silhouettes
# and large color clusters make the three voices recognizable at 2x scale.
COMMON = {
    "o": "#1e1b25", "s": "#ba8469", "l": "#dda181", "f": "#efbd91",
    "e": "#3b292c", "w": "#e9dbc5", "h": "#5b3f37", "b": "#ad7e54",
    "d": "#805940", "a": "#ce9a65", "p": "#ece0bb", "m": "#bbab96",
}
HEADS = {
    "survey": {
        "colors": {"k": "#273134", "j": "#414d4a", "g": "#3e634a", "r": "#6e8860", "t": "#294838"},
        "rows": (
            ".........oooooo.........",
            ".......ookkkkkkoo.......",
            "......okjjjkkkkkko......",
            ".....okjjkkkkjkkkko.....",
            ".....okkkkkljkkkkko.....",
            "....okkkkklffjkkkko.....",
            "....okkkkllffjjkkko.....",
            "....okkklessffeekko.....",
            "....okkklewlffewoko.....",
            "...okkkklslfllfskko.....",
            "...okkkkksllsllskko.....",
            "...okkkkkslllssskko.....",
            "...okkkkooklhelloo......",
            "...okkkkoosllllo........",
            "..okkkkoorssllotro......",
            "..okkkorrrgsstggtro.....",
            "..okkorrrggpggtgggro....",
            "..okorrrggppggtggggro...",
            "...orrrgggmmggttggggro..",
            "..orrgggggggggttgggggo..",
            "..orgggtrgggggttgggggo..",
            "..otgggtrgggggttgggtgo..",
            "..otggttrgggggttgggtgo..",
            "...oooooooooooooooooo...",
        ),
    },
    "watch": {
        "colors": {"k": "#554139", "j": "#805e48", "g": "#8b5151", "r": "#ab6c61", "t": "#653d46"},
        "rows": (
            "........................",
            "........oooooo..........",
            "......ookkjkkkoo........",
            ".....okjjkkkkkjko.......",
            "....okjjkkjkkkkkoo......",
            "....okkkkjjkkkklko......",
            "....okkkkslkkllfko......",
            "....okkkseelffelko......",
            "....okkslewlffewko......",
            "....okksllflllflko......",
            "....ookssllsllfsko......",
            ".....ooksslllfsooo......",
            ".......ooslhelloo.......",
            "........oosllllo........",
            ".......oodsslloao.......",
            ".....ooaaddslsbaao......",
            "...ooaaabbdppbaaaboo....",
            "...oaaabbdamppabbbaao...",
            "..obggbbhbbmmbbdbbtao...",
            "..obrrgbhbbbbbbdbbtbo...",
            "..obgggdhbbbbbbdbbtbo...",
            "..obttbdhbbbbbbdbbtbo...",
            "..odbbddhbbbbbbdbbtbo...",
            "...ooooooooooooooooo....",
        ),
    },
    "command": {
        "colors": {"k": "#706c63", "j": "#a7a393", "g": "#4d5961", "r": "#73818c", "t": "#343d49"},
        "rows": (
            "........................",
            "........ooooooo.........",
            "......ookjjjjkkoo.......",
            ".....okjjjjjkkkkko......",
            ".....okjjjkkkkkkko......",
            ".....okkklflkkkjko......",
            "....okkkllfflskkko......",
            "....okksjjfsjjkkko......",
            "....okkslewlfeweko......",
            "....okkslslfllskko......",
            "....ookssllsllskoo......",
            ".....ookssljlskoo.......",
            ".......ooskekkkoo.......",
            ".......ooskjsko.........",
            "......ootdskklooo.......",
            ".....orrrtdslbgroo......",
            "...orrraaamppmrgttto....",
            "...orraaabmppmrgggto....",
            "..orrrgttbbmmbtggggto...",
            "..orgggttbbbbbtggggto...",
            "..orgggttbbbbbtggggto...",
            "..otgggttbbbbbtggggto...",
            "..otgggttbbbbbtggggto...",
            "...ooooooooooooooooo....",
        ),
    },
}


def portrait(role):
    art = HEADS[role]
    image = Image.new("RGBA", (24, 24))
    palette = {**COMMON, **art["colors"]}
    assert len(art["rows"]) == image.height
    for y, row in enumerate(art["rows"]):
        assert len(row) == image.width, (role, y, len(row))
        for x, color in enumerate(row):
            if color != ".":
                image.putpixel((x, y), tuple(bytes.fromhex(palette[color][1:])) + (255,))
    return image


def preview(assets):
    canvas = Image.new("RGB", (572, 362), "#202628")
    draw = ImageDraw.Draw(canvas)
    fonts = Path("C:/Windows/Fonts")
    heading = ImageFont.truetype(str(fonts / "msyhbd.ttc"), 18)
    small = ImageFont.truetype(str(fonts / "msyh.ttc"), 13)
    body_font = ImageFont.truetype(str(fonts / "msyh.ttc"), 16)
    samples = [
        ("survey", "墙外调查 · 开始", "调查兵团 · 队长", "#b9c98b", "#3f4f38",
         "这次由 9 名骑手调查荒废村庄。\n先到营地集结上马，出城后保持队形。"),
        ("watch", "巨人袭击 · 开始", "驻屯兵团 · 哨兵", "#e6a192", "#5b3c40",
         "玛利亚之墙北侧发现超大型巨人，巨人正在逼近。\n驻屯兵上墙，协助居民撤离。"),
    ]

    def rect(x, y, width, height, color):
        draw.rectangle((x, y, x + width - 1, y + height - 1), fill=color)

    for index, (role, title, speaker, accent, plate, body) in enumerate(samples):
        x, y, width, height = 26, 20 + 168 * index, 520, 154
        rect(x + 2, y, width - 4, height, "#19202b")
        rect(x, y + 2, width, height - 4, "#19202b")
        rect(x + 3, y + 2, width - 6, height - 4, "#69727d")
        rect(x + 2, y + 4, width - 4, height - 8, "#69727d")
        rect(x + 4, y + 4, width - 8, height - 8, "#353e4d")
        rect(x + 4, y + 4, width - 8, 54, "#414d5d")
        rect(x + 4, y + 56, width - 8, 2, "#252d39")
        rect(x + 4, y + 116, width - 8, 34, "#2a3341")
        rect(x + 12, y + 7, 50, 50, "#19202b")
        rect(x + 13, y + 8, 48, 48, plate)
        face = assets[role].resize((48, 48), Image.Resampling.NEAREST)
        canvas.paste(face, (x + 13, y + 8), face)
        draw.text((x + 74, y + 11), title, font=heading, fill=accent)
        draw.text((x + 74, y + 36), speaker, font=small, fill="#d6c8a7")
        lines = [""]
        for ch in body:
            if ch == "\n":
                lines.append("")
                continue
            if draw.textlength(lines[-1] + ch, font=body_font) > width - 30:
                lines.append("")
            lines[-1] += ch
        for n, row in enumerate(lines):
            draw.text((x + 15, y + 65 + n * 21), row, font=body_font, fill="#f4ead6")
        for i in range(14):
            rect(x + 15 + 8 * i, y + 133, 6, 3, accent if i < 10 else "#4d5969")
        rect(x + width - 97, y + height - 36, 82, 26, "#202734")
        rect(x + width - 95, y + height - 34, 78, 22, "#5b6853")
        rect(x + width - 95, y + height - 34, 78, 2, "#839072")
        draw.text((x + width - 56, y + height - 23), "收到", font=small, fill="#fff0bf", anchor="mm")
    canvas.save(ROOT / "artifacts/dialogue-preview.png")


if __name__ == "__main__":
    ASSETS.mkdir(parents=True, exist_ok=True)
    assets = {name: portrait(name) for name in HEADS}
    for name, sprite in assets.items():
        sprite.save(ASSETS / f"{name}.png", optimize=True)
    preview(assets)
