"""Draw small original WorldBox-style camp landmarks with local Pillow."""
from pathlib import Path
from PIL import Image, ImageDraw

ROOT=Path(__file__).resolve().parents[1]
OUT=ROOT/'src/AOT_TITAN_GRAPPLE/GameResources/aot/campaign'
OUT.mkdir(parents=True,exist_ok=True)

P={
    'dark':'#30382c','earth':'#72543b','stone':'#8f9385','shade':'#5d655b',
    'light':'#c6c4a2','wood':'#8b603e','red':'#aa5948','roof':'#79473e',
    'green':'#647b43','leaf':'#91a459','gold':'#d8ba63','water':'#729b9a',
    'cream':'#e1d9b2','flag':'#4f8a79'
}

def canvas():
    im=Image.new('RGBA',(32,32));return im,ImageDraw.Draw(im)

def shadow(d,x0=3,y0=25,x1=29,y1=29):
    d.rectangle((x0+2,y0,x1-2,y1),fill=(28,36,27,70))

def house(d,x,y,w=15,h=12,roof='red'):
    d.rectangle((x,y+4,x+w,y+h),fill=P['dark'])
    d.rectangle((x+1,y+4,x+w-1,y+h-1),fill=P['light'])
    d.rectangle((x+1,y+8,x+w-1,y+9),fill=P['stone'])
    d.polygon([(x-1,y+4),(x+3,y),(x+w-3,y),(x+w+1,y+4)],fill=P['dark'])
    d.polygon([(x,y+3),(x+3,y),(x+w-3,y),(x+w,y+3)],fill=P[roof])
    d.line((x+3,y,x+w-3,y),fill=P['cream'])
    d.rectangle((x+w//2-1,y+h-4,x+w//2+1,y+h),fill=P['wood'])

sprites={}
im,d=canvas();shadow(d)
d.rectangle((2,16,29,27),fill=P['earth'])
for x in (4,10,16,22):
    d.rectangle((x,18,x+3,25),fill=P['green'])
    for y in (18,22):
        d.rectangle((x+1,y,x+2,y+2),fill=P['gold'])
house(d,13,4,14,12)
d.rectangle((15,10,17,12),fill=P['dark'])
sprites['farm']=im

im,d=canvas();shadow(d);house(d,5,10,22,16,roof='roof')
d.rectangle((8,3,12,13),fill=P['dark']);d.rectangle((9,4,11,13),fill=P['stone'])
d.rectangle((10,1,13,3),fill=(171,179,164,150))
d.rectangle((20,18,25,23),fill=P['dark']);d.rectangle((21,19,24,22),fill='#ce8750')
d.rectangle((3,25,12,27),fill=P['wood']);d.rectangle((6,22,9,24),fill=P['stone'])
sprites['workshop']=im

im,d=canvas();shadow(d)
for x in (5,17):
    d.rectangle((x+1,9,x+9,25),fill=P['dark'])
    d.rectangle((x,12,x+10,22),fill=P['shade'])
    d.rectangle((x+2,9,x+8,24),fill=P['stone'])
    d.rectangle((x+3,11,x+4,22),fill=P['light'])
    d.rectangle((x,14,x+10,16),fill=P['wood'])
d.rectangle((8,5,11,9),fill=P['dark']);d.rectangle((9,4,21,6),fill=P['wood'])
d.rectangle((20,5,22,9),fill=P['dark'])
d.rectangle((12,21,17,24),fill=P['water'])
sprites['refinery']=im

im,d=canvas();shadow(d);house(d,4,8,24,18,roof='green')
d.rectangle((6,15,10,20),fill=P['dark']);d.rectangle((21,15,25,20),fill=P['dark'])
d.rectangle((7,16,9,18),fill=P['water']);d.rectangle((22,16,24,18),fill=P['water'])
d.rectangle((13,16,19,20),fill=P['wood']);d.rectangle((14,17,18,19),fill=P['cream'])
d.line((16,17,16,20),fill=P['earth'])
d.rectangle((14,2,15,8),fill=P['wood']);d.rectangle((16,2,23,5),fill=P['flag'])
sprites['academy']=im

im,d=canvas();shadow(d);house(d,4,9,24,17,roof='red')
d.rectangle((12,13,20,20),fill=P['cream'])
d.rectangle((15,14,17,19),fill=P['red']);d.rectangle((13,16,19,17),fill=P['red'])
d.rectangle((6,21,9,23),fill=P['water']);d.rectangle((23,21,26,23),fill=P['water'])
sprites['hospital']=im

im,d=canvas();shadow(d)
d.rectangle((5,19,27,27),fill=P['shade'])
d.rectangle((6,20,26,25),fill=P['stone'])
for x in (7,12,17,22):d.rectangle((x,18,x+2,20),fill=P['light'])
d.rectangle((11,10,21,22),fill=P['wood'])
d.rectangle((12,10,20,20),fill=P['light'])
d.polygon([(9,11),(14,6),(19,6),(23,11)],fill=P['roof'])
d.rectangle((15,17,18,24),fill=P['dark'])
d.rectangle((14,1,15,7),fill=P['dark']);d.rectangle((16,1,25,5),fill=P['flag'])
sprites['outpost']=im

im,d=canvas();shadow(d,8,26,25,29)
d.rectangle((11,4,13,27),fill=P['dark']);d.rectangle((12,5,12,27),fill=P['wood'])
d.polygon([(14,4),(27,4),(24,9),(27,14),(14,14)],fill=P['dark'])
d.polygon([(14,5),(25,5),(22,9),(25,12),(14,12)],fill=P['cream'])
d.rectangle((16,7,18,10),fill=P['green'])
d.rectangle((7,26,20,28),fill=P['stone'])
sprites['flag']=im

for name,im in sprites.items():im.save(OUT/(name+'.png'))
preview=Image.new('RGB',(7*150,190),'#344532');d=ImageDraw.Draw(preview)
for index,(name,im) in enumerate(sprites.items()):
    preview.paste(im.resize((128,128),Image.Resampling.NEAREST),(index*150+11,14),im.resize((128,128),Image.Resampling.NEAREST))
    d.text((index*150+14,153),name,fill='#e1d9b2')
preview.save(ROOT/'artifacts/campaign-preview.png')
print('Generated 7 original 32px camp landmarks and campaign flags.')
