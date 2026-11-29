"""Play authored source combo poses. This is not a game recording or test."""
from pathlib import Path
from PIL import Image,ImageDraw
import importlib.util

ROOT=Path(__file__).resolve().parents[1]
spec=importlib.util.spec_from_file_location('combo_art',ROOT/'tools/redraw-titan-motion.py')
art=importlib.util.module_from_spec(spec);spec.loader.exec_module(art)
VERSION=art.VERSION
CASES=[
    (0,('attack','palm'),(.58,.616),(.48,.55),'PURE / SWIPE -> PALM',1),
    (1,('lunge','rake'),(.416,.28),(.36,.36),'ABNORMAL / LUNGE -> RAKE',1),
    (6,('shoulder','rake'),(.48,.28),(.48,.36),'ARMORED / SHOULDER -> RAKE',1),
    (7,('jab','hook','uppercut'),(.207,.22,.235),(.28,.38,.36),'ATTACK / JAB -> HOOK -> UPPERCUT',1),
    (8,('stomp','sweep'),(1.25,1.19),(.8,.8),'COLOSSAL / STOMP -> SWEEP',1),
    (7,('jab','hook','uppercut'),(.207,.22,.235),(.28,.38,.36),'ATTACK / LEFT-FACING COMBO',-1),
]


def timeline(case):
    v,moves,windups,lengths,label,direction=case
    result=[]
    for i,move in enumerate(moves):
        name=('windup' if move=='attack' else move+'windup') if i==0 else 'chain_'+moves[i-1]+'_'+move
        result.append((name,windups[i],11,'PREPARE' if i==0 else 'LINK / '+str(i+1)))
        duration=lengths[i] if i==len(moves)-1 else max(.2,lengths[i]*6/11)
        result.append((move,duration,11 if i==len(moves)-1 else 6,'STRIKE / '+str(i+1)))
    result.append(('idle',1.5,7,'RECOVER'))
    return result


sheet=Image.new('RGBA',(1152,len(CASES)*144),'#354435');draw=ImageDraw.Draw(sheet)
for row,case in enumerate(CASES):
    v,moves,_,_,label,direction=case
    previous,following=moves[:2];chain='chain_'+previous+'_'+following
    draw.text((12,row*144+3),label+' / SOURCE TRANSITION FRAMES',fill='#e8e4c8')
    samples=[(previous,6),(chain,0),(chain,2),(chain,4),(chain,7),(chain,9),(chain,11),(following,0)]
    for i,(action,index) in enumerate(samples):
        sprite=art.pose(v,action,index,12,direction).resize((112,112),Image.Resampling.NEAREST)
        sheet.alpha_composite(sprite,(i*142+16,row*144+25))
sheet.convert('RGB').save(ROOT/'artifacts'/f'titan-combo-frames-{VERSION}.png')

frames=[]
for frame in range(160):
    t=frame*.05
    canvas=Image.new('RGBA',(960,526),'#354435');d=ImageDraw.Draw(canvas)
    d.text((12,9),VERSION+' / SOURCE COMBO PLAYBACK / NOT GAME FOOTAGE',fill='#e8e4c8')
    for cell,case in enumerate(CASES):
        v,_,_,_,label,direction=case;events=timeline(case)
        local=t%sum(duration for _,duration,_,_ in events)
        for action,duration,last,phase in events:
            if local<duration:break
            local-=duration
        if action=='idle':index=int(t*6)%8;n=8
        elif phase.startswith('STRIKE') and last==6:
            step=list(case[1]).index(action)
            index=min(6,round(local/case[3][step]*11));n=12
        else:index=min(last,round(local/duration*last));n=12
        sprite=art.pose(v,action,index,n,direction).resize((208,208),Image.Resampling.NEAREST)
        x,y=cell%3*320,cell//3*244+30
        canvas.alpha_composite(sprite,(x+56,y))
        d.text((x+10,y+202),label,fill='#e8e4c8')
        d.text((x+10,y+218),phase,fill='#b4c3a4')
    frames.append(canvas.convert('RGB'))
frames[0].save(ROOT/'artifacts'/f'titan-combos-{VERSION}.gif',save_all=True,
    append_images=frames[1:],duration=50,loop=0,optimize=False,disposal=2)
print('Saved source combo playback and transition sheet. No game checks run.')
