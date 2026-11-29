"""Separate hair-thin golden electrical fragments around the whole body."""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFilter
import math
import random
import json

ROOT=Path(__file__).resolve().parents[1]
OUT=ROOT/'src/AOT_TITAN_GRAPPLE/GameResources/aot/effects'
ART=ROOT/'artifacts'


SIZE=(96,128)
FRAME_COUNT=12


def frame(index):
    im=Image.new('RGBA',SIZE)
    # Anatomical zones, deliberately irregular: crown, shoulder, forearm,
    # ribs, thigh and ankle. An arc survives a few frames and then relocates.
    zones=[(36,17,-.5),(60,23,.8),(24,39,-1.1),(74,43,1.0),
           (17,64,-.3),(77,74,.5),(37,57,.9),(55,80,-.6),
           (28,94,-.3),(65,103,.4),(40,114,-.9)]
    for j,(cx,cy,angle) in enumerate(zones):
        phase=(index+j*2)%FRAME_COUNT
        if phase in (0,1,7):continue
        rng=random.Random(711+j*157+(phase//3)*1901)
        length=rng.randint(10,23)
        angle+=rng.uniform(-.7,.7)
        ux,uy=math.sin(angle),math.cos(angle)
        vx,vy=-uy,ux
        # Empty space between each stroke is mandatory, including soft edging.
        for attempt in range(8):
            x=cx+rng.randint(-5,5);y=cy+rng.randint(-4,4)
            points=[]
            parts=rng.randint(4,6)
            for k in range(parts):
                along=(k/(parts-1)-.5)*length
                zig=(rng.uniform(1,3) if k%2 else -rng.uniform(1,3))
                points.append((round(x+ux*along+vx*zig),round(y+uy*along+vy*zig)))
            layer=Image.new('RGBA',SIZE);d=ImageDraw.Draw(layer)
            # Restrained amber edging on an otherwise one-pixel pale-gold line.
            # No filled halo or gold body overlay.
            brightness=255 if phase%3!=0 else 198
            d.line(points,fill=(224,144,24,32),width=3)
            d.line(points,fill=(255,209,75,brightness),width=1)
            d.line(points[1:3],fill=(255,246,185,brightness),width=1)
            if j%3==index%3:
                p=points[2]
                branch=[p,(p[0]+rng.choice((-3,3)),p[1]-2),(p[0]+rng.choice((-5,5)),p[1]-5)]
                d.line(branch,fill=(255,215,102,brightness),width=1)
            box=layer.getbbox()
            if box is None or min(box[:2])<2 or box[2]>94 or box[3]>126:continue
            mask=layer.getchannel('A').point(lambda a:255 if a else 0)
            occupied=im.getchannel('A').point(lambda a:255 if a else 0).filter(ImageFilter.MaxFilter(5))
            from PIL import ImageChops
            if ImageChops.multiply(mask,occupied).getbbox():continue
            im.alpha_composite(layer)
            break
    return im


def components(im):
    remaining={(x,y) for y in range(im.height) for x in range(im.width) if im.getpixel((x,y))[3]}
    groups=[]
    while remaining:
        first=remaining.pop();group={first};stack=[first]
        while stack:
            x,y=stack.pop()
            for dx in (-1,0,1):
                for dy in (-1,0,1):
                    p=(x+dx,y+dy)
                    if p in remaining:
                        remaining.remove(p);group.add(p);stack.append(p)
        groups.append(group)
    return groups


def core_flash():
    im=Image.new('RGBA',(64,64));d=ImageDraw.Draw(im)
    # A compact gold pulse with a pale hot center. Stepped bands keep the
    # WorldBox pixel style; this is separate from the disconnected arc texture.
    for radius,color in ((30,(255,164,25,12)),(26,(255,180,35,24)),
                         (22,(255,194,47,46)),(18,(255,206,65,76)),
                         (14,(255,218,90,113)),(10,(255,230,126,164))):
        d.ellipse((32-radius,32-radius,32+radius,32+radius),fill=color)
    d.polygon([(32,4),(35,25),(48,18),(39,29),(60,32),(39,35),
               (48,46),(35,39),(32,60),(29,39),(18,46),(25,35),
               (4,32),(25,29),(18,18),(29,25)],fill=(255,214,78,143))
    d.polygon([(32,15),(35,29),(49,32),(35,35),(32,49),(29,35),
               (15,32),(29,29)],fill=(255,236,152,210))
    d.rectangle((29,29,35,35),fill=(255,249,205,245))
    return im


def composite_core(cell,core,alpha):
    glow=core.resize((58,78),Image.Resampling.NEAREST)
    glow.putalpha(glow.getchannel('A').point(lambda a:round(a*alpha)))
    cell.alpha_composite(glow,(19,22))


def main():
    OUT.mkdir(parents=True,exist_ok=True)
    frames=[frame(i) for i in range(FRAME_COUNT)]
    core=core_flash();core.save(OUT/'shift_core_flash.png')
    fragments=[]
    for i,im in enumerate(frames):
        b=im.getbbox()
        assert b[0]>0 and b[1]>0 and b[2]<SIZE[0] and b[3]<SIZE[1],(i,b)
        groups=components(im)
        assert 5<=len(groups)<=12,(i,len(groups))
        assert all(max(x for x,y in g)-min(x for x,y in g)<=36 and
                   max(y for x,y in g)-min(y for x,y in g)<=36 for g in groups)
        fragments.append(len(groups))
        im.save(OUT/f'shift_aura_{i}.png')
    assert len({im.tobytes() for im in frames})==FRAME_COUNT
    # Preview composites the installed body under the effect at matched bounds.
    body=Image.open(OUT.parent/'animation/titan_attack_right/idle_0.png').convert('RGBA')
    crop=body.crop(body.getbbox())
    cover=Image.new('RGBA',(1152,620),'#334535')
    draw=ImageDraw.Draw(cover)
    draw.text((18,14),'GOLDEN CENTRAL FLASH + DISCONNECTED FINE ARCS / BURST THEN FADE',fill='#f1d394')
    for i,fx in enumerate(frames):
        cell=Image.new('RGBA',SIZE)
        giant=crop.resize((round(96/1.45),round(128/1.28)),Image.Resampling.NEAREST)
        cell.alpha_composite(giant,((96-giant.width)//2,(128-giant.height)//2))
        composite_core(cell,core,max(0,1-i/7))
        cell.alpha_composite(fx)
        cover.alpha_composite(cell.resize((192,256),Image.Resampling.NEAREST),((i%6)*192,48+(i//6)*272))
    cover.convert('RGB').save(ART/'shift-golden-aura-preview.png')
    cover.convert('RGB').save(ART/'shift-golden-aura-preview.jpg')
    sequence=[]
    for i in range(32):
        cell=Image.new('RGBA',SIZE,'#334535')
        giant=crop.resize((66,100),Image.Resampling.NEAREST)
        cell.alpha_composite(giant,(15,14))
        flash=(i/6)**3*.45 if i<6 else max(0,1-(i-6)/10)
        composite_core(cell,core,flash)
        fx=frames[i%FRAME_COUNT].copy()
        alpha=min(1,(i+1)/5) if i<20 else max(0,(32-i)/12)
        fx.putalpha(fx.getchannel('A').point(lambda a:round(a*alpha)))
        cell.alpha_composite(fx)
        sequence.append(cell.resize((288,384),Image.Resampling.NEAREST).convert('RGB'))
    sequence[0].save(ART/'shift-golden-aura.gif',save_all=True,append_images=sequence[1:],duration=80,loop=0,disposal=2)
    sequence[0].save(ART/'shift-irregular-arcs.gif',save_all=True,append_images=sequence[1:],duration=80,loop=0,disposal=2)
    sequence[0].save(ART/'shift-central-flash.gif',save_all=True,append_images=sequence[1:],duration=80,loop=0,disposal=2)
    audit={'frames':FRAME_COUNT,'dimensions':list(SIZE),'unique_frames':FRAME_COUNT,'clipped':[],
           'style':'irregular disconnected fine arcs with separate short central golden flash',
           'central_flash':{'size':[64,64],'asset':'shift_core_flash.png','pulse':'pale yellow center, gold stepped falloff'},
           'disconnected_fragments_per_frame':fragments,
           'body_coverage':'head, shoulders, torso, arms and feet','preview':'shift-golden-aura-preview.png'}
    (ART/'shift-golden-aura-audit.json').write_text(json.dumps(audit,indent=2),encoding='utf-8')
    print(json.dumps(audit))


if __name__=='__main__':main()
