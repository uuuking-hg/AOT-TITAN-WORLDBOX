"""Local pixel reaction/dodge sprites using the established titan anatomy.

Only writes the new action names. No game launch, compilation or tests.
"""
from pathlib import Path
import importlib.util
import math
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[1]
spec = importlib.util.spec_from_file_location('aot_titan_art', ROOT/'tools/redraw-titan-motion.py')
art = importlib.util.module_from_spec(spec)
spec.loader.exec_module(art)
base_rig = art.rig


def mix(a, b, t):
    t = max(0, min(1, t))
    t = t*t*(3-2*t)
    result = {k:a[k]+(b[k]-a[k])*t for k in ('bob','lean','shift','twist','roll')}
    for group in ('legs','arms'):
        result[group] = [[tuple(x+(y-x)*t for x,y in zip(p,q))
                          for p,q in zip(limb,other)]
                         for limb,other in zip(a[group],b[group])]
    return result


def kneeling():
    r = base_rig('idle',0,8)
    r.update(bob=12,lean=2,shift=1,twist=-4,roll=1)
    r['legs'] = [[(-4,16),(-9,25),(-13,28)],[(4,16),(10,28),(16,28)]]
    r['arms'] = [[(-10,-5),(-16,10),(-19,27)],[(10,-5),(15,7),(12,19)]]
    return r


def reaction_rig(action, f, n, colossal=False):
    t=f/max(1,n-1)
    rest=base_rig('idle',0,8,colossal)
    if action=='dodge':
        ready=base_rig('guard',4,8,colossal)
        ready.update(bob=2.8,lean=-2,shift=-1,twist=-12,roll=-2)
        ready['legs']=[[(-4,16),(-9,28),(-11,37.2)],[(4,16),(8,28),(10,37.2)]]
        step=base_rig('sidestep',4,8,colossal)
        step.update(bob=2,lean=2,shift=2,twist=10,roll=2)
        step['legs']=[[(-4,16),(-11,28),(-15,38)],[(4,16),(9,26),(13,34)]]
        step['arms']=[[(-10,-5),(-16,0),(-17,6)],[(10,-5),(15,-3),(12,-9)]]
        if t<.2:return mix(rest,ready,t/.2)
        if t<.58:return mix(ready,step,(t-.2)/.38)
        return mix(step,rest,(t-.58)/.42)
    if action=='stagger':
        hurt=base_rig('hurt',3,6,colossal)
        hurt.update(bob=2,lean=-4,shift=-1,twist=-9,roll=-3)
        hurt['legs']=[[(-4,16),(-10,27),(-13,38)],[(4,16),(7,27),(8,38)]]
        hurt['arms']=[[(-10,-5),(-17,2),(-22,5)],[(10,-5),(16,-2),(17,-9)]]
        return mix(rest,hurt,t/.35) if t<.35 else mix(hurt,rest,(t-.35)/.65)
    if action in ('struggle','kneelstruggle','downhit','kneelhit'):
        knee=kneeling()
        if action.endswith('hit'):
            pulse=math.sin(t*math.pi)
            knee.update(lean=2-2*pulse,twist=-4-9*pulse,roll=1-3*pulse)
            knee['arms'][1]=[(10,-5),(16,2-pulse*3),(14,15-pulse*7)]
            knee['legs'][1]=[(4,16),(10+2*pulse,25),(16+2*pulse,28)]
        else:
            # Uneven alternating bracing: palm pushes, knee draws in, then
            # the body settles; frames 0/11 return to the same held pose.
            push=math.sin(t*math.pi)**2
            kick=math.sin(t*math.tau)*push
            knee.update(bob=12-1.8*push,lean=2+1.4*push,
                        shift=1+.5*kick,twist=-4+6*kick,roll=1-1.3*push)
            knee['arms'][0]=[(-10,-5),(-16,10-3*push),(-19,27+1.8*push)]
            knee['arms'][1]=[(10,-5),(15,7-4*push),(12+3*kick,19-5*push)]
            knee['legs'][0]=[(-4,16),(-9+2*push,25-2*push),(-13+3*push,28+1.8*push)]
            knee['legs'][1]=[(4,16),(10-3*push,28-3*push),(16-5*push,28+1.8*push)]
        return knee
    if action in ('knockdown','down','getup','kneeldown','kneel','kneelrise'):
        knee=kneeling()
        if action in ('down','kneel'):
            knee['bob']+=math.sin(t*math.tau)*.25
            return knee
        if action in ('getup','kneelrise'):
            # Plant one foot, then lift the hips and torso; arms push off.
            planted=mix(knee,rest,.45)
            planted['arms'][0]=[(-10,-5),(-16,8),(-19,24)]
            return mix(knee,planted,t/.4) if t<.4 else mix(planted,rest,(t-.4)/.6)
        return mix(rest,knee,min(1,t/.65))
    return base_rig(action,f,n,colossal)


art.rig=reaction_rig


def sprite(variant,action,f,n,direction):
    im=art.pose(variant,action,f,n,direction)
    if action not in ('knockdown','down','getup','struggle','downhit'):
        return im
    t=f/max(1,n-1)
    if action=='knockdown':power=art.curve([(0,(0,)),(.35,(0,)),(1,(1,))],t)[0]
    elif action=='getup':power=art.curve([(0,(1,)),(.42,(0,)),(1,(0,))],t)[0]
    else:power=1
    if power<=0:return im
    # Body art stays at its established pixel scale and rotates onto the
    # ground inside the same canvas; no actor height/scale or collider changes.
    body=im.rotate((-78 if direction>=0 else 78)*power,
                   resample=Image.Resampling.NEAREST,expand=True)
    bbox=body.getbbox()
    if bbox is None:return im
    body=body.crop(bbox)
    result=Image.new('RGBA',(80,80))
    result.alpha_composite(body,((80-body.width)//2,77-body.height))
    return result


def main(struggle_only=False):
    count=0
    for v in range(9):
        actions={'dodge':12,'stagger':12}
        actions.update({'kneeldown':12,'kneel':8,'kneelrise':12} if v==8 else
                       {'knockdown':12,'down':8,'getup':12})
        if struggle_only:actions={}
        actions.update({'kneelstruggle':12,'kneelhit':8} if v==8 else {'struggle':12,'downhit':8})
        for suffix,direction in (('',0),('_left',-1),('_right',1)):
            folder=art.OUT/(art.foldername(v)+suffix)
            folder.mkdir(parents=True,exist_ok=True)
            for action,n in actions.items():
                for f in range(n):
                    sprite(v,action,f,n,direction).save(folder/f'{action}_{f}.png')
                    count+=1
    # Static source contact sheet, not a game screenshot or gameplay test.
    rows=[(0,'struggle',12),(0,'downhit',8),(6,'struggle',12),
          (7,'struggle',12),(8,'kneelstruggle',12),(8,'kneelhit',8)] if struggle_only else \
         [(0,'dodge',12),(1,'stagger',12),(0,'knockdown',12),
          (0,'getup',12),(7,'dodge',12),(8,'kneeldown',12),(8,'kneelrise',12)]
    sheet=Image.new('RGBA',(1040,len(rows)*125+26),'#354435')
    d=ImageDraw.Draw(sheet)
    version='0.9.42' if struggle_only else '0.9.41'
    d.text((8,5),version+' / SOURCE PIXEL POSES / NOT GAME FOOTAGE',fill='#e8e4c8')
    for row,(v,action,n) in enumerate(rows):
        y=row*125+26
        d.text((8,y),art.foldername(v)+' / '+action,fill='#e8e4c8')
        for col,f in enumerate(tuple(round(i*(n-1)/5) for i in range(6))):
            sheet.alpha_composite(sprite(v,action,f,n,1).resize((96,96),Image.Resampling.NEAREST),(col*170+20,y+20))
    sheet.convert('RGB').save(ROOT/f'artifacts/titan-reactions-{version}.png')
    print(f'Generated {count} new reaction/dodge frames and a source contact sheet. No game checks run.')


if __name__=='__main__':
    import sys
    main('--struggle-only' in sys.argv)
