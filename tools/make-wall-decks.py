"""Draw compact WorldBox-style masonry; every pixel stays in its wall cell."""
from pathlib import Path
from PIL import Image, ImageDraw
import json

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / 'src/AOT_TITAN_GRAPPLE/GameResources/aot/walls'
ART = ROOT / 'artifacts'
TOP, JOINT = '#c7c5ac', '#a7a58f'
CREST, LIGHT = '#e5dfbf', '#f4edcf'
SIDE, MORTAR, FOOT = '#898675', '#6b6c60', '#51594f'

def deck(key):
    im = Image.new('RGBA', (16, 16), TOP)
    d = ImageDraw.Draw(im)
    for y in (4, 9, 14):
        d.line((0, y, 15, y), fill=JOINT)
        for x in range(3 if y == 9 else 7, 16, 8):
            d.line((x, y - 4, x, y - 1), fill=JOINT)
    if key < 16:
        # Upper lip catches light. Lower exposed edge is a six-pixel stone
        # elevation with offset joints and a contact shadow, not a flat outline.
        if not key & 4:
            d.rectangle((0, 0, 15, 2), fill=CREST)
            d.line((0, 0, 15, 0), fill=LIGHT)
            for x in (3, 11): d.rectangle((x, 1, x+2, 2), fill=JOINT)
        if not key & 1:
            d.rectangle((0, 0, 2, 15), fill=CREST)
            d.line((0, 0, 0, 15), fill=LIGHT)
            d.line((3, 3, 3, 14), fill=JOINT)
        if not key & 2:
            d.rectangle((13, 0, 15, 15), fill=SIDE)
            d.line((13, 0, 13, 15), fill=CREST)
            d.line((15, 0, 15, 15), fill=FOOT)
        if not key & 8:
            d.rectangle((0, 10, 15, 15), fill=SIDE)
            d.line((0, 12, 15, 12), fill=MORTAR)
            for x in (3, 11): d.line((x, 10, x, 11), fill=MORTAR)
            for x in (7, 15): d.line((x, 13, x, 14), fill=MORTAR)
            d.line((0, 9, 15, 9), fill=CREST)
            d.line((0, 8, 15, 8), fill=LIGHT)
            d.line((0, 15, 15, 15), fill=FOOT)
    else:
        # Small arch and iron-bound wooden doors, viewed from above/front.
        d.rectangle((1, 2, 14, 15), fill=SIDE)
        d.rectangle((3, 3, 12, 14), fill='#514c3d')
        d.rectangle((4, 4, 11, 14), fill='#89704b')
        for x in (6, 9): d.line((x, 5, x, 14), fill='#5b513a')
        for y in (7, 12): d.line((4, y, 11, y), fill='#b3aa8d')
        d.line((1, 2, 14, 2), fill=LIGHT, width=2)
        d.rectangle((1, 4, 2, 14), fill=CREST)
        d.rectangle((13, 4, 14, 14), fill=CREST)
        d.line((0, 15, 15, 15), fill=FOOT)
    return im

textures = {key: deck(key) for key in range(20) if key != 16}
for key, im in textures.items():
    im.save(OUT / f'deck_{key}.png')
    assert im.size == (16, 16) and im.getextrema()[3] == (255, 255)

# Show connected, three-cell-wide wall tops and both exposed masonry faces.
preview = Image.new('RGB', (176, 96), '#568140')
cells = {(x, y) for x in range(1, 10) for y in range(1, 4)}
cells |= {(x, y) for x in range(8, 11) for y in range(1, 6)}
for x, y in cells:
    mask = sum(bit for dx, dy, bit in [(-1,0,1),(1,0,2),(0,-1,4),(0,1,8)] if (x+dx,y+dy) in cells)
    preview.paste(textures[17 if (x,y)==(5,3) else mask], (x*16,y*16))
preview.resize((1056,576), Image.Resampling.NEAREST).save(ART / 'wall-depth-0.7.0.png')
(ART / 'wall-asset-audit-0.7.0.json').write_text(json.dumps({
    'textures': len(textures), 'pixels_per_tile': 16,
    'sprite_world_size': [1,1], 'opaque_pixels_confined_to_tile': True,
    'features': ['highlighted parapet', 'stone deck', 'shaded front masonry', 'inset contact shadow', 'wooden gate']
}, indent=2), encoding='utf-8')
print('19 compact masonry textures generated; all 16x16, with no overhang.')
