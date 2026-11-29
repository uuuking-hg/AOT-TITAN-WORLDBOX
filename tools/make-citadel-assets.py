"""Pale monumental ring-wall masonry and recessed district gate facades."""
from pathlib import Path
from PIL import Image,ImageDraw
ROOT=Path(__file__).resolve().parents[1]
OUT=ROOT/'src/AOT_TITAN_GRAPPLE/GameResources/aot/walls'
LIGHT='#f0ebdc';STONE='#d7d5c9';EDGE='#8a9189';SHADOW='#959e95'

def face(w=8,h=120,phase=0,side=0,support=False):
    im=Image.new('RGBA',(w,h));d=ImageDraw.Draw(im)
    # 8 texture pixels per world tile: 112 px of exposed wall = 14 tiles.
    for y in range(12,h-4):
        v=(y-12)/(h-16);base=(217-int(v*12),216-int(v*11),201-int(v*11))
        if side>0:base=tuple(int(c*.86) for c in base)
        if side<0:base=tuple(min(255,c+7) for c in base)
        d.line((0,y,w-1,y),fill=base)
    for y in range(24,h-8,18):
        d.line((0,y,w-1,y),fill='#c3c5b8' if side<=0 else '#a7b0a6')
        x=(phase*8+(y//18%2)*12)%24
        if x<w:d.line((x,y-16,x,y-1),fill='#bfc3b7')
    if support:
        d.rectangle((w//2-1,13,w//2, h-6),fill='#dfe0d1');d.line((w//2+1,13,w//2+1,h-6),fill='#b8beaf')
    d.rectangle((0,6,w-1,12),fill='#b5beb2');d.line((0,6,w-1,6),fill=LIGHT)
    d.rectangle((0,3,w-1,5),fill='#e6e4d5');d.line((0,12,w-1,12),fill='#9ca89d')
    if phase%2==0:d.rectangle((0,0,w-2,3),fill='#e8e6d8')
    d.line((0,0,w-2,0),fill=LIGHT)
    d.rectangle((0,h-8,w-1,h-5),fill='#b5baaa');d.line((0,h-5,w-1,h-5),fill=EDGE)
    return im

def gate():
    im=face(72,132);d=ImageDraw.Draw(im)
    # Plain high wall overhead; the gate is a comparatively small industrial opening.
    d.rectangle((20,97,51,127),fill='#606b65')
    d.pieslice((20,78,51,110),180,360,fill='#616c67');d.rectangle((23,97,48,127),fill='#37433f')
    d.pieslice((23,83,48,109),180,360,fill='#3c4943')
    d.rectangle((25,98,46,127),fill='#766e58');d.pieslice((25,87,46,110),180,360,fill='#766e58')
    for x in range(27,47,4):d.line((x,100,x,126),fill='#aaa18a')
    for y in (106,117,124):d.line((25,y,46,y),fill='#434c46',width=2)
    d.line((36,95,36,127),fill='#3a433d',width=2)
    d.arc((19,78,52,113),180,360,fill=LIGHT,width=3)
    d.line((20,96,20,127),fill=LIGHT,width=2);d.line((51,96,51,127),fill='#acb4a6',width=2)
    for x in (10,59):
        d.rectangle((x,14,x+2,126),fill='#c4cabe');d.line((x,14,x,125),fill=LIGHT)
        # Long muted green banners and a simple silver wing motif.
        d.polygon([(x-1,36),(x+4,36),(x+4,66),(x+1,71),(x-1,66)],fill='#3d5d51')
        for i in range(3):d.line((x+1,56-i*2,x-1+i,44+i*3),fill='#dadfd0')
    d.rectangle((2,4,69,10),fill='#d7d9c9');d.line((2,4,69,4),fill=LIGHT)
    # Low cannon silhouettes on the wall walk, not medieval keep turrets.
    for x in (14,54):
        d.ellipse((x-2,8,x+3,12),fill='#4d5e55');d.line((x,7,x-4,4),fill='#4a5b52',width=2)
    d.ellipse((31,59,41,70),fill='#8b9a87');d.ellipse((33,61,39,68),outline='#e0dec9')
    return im

assets={**{f'wall_h_{i}':face(phase=i) for i in range(4)},'buttress':face(support=True),
        'wall_w':face(side=-1),'wall_e':face(side=1),'tower':face(24,128,support=True),
        'gate_closed':gate(),'end_h_l':face(),'end_h_r':face(phase=1)}
for name,side in [('gate_side_w',-1),('gate_side_e',1)]:
    im=face(16,124,side=side);d=ImageDraw.Draw(im)
    d.rounded_rectangle((4,91,11,119),radius=4,fill='#5c685d');d.line((8,96,8,119),fill='#b4af96')
    d.rectangle((1,34,3,58),fill='#496454');assets[name]=im
im=Image.new('RGBA',(8,8),'#b7beaa');ImageDraw.Draw(im).line((0,7,7,7),fill='#879585');assets['foundation']=im
for name,im in assets.items():im.save(OUT/(name+'.png'))
sheet=Image.new('RGBA',(960,340),'#293b34');d=ImageDraw.Draw(sheet)
for i,(name,im) in enumerate(assets.items()):
    x=10+i*68;sheet.alpha_composite(im,(x,30));d.text((x,180),name.replace('wall_',''),fill='#e1d8be')
sheet.save(ROOT/'artifacts/wall-textures-0.5.0.png')
print('Generated',len(assets),'monumental wall textures.')
