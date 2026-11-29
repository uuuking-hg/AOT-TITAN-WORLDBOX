from pathlib import Path
from random import Random

from PIL import Image, ImageDraw


ROOT = Path(__file__).resolve().parents[1]
WIDTH, HEIGHT = 192, 256
TOP_PADDING = HEIGHT - WIDTH
ART = ROOT / "src/AOT_TITAN_GRAPPLE/GameResources/aot/campaign/survey_headquarters/main_0.png"
PREVIEW = ROOT / "artifacts/survey_headquarters_preview.png"
WINGS = ROOT / "src/AOT_TITAN_GRAPPLE/GameResources/aot/icons/wings.png"
image = Image.new("RGBA", (WIDTH, HEIGHT))
draw = ImageDraw.Draw(image)
random = Random(424)
elevation_scale = 1.0
ink = "#302d28"
shadow = (41, 37, 30, 74)
light_stone = ["#cab598", "#c2ab8e", "#bda487", "#ccb899", "#b59c81"]
side_stone = ["#927962", "#a0866b", "#9b8169", "#a58c71", "#8e755f"]
wood = "#664633"
gold = "#d4ac62"
ridge = "#a99465"


def point(position):
    x, y, z = position
    return (round(6 + x + .25 * y), round(TOP_PADDING + 59 + .61 * y - z * elevation_scale))


def face(vertices, color, edge=None):
    draw.polygon([point(v) for v in vertices], fill=color, outline=edge)


def stroke(vertices, color, width=1):
    draw.line([point(v) for v in vertices], fill=color, width=width)


def front(x0, x1, y, z0, z1, color, edge=None):
    face([(x0, y, z0), (x1, y, z0), (x1, y, z1), (x0, y, z1)], color, edge)


def ground(vertices, color, height=0):
    face([(x, y, height) for x, y in vertices], color)


def masonry(width, height, dark=False):
    palette = side_stone if dark else light_stone
    texture = Image.new("RGBA", (width, height), "#7d6c59" if dark else "#95806b")
    brush = ImageDraw.Draw(texture)
    for y in range(-2, height, 5):
        x = -random.randrange(8)
        while x < width:
            length = random.randrange(5, 13)
            brush.rectangle((x, y, x + length - 2, y + 3), fill=random.choice(palette))
            if length >= 8:
                brush.line((x + 1, y + 1, x + 3, y + 1), fill=palette[3])
            x += length
    return texture


def facade(x0, x1, y, height):
    left, top = point((x0, y, height))
    right, bottom = point((x1, y, 0))
    image.alpha_composite(masonry(right - left + 1, bottom - top + 1), (left, top))
    stroke([(x0, y, 0), (x1, y, 0)], "#4a3b31")
    stroke([(x0, y, height), (x0, y, 0)], "#79634f")


def side(x, back, front_y, height):
    face([(x, back, 0), (x, front_y, 0), (x, front_y, height), (x, back, height)], "#7f6c59", ink)
    for z in range(2, height, 5):
        y = back + 2 + random.randint(0, 3)
        while y < front_y - 3:
            end = min(y + random.randint(5, 11), front_y - 1)
            face([(x, y, z), (x, end, z), (x, end, min(z + 3, height - 1)),
                  (x, y, min(z + 3, height - 1))], random.choice(side_stone))
            y = end + 2


def roof_plane(vertices, colors):
    # Pixel shading and staggered slate joints in roof-plane coordinates.
    a, b, c, d = vertices
    face(vertices, colors[1], ink)

    def at(u, v):
        return tuple((1 - v) * ((1 - u) * a[i] + u * b[i]) +
                     v * ((1 - u) * d[i] + u * c[i]) for i in range(3))

    rows = max(3, round(abs(a[2] - d[2]) / 3.5))
    columns = max(4, round(abs(a[0] - b[0]) / 5))
    for row in range(rows):
        t0, t1 = (row + .13) / rows, (row + .92) / rows
        for column in range(-1, columns + 1):
            u0 = max(.01, (column + (row % 2) * .5 + .07) / columns)
            u1 = min(.99, (column + (row % 2) * .5 + .88) / columns)
            if u1 <= u0:
                continue
            p = [at(u0, t0), at(u1, t0), at(u1, t1), at(u0, t1)]
            face(p, random.choice(colors[2:]))
        stroke([at(.01, t1), at(.99, t1)], colors[0])


def arch(x, y, z, w, h, opening="#433b36", frame="#ddc6a1"):
    top = z + h
    face([(x - 1, y, z), (x + w + 1, y, z), (x + w + 1, y, top - 3),
          (x + w - 1, y, top), (x + 1, y, top), (x - 1, y, top - 3)], frame, "#8c7058")
    face([(x + 1, y, z + 1), (x + w - 1, y, z + 1), (x + w - 1, y, top - 4),
          (x + w - 3, y, top - 2), (x + 3, y, top - 2), (x + 1, y, top - 4)], opening)
    stroke([(x - 1, y, z), (x + w + 1, y, z)], "#5c5144")


def window(x, y, z, w=7, h=12):
    arch(x, y, z, w, h, "#424e4d")
    front(x + 2, x + w - 2, y, z + 3, z + h - 5, "#89a49c")
    stroke([(x + w / 2, y, z + 2), (x + w / 2, y, z + h - 3)], "#605045")
    stroke([(x + 2, y, z + 6), (x + w - 2, y, z + 6)], "#605045")
    stroke([(x - 1, y, z), (x + w + 1, y, z)], "#e3c69b")


def hall(x0, x1, back, front_y, wall, rise):
    side(x0, back, front_y, wall)
    facade(x0, x1, front_y, wall)
    middle = (back + front_y) / 2
    colors = ("#324949", "#415a58", "#4d6964", "#54716b", "#5b7970", "#45635e")
    roof_plane([(x0 - 2, back - 2, wall), (x1 + 2, back - 2, wall),
                (x1 + 2, middle, wall + rise), (x0 - 2, middle, wall + rise)], colors)
    face([(x1 + 2, back - 2, wall), (x1 + 2, front_y + 2, wall),
          (x1 + 2, middle, wall + rise)], "#75634f", ink)
    roof_plane([(x0 - 2, middle, wall + rise), (x1 + 2, middle, wall + rise),
                (x1 + 2, front_y + 2, wall), (x0 - 2, front_y + 2, wall)], colors)
    stroke([(x0 - 2, middle, wall + rise), (x1 + 2, middle, wall + rise)], ridge, 2)
    stroke([(x0 - 2, front_y + 2, wall - 1), (x1 + 2, front_y + 2, wall - 1)], "#594538", 2)


def banner(x, y, top):
    width, length = 23, 23
    bottom = top - length
    face([(x, y, top), (x + width, y, top), (x + width, y, bottom + 5),
          (x + width / 2, y, bottom), (x, y, bottom + 5)], "#29453d", ink)
    stroke([(x + 1, y, top - 1), (x + 1, y, bottom + 5),
            (x + width / 2, y, bottom + 1), (x + width - 1, y, bottom + 5),
            (x + width - 1, y, top - 1)], "#809080")
    stroke([(x - 2, y, top + 1), (x + width + 2, y, top + 1)], gold, 2)
    with Image.open(WINGS) as source:
        emblem = source.convert("RGBA")
    emblem = emblem.crop(emblem.getbbox()).resize((19, 23), Image.Resampling.NEAREST)
    emblem_x, emblem_y = point((x + 2, y, top - 3))
    image.alpha_composite(emblem, (emblem_x, emblem_y))


def fence(x0, y0, x1, y1, posts):
    for z in (4, 7):
        stroke([(x0, y0, z), (x1, y1, z)], "#4f392d", 3)
        stroke([(x0, y0, z + 1), (x1, y1, z + 1)], "#97734e")
    for i in range(posts):
        t = i / (posts - 1)
        x, y = x0 + (x1 - x0) * t, y0 + (y1 - y0) * t
        front(x - 1, x + 1, y, 0, 10, wood, ink)
        stroke([(x - 1, y, 1), (x - 1, y, 9)], "#b1915d")
        stroke([(x - 1, y, 10), (x + 1, y, 10)], "#cfaa6c")


def crates(x, y):
    front(x, x + 8, y, 0, 6, "#986a43", ink)
    face([(x, y, 6), (x + 8, y, 6), (x + 8, y - 5, 6), (x, y - 5, 6)], "#c29a66", wood)
    stroke([(x + 1, y, 1), (x + 7, y, 5)], "#5b4131")
    front(x + 9, x + 15, y - 2, 0, 4, "#a9784a", ink)


def dummy(x, y):
    ground([(x - 3, y - 2), (x + 4, y - 2), (x + 8, y + 5), (x + 3, y + 5)], "#72664e")
    front(x - 1, x + 1, y, 0, 17, "#805c3e", ink)
    stroke([(x - 6, y, 10), (x + 6, y, 10)], wood, 2)
    arch(x - 4, y, 7, 8, 11, "#b7915e", "#dac18a")
    stroke([(x - 2, y, 12), (x + 2, y, 12)], "#a96848", 2)


# A gravel forecourt with a worn central walk and an open gate facing south.
edge = [(-1, 40), (14, 29), (118, 29), (133, 46), (133, 138),
        (123, 150), (13, 150), (-1, 137)]
ground([(x + 2, y + 5) for x, y in edge], shadow)
ground(edge, "#58594a")
ground([(3, 43), (16, 33), (116, 33), (129, 48), (129, 136),
        (121, 146), (15, 146), (3, 135)], "#878365")
ground([(9, 57), (35, 47), (112, 49), (123, 66), (121, 134),
        (106, 141), (20, 142), (9, 130)], "#9b8e6b")
ground([(58, 81), (83, 81), (79, 146), (50, 146)], "#b3a07e")
for _ in range(420):
    x, y = random.randrange(9, 123), random.randrange(51, 139)
    walk_center = 71 - (y - 85) * .1
    if y > 81 and abs(x - walk_center) < 13:
        colors = ["#c2ad89", "#9f8d71", "#ab9777"]
    else:
        colors = ["#a49673", "#8a805f", "#817d5d", "#ad9c74"]
    ground([(x, y), (x + random.randrange(1, 5), y), (x + 2, y + 2)], random.choice(colors))
for y in range(91, 143, 7):
    x = round(66 - (y - 85) * .1) + random.randrange(-5, 6)
    ground([(x, y), (x + 9, y), (x + 10, y + 3), (x - 1, y + 3)], "#c6b493")
    stroke([(x, y + 3, 0), (x + 9, y + 3, 0)], "#938268")

fence(3, 44, 13, 34, 3)
fence(14, 33, 119, 33, 10)
fence(119, 34, 131, 47, 3)
fence(3, 44, 3, 133, 7)

def stepped_gable(left, right, back, y, eave, steps, height):
    """Rathaus crow-stepped gable in front of a steep roof with two tiled slopes."""
    center = (left + right) / 2
    terracotta = ("#553733", "#75483c", "#8c503f", "#985945", "#a76048", "#b16a4d")
    peak = eave + steps * height
    roof_plane([(left, back, eave), (center, back, peak),
                (center, y, peak), (left, y, eave)], terracotta)
    roof_plane([(center, back, peak), (right, back, eave),
                (right, y, eave), (center, y, peak)], terracotta)
    stroke([(center, back, peak), (center, y, peak)], "#b98563", 2)

    # Each step has a cap above a narrow, shadowed course.
    tread = (right - left) / (2 * steps + 1)
    for step in range(steps):
        x0, x1 = left + step * tread, right - step * tread
        z = eave + step * height
        front(x0, x1, y, z, z + height, "#a36350", "#624638")
        stroke([(x0, y, z + height), (x1, y, z + height)], "#debda0", 2)
        stroke([(x0 + 2, y, z + height - 3), (x1 - 2, y, z + height - 3)], "#bc7e62")
    finial = peak + 6
    front(center - 2, center + 2, y, peak - 1, finial, "#d4b390", "#654c3d")
    stroke([(center - 3, y, finial), (center + 3, y, finial)], "#eed1ac", 2)
    window(center - 3, y, eave + 1, 6, 11)


def mullioned_window(x, y, z, h=14):
    arch(x, y, z, 9, h, "#343e41", "#dfc5a0")
    front(x + 2, x + 7, y, z + 4, z + h - 5, "#779497")
    front(x + 3, x + 4, y, z + 5, z + h - 5, "#a4beb6")
    stroke([(x + 4, y, z + 2), (x + 4, y, z + h - 3)], "#5f5449")
    stroke([(x + 2, y, z + 7), (x + 7, y, z + 7)], "#54493f")
    stroke([(x - 2, y, z), (x + 11, y, z)], "#eed0a6", 2)


def council_wing(left, right, back, y, height):
    side(left, back, y, height)
    facade(left, right, y, height)
    for z, color in ((2, "#7d6350"), (15, "#c4a483"), (29, "#c4a483"), (height - 2, "#e9caa2")):
        stroke([(left, back, z), (left, y, z), (right, y, z)], color, 2)
    for x in (left, right - 3):
        for z in range(5, height - 3, 6):
            front(x, x + 3, y, z, z + 3, "#d6bc9b", "#a28268")
    for x in (left + 5, right - 14):
        for z in (4, 18, 32):
            mullioned_window(x, y, z, 11)
    stepped_gable(left - 1, right + 1, back, y, height, 5, 4)


# The back office reads as a solid volume above the left wing.
elevation_scale = 1.48
hall(52, 93, 25, 65, 42, 21)
for y in (33, 48):
    face([(52, y, 13), (52, y + 7, 13), (52, y + 7, 27), (52, y, 28)],
         "#4c5954", "#b08262")

# Red gables and rows of high windows give the council chambers a civic silhouette.
council_wing(29, 62, 38, 85, 45)
council_wing(77, 116, 47, 80, 45)

# The clock tower rises from the front arcade. Its stone bands continue around the visible side.
left, right, back, tower_y = 57, 84, 52, 85
side(left, back, tower_y, 72)
facade(left, right, tower_y, 76)
for z, color in ((4, "#755a46"), (25, "#bc9674"), (44, "#a68667"), (52, "#dfbd93"), (74, "#eed4ac")):
    stroke([(left, back, z), (left, tower_y, z), (right, tower_y, z)], color, 2)
for x in (left, right - 3):
    for z in range(7, 72, 7):
        front(x, x + 3, tower_y, z, z + 4, "#cfb18d", "#9e8067")

# Recessed double door, dressed voussoirs and worn stone steps.
arch(63, tower_y, 2, 15, 22, "#573e31", "#e0c19b")
for x in (66, 69, 72, 75):
    stroke([(x, tower_y, 4), (x, tower_y, 17)], "#96704c")
stroke([(70, tower_y, 3), (70, tower_y, 18)], "#3c2c28")
stroke([(64, tower_y, 8), (76, tower_y, 8)], "#bd8f54", 2)
front(68, 69, tower_y, 10, 11, "#dab77b")
front(72, 73, tower_y, 10, 11, "#dab77b")
for end, z in ((89, 3), (94, 1)):
    face([(61, tower_y, z), (80, tower_y, z), (81, end, z), (60, end, z)], "#bcaa91", "#756553")
    stroke([(60, end, z), (81, end, z)], "#e2ccb0")
for x in (59, 81):
    front(x, x + 2, tower_y, 11, 17, "#765235", "#534136")
    front(x, x + 1, tower_y, 14, 16, "#f0cd7e")

# Civic balcony and twin wings on the regiment's blue banner.
front(59, 82, tower_y, 45, 47, "#d9b995", "#8c6c55")
for x in range(63, 80, 3):
    stroke([(x, tower_y, 46), (x, tower_y, 51)], "#5d5148")
stroke([(59, tower_y, 51), (82, tower_y, 51)], "#4c4842", 2)
banner(59, tower_y, 46)

# A pale clock dial in a dark stone recess, readable at normal game zoom.
clock_x, clock_y = point((70.5, tower_y, 63))
draw.ellipse((clock_x - 9, clock_y - 9, clock_x + 9, clock_y + 9), fill="#6b5746", outline="#3e342c")
draw.ellipse((clock_x - 7, clock_y - 7, clock_x + 7, clock_y + 7), fill="#eadbb5", outline="#b48e5d")
for dx, dy in ((0, -5), (5, 0), (0, 5), (-5, 0)):
    draw.point((clock_x + dx, clock_y + dy), fill="#655044")
draw.line((clock_x - 3, clock_y - 3, clock_x, clock_y, clock_x + 4, clock_y - 1), fill="#493e37")
draw.point((clock_x, clock_y), fill="#3f3832")

# A weathered copper spire on a square plinth. The visible left hip
# narrows with the front pitch and shares its eave and apex.
roof_x, roof_y = 70.5, 70
shell = [(74, 16, 17), (82, 13, 13), (91, 7, 7), (98, 1, 1)]
for (low, spread, depth), (high, upper, upper_depth) in zip(shell, shell[1:]):
    left_eave = (roof_x - spread, roof_y + depth, low)
    right_eave = (roof_x + spread, roof_y + depth, low)
    left_peak = (roof_x - upper, roof_y + upper_depth, high)
    right_peak = (roof_x + upper, roof_y + upper_depth, high)
    face([left_eave, (roof_x - spread, roof_y - depth, low),
          (roof_x - upper, roof_y - upper_depth, high), left_peak], "#36595b", "#2d494d")
    face([left_eave, right_eave, right_peak, left_peak], "#4f7775", "#2d494d")
    stroke([left_eave, right_eave], "#77948a")
stroke([(roof_x, roof_y + 1, 98), (roof_x, roof_y + 1, 101)], "#c49e61", 2)
stroke([(roof_x - 2, roof_y + 1, 100), (roof_x + 2, roof_y + 1, 100)], "#d9b675")

# Equipment at the yard edges leaves the main approach clear.
elevation_scale = 1.0
crates(8, 109)
crates(111, 106)
for x, y in [(23, 124), (93, 106), (103, 125)]:
    dummy(x, y)
for x, y in [(14, 120), (117, 118), (15, 138), (109, 138)]:
    ground([(x - 4, y - 3), (x + 4, y - 2), (x + 6, y + 5), (x - 4, y + 4)], "#757a52")
    for _ in range(9):
        dx, dy = random.randrange(-4, 5), random.randrange(-2, 4)
        stroke([(x + dx, y + dy, 0), (x + dx + 1, y + dy, random.randrange(1, 4))],
               random.choice(["#92946a", "#a4a471", "#666e48"]))
fence(131, 47, 131, 133, 7)
fence(3, 133, 13, 146, 3)
fence(13, 146, 47, 146, 4)
fence(126, 146, 82, 146, 5)
fence(126, 146, 131, 133, 3)
for x in (47, 82):
    front(x - 2, x + 2, 146, 0, 13, "#94806b", ink)
    front(x - 3, x + 3, 146, 12, 14, "#cfb28e", "#79644e")
    front(x - 1, x + 1, 146, 13, 15, "#e6bb6d", wood)

left, top, right, bottom = image.getbbox()
assert 0 < left < right < WIDTH and 0 < top < bottom < HEIGHT, "Headquarters art touches the canvas edge"
ART.parent.mkdir(parents=True, exist_ok=True)
image.save(ART, optimize=True)
# Show the pixel edges at 3x on a neutral background.
preview = image.crop((left - 5, max(0, top - 5), right + 5, bottom + 5))
preview = preview.resize((preview.width * 3, preview.height * 3), Image.Resampling.NEAREST)
backdrop = Image.new("RGBA", preview.size, "#373f38")
backdrop.alpha_composite(preview)
backdrop.convert("RGB").save(PREVIEW, optimize=True)
print(f"Wrote {ART.name} and {PREVIEW.name}")

