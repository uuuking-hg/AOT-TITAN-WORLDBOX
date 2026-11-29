from pathlib import Path
from PIL import Image,ImageDraw
ROOT=Path(__file__).resolve().parents[1]
ART=ROOT/'src/AOT_TITAN_GRAPPLE/GameResources/aot/walls'
cells=[tuple(map(int,s.split(','))) for s in (ROOT/'artifacts/citadel-plan-0.5.0.csv').read_text().splitlines()]
lookup={(x,y):(r,g) for x,y,r,g in cells}
im=Image.new('RGBA',(1100,1280),'#58715a');d=ImageDraw.Draw(im)
for r in (48,31,14):
    for a in range(0,360,15):
        import math
        x=550+math.cos(math.radians(a))*r*8;y=690-math.sin(math.radians(a))*r*8
        d.ellipse((x-1,y-1,x+1,y+1),fill='#768664')
for x,y,r,g in sorted(cells,key=lambda c:(-c[1],c[0])):
    gate=None
    if g in (2,3):key='gate_side_w' if g==2 else 'gate_side_e'
    else:
        for dx in range(-4,5):
            if lookup.get((x+dx,y))==(r,1):gate=-dx;break
        if gate is not None:
            a=Image.open(ART/'gate_closed.png');a=a.crop(((gate+4)*8,0,(gate+5)*8,a.height))
        else:
            vertical=(x,y+1) in lookup or (x,y-1) in lookup
            horizontal=(x+1,y) in lookup or (x-1,y) in lookup
            key=('wall_w' if x<0 else 'wall_e') if vertical and not horizontal else ('buttress' if x%6==0 else f'wall_h_{x%4}')
    if gate is None:a=Image.open(ART/(key+'.png'))
    im.alpha_composite(a,(550+x*8-a.width//2,690-y*8-a.height+4))
d.text((32,30),'MARIA / ROSE / SINA',fill='#f0e8cc');d.text((32,53),'Three concentric walls / twelve outward districts',fill='#e0dec4')
im.save(ROOT/'artifacts/citadel-preview-0.5.0.png')
