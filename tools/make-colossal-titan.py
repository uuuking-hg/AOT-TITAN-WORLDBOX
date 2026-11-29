"""Colossal Titan in the established 40 px WorldBox cast; no external images.

Draw only new boss assets. Large in-world size comes from saved actor kind,
not extra texture detail. Explicit profiles share a small, binary-alpha palette.
"""
from pathlib import Path
from PIL import Image, ImageDraw, ImageOps
import math
import json

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / 'src/AOT_TITAN_GRAPPLE/GameResources/aot'
ART = ROOT / 'artifacts'
ACTIONS = {'idle': 4, 'walk': 6, 'run': 6, 'windup': 4, 'attack': 4,
           'recover': 4, 'hurt': 4, 'fall': 4, 'kickwindup': 4,
           'kick': 4, 'steamwindup': 4, 'steam': 4,
           'stompwindup': 4, 'stomp': 4, 'sweepwindup': 4, 'sweep': 4}
INK, RED, SHADE, LIGHT = '#493133', '#ad534b', '#793c3b', '#ce7b65'
BONE, BONE_SHADE, EYE = '#e3d5b1', '#b6a48b', '#171717'


def pose(action, f, n, direction=0):
    im = Image.new('RGBA', (40, 40))
    d = ImageDraw.Draw(im)
    c, y = 20, 18
    t, phase = f / max(1, n - 1), f * math.tau / n
    original = action
    if action == 'fall':
        action = 'idle'
    if action == 'idle':
        y += f == 1
    if action == 'hurt':
        c -= 1
    if action in ('steamwindup', 'steam', 'recover'):
        y += 1
    stride = math.sin(phase) * 1.8 if action in ('walk', 'run') else 0
    # Legs are long, head is small, so the silhouette reads as a towering boss.
    legs = [[(-2, 5), (-3-stride, 11), (-3-stride, 17)],
            [(2, 5), (3+stride, 11), (3+stride, 17)]]
    if action == 'kickwindup':
        legs[1] = [(2, 5), (5+3*t, 6-3*t), (6+3*t, 12-3*t)]
    elif action in ('kick', 'attack'):
        reach = math.sin((.25+t*.6)*math.pi)
        legs[1] = [(2, 5), (6+5*reach, 6), (8+6*reach, 8+3*t)]
    if action == 'recover':
        legs[1] = [(2, 5), (5-2*t, 9), (6-3*t, 17)]
    if action == 'stompwindup':
        legs[1] = [(2, 5), (5+2*t, 6-3*t), (7+2*t, 12-5*t)]
    elif action == 'stomp':
        # A bent raised knee extends into one planted foot. No forward kick.
        knee = [(7, 3), (8, 8), (7, 12), (5, 11)][f]
        foot = [(9, 7), (11, 14), (10, 17), (7, 17)][f]
        legs[1] = [(2, 5), knee, foot]
    arms = [[(-5, -5), (-8, 0), (-9, 7)], [(5, -5), (8, 0), (9, 7)]]
    if action in ('walk', 'run'):
        arms[0][-1] = (-9, 6+math.cos(phase)*2)
        arms[1][-1] = (9, 6-math.cos(phase)*2)
    if action in ('steamwindup', 'windup'):
        arms = [[(-5,-5),(-8,-2-2*t),(-10,-1-4*t)],
                [(5,-5),(8,-2-2*t),(10,-1-4*t)]]
    if action == 'steam':
        arms = [[(-5,-5),(-9,-4),(-12,-3+f%2)],
                [(5,-5),(9,-4),(12,-3+f%2)]]
    if action in ('kickwindup', 'kick', 'attack'):
        arms[0][-1] = (-11, 1)
        arms[1][-1] = (9, -4)
    if action in ('stompwindup', 'stomp'):
        arms[0] = [(-5, -5), (-9, -2), (-11, 1)]
        arms[1] = [(5, -5), (9, -3), (11, -5)]
    if action == 'sweepwindup':
        arms[1] = [(5, -5), (9, -7-2*t), (11-2*t, -6-6*t)]
        arms[0] = [(-5, -5), (-8, -1), (-8, 4)]
    if action == 'sweep':
        hands = [(12, -8), (15, -3), (9, 0), (-1, 1)]
        hand = hands[f]
        arms[1] = [(5, -5), ((5+hand[0])/2, -4), hand]
        arms[0] = [(-5, -5), (-8, -1), (-8, 4)]

    def pt(p):
        return round(c+p[0]), round(y+p[1])

    def line(points, color, width=1):
        d.line([pt(p) for p in points], fill=color, width=width)

    def poly(points, color):
        d.polygon([pt(p) for p in points], fill=color)

    def limb(points):
        line(points, INK, 4)
        line(points, RED, 3)
        a, b, e = points
        line([a, ((a[0]+b[0])/2, (a[1]+b[1])/2)], LIGHT)
        line([b, e], SHADE)
        d.point(pt(b), fill=BONE_SHADE)

    for leg in legs:
        limb(leg)
        foot = leg[-1]
        line([(foot[0]-1,foot[1]),(foot[0]+1,foot[1])], BONE_SHADE)
    poly([(-4,-7),(4,-7),(6,-4),(5,0),(3,6),(-3,6),(-5,0),(-6,-4)], INK)
    poly([(-3,-6),(3,-6),(5,-4),(4,0),(2,5),(-2,5),(-4,0),(-5,-4)], RED)
    # A handful of muscle blocks and pale tendons, not anatomical illustration.
    line([(-4,-4),(-1,-3)], LIGHT, 2)
    line([(1,-3),(4,-4)], LIGHT, 2)
    line([(0,-5),(0,1)], SHADE)
    for yy in (-1,1,3):
        line([(-3,yy),(-1,yy+1)], BONE_SHADE)
        line([(1,yy+1),(3,yy)], BONE_SHADE)
    line([(-1,4),(1,4)], SHADE)
    for arm in arms:
        limb(arm)
    # Hairless rounded skull, black eyes and pale jaw distinguish the boss.
    hy = y-11
    d.polygon([(c-2,hy-4),(c+2,hy-4),(c+3,hy-2),(c+3,hy+2),
               (c+1,hy+4),(c-1,hy+4),(c-3,hy+2),(c-3,hy-2)], fill=INK)
    d.rectangle((c-2,hy-3,c+2,hy+2), fill=RED)
    d.line((c-1,hy-3,c+1,hy-3), fill=LIGHT)
    if direction:
        # Profile has a nose and one eye; never just a flipped front view.
        d.line((c-2,hy-1,c-2,hy+1), fill=SHADE)
        d.point((c+2,hy), fill=EYE)
        d.point((c+3,hy+1), fill=BONE_SHADE)
        d.line((c,hy+2,c+2,hy+2), fill=BONE)
        d.line((c-1,hy+3,c+1,hy+3), fill=BONE_SHADE)
        line([(2,-5),(3,-2)], LIGHT)
        line([(-3,-3),(-2,2)], SHADE)
    else:
        d.point((c-2,hy), fill=EYE)
        d.point((c+2,hy), fill=EYE)
        d.point((c,hy+1), fill=BONE_SHADE)
        d.line((c-2,hy+2,c+2,hy+2), fill=BONE)
        d.point((c,hy+2), fill=SHADE)
        d.line((c-1,hy+3,c+1,hy+3), fill=BONE_SHADE)
    if action == 'hurt':
        pix = im.load()
        for yy in range(40):
            for xx in range(40):
                r,g,b,a = pix[xx,yy]
                if a and (r,g,b) != (23,23,23):
                    pix[xx,yy] = min(255,r+18),g,b,255
    if direction < 0:
        im = ImageOps.mirror(im)
    if original == 'fall':
        im = im.rotate(-85*t, resample=Image.Resampling.NEAREST, center=(20,20))
    return im


def main():
    counts, clipped = {}, []
    for suffix, direction in (('',0),('_left',-1),('_right',1)):
        folder = OUT / 'animation' / ('titan_colossal'+suffix)
        folder.mkdir(parents=True, exist_ok=True)
        counts[folder.name] = 0
        for action,n in ACTIONS.items():
            for f in range(n):
                im = pose(action,f,n,direction)
                box = im.getbbox()
                assert box
                if box[0] == 0 or box[1] == 0 or box[2] == 40 or box[3] == 40:
                    clipped.append(f'{folder.name}/{action}_{f}')
                assert {p[3] for p in im.get_flattened_data()} <= {0,255}
                im.save(folder / f'{action}_{f}.png')
                counts[folder.name] += 1
    assert not clipped, clipped
    assert len({pose('walk',i,6,1).tobytes() for i in range(6)}) >= 4
    assert len({pose('kick',i,4,1).tobytes() for i in range(4)}) >= 3
    # Native bottom-bar icon, same black eyes and limited palette as the body.
    icon = Image.new('RGBA',(32,32))
    d = ImageDraw.Draw(icon)
    d.polygon([(5,28),(7,20),(12,17),(20,17),(25,20),(27,28)], fill=INK)
    d.polygon([(7,27),(9,21),(13,19),(19,19),(23,21),(25,27)], fill=RED)
    d.line((16,20,16,27),fill=SHADE)
    d.polygon([(11,5),(20,5),(23,9),(22,17),(18,20),(13,19),(9,15),(9,9)], fill=INK)
    d.polygon([(12,6),(19,6),(21,9),(20,16),(17,18),(13,17),(11,14),(11,9)], fill=RED)
    d.line((13,7,18,7),fill=LIGHT)
    d.rectangle((12,11,14,12),fill=EYE)
    d.rectangle((18,11,20,12),fill=EYE)
    d.line((12,15,19,15),fill=BONE,width=2)
    d.point((16,15),fill=SHADE)
    (OUT/'icons').mkdir(exist_ok=True)
    icon.save(OUT/'icons/colossal.png')
    sheet = Image.new('RGBA',(880,250+len(ACTIONS)*45),'#334535')
    draw = ImageDraw.Draw(sheet)
    draw.text((20,15),'COLOSSAL TITAN / WORLD BOX PIXEL CAST / 40 PX',fill=BONE)
    for col,(label,direction) in enumerate((('LEFT',-1),('FRONT',0),('RIGHT',1))):
        sheet.alpha_composite(pose('idle',0,4,direction).resize((160,160),Image.Resampling.NEAREST),(20+col*180,35))
        draw.text((65+col*180,202),label,fill=BONE)
    sheet.alpha_composite(icon.resize((96,96),Image.Resampling.NEAREST),(680,65))
    for row,(action,n) in enumerate(ACTIONS.items()):
        yy = 235+row*45
        draw.text((12,yy+12),action.upper(),fill=BONE)
        for f in range(n):
            sheet.alpha_composite(pose(action,f,n,1),(125+f*54,yy))
    ART.mkdir(exist_ok=True)
    sheet.convert('RGB').save(ART/'colossal-titan-preview.png')
    audit = {'frames':sum(counts.values()),'counts':counts,'clipped':clipped,
             'size':[40,40],'actions':ACTIONS,'alpha':'binary','source':'local drawing'}
    (ART/'colossal-titan-audit.json').write_text(json.dumps(audit,indent=2),encoding='utf-8')
    print(json.dumps(audit))


if __name__ == '__main__':
    # Preserve the old draw functions as source history, but normal rebuilds
    # must use the detailed 0.9.27 cast rather than overwrite it with 40 px art.
    import runpy
    runpy.run_path(str(ROOT/'tools/refine-colossal-titan.py'),run_name='__main__')
