"""Seam-safe original pixel masonry, at the native wall renderer's 0.25 scale."""
from pathlib import Path
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / 'src/AOT_TITAN_GRAPPLE/GameResources/aot/walls'
OUT.mkdir(parents=True, exist_ok=True)
INK = '#515858'
MORTAR = '#8b8d80'
STONE = ['#c5c2a8', '#d1ccb2', '#bebda5', '#d8d2b8']
LIGHT = '#ece3c8'

def masonry(im, box, offset=0, dark=False):
    d = ImageDraw.Draw(im)
    x0, y0, x1, y1 = box
    for y in range(y0, y1 + 1):
        for x in range(x0, x1 + 1):
            gx = x + offset
            row = y // 3
            color = STONE[((gx + (row % 2) * 3) // 6 + row * 3) % 4]
            if y % 3 == 2 or (gx + (row % 2) * 3) % 6 == 5:
                color = MORTAR
            if dark:
                rgb = tuple(int(color[i:i+2], 16) for i in (1, 3, 5))
                color = tuple(int(c * .79) for c in rgb) + (255,)
            d.point((x, y), fill=color)

def horizontal(phase, support=False, end=0):
    w = 8 if support else 4
    im = Image.new('RGBA', (w, 40)); d = ImageDraw.Draw(im)
    masonry(im, (0, 8, w-1, 36), phase*4)
    d.rectangle((0, 34, w-1, 38), fill='#939583')
    d.line((0, 37, w-1, 37), fill=INK)
    d.line((0, 33, w-1, 33), fill='#b0ae96')
    d.rectangle((0, 2, w-1, 7), fill='#d9d4bc')
    d.line((0, 2, w-1, 2), fill=LIGHT)
    d.line((0, 7, w-1, 7), fill=INK)
    d.line((0, 4, w-1, 4), fill='#abae9c')
    # Narrow sunlit coping; regular low parapet blocks read as a continuous rim.
    if phase % 2 == 0: d.rectangle((0, 0, w-2, 2), fill='#e5dec3')
    d.line((0, 8, w-1, 8), fill='#a3a38f')
    if support:
        d.rectangle((2, 9, 5, 37), fill='#aaa991')
        d.line((2, 9, 2, 36), fill='#e3d9bc')
        d.line((5, 9, 5, 37), fill='#777f75')
        for y in range(11, 36, 4): d.line((3, y, 5, y), fill='#8c907f')
    if end:
        x = 0 if end < 0 else w-1
        d.line((x, 1, x, 37), fill=INK)
    return im

def vertical(left=True):
    im=Image.new('RGBA',(8,40)); d=ImageDraw.Draw(im)
    # The narrow side face repeats along Y; the top walk occupies the same width.
    masonry(im,(1,5,6,37),dark=not left)
    d.rectangle((2,0,5,6),fill='#d6d1b8')
    d.line((1,0,1,37),fill=LIGHT if left else '#8e9386')
    d.line((6,0,6,37),fill=INK)
    d.rectangle((2,0,4,3),fill='#e7dfc3')
    d.line((1,37,6,37),fill=INK)
    return im

def tower():
    im=Image.new('RGBA',(16,48));d=ImageDraw.Draw(im)
    masonry(im,(2,11,12,44)); masonry(im,(13,10,14,43),dark=True)
    d.rectangle((1,41,14,46),fill='#919582');d.line((1,46,14,46),fill=INK)
    d.rectangle((1,5,14,11),fill='#b5b6a2');d.rectangle((2,5,12,8),fill='#d9d4ba')
    d.rectangle((0,4,15,5),fill=INK);d.line((1,4,14,4),fill=LIGHT)
    for x in range(1,15,5):
        d.rectangle((x,1,x+2,5),fill='#ded8be');d.line((x,1,x+2,1),fill=LIGHT)
    for y in (17,28):
        d.rectangle((6,y,8,y+4),fill=INK);d.line((6,y,6,y+3),fill='#a1a18d')
    d.line((3,12,3,40),fill='#e3d9bd')
    return im

def gate():
    im=Image.new('RGBA',(36,52));d=ImageDraw.Draw(im)
    # Two stone pylons, a heavy arch and a closed reinforced double gate.
    masonry(im,(2,12,33,48));masonry(im,(31,12,34,47),dark=True)
    d.rectangle((2,45,33,50),fill='#8e9382');d.line((2,50,33,50),fill=INK)
    arch=[(8,47),(8,28),(10,22),(14,18),(18,16),(22,18),(26,22),(28,28),(28,47)]
    d.polygon(arch,fill=INK)
    door=[(10,47),(10,28),(12,23),(18,19),(24,23),(26,28),(26,47)]
    d.polygon(door,fill='#624f3b')
    for x in range(11,26,3): d.line((x,27,x,46),fill='#89714d')
    d.line((18,21,18,47),fill='#302f2b',width=2)
    for y in (29,37,44):
        d.line((10,y,25,y),fill='#374647',width=2)
        for x in (11,15,21,25): d.point((x,y),fill='#b3b8a4')
    # Individual arch voussoirs.
    for a,b in [((7,27),(10,28)),((8,22),(11,24)),((11,18),(13,21)),((15,16),(16,19)),((20,16),(20,19)),((23,18),(22,21)),((27,22),(25,24)),((29,27),(26,28))]: d.line((a,b),fill=LIGHT)
    d.rectangle((1,8,34,12),fill='#c1c0a8');d.line((1,8,34,8),fill=LIGHT);d.line((1,12,34,12),fill=INK)
    d.rectangle((2,4,33,7),fill='#e3dcc2')
    for x in range(2,34,5):d.rectangle((x,1,x+2,4),fill='#e5dec4')
    # Small blue/silver survey banners distinguish the gate at play zoom.
    for x in (4,29):
        d.rectangle((x,15,x+2,29),fill='#365866');d.polygon([(x,29),(x+2,29),(x+1,32)],fill='#365866')
        d.line((x,17,x+2,22),fill='#e3e0c8');d.line((x+2,17,x,22),fill='#9fbdc0')
    return im

assets={**{f'wall_h_{i}':horizontal(i) for i in range(4)},'buttress':horizontal(0,True),
        'wall_w':vertical(True),'wall_e':vertical(False),'tower':tower(),'gate_closed':gate(),
        'end_h_l':horizontal(0,end=-1),'end_h_r':horizontal(1,end=1)}
base=Image.new('RGBA',(4,4),'#a6a690');ImageDraw.Draw(base).line((0,3,3,3),fill='#777f73');assets['foundation']=base
for name,im in assets.items():im.save(OUT/(name+'.png'))

# Readable art review sheet, and a ring mockup using exactly the runtime sprites.
sheet=Image.new('RGB',(640,330),'#253c37');d=ImageDraw.Draw(sheet)
for i,(name,im) in enumerate(assets.items()):
    x=12+(i%6)*105;y=12+(i//6)*160
    big=im.resize((im.width*2,im.height*2),Image.Resampling.NEAREST)
    sheet.paste(big,(x+(80-big.width)//2,y),big)
    d.text((x,y+110),name,fill='#e3dcc2')
sheet.save(ROOT/'artifacts/wall-textures-0.4.1.png')
print(f'Generated {len(assets)} wall textures')
