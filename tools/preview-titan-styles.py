"""Pixel source playback of type-specific actions; never game capture."""
from pathlib import Path
from PIL import Image,ImageDraw
import importlib.util
import math

ROOT=Path(__file__).resolve().parents[1]
spec=importlib.util.spec_from_file_location('titan_styles',ROOT/'tools/redraw-titan-motion.py')
art=importlib.util.module_from_spec(spec);spec.loader.exec_module(art)
VERSION=art.VERSION
CELLS=[(0,'palm','PURE / DOWNWARD PALM'),(1,'lunge','ABNORMAL / LUNGE STRIKE'),
       (6,'shoulder','ARMORED / SHOULDER'),(7,'jab','ATTACK / BOXING COMBO'),
       (8,'doubleslam','COLOSSAL / DOUBLE SLAM'),(8,'highswat','COLOSSAL / AIR SWAT'),
       (0,'attack','PURE / FULL BODY SWIPE'),(8,'kick','COLOSSAL / BALANCED KICK'),
       (7,'uppercut','ATTACK / RISING UPPERCUT')]
sheet=Image.new('RGBA',(960,694),'#354435');d=ImageDraw.Draw(sheet)
d.text((12,10),VERSION+' / TYPE-SPECIFIC TITAN ACTIONS / SOURCE ART',fill='#e8e4c8')
for i,(v,action,label) in enumerate(CELLS):
    x,y=i%3*320,i//3*218+30
    n=8 if action in art.DEFENSES else art.STRIKE_FRAMES
    sheet.alpha_composite(art.pose(v,action,0 if action not in art.DEFENSES else 4,n,1).resize((192,192),Image.Resampling.NEAREST),(x+64,y))
    d.text((x+12,y+194),label,fill='#e8e4c8')
sheet.convert('RGB').save(ROOT/'artifacts'/f'titan-styles-{VERSION}.png')

motion=Image.new('RGBA',(1152,7*142),'#354435');d=ImageDraw.Draw(motion)
for row,(v,action) in enumerate(((0,'palm'),(1,'lunge'),(6,'shoulder'),(7,'uppercut'),(8,'doubleslam'),(8,'highswat'),(6,'guard'))):
    d.text((12,row*142+4),str(v)+' / '+action+' / WINDUP -> CONTACT -> RECOVERY',fill='#e8e4c8')
    for f in range(8):
        name=action if action in art.DEFENSES or f>=4 else action+'windup'
        index=f if action in art.DEFENSES else (0,3,7,11)[f%4]
        n=8 if action in art.DEFENSES else art.STRIKE_FRAMES
        motion.alpha_composite(art.pose(v,name,index,n,1).resize((112,112),Image.Resampling.NEAREST),(f*140+10,row*142+23))
motion.convert('RGB').save(ROOT/'artifacts'/f'titan-styles-frames-{VERSION}.png')

frames=[]
for f in range(120):
    t=f*.05
    canvas=Image.new('RGBA',(960,694),'#354435');draw=ImageDraw.Draw(canvas)
    draw.text((12,10),VERSION+' / SOURCE ANIMATION / NOT GAME FOOTAGE',fill='#e8e4c8')
    for i,(v,action,label) in enumerate(CELLS):
        local=t%3
        if action in art.DEFENSES:
            duration=.6 if action=='sidestep' else 1.15
            if local<duration:
                at=local/duration
                index=round(at*7) if action=='sidestep' else round(local/.25*3) if local<.25 else 5+round((1-(duration-local)/.18)*2) if duration-local<.18 else 4
                name=action;index=min(7,index)
            else:name='idle';index=int(t*6)%8
        else:
            attack=action
            if v==7 and action=='jab':attack=('jab','hook','uppercut')[int(t/1.5)%3];local=t%1.5
            windup=1.6 if attack=='doubleslam' else 1.65 if attack=='kick' else 1.1 if attack=='highswat' else .55
            length=.8 if v==8 else .55 if attack=='palm' else .28 if attack=='jab' else .38 if attack=='hook' else .36 if v in (1,6,7) else .48
            if local<windup:name='windup' if attack=='attack' else attack+'windup';index=min(11,round(local/windup*11))
            elif local<windup+length:name=attack;index=min(11,round((local-windup)/length*11))
            else:name='idle';index=int(t*6)%8
        n=8 if name in art.DEFENSES or name=='idle' else art.STRIKE_FRAMES
        sprite=art.pose(v,name,index,n,1)
        if action=='sidestep':
            # Illustrate the visual motion with the same bounded side-step
            # shape; the game uses ClipMovement rather than this canvas shift.
            dx=round(math.sin(min(1,local/.6)*math.pi)*12) if local<.6 else 0
        else:dx=0
        x,y=i%3*320,i//3*218+30
        canvas.alpha_composite(sprite.resize((192,192),Image.Resampling.NEAREST),(x+64+dx,y))
        draw.text((x+12,y+194),label,fill='#e8e4c8')
    frames.append(canvas.convert('RGB'))
frames[0].save(ROOT/'artifacts'/f'titan-styles-{VERSION}.gif',save_all=True,append_images=frames[1:],duration=50,loop=0,optimize=False,disposal=2)
print('Saved style models, frame sheet and source animation playback.')
