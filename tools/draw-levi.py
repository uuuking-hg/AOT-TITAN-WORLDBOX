"""Generate the mod's original Levi sprites, icon and a pixel preview."""
from pathlib import Path
import runpy
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[1]
TOOLS = ROOT / "tools"
ANIMATION = ROOT / "src/AOT_TITAN_GRAPPLE/GameResources/aot/animation"
rig = runpy.run_path(str(TOOLS / "redraw-human-style.py"))
cast = runpy.run_path(str(TOOLS / "refine-human-cast.py"))
mounted = runpy.run_path(str(TOOLS / "build-mounted-poses.py"))
grip = runpy.run_path(str(TOOLS / "redraw-titan-motion.py"))
ACTIONS = cast["ACTIONS"]


def pose(action, frame, direction):
    return rig["pose"](0, 6, action, frame, ACTIONS[action], direction, levi=True)


def miniature(_kind, suffix, frame):
    direction = -1 if suffix == "_left" else 1 if suffix else 0
    source = pose("caught", frame * ACTIONS["caught"] // 12, direction)
    return source.crop(source.getbbox()).resize((12, 26), Image.Resampling.NEAREST)


def main():
    preview = Image.new("RGBA", (772, 198), "#36423e")
    labels = ImageDraw.Draw(preview)
    for side, direction in (("left", -1), ("right", 1)):
        folder = ANIMATION / f"scout_levi_{side}"
        horse = ANIMATION / f"scout_levi_{side}_horse"
        folder.mkdir(exist_ok=True)
        horse.mkdir(exist_ok=True)
        for action, count in ACTIONS.items():
            for frame in range(count):
                pose(action, frame, direction).save(folder / f"{action}_{frame}.png", optimize=True)
        rider = pose("idle", 0, direction)
        for coat in range(len(mounted["COATS"])):
            action = "ride" if coat == 0 else f"ride{coat}"
            for frame in range(len(mounted["GAITS"])):
                sprite = mounted["mounted_pose"](rider, direction < 0, coat, frame)
                sprite.save(horse / f"{action}_{frame}.png", optimize=True)

        grip["eating"].__globals__["miniature"] = miniature
        for variant in range(7):
            titan_folder = ANIMATION / f"{grip['foldername'](variant)}_{side}"
            for frame in range(12):
                grip["eating"](titan_folder, variant, direction, frame, "levi").save(
                    titan_folder / f"eat_levi_{frame}.png", optimize=True
                )

    face = pose("idle", 0, 1).crop((18, 6, 46, 35))
    icon = Image.new("RGBA", (32, 32))
    icon.alpha_composite(face, (2, 2))
    icon.save(ANIMATION.parent / "icons/levi.png", optimize=True)

    for col, (label, sprite) in enumerate((
        ("PORTRAIT", icon),
        ("READY", pose("idle", 0, 1)),
        ("ODM", pose("boost", 3, 1)),
        ("BLADE PASS", pose("slashair1", 4, -1)),
        ("MOUNTED", mounted["mounted_pose"](pose("idle", 0, 1), False, 0, 1)),
    )):
        if sprite is icon:
            sprite = icon.resize((64, 64), Image.Resampling.NEAREST)
        elif sprite.width != 64:
            box = Image.new("RGBA", (64, 64))
            sprite.thumbnail((64, 64), Image.Resampling.NEAREST)
            box.alpha_composite(sprite, ((64 - sprite.width) // 2, (64 - sprite.height) // 2))
            sprite = box
        preview.alpha_composite(sprite.resize((128, 128), Image.Resampling.NEAREST), (col * 151 + 20, 22))
        labels.text((col * 151 + 84, 174), label, fill="#e0dfcf", anchor="mm")
    preview.convert("RGB").save(ROOT / "artifacts/levi-preview.png")


if __name__ == "__main__":
    main()
