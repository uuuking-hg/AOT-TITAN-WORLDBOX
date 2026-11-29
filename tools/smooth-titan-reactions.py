"""Articulated reaction sprites with stable ground contacts, no bitmap rotation.

Writes only soft_* action names. Source artwork generation, not game testing.
"""
from pathlib import Path
import importlib.util
import math
from PIL import Image, ImageDraw

ROOT=Path(__file__).resolve().parents[1]
spec=importlib.util.spec_from_file_location('aot_smooth_art',ROOT/'tools/redraw-titan-motion.py')
art=importlib.util.module_from_spec(spec);spec.loader.exec_module(art)
original_rig,original_project=art.rig,art.project_point
VERSION='0.9.43'
PHASES=24
FRAMES={'soft_fall':24,'soft_rise':28,'soft_struggle':PHASES,
        'soft_kneelfall':24,'soft_kneelrise':28,'soft_kneelstruggle':PHASES,
        'soft_dodge':20,'soft_stagger':16}
# Torso angle, hip x/y, planted feet, hands, articulation strength.
# Coordinates use a fixed floor at y=74, never a per-frame alpha bounding box.
REST=(0,0,50,-5,74,6,74,-14,54,14,54,0)
LOAD=(-5,-1,52,-7,74,8,74,-18,48,16,40,1)
KNEE=(14,-3,61,-15,74,15,74,-21,72,14,55,1)
CONTACT=(65,-8,66,-25,74,-9,74,-5,74,24,67,1)
PRONE=(76,-8,65,-26,74,-12,73,-7,74,22,64,1)
PUSH=(62,-8,64,-24,74,-9,74,-6,74,24,74,1)
ALLFOUR=(40,-7,62,-21,74,1,74,-13,74,24,74,1)
HALFKNEE=(18,-2,59,-14,74,12,74,-19,74,18,56,1)


def sample(keys,t):return art.curve(keys,max(0,min(1,t)))


def posture(action,t):
    if action=='soft_fall':
        return sample([(0,REST),(.18,LOAD),(.56,KNEE),(.86,CONTACT),(1,PRONE)],t)
    if action=='soft_kneelfall':
        return sample([(0,REST),(.25,LOAD),(.82,KNEE),(1,KNEE)],t)
    if action=='soft_rise':
        return sample([(0,PRONE),(.23,PUSH),(.5,ALLFOUR),(.76,HALFKNEE),(1,REST)],t)
    if action=='soft_kneelrise':
        return sample([(0,KNEE),(.38,HALFKNEE),(.8,LOAD),(1,REST)],t)
    if action=='soft_dodge':
        ready=(0,-1,52,-7,74,7,74,-12,35,11,29,1)
        step=(-4,1,52,-13,74,14,69,-18,40,14,31,1)
        plant=(2,1,51,-10,74,12,74,-16,45,16,38,1)
        return sample([(0,REST),(.2,ready),(.55,step),(.78,plant),(1,REST)],t)
    if action=='soft_stagger':
        recoil=(-8,-2,52,-10,74,8,74,-21,43,18,33,1)
        balance=(3,1,52,-10,74,10,74,-18,47,15,43,1)
        return sample([(0,REST),(.25,recoil),(.64,balance),(1,REST)],t)
    kneel=action.startswith('soft_kneel')
    q=list(KNEE if kneel else PRONE)
    envelope=math.sin(math.pi*t)**2
    # Different delays for the brace, knee pull, chest lift, and exhale.
    brace=math.sin(math.pi*max(0,min(1,(t-.03)/.8)))**2*envelope
    knee=math.sin(math.pi*max(0,min(1,(t-.18)/.78)))**2*envelope
    breath=math.sin(math.tau*t)*envelope
    q[0]-=(2.4 if kneel else 3.5)*brace
    q[1]+=.45*breath;q[2]-=.7*brace
    q[5]+=2*knee;q[6]-=1.5*knee
    q[7]-=.8*brace;q[8]+=.7*brace
    q[9]+=1.3*breath;q[10]-=2*brace
    return tuple(q)


def rotate(q,angle):
    c,s=math.cos(angle),math.sin(angle)
    return q[0]*c-q[1]*s,q[0]*s+q[1]*c


def joint(root,end,l1,l2,hint):
    dx,dy=end[0]-root[0],end[1]-root[1]
    distance=max(.01,math.hypot(dx,dy))
    length=min(distance,l1+l2-.03)
    end=(root[0]+dx/distance*length,root[1]+dy/distance*length)
    along=(l1*l1-l2*l2+length*length)/(2*length)
    bend=math.sqrt(max(0,l1*l1-along*along))
    ux,uy=dx/distance,dy/distance
    options=[(root[0]+ux*along-uy*bend*sign,root[1]+uy*along+ux*bend*sign) for sign in (-1,1)]
    middle=min(options,key=lambda p:(p[0]-hint[0])**2+(p[1]-hint[1])**2)
    return root,middle,end


def rig(action,f,n,colossal=False):
    if not action.startswith('soft_'):return original_rig(action,f,n,colossal)
    phase=f/max(1,n-1);strength=0
    if '_hit_' in action:
        # Every pain level is authored over the SAME ongoing struggle phase.
        phase_index=int(action.rsplit('_',1)[1]);phase=phase_index/(PHASES-1)
        strength=f/3
        base='soft_kneelstruggle' if colossal else 'soft_struggle'
    else:base=action
    q=list(posture(base,phase))
    q[0]+=2*strength;q[2]+=.35*strength
    q[9]-=1*strength;q[10]-=1.5*strength
    angle=math.radians(q[0]);hip=(q[1],q[2])
    r=original_rig('idle',0,8,colossal)
    r.update(body_angle=q[0],root_x=hip[0],bob=hip[1]-50,lean=0,shift=0,twist=0,roll=0)
    def world(point):
        x,y=rotate((point[0],point[1]-16),angle)
        return x+hip[0],y+hip[1]
    def local(point):
        x,y=rotate((point[0]-hip[0],point[1]-hip[1]),-angle)
        return x,y+16
    for group,lengths in (('legs',(12.8,12.5)),('arms',(13,13.2))):
        for i,sign in enumerate((-1,1)):
            root=world((sign*(4 if group=='legs' else 10),16 if group=='legs' else -5))
            index=3+i*2 if group=='legs' else 7+i*2
            end=(q[index],q[index+1])
            hint=(hip[0]+sign*(12 if group=='legs' else 21),min(73,hip[1]+8) if group=='legs' else end[1]-9)
            points=[local(p) for p in joint(root,end,*lengths,hint)]
            # Exact endpoint match with the existing standing frame.
            r[group][i]=[tuple(a+(b-a)*q[11] for a,b in zip(old,new)) for old,new in zip(r[group][i],points)]
    return r


def project(q,r,cx,cy,width):
    if 'body_angle' not in r:return original_project(q,r,cx,cy,width)
    x,y=rotate((q[0],q[1]-16),math.radians(r['body_angle']))
    return round(cx+(x+r['root_x'])*width),round(cy+16+y)


art.rig=rig;art.project_point=project


def sprite(v,action,f,n,direction):return art.pose(v,action,f,n,direction)


def main():
    count=0
    for v in range(9):
        actions={k:n for k,n in FRAMES.items() if ('kneel' in k)==(v==8) or k in ('soft_dodge','soft_stagger')}
        for phase in range(PHASES):actions[('soft_kneel_hit_' if v==8 else 'soft_hit_')+str(phase)]=4
        for suffix,direction in (('',0),('_left',-1),('_right',1)):
            folder=art.OUT/(art.foldername(v)+suffix);folder.mkdir(parents=True,exist_ok=True)
            for action,n in actions.items():
                for f in range(n):
                    sprite(v,action,f,n,direction).save(folder/f'{action}_{f}.png');count+=1
    rows=[(0,'soft_fall',24),(0,'soft_struggle',24),(0,'soft_rise',28),
          (7,'soft_dodge',20),(8,'soft_kneelfall',24),(8,'soft_kneelrise',28)]
    sheet=Image.new('RGBA',(1152,len(rows)*138+26),'#354435');d=ImageDraw.Draw(sheet)
    d.text((8,6),VERSION+' / ARTICULATED SOURCE POSES / NOT GAME FOOTAGE',fill='#e8e4c8')
    for row,(v,action,n) in enumerate(rows):
        y=row*138+26;d.text((8,y),art.foldername(v)+' / '+action,fill='#e8e4c8')
        for col in range(8):
            f=round(col*(n-1)/7)
            sheet.alpha_composite(sprite(v,action,f,n,1).resize((112,112),Image.Resampling.NEAREST),(col*144+16,y+20))
    sheet.convert('RGB').save(ROOT/f'artifacts/titan-smooth-{VERSION}.png')
    frames=[]
    for tick in range(84):
        t=tick/24
        canvas=Image.new('RGBA',(672,310),'#354435');draw=ImageDraw.Draw(canvas)
        draw.text((8,8),VERSION+' / SOURCE ANIMATION / NOT GAME FOOTAGE',fill='#e8e4c8')
        for col,v in enumerate((0,7,8)):
            if t<.5:action='soft_kneelfall' if v==8 else 'soft_fall';n=24;f=round(t/.5*(n-1))
            elif t<1.95:
                phase=max(0,min(23,round((t-.5)/1.45*23)))
                hit_age=t-1.1
                if 0<=hit_age<.32:
                    action=('soft_kneel_hit_' if v==8 else 'soft_hit_')+str(phase);n=4;f=round(math.sin(hit_age/.32*math.pi)**2*3)
                else:action='soft_kneelstruggle' if v==8 else 'soft_struggle';n=24;f=phase
            elif t<2.8:action='soft_kneelrise' if v==8 else 'soft_rise';n=28;f=round((t-1.95)/.85*27)
            else:action='idle';n=8;f=0
            canvas.alpha_composite(sprite(v,action,f,n,1).resize((192,192),Image.Resampling.NEAREST),(col*224+16,58))
            draw.text((col*224+10,268),art.foldername(v),fill='#e8e4c8')
        frames.append(canvas.convert('RGB'))
    frames[0].save(ROOT/f'artifacts/titan-smooth-{VERSION}.gif',save_all=True,append_images=frames[1:],duration=42,loop=0,disposal=2)
    print(f'Generated {count} articulated reaction frames and source previews. No game checks run.')


if __name__=='__main__':main()
