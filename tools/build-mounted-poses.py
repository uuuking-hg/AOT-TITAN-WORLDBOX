"""Draw the corps' mounted poses from original pixel horse art and the mod's rider sprites."""
from pathlib import Path

from PIL import Image, ImageDraw, ImageOps


ART = Path(__file__).resolve().parents[1] / "src/AOT_TITAN_GRAPPLE/GameResources/aot/animation"
COATS = (
    ("#392721", "#704332", "#995e43", "#bf8461", "#392d2d"),
    ("#302a27", "#51433d", "#756259", "#9b8575", "#272426"),
    ("#47342f", "#926846", "#bb8b59", "#e5b784", "#53403a"),
)
GAITS = (
    ((0, 0, 0, 0), 0),
    ((-7, 5, 7, -5), 1),
    ((-3, 2, 1, -3), 0),
    ((7, -5, -7, 5), 2),
    ((2, -2, -4, 3), 0),
)


def mounted_pose(rider, facing_left, coat, frame):
    # Draw at a lower resolution to keep the silhouette readable in WorldBox.
    outline, shadow, body, light, mane = COATS[coat]
    stride, lift = GAITS[frame]
    horse = Image.new("RGBA", (44, 38))
    pen = ImageDraw.Draw(horse)
    top = 18 - lift

    def line(points, color, width=1):
        pen.line(points, fill=color, width=width)

    def poly(points, color):
        pen.polygon(points, fill=color, outline=outline)

    def leg(x, lean, near):
        rest = 28 if abs(lean) > 5 else 31
        knee = (x + lean // 2, 27 - lift)
        heel = (x + lean, rest)
        line([(x, top + 3), knee, heel], outline, 4 if near else 3)
        line([(x, top + 3), knee, heel], body if near else shadow, 2)
        line([(heel[0] - 1, heel[1]), (heel[0] + 1, heel[1])], "#271f22", 2)

    leg(13, stride[0], False)
    leg(27, stride[1], False)
    poly([(11, top-3), (8, top-4), (5, top-1), (5, top+3),
          (2, top+9), (5, top+8), (8, top+5), (9, top+1), (13, top-1)], mane)
    poly([(9, top-2), (12, top-5), (18, top-5), (21, top-4), (26, top-6),
          (31, top-4), (32, top+1), (28, top+5), (22, top+6), (14, top+4), (10, top+2)], body)
    line([(12, top-3), (16, top-4), (21, top-3), (25, top-5)], light, 2)
    line([(13, top+2), (17, top+4), (22, top+5), (27, top+3)], shadow, 2)
    line([(10, top-2), (12, top-3), (14, top-2)], body)
    poly([(24, top-4), (27, top-8), (29, top-13), (33, top-14), (36, top-11),
          (32, top-5), (31, top+1), (28, top+4)], body)
    poly([(25, top-5), (27, top-11), (31, top-15), (33, top-13), (30, top-9),
          (29, top-7), (28, top-4)], mane)
    poly([(31, top-13), (32, top-18), (34, top-15), (36, top-17), (37, top-14),
          (38, top-12), (39, top-9), (42, top-7), (42, top-5), (40, top-4),
          (37, top-6), (34, top-8), (33, top-10)], body)
    line([(36, top-13), (37, top-11), (38, top-9), (40, top-7)], light)
    pen.point((36, top-12), fill="#1f191b")
    pen.point((41, top-6), fill="#241d20")
    leg(15, stride[2], True)
    leg(28, stride[3], True)
    line([(26, top+1), (29, top-2), (30, top-5)], light, 1)
    poly([(15, top-4), (23, top-4), (24, top+1), (22, top+3), (16, top+2)], "#435747")
    line([(16, top+1), (22, top+2)], "#829666")
    poly([(17, top-6), (23, top-6), (25, top-4), (23, top-3), (17, top-4)], "#6e4936")
    line([(19, top-3), (20, top+2)], "#503528")
    pen.point((20, top+1), fill="#ae8a56")
    line([(39, top-6), (37, top-8), (32, top-7), (27, top-6), (23, top-7)], "#573b2e")
    line([(39, top-9), (37, top-7), (36, top-7)], "#573b2e")
    if facing_left:
        horse = ImageOps.mirror(horse)
    canvas = Image.new("RGBA", (88, 84))
    canvas.alpha_composite(horse.resize((88, 76), Image.Resampling.NEAREST), (0, 8))
    if rider is None:
        return canvas
    bounds = rider.getbbox()
    torso = rider.crop((bounds[0], bounds[1], bounds[2], bounds[1] + 31))
    rider_x = (44 if facing_left else 42) - torso.width // 2
    rider_y = 2 * (top - 5) - torso.height + 13
    canvas.alpha_composite(torso, (rider_x, rider_y))
    pen = ImageDraw.Draw(canvas)
    seat = 44 if facing_left else 42
    knee = seat + (-5 if facing_left else 5)
    pen.line([(seat, rider_y+29), (knee, rider_y+32), (knee, rider_y+38)], fill="#3b302e", width=5)
    pen.line([(seat, rider_y+29), (knee, rider_y+32)], fill="#b6a38c", width=2)
    pen.line([(knee-2, rider_y+38), (knee+1, rider_y+38)], fill="#221c1d", width=2)
    return canvas


def main():
    horse = ART.parent / "horse"
    poses = horse / "poses"
    native = horse / "main"
    poses.mkdir(exist_ok=True, parents=True)
    native.mkdir(exist_ok=True)
    for coat in range(len(COATS)):
        for left in (False, True):
            side = "left" if left else "right"
            for frame in range(len(GAITS)):
                image = mounted_pose(None, left, coat, frame)
                image.save(poses / f"{coat}_{side}_{frame}.png", optimize=True)
                if coat == 0 and not left:
                    key = "idle_0" if frame == 0 else f"walk_{frame - 1}"
                    image.save(native / f"{key}.png", optimize=True)
    icon = mounted_pose(None, False, 0, 0)
    icon = icon.crop(icon.getbbox())
    icon.thumbnail((27, 24), Image.Resampling.NEAREST)
    square = Image.new("RGBA", (32, 32))
    square.alpha_composite(icon, ((32 - icon.width) // 2, (32 - icon.height) // 2))
    square.save(ART.parent / "icons/horse.png")
    rally = square.copy()
    flag = ImageDraw.Draw(rally)
    flag.line([(25, 18), (25, 2)], fill="#e1ddbc")
    flag.polygon([(26, 2), (31, 3), (31, 6), (26, 7)], fill="#78a963")
    rally.save(ART.parent / "icons/horse_rally.png")
    for source in sorted(ART.glob("scout_detail_*")):
        if not source.name.endswith(("_left", "_right")):
            continue
        side = source.name.rsplit("_", 1)[-1]
        target = source.with_name(source.name + "_horse")
        target.mkdir(exist_ok=True)
        rider = Image.open(source / "idle_0.png").convert("RGBA")
        for coat in range(len(COATS)):
            action = "ride" if coat == 0 else f"ride{coat}"
            for frame in range(len(GAITS)):
                mounted_pose(rider, side == "left", coat, frame).save(
                    target / f"{action}_{frame}.png", optimize=True
                )


if __name__ == "__main__":
    main()

