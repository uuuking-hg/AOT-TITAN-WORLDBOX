"""Source-sprite playback only; does not launch or validate WorldBox."""
from pathlib import Path
from PIL import Image,ImageDraw
import math

ROOT=Path(__file__).resolve().parents[1]
OUT=ROOT/'src/AOT_TITAN_GRAPPLE/GameResources/aot/animation'
ART=ROOT/'artifacts'

def sprite(look,action,f):
    return Image.open(OUT/f'scout_detail_0_{look}_right/{action}_{f}.png').convert('RGBA')

sheet=Image.new('RGBA',(1152,438),'#354435');d=ImageDraw.Draw(sheet)
for row,action in enumerate(('run','flight','slashair1')):
    d.text((8,row*146+4),action.upper(),fill='#e8e4c8')
    for f in range(12):
        sheet.alpha_composite(sprite(row,action,f).resize((112,112),Image.Resampling.NEAREST),(f*96-8,row*146+24))
sheet.convert('RGB').save(ART/'human-motion-0.9.30.png')

frames=[]
for f in range(120):
    t=f*.05
    im=Image.new('RGBA',(720,300),'#354435');d=ImageDraw.Draw(im)
    d.text((16,12),'0.9.30 / SOURCE SPRITE ANIMATION / NOT GAME FOOTAGE',fill='#e8e4c8')
    a=int(t*1.8*12)%12;b=int(t*1.25*12)%12
    local=t%2
    if local<.28:action='launch';index=min(7,round(local/.28*7))
    elif local<.8:action='flight';index=int((local-.28)*1.25*12)%12
    elif local<1.22:
        age=local-.8
        phase=age/.1*.32 if age<.1 else .32+(age-.1)/.32*.68
        action='slashair1';index=min(11,round(phase*11))
    elif local<1.55:action='flight';index=int((local-.28)*1.25*12)%12
    elif local<1.91:action='land';index=min(7,round((local-1.55)/.36*7))
    else:action='idle';index=0
    for col,(look,act,idx,label) in enumerate(((0,'run',a,'RUN / CONTACT & LIFT'),(1,'flight',b,'GLIDE / FOLLOW-THROUGH'),(3,action,index,'LAUNCH / SLASH / LAND'))):
        im.alpha_composite(sprite(look,act,idx).resize((224,224),Image.Resampling.NEAREST),(col*240+8,38))
        d.text((col*240+12,278),label,fill='#e8e4c8')
    frames.append(im.convert('RGB'))
frames[0].save(ART/'human-motion-0.9.30.gif',save_all=True,append_images=frames[1:],duration=50,loop=0,optimize=False,disposal=2)
print('Saved source sprite sheet and animated preview.')
