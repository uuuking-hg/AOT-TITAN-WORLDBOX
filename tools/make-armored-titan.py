"""Draw the Armored Titan in the existing small WorldBox pixel cast style.

Outputs only new armored folders; existing human and titan assets are untouched.
All poses use the same 40 px canvas, limb animation and binary alpha as the cast.
"""
from pathlib import Path
from PIL import Image, ImageDraw
import importlib.util
import json
import math

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / 'src/AOT_TITAN_GRAPPLE/GameResources/aot/animation'
ART = ROOT / 'artifacts'
spec = importlib.util.spec_from_file_location('pixel_cast', ROOT / 'tools/polish-first-pixel-cast.py')
cast = importlib.util.module_from_spec(spec)
spec.loader.exec_module(cast)
ACTIONS = {'idle': 4, 'walk': 6, 'run': 6, 'windup': 4, 'attack': 4, 'recover': 4, 'hurt': 4, 'fall': 4}
MUSCLE = '#965449'
JOINT = '#623c35'
PLATE = '#d4c7a0'
HIGHLIGHT = '#ebdfb7'
SHADOW = '#aa9b78'
HAIR = '#c9b465'
INK = '#3c3432'


def pose(action, f, n, direction):
    # Lay the armor over the established silhouette, not a larger detailed cast.
    original_action = 'idle' if action == 'fall' else action
    original_frame = 0 if action == 'fall' else f
    original_n = 4 if action == 'fall' else n
    im = cast.pose('titan', original_action, original_frame, original_n, 0, direction)
    pixels = im.load()
    palette = {
        (201, 148, 112): MUSCLE, (165, 109, 83): JOINT,
        (226, 175, 133): '#bb7861', (64, 55, 46): HAIR,
    }
    # Hurt sprites are tinted by the base drawing; tint once after adding plates.
    if action == 'hurt':
        im = cast.pose('titan', 'hurt', f, n, 0, direction)
        tinted = {}
        for rgb, target in palette.items():
            tinted[(min(255, rgb[0] + 22), max(0, rgb[1] - 10), max(0, rgb[2] - 10))] = target
        palette = tinted
    pixels = im.load()
    for yy in range(40):
        for xx in range(40):
            value = pixels[xx, yy]
            target = palette.get(value[:3])
            if target and value[3]:
                pixels[xx, yy] = tuple(bytes.fromhex(target[1:])) + (255,)
    d = ImageDraw.Draw(im)
    c, y = 20, 18
    t = f / max(1, n - 1)
    stride = math.sin(f * math.tau / n) * 2 if action == 'walk' else 0
    if action == 'run':
        c += 2
        stride = math.sin(f * math.tau / n) * 3.5
    if action == 'idle' and f == 1:
        y += 1
    if action == 'recover':
        y += round(1 - t)
    if action == 'attack':
        c += round(2 * math.sin(t * math.pi))
    if action == 'hurt':
        c -= 1
    left, right = (-10, 8), (10, 7)
    if action == 'run':
        left=(-9,2+math.cos(f*math.tau/n)*5)
        right=(9,2-math.cos(f*math.tau/n)*5)
    if action == 'windup':
        left, right = (-11, -3 - 7*t), (11, -3 - 7*t)
    elif action == 'attack':
        left, right = (-11 + 8*t, -10 + 19*t), (11 - 7*t, -10 + 18*t)
    elif action == 'recover':
        left, right = (-10, 8), (10, 8)
    elif action == 'hurt':
        left, right = (-11, 1), (10, 0)

    def pt(x, yy):
        return round(c + x), round(y + yy)

    def poly(points, color):
        d.polygon([pt(*p) for p in points], fill=color)

    def line(points, color, width=1):
        d.line([pt(*p) for p in points], fill=color, width=width)

    # Separate chest plates, shoulder caps and four small abdominal segments.
    poly([(-4, -4), (-1, -4), (-1, -1), (-4, -1)], PLATE)
    poly([(1, -4), (4, -4), (4, -1), (1, -1)], PLATE)
    line([(-4, -4), (-1, -4)], HIGHLIGHT)
    line([(1, -4), (4, -4)], HIGHLIGHT)
    for yy in (1, 3):
        line([(-2, yy), (-1, yy)], PLATE)
        line([(1, yy), (2, yy)], PLATE)
    line([(-2, 6), (2, 6)], SHADOW, 2)
    for sign, hand in ((-1, left), (1, right)):
        elbow = (sign * 8, (hand[1] - 3) / 2)
        shoulder = (sign * 5, -3)
        line([shoulder, (sign * 6, -3)], PLATE, 3)
        # Joint remains red: armor follows the limb but does not join into a tube.
        upper = ((shoulder[0] + elbow[0]) / 2, (shoulder[1] + elbow[1]) / 2)
        line([shoulder, upper], PLATE, 2)
        forearm = ((elbow[0] + hand[0]) / 2, (elbow[1] + hand[1]) / 2)
        line([forearm, hand], PLATE, 2)
        knee = sign * (3 + abs(stride)*.5) + stride * sign
        foot = sign * 3 + stride * sign
        line([(sign*2, 7), (knee, 8)], PLATE, 2)
        line([(knee, 11), (foot, 15)], PLATE, 2)
        line([(foot - 1, 16), (foot + 1, 16)], SHADOW)

    # Gold cropped hair and mask-like cheek/jaw armor are the key identifiers.
    hy = y - 10
    d.line((c-3, hy-3, c+3, hy-3), fill=HAIR, width=2)
    d.point((c-2, hy-4), fill=HAIR)
    d.point((c, hy-4), fill=HAIR)
    d.point((c+2, hy-4), fill=HAIR)
    if direction:
        front = c + direction*3
        rear = c - direction*3
        d.line((rear, hy-2, rear, hy+1), fill=HAIR, width=2)
        d.line((front-direction, hy-2, front, hy-2), fill=PLATE)
        d.point((front, hy), fill='#171717')
        d.point((front+direction, hy+1), fill=PLATE)
        d.line((front-direction*3, hy+2, front, hy+2), fill=PLATE)
    else:
        d.line((c-3, hy-2, c+3, hy-2), fill=PLATE)
        d.point((c-2, hy), fill='#171717')
        d.point((c+2, hy), fill='#171717')
        d.line((c-3, hy+1, c-3, hy+2), fill=PLATE)
        d.line((c+3, hy+1, c+3, hy+2), fill=PLATE)
        d.line((c-2, hy+3, c+2, hy+3), fill=PLATE)
    if action == 'hurt':
        pixels = im.load()
        for yy in range(40):
            for xx in range(40):
                r,g,b,a = pixels[xx,yy]
                if a and (r,g,b) != (23,23,23):
                    pixels[xx,yy] = min(255,r+12), max(0,g-6), max(0,b-6), 255
    if action == 'fall':
        im = im.rotate(-90*t, resample=Image.Resampling.NEAREST, center=(20,20))
    return im


def main():
    counts, clipped, eye_checks = {}, [], []
    for suffix, direction in (('',0),('_left',-1),('_right',1)):
        folder = OUT / ('titan_armored' + suffix)
        folder.mkdir(parents=True, exist_ok=True)
        counts[folder.name] = 0
        for action,n in ACTIONS.items():
            for f in range(n):
                im = pose(action,f,n,direction)
                im.save(folder / f'{action}_{f}.png')
                counts[folder.name] += 1
                b = im.getbbox()
                assert b is not None
                if b[0] == 0 or b[1] == 0 or b[2] == 40 or b[3] == 40:
                    clipped.append(f'{folder.name}/{action}_{f}')
                assert {p[3] for p in im.get_flattened_data()} <= {0,255}
        idle = pose('idle',0,4,direction)
        eye = (20+direction*3, 8) if direction else (18,8)
        eye_checks.append(idle.getpixel(eye) == (23,23,23,255))
    assert not clipped, clipped
    assert all(eye_checks)
    sheet = Image.new('RGBA',(1010,620),'#334535')
    draw = ImageDraw.Draw(sheet)
    draw.text((20,16),'ARMORED TITAN / WORLD BOX PIXEL CAST / 40 PX / BLACK EYES',fill='#edddae')
    for col,(label,direction) in enumerate((('LEFT',-1),('FRONT',0),('RIGHT',1))):
        im = pose('idle',0,4,direction).resize((160,160),Image.Resampling.NEAREST)
        sheet.alpha_composite(im,(col*180+20,38))
        draw.text((col*180+55,205),label,fill='#edddae')
    for row,(action,n) in enumerate(ACTIONS.items()):
        yy = 235 + row*53
        draw.text((10,yy+15),action.upper(),fill='#edddae')
        for f in range(n):
            im = pose(action,f,n,1).resize((52,52),Image.Resampling.NEAREST)
            sheet.alpha_composite(im,(110+f*65,yy))
    ART.mkdir(exist_ok=True)
    preview = ART / 'armored-titan-preview.png'
    sheet.convert('RGB').save(preview)
    audit = {'style':'first pixel cast; limited palette; binary alpha',
             'size':[40,40], 'frames':sum(counts.values()), 'counts':counts,
             'clipped':clipped, 'black_eye_checks':eye_checks,
             'actions':ACTIONS, 'preview':str(preview)}
    (ART / 'armored-titan-audit.json').write_text(json.dumps(audit,indent=2),encoding='utf-8')
    print(json.dumps(audit))


if __name__ == '__main__':
    main()
