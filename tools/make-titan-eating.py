"""Local pixel grip poses: one captive enclosed by the giant's fingers."""
from pathlib import Path
from PIL import Image, ImageDraw
import json

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / 'src/AOT_TITAN_GRAPPLE/GameResources/aot/animation'
SKIN = ['#c99470', '#c0a181', '#b67d5d', '#d3ac87', '#b88d70', '#c79a79', '#c9ac73']
LIGHT = ['#e2af85', '#d8bc96', '#cf9e76', '#e7c49c', '#d0a58a', '#dfb28b', '#e3d49b']
SHADE = ['#a56d53', '#938065', '#8c5946', '#ad8567', '#936b56', '#a3745a', '#95845b']
INK = '#3c3432'
# Matched by TitanGrab.HandPixels and HoldFrame. The fist holds the torso,
# leaving a head above it and dangling legs below, including the mouth pose.
HANDS = [(29, 25), (29, 24), (28, 22), (27, 20), (26, 18), (25, 17)]
CAPTIVES = [('eat', 'scout'), ('eat_guard', 'scout_v1'),
            ('eat_police', 'scout_v2'), ('eat_inheritor', 'scout_inheritor'),
            ('eat_civilian', None)]


def caught(folder, frame):
    """Restrained, upright body: no flight stance, knives or active equipment."""
    base = folder.name.split('_left')[0].split('_right')[0]
    role = 1 if base == 'scout_v1' else 2 if base == 'scout_v2' else 0
    jacket = ['#a88a58', '#a97d64', '#697a77'][role]
    cape = ['#2c4836', '#583735', '#24383c'][role]
    im = Image.new('RGBA', (32, 32))
    d = ImageDraw.Draw(im)
    d.polygon([(12, 14), (19, 14), (21, 23), (12, 23)], fill=cape)
    d.rectangle((14, 14, 18, 22), fill=INK)
    d.rectangle((14, 15, 18, 20), fill=jacket)
    d.line((16, 15, 16, 18), fill='#e5ddbc')
    d.line((14, 20, 18, 20), fill='#493f30', width=2)
    if base == 'scout_inheritor':
        d.line((14, 14, 18, 14), fill='#38745e')
    elbow = [13, 12, 14, 12][frame]
    d.line([(14, 16), (11, elbow), (11, elbow - 2)], fill=INK, width=3)
    d.line([(18, 16), (21, 25 - elbow), (22, 23 - elbow)], fill=INK, width=3)
    d.line([(14, 16), (11, elbow)], fill=jacket, width=2)
    d.line([(18, 16), (21, 25 - elbow)], fill=jacket, width=2)
    d.point((11, elbow - 2), fill='#e2af85')
    d.point((22, 23 - elbow), fill='#e2af85')
    for x, kick in [(14, [0, -1, 0, 1][frame]), (18, [1, 0, -1, 0][frame])]:
        d.line([(x, 22), (x, 25), (x + kick, 28)], fill=INK, width=3)
        d.line([(x, 22), (x, 25)], fill='#ddd6b8', width=2)
        d.line([(x, 25), (x + kick, 28)], fill='#66513b', width=2)
        d.line((x + kick - 1, 29, x + kick + 1, 29), fill='#453e32')
    source = Image.open(folder / 'idle_0.png').convert('RGBA')
    im.alpha_composite(source.crop((12, 2, 21, 11)), (12, 5))
    return im


def miniature(kind, suffix, frame):
    if kind is None:
        im = Image.new('RGBA', (6, 13))
        d = ImageDraw.Draw(im)
        d.rectangle((2, 0, 4, 3), fill='#d6ac85')
        d.line((2, 0, 4, 0), fill='#554235')
        d.rectangle((1, 4, 4, 8), fill='#8c886b')
        d.line((2, 9, 2, 12), fill='#554d42')
        d.line((4, 9, 4, 12), fill='#554d42')
        return im
    source = caught(OUT / (kind + suffix), frame % 4)
    return source.crop(source.getbbox()).resize((6, 13), Image.Resampling.NEAREST)


def eating(folder, variant, direction, frame, captive):
    im = Image.open(folder / 'idle_0.png').convert('RGBA')
    d = ImageDraw.Draw(im)
    d.rectangle((7, 13, 14, 29), fill=(0, 0, 0, 0))
    d.rectangle((26, 13, 33, 29), fill=(0, 0, 0, 0))
    sign = direction or 1
    def pt(x, y):
        return (20 + sign * (x - 20), y)
    def limb(points):
        points = [pt(x, y) for x, y in points]
        d.line(points, fill=INK, width=5)
        d.line(points, fill=SKIN[variant], width=3)
    hx, hy = HANDS[frame]
    limb([(15, 15), (12, 21), (13, 27)])
    limb([(25, 15), (31, 21 if frame < 3 else 22), (hx, hy)])
    # Palm behind the person; the thumb and curled fingers go in front.
    px, py = pt(hx, hy)
    d.ellipse((px - 3, py - 2, px + 3, py + 2), fill=INK)
    d.rectangle((px - 2, py - 1, px + 2, py + 1), fill=SHADE[variant])
    if frame >= 4:
        d.line([pt(22, 10), pt(24, 10)], fill=INK, width=2)
        d.line([pt(22, 9), pt(24, 9)], fill='#e8d7b0')
    suffix = '_left' if direction < 0 else '_right' if direction > 0 else ''
    person = miniature(captive, suffix, frame)
    im.alpha_composite(person, (px - 3, py - 7))
    d = ImageDraw.Draw(im)
    d.rectangle((px - 2, py - 1, px + 2, py + 1), fill=SKIN[variant])
    d.line((px - 2, py - 1, px + 1, py - 1), fill=LIGHT[variant])
    d.line((px - 2, py + 1, px + 1, py + 1), fill=SHADE[variant])
    thumb = px + sign * 3
    d.line((thumb, py - 2, thumb, py + 1), fill=INK, width=2)
    d.line((thumb - sign, py - 2, thumb - sign, py), fill=LIGHT[variant])
    return im


def main():
    audit = []
    sheet = Image.new('RGBA', (6 * 160, 7 * 160), '#344538')
    for v in range(7):
        base = 'titan_armored' if v == 6 else 'titan' + (f'_v{v}' if v else '')
        for suffix, direction in [('', 0), ('_left', -1), ('_right', 1)]:
            folder = OUT / (base + suffix)
            for action, captive in CAPTIVES:
                for f in range(6):
                    im = eating(folder, v, direction, f, captive)
                    im.save(folder / f'{action}_{f}.png')
                    if direction == 1 and action == 'eat':
                        sheet.alpha_composite(im.resize((160, 160), Image.Resampling.NEAREST), (f * 160, v * 160))
                audit.append({'folder': folder.name, 'action': action, 'frames': 6,
                              'captive': captive or 'civilian', 'fingers_in_front': True})
    for base in ['scout', 'scout_v1', 'scout_v2', 'scout_inheritor']:
        for suffix in ['', '_left', '_right']:
            folder = OUT / (base + suffix)
            for f in range(4):
                caught(folder, f).save(folder / f'caught_{f}.png')
            audit.append({'folder': folder.name, 'action': 'caught', 'frames': 4})
    sheet.convert('RGB').save(ROOT / 'artifacts/titan-eating-preview.png')
    (ROOT / 'artifacts/titan-eating-audit.json').write_text(json.dumps(audit, indent=2), encoding='utf-8')
    print('Generated', sum(x['frames'] for x in audit), 'grip and captive pixel frames')


if __name__ == '__main__':
    main()
