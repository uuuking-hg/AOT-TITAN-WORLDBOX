"""Unified local pixel anatomy and articulated titan actions. No game tests.

80 px sources retain the existing world footprint through Motions.Frame.
Captive hand coordinates are shared with TitanGrab (canvas fractions).
"""
from pathlib import Path
from PIL import Image,ImageDraw,ImageOps
import math
import importlib.util

ROOT=Path(__file__).resolve().parents[1]
OUT=ROOT/'src/AOT_TITAN_GRAPPLE/GameResources/aot/animation'
ART=ROOT/'artifacts'
VERSION='0.9.37'
STRIKE_FRAMES=12
STYLE_POSES={
    # Two hands, torso lean, knee compression: ready/contact/follow-through.
    'palm':((-19,7,12,-17,-1,0),(-18,0,19,18,2,2),(-14,10,14,23,2,1)),
    'reach':((-17,3,11,3,-1,1),(-18,12,17,-19,1,-1),(-14,16,19,-6,1,0)),
    'rake':((-15,-3,18,-7,-2,0),(2,10,-4,4,2,0),(12,13,-11,10,1,0)),
    'lunge':((-19,-4,13,2,-1,2),(-13,16,25,-2,4,0),(-17,10,19,8,2,0)),
    'shoulder':((-15,2,11,1,-2,2),(-10,12,10,4,5,1),(-16,6,12,11,2,1)),
    'jab':((-8,-5,9,-6,-1,0),(-12,-1,25,-5,2,0),(-9,-3,17,-4,1,0)),
    'hook':((-9,-7,17,-11,-2,0),(-3,-11,-3,-3,3,0),(-10,-5,-9,2,1,0)),
    'uppercut':((-10,-5,10,10,-2,2),(-16,3,14,-19,2,-1),(-12,0,16,-9,1,0)),
    'doubleslam':((-11,-16,11,-16,-1,0),(-10,20,13,20,2,3),(-11,22,12,22,1,2)),
    'highswat':((-14,8,14,-16,-1,0),(-13,8,27,-10,2,0),(-12,15,6,-5,1,0)),
}
# Feet, heel lift, pelvis transfer, shoulder twist/roll and body compression.
# Ready -> impact -> overshoot; the support foot stays grounded while the
# other foot plants, then returns. This is posing, never extra actor travel.
STANCE_REST=(-5,6,0,0,0,0,0,0)
STANCE_POSES={
    'swipe':((-8,7,0,2,-1,-12,-2,1.6),(-9,12,2,0,1.4,17,2,1),(-8,12,1,0,1,9,1,1.2)),
    'palm':((-7,7,0,1,-.8,-8,-2,.7),(-8,11,1,0,1.5,10,3,2),(-8,12,1,0,1.5,7,2,1.4)),
    'reach':((-7,8,0,0,-.5,-8,1,2),(-9,10,2,0,1,12,-2,.2),(-8,10,1,0,.8,7,-1,.7)),
    'rake':((-9,9,0,1,-1,-18,-2,1.2),(-10,12,2,0,1.4,21,2,1.5),(-8,12,1,0,1.6,14,1,1.2)),
    'lunge':((-10,7,0,2,-1.4,-11,-1,1.5),(-12,15,2,0,2.2,14,1,.7),(-10,14,1,0,1.8,8,1,1.2)),
    'shoulder':((-10,8,0,1,-1.5,-16,1,1.5),(-12,14,2,0,2,22,-2,1),(-10,12,1,0,1.4,12,-1,1.1)),
    'jab':((-8,8,0,1,-.8,-9,-1,.8),(-9,12,1.8,0,1.2,16,1,.4),(-8,10,1,0,.8,9,1,.7)),
    'hook':((-9,10,0,1,-1,-21,-2,1.3),(-11,12,2,0,1.2,24,2,1.2),(-9,12,1,0,1,16,1,1)),
    'uppercut':((-9,9,0,0,-1,-13,2,2),(-11,12,2,0,1.2,19,-2,.2),(-9,12,1,0,.8,11,-1,.6)),
    'doubleslam':((-9,10,0,0,-.5,-3,-1,.5),(-12,13,0,0,1,5,1,2.8),(-11,12,0,0,.8,3,1,2)),
    'highswat':((-8,9,0,1,-.7,-12,-2,1),(-10,12,1.5,0,1,17,2,.5),(-9,11,1,0,.7,10,1,1)),
}
DEFENSES=('napecover','guard','sidestep','brace')
ACTIONS={'idle':8,'walk':12,'run':12,'rushwindup':8,'windup':STRIKE_FRAMES,'attack':STRIKE_FRAMES,'recover':8,
         'hurt':6,'fall':8,'pouncewindup':8,'pounce':12}
EXTRA={'kickwindup':STRIKE_FRAMES,'kick':STRIKE_FRAMES,'steamwindup':8,'steam':8,
       'stompwindup':STRIKE_FRAMES,'stomp':STRIKE_FRAMES,'sweepwindup':STRIKE_FRAMES,'sweep':STRIKE_FRAMES}
SKIN=['#c99470','#c0a181','#b67d5d','#d3ac87','#b88d70','#c79a79','#c4a16c','#b78263']
LIGHT=['#e2af85','#d8bc96','#cf9e76','#e7c49c','#d0a58a','#dfb28b','#e5cf93','#d3a07b']
SHADE=['#a56d53','#938065','#8c5946','#ad8567','#936b56','#a3745a','#8d754f','#865844']
INK='#493c34';HAIR=['#49382e','#785238','#383633','#786149','#584334','#292d28','#c4b376','#30382f']


def curve(keys,t):
    for (at,a),(bt,b) in zip(keys,keys[1:]):
        if t<=bt:
            u=max(0,min(1,(t-at)/(bt-at)));u=u*u*(3-2*u)
            return tuple(x+(y-x)*u for x,y in zip(a,b))
    return keys[-1][1]


def project_point(q,r,cx,cy,width):
    # Keep the sole plane still. Pelvis transfer and counter-rotation gradually
    # affect the torso/shoulders instead of sliding the entire sprite around.
    x,y=q;upper=max(0,min(1,(18-y)/26))
    twist=math.radians(r.get('twist',0))*upper
    px=x*math.cos(twist)*width+r['lean']*max(0,(18-y)/28)
    px+=r.get('shift',0)*max(0,min(1,(40-y)/24))
    py=y+r.get('roll',0)*x/12*upper
    return round(cx+px),round(cy+py)


def planted_leg(hip,foot,sign,blend):
    # Two-bone knee, blended out to the existing idle leg at rest. The ankle
    # comes from the planted/lifted foot, never an independently bobbing calf.
    dx,dy=foot[0]-hip[0],foot[1]-hip[1]
    distance=max(.01,math.hypot(dx,dy));a,b=12.8,12.5
    along=(a*a-b*b+distance*distance)/(2*distance)
    bend=math.sqrt(max(0,a*a-along*along))
    # Both knees hinge toward the facing direction in this three-quarter
    # view. Mirroring them outward produced a bow-legged squat on every hit.
    bend*=.55 if sign>0 else .42
    knee=(hip[0]+dx/distance*along+dy/distance*bend,
          hip[1]+dy/distance*along-dx/distance*bend)
    rest=(-5,28) if sign<0 else (6,28)
    knee=tuple(v+(w-v)*blend for v,w in zip(rest,knee))
    return [hip,knee,foot]


def rig(action,f,n,colossal=False):
    t=f/max(1,n-1);phase=f*math.tau/n
    if action.startswith('chain_'):
        _,previous,following=action.split('_')
        source=rig(previous,6,STRIKE_FRAMES,colossal)
        next_windup='windup' if following=='attack' else following+'windup'
        # Start at the outgoing strike's exact handoff frame. Hips lead into
        # the next preparation while elbows/hands follow, without an idle pose.
        target=rig(next_windup,round((.28+.72*t)*(STRIKE_FRAMES-1)),STRIKE_FRAMES,colossal)
        def ease(value):
            value=max(0,min(1,value));return value*value*(3-2*value)
        result={key:source[key]+(target[key]-source[key])*ease(t/.72)
                for key in ('bob','lean','shift','twist','roll')}
        for group in ('legs','arms'):
            result[group]=[]
            for limb in range(2):
                points=[]
                for joint in range(3):
                    weight=ease(t/(.65 if group=='legs' else .9 if joint==2 else .8))
                    points.append(tuple(a+(b-a)*weight for a,b in zip(source[group][limb][joint],target[group][limb][joint])))
                result[group].append(points)
        return result
    bob=0;lean=0
    legs=[[(-4,16),(-5,28),(-5,40)],[(4,16),(6,28),(6,40)]]
    arms=[[(-10,-5),(-14,7),(-14,20)],[(10,-5),(14,7),(14,20)]]
    if action=='idle':
        bob=math.sin(phase)*.35
        for arm in arms:arm[2]=(arm[2][0],arm[2][1]+math.sin(phase-.4)*.45)
    if action in ('walk','run'):
        running=action=='run';stride=6 if running else 4
        bob=-abs(math.sin(phase))*(1.1 if running else .65)
        lean=2 if running else .7
        for i,sign in enumerate((-1,1)):
            p=phase+i*math.pi;fore=math.cos(p);lift=max(0,math.sin(p))*(8 if running else 4)
            legs[i]=[(sign*4,16),(sign*5+fore*stride*.65,28-lift*.6-bob*.5),
                     (sign*5+fore*stride,40-lift-bob)]
            swing=-fore
            arms[i]=[(sign*10,-5),(sign*14+swing*2,6-swing*2),
                     (sign*14+swing*(5 if running else 3),19-swing*(6 if running else 3))]
    # Windups end at the exact first action pose; strikes settle into rest.
    elif action in ('windup','attack','recover'):
        start=((-14,20),(14,20));ready=((-11,5),(15,-15))
        if action=='windup':
            hands=curve([(0,(*start[0],*start[1],0)),(.72,(*ready[0],*ready[1],-1.7)),
                         (1,(-10,6,25,0,3))],t)
        elif action=='attack':
            hands=curve([(0,(-10,6,25,0,3)),(.5,(-12,15,18,20,2)),
                         (1,(*start[0],*start[1],0))],t)
        else:
            hands=(*start[0],*start[1],0)
            bob=math.sin(t*math.pi)*.5
        lean=hands[4]
        for i,sign in enumerate((-1,1)):
            hand=hands[i*2:i*2+2]
            elbow=(sign*14+(hand[0]-sign*14)*.25,2+(hand[1]-5)*.45)
            arms[i]=[(sign*10,-5),elbow,hand]
    elif action=='rushwindup':
        lean=3*t;bob=1.5*t
        for i,sign in enumerate((-1,1)):
            legs[i]=[(sign*4,16),(sign*(5+2*t),28-t),(sign*(5+2*t),40-bob)]
            arms[i]=[(sign*10,-5),(sign*14,3),(sign*12,12-t*3)]
    elif action in ('pouncewindup','pounce'):
        if action=='pouncewindup':
            q=curve([(0,(0,0,28,40,28,40,-14,20,14,20)),
                     (1,(3,2,26,37,27,37,-12,8,14,6))],t)
        else:
            q=curve([(0,(3,2,26,37,27,37,-12,8,14,6)),
                     (.3,(-1,6,22,30,26,34,12,-3,24,-1)),
                     (.68,(0,5,24,32,25,34,15,0,25,2)),
                     (.85,(3,2,26,37,27,37,-10,13,16,11)),
                     (1,(0,0,28,40,28,40,-14,20,14,20))],t)
        bob,lean=q[:2]
        for i,sign in enumerate((-1,1)):
            legs[i]=[(sign*4,16),(sign*7,q[2+i*2]),(sign*6-lean*.5,q[3+i*2])]
            hand=q[6+i*2:8+i*2]
            arms[i]=[(sign*10,-5),(sign*12+(hand[0]-sign*12)*.4,1),hand]
    elif action=='hurt':
        lean=-math.sin(t*math.pi)*2
        arms[1]=[(10,-5),(14,0),(10,6)]
    elif action in ('steamwindup','steam'):
        power=t if action=='steamwindup' else 1
        bob=math.sin(phase)*.35 if action=='steam' else 0
        for i,sign in enumerate((-1,1)):
            arms[i]=[(sign*10,-5),(sign*(14+power*2),6-power*5),
                     (sign*(14+power*7),20-power*16+math.sin(phase)*.5)]
    elif action in ('kickwindup','kick','stompwindup','stomp'):
        stomp=action.startswith('stomp')
        if action.endswith('windup'):
            contact=(13,29,17,40,1.2) if stomp else (18,18,28,22,1)
            foot=curve([(0,(6,28,6,40,0)),(.78,(11,16,14,27,-1)),(1,contact)],t)
        elif stomp:
            foot=curve([(0,(13,29,17,40,1.2)),(.4,(10,28,13,40,.5)),(1,(6,28,6,40,0))],t)
        else:
            foot=curve([(0,(18,18,28,22,1)),(.45,(14,22,21,28,.5)),(1,(6,28,6,40,0))],t)
        legs[1]=[(4,16),foot[:2],foot[2:4]];lean=foot[4]
        arms=[[(-10,-5),(-15,3),(-17,10)],[(10,-5),(15,-1),(15,-7)]]
    elif action in ('sweepwindup','sweep'):
        if action.endswith('windup'):
            hand=curve([(0,(14,20,0)),(.78,(13,-15,-2)),(1,(29,-1,2))],t)
        else:
            hand=curve([(0,(29,-1,2)),(.5,(-1,10,1)),(1,(14,20,0))],t)
        arms[1]=[(10,-5),((10+hand[0])*.5,-3),hand[:2]];lean=hand[2]
    name=action[:-6] if action.endswith('windup') else action
    if name in STYLE_POSES:
        ready,contact,follow=STYLE_POSES[name]
        rest=(-14,20,14,20,0,0)
        if action.endswith('windup'):
            q=curve([(0,rest),(.72,ready),(1,contact)],t)
        else:q=curve([(0,contact),(.32,follow),(.8,rest),(1,rest)],t)
        lean,bob=q[4:6]
        for i,sign in enumerate((-1,1)):
            hand=q[i*2:i*2+2]
            # Shoulder bash keeps the guard close; fists follow a compact
            # elbow arc, unlike a fixed horizontal stick attached to a chest.
            elbow=(sign*12+(hand[0]-sign*12)*.3,-1+(hand[1]+1)*.45)
            arms[i]=[(sign*10,-5),elbow,hand]
            legs[i]=[(sign*4,16),(sign*6,28-bob*.5),(sign*6,40-bob)]
    elif action in DEFENSES:
        strength=curve([(0,(0,)),(.43,(1,)),(.65,(1,)),(1,(0,))],t)[0]
        rest=(-14,20,14,20,0)
        target=(-8,-13,8,-13,-1) if action=='napecover' else \
               (-6,-13,6,-13,-.6) if action=='guard' else \
               (-9,-5,9,-4,2) if action=='sidestep' else (-7,-5,7,-5,-1)
        q=tuple(a+(b-a)*strength for a,b in zip(rest,target));lean=q[4]
        bob=(1.5 if action=='sidestep' else .6)*strength
        for i,sign in enumerate((-1,1)):
            hand=q[i*2:i*2+2]
            arms[i]=[(sign*10,-5),(sign*13,2+(hand[1]-2)*.45),hand]
            legs[i]=[(sign*4,16),(sign*(6+strength),28-bob*.5),(sign*(6+strength),40-bob)]
    elif action=='pounceland':
        strength=(1-t)*(1-t);bob=2.4*strength;lean=1.5*strength
        for i,sign in enumerate((-1,1)):
            legs[i]=[(sign*4,16),(sign*(6+strength*2),28-bob*.5),(sign*(6+strength),40-bob)]
            arms[i]=[(sign*10,-5),(sign*14,6),(sign*14,20-strength*4)]
    twist=roll=shift=0
    stance='swipe' if action in ('windup','attack') else 'highswat' if action in ('sweepwindup','sweep') else name
    if stance in STANCE_POSES:
        ready,contact,follow=STANCE_POSES[stance]
        windup=action.endswith('windup') or action=='windup'
        if windup:
            q=curve([(0,STANCE_REST),(.64,ready),(1,contact)],t)
            strength=curve([(0,(0,)),(.48,(1,)),(1,(1,))],t)[0]
        else:
            q=curve([(0,contact),(.28,follow),(.88,STANCE_REST),(1,STANCE_REST)],t)
            strength=curve([(0,(1,)),(.35,(1,)),(.88,(0,)),(1,(0,))],t)[0]
        shift,twist,roll=q[4:7];bob=max(bob,q[7]) if bob>=0 else bob+q[7]
        for i,sign in enumerate((-1,1)):
            foot=(q[i],40-bob-q[2+i])
            legs[i]=planted_leg((sign*4,16),foot,sign,strength)
        if stance=='swipe':
            # The free arm counterbalances the swinging arm, not a limp post.
            free=curve([(0,(-14,20)),(.64,(-19,3)),(1,(-17,11))],t) if windup else \
                 curve([(0,(-17,11)),(.3,(-12,17)),(.88,(-14,20)),(1,(-14,20))],t)
            arms[0]=[(-10,-5),(-16,1),free]
        elif action in ('sweepwindup','sweep'):
            free=curve([(0,(-14,20)),(.64,(-17,-3)),(1,(-12,9))],t) if windup else \
                 curve([(0,(-12,9)),(.3,(-4,3)),(.88,(-14,20)),(1,(-14,20))],t)
            arms[0]=[(-10,-5),(-16,0),free]
        for i,sign in enumerate((-1,1)):
            elbow=arms[i][1]
            arms[i][1]=(sign*14+(elbow[0]-sign*14)*strength,7+(elbow[1]-7)*strength)
    elif action in ('kickwindup','kick','stompwindup','stomp'):
        # Load the support leg first; balance with both arms, then replace
        # the striking foot. The last frame shares the idle stance exactly.
        windup=action.endswith('windup');stomp=action.startswith('stomp')
        if windup:
            power=curve([(0,(0,)),(.65,(1,)),(1,(1,))],t)[0]
            foot=curve([(0,(6,40)),(.7,((13 if stomp else 14),24)),
                        (1,((17 if stomp else 28),(40 if stomp else 22)))],t)
        else:
            power=curve([(0,(1,)),(.28,(1,)),(.9,(0,)),(1,(0,))],t)[0]
            foot=curve([(0,((17 if stomp else 28),(40 if stomp else 22))),
                        (.28,((17 if stomp else 23),(40 if stomp else 26))),
                        (.75,(10,36)),(1,(6,40))],t)
        bob=(1.8 if stomp else 1)*power
        shift=-1.8*power;twist=(-9 if stomp else -16)*power;roll=-1.5*power
        lean=(1 if stomp else -1.4)*power
        legs[0]=planted_leg((-4,16),(-7*power-5*(1-power),40-bob),-1,power)
        legs[1]=planted_leg((4,16),(foot[0],foot[1]-bob),1,power)
        for i,sign in enumerate((-1,1)):
            hand=(sign*(14+power*5),20-power*(12 if i==0 else 22))
            arms[i]=[(sign*10,-5),(sign*(14+power),7-power*7),hand]
    return {'bob':bob,'lean':lean,'legs':legs,'arms':arms,'shift':shift,'twist':twist,'roll':roll}


def handpoint(frame,n=12):
    t=frame/max(1,n-1)
    return curve([(0,(58,50)),(.12,(58,48)),(.4,(56,44)),
                  (.58,(53,38)),(.74,(48,33)),(1,(45,30))],t)


def pose(variant,action,f,n,direction=0,grip=None):
    if variant==8:return colossal_pose(action,f,n,direction)
    im=Image.new('RGBA',(80,80));d=ImageDraw.Draw(im)
    r=rig(action,f,n);cx,cy=40,34+r['bob'];lean=r['lean']
    skin,light,shade=SKIN[variant],LIGHT[variant],SHADE[variant]
    armored=variant==6;attack=variant==7
    widths=[1,.91,.9,1.13,1.02,1.18,1.12,1.03];width=widths[variant]*(.94 if direction else 1)
    if grip is not None:
        hx,hy=handpoint(grip)
        r['arms'][1]=[(10,-5),(18,3),((hx-40)/width,hy-cy)]
    def p(q):return project_point(q,r,cx,cy,width)
    def poly(points,col):d.polygon([p(q) for q in points],fill=col)
    def line(points,col,w=1):d.line([p(q) for q in points],fill=col,width=w)
    def ell(x,y,rx,ry,col):
        if 'body_angle' in r:
            ex,ey=p((x,y));d.ellipse((ex-rx*width,ey-ry,ex+rx*width,ey+ry),fill=col)
        else:d.ellipse((*p((x-rx,y-ry)),*p((x+rx,y+ry))),fill=col)
    def segment(a,b,ra,rb,col):
        dx,dy=b[0]-a[0],b[1]-a[1];length=max(.01,math.hypot(dx,dy));nx,ny=-dy/length,dx/length
        poly([(a[0]+nx*ra,a[1]+ny*ra),(b[0]+nx*rb,b[1]+ny*rb),
              (b[0]-nx*rb,b[1]-ny*rb),(a[0]-nx*ra,a[1]-ny*ra)],col)
        ell(*a,ra,ra,col);ell(*b,rb,rb,col)
    def bone(a,b,ra,rb,far=False):
        segment(a,b,ra+.6,rb+.6,INK);segment(a,b,ra,rb,shade if far else skin)
        if not far:line([(a[0]-1,a[1]+1),(b[0]-1,b[1]-1)],light)
        if armored:
            dx,dy=b[0]-a[0],b[1]-a[1]
            for q in (.2,.55):
                x,y=a[0]+dx*q,a[1]+dy*q
                ell(x,y,ra*.82,2.2,'#d9c18a');line([(x-1,y-1),(x+1,y-1)],'#f0ddb0')
    def leg(points,far):
        hip,knee,foot=points
        bone(hip,knee,3.5,2.7,far);bone(knee,foot,2.7,1.6,far)
        ell(*knee,2,2,shade if far else light)
        poly([(foot[0]-2,foot[1]-1),(foot[0]+2,foot[1]-1),(foot[0]+4,foot[1]+1),
              (foot[0]+3,foot[1]+2),(foot[0]-2,foot[1]+2)],INK)
        line([(foot[0]-1,foot[1]),(foot[0]+3,foot[1]+1)],shade if far else skin,2)
    def arm(points,far):
        shoulder,elbow,hand=points
        bone(shoulder,elbow,3.5,2.2,far);bone(elbow,hand,2.5,1.6,far)
        ell(*shoulder,3.6,3.7,shade if far else skin)
        ell(hand[0],hand[1]+1,2.4,3,INK)
        ell(hand[0],hand[1]+1,1.8,2.4,shade if far else skin)
        line([(hand[0]-1,hand[1]+1),(hand[0]-1,hand[1]+3)],light)
    leg(r['legs'][0],True);leg(r['legs'][1],False);arm(r['arms'][0],True)
    # Rounded shoulder/chest/waist silhouette with a real pelvis; broader
    # variants gain a belly instead of uniformly stretching every body part.
    belly=2 if variant in (3,5) else 0
    torso=[(-4,-11),(-9,-8),(-11,-4),(-10,3),(-7-belly,10),(-6-belly,15),
           (-7,19),(-3,22),(3,22),(7,19),(6+belly,15),(7+belly,10),(10,3),(11,-4),(9,-8),(4,-11)]
    poly(torso,INK);poly([(x*.91,y) for x,y in torso],skin)
    for sign in (-1,1):
        def mirror(q):return [(sign*x,y) for x,y in q]
        poly(mirror([(1,-6),(6,-7),(9,-4),(8,0),(3,1),(1,-1)]),light if sign==1 else skin)
        line(mirror([(1,1),(5,2),(8,0)]),shade)
        line(mirror([(7,5),(5,10),(5,15)]),shade)
        if not belly:
            for yy in (5,9,13):
                line(mirror([(1,yy),(3,yy-1),(4,yy)]),light)
                line(mirror([(1,yy+2),(3,yy+2)]),shade)
        if armored:
            for yy,ww in ((-4,8),(3,6),(9,5),(15,4)):
                poly(mirror([(1,yy-2),(ww,yy-2),(ww-1,yy+2),(2,yy+3)]),'#d7bf87')
                line(mirror([(2,yy-1),(ww-1,yy-1)]),'#f1dca7')
    line([(0,1),(0,15)],shade)
    poly([(-5,18),(0,20),(5,18),(4,21),(0,23),(-4,21)],shade)
    poly([(-3,-14),(3,-14),(4,-10),(8,-7),(2,-6),(-2,-6),(-8,-7),(-4,-10)],skin)
    line([(-3,-12),(-2,-9),(-5,-7)],light)
    arm(r['arms'][1],False)
    # Separate jaw, nose and sunken black eyes for every ordinary giant.
    hx,hy=p((.5 if direction else 0,-22))
    fw=[1,.94,.9,1.12,1.02,1.14,1.04,.95][variant]
    fh=[1,1.05,1.1,.94,1.02,1,1.02,1.1][variant]
    face_roll=math.radians(r.get('roll',0)*.7+r.get('body_angle',0))
    def fp(q):
        x,y=q[0]*fw,q[1]*fh
        return round(hx+x*math.cos(face_roll)-y*math.sin(face_roll)),round(hy+y*math.cos(face_roll)+x*math.sin(face_roll))
    def face(q,col):d.polygon([fp(v) for v in q],fill=col)
    def fl(q,col,w=1):d.line([fp(v) for v in q],fill=col,width=w)
    hair=HAIR[variant]
    if variant in (2,5,7):
        face([(-7,-6),(6,-6),(9,5),(7,11),(4,10),(-8,10),(-9,4)],hair)
    outline=[(-4,-9),(3,-9),(6,-7),(7,-3),(7,3),(5,7),(2,10),(-3,9),(-6,5),(-7,0),(-6,-6)]
    face(outline,INK);face([(x*.87,y*.91) for x,y in outline],skin)
    face([(-3,-6),(2,-6),(5,-3),(5,1),(2,3),(-3,2),(-5,-1)],light)
    fl([(-5,0),(-4,4),(-2,6)],shade,2)
    if variant==3:
        fl([(-6,-3),(-6,2)],hair,2);fl([(6,-3),(6,2)],hair,2)
        fl([(-2,-6),(1,-7),(3,-6)],light)
    elif armored:
        face([(-6,-6),(-3,-9),(3,-9),(6,-6),(6,-3),(2,-4),(0,-3),(-3,-4),(-6,-2)],'#d9c68c')
        fl([(-4,-7),(-1,-8),(3,-7)],'#f1e0ae',2)
    else:
        fringe=[(-7,-3),(-6,-7),(-3,-10),(2,-10),(6,-7),(7,-3),(4,-2),(2,-4),(-1,-2),(-3,-4),(-5,0)]
        if variant==0:fringe=[(-7,-3),(-6,-7),(-3,-9),(3,-9),(6,-6),(6,-3),(2,-4),(-2,-3),(-5,-1)]
        if variant==1:fringe=[(-7,-3),(-8,-6),(-5,-7),(-4,-10),(-1,-8),(1,-11),(3,-8),(6,-9),(7,-5),(5,-1),(2,-4),(-2,-2)]
        if variant==4:fringe=[(-7,-3),(-6,-7),(-2,-9),(3,-9),(6,-6),(7,-2),(4,-2),(1,-5),(-4,0)]
        face(fringe,hair);fl([(-4,-6),(-1,-7),(3,-6)],'#77644b' if variant!=7 else '#56604b')
    shift=1 if direction else 0
    for ex in (-3+shift,3+shift):
        fl([(ex-1,-1),(ex+1,-1)],shade)
        fl([(ex,0),(ex,1)],'#171b18',2)
        fl([(ex-1,-3),(ex+1,-2)],hair if not armored else shade)
    fl([(shift,1),(shift+1,3)],shade)
    fl([(shift-1,4),(shift+1,4)],light)
    wide=variant in (1,3,5,7)
    mouth_y=6;mouth_w=4 if wide else 3
    face([(-mouth_w,5),(mouth_w,5),(mouth_w-1,8),(-mouth_w+1,8)],'#714838')
    fl([(-mouth_w+1,mouth_y),(mouth_w-1,mouth_y)],'#e6d8b7')
    if variant in (1,5,7):
        for x in (-2,0,2):d.point(fp((x,6)),fill=shade)
    if armored:
        for sign in (-1,1):
            face([(sign*5,2),(sign*6,4),(sign*4,8),(sign*2,9),(sign*2,7)],'#d8c28b')
    if attack:
        for sign in (-1,1):face([(sign*6,0),(sign*10,-2),(sign*8,3),(sign*6,4)],skin)
        fl([(-4,8),(0,10),(4,8)],shade)
    if action in ('napecover','guard','brace'):
        # Raise the forearms in front of the neck/face as the final layer.
        # Keeping them behind the head made a nape cover invisible on sprites.
        arm(r['arms'][0],False);arm(r['arms'][1],False)
    if grip is not None or action=='swallow':
        # The jaw moves, not just the colour of a fixed mouth line. Raise the
        # hand first, open before contact, then close around the final bite.
        if grip is not None:
            amount=curve([(0,(0,)),(.3,(0,)),(.52,(2,)),(.72,(5,)),
                          (.86,(4,)),(1,(1,))],grip/11)[0]
            chin=10+amount*.55
        else:
            amount=curve([(0,(1,)),(.3,(0,)),(.55,(.7,)),(1,(0,))],f/max(1,n-1))[0]
            chin=10+math.sin(f/max(1,n-1)*math.pi)*.7
        # Repaint lower cheeks over the old resting teeth, preserving the
        # forehead, nose, eyes and hairstyle of this giant appearance.
        jaw_half=5 if wide else 4
        face([(-jaw_half-1,4),(jaw_half+1,4),(jaw_half,chin-2),
              (2,chin),(-2,chin),(-jaw_half,chin-2)],INK)
        face([(-jaw_half,4),(jaw_half,4),(jaw_half-1,chin-2),
              (1,chin-1),(-2,chin-1),(-jaw_half+1,chin-2)],skin)
        mouth_x=1 if direction else 0
        top=5;bottom=7+amount
        face([(mouth_x-mouth_w,top),(mouth_x+mouth_w,top),
              (mouth_x+mouth_w-1,bottom),(mouth_x-mouth_w+1,bottom)],'#50312d')
        fl([(mouth_x-mouth_w+1,top),(mouth_x+mouth_w-1,top)],'#e6d8b7')
        fl([(mouth_x-mouth_w+2,bottom-1),(mouth_x+mouth_w-2,bottom-1)],'#c5b595')
        if amount>2:
            fl([(mouth_x-1,bottom-2),(mouth_x+1,bottom-2)],'#ae7264')
            for tooth in range(-mouth_w+2,mouth_w-1,2):
                d.point(fp((mouth_x+tooth,top)),fill=shade)
        fl([(-2,chin-1),(1,chin-1)],light)
        if armored:
            for sign in (-1,1):
                fl([(sign*jaw_half,5),(sign*(jaw_half-1),chin-3)],'#d8c28b',2)
        if action=='swallow':
            # One brief throat contraction after the actual kill. No living
            # captive is hidden early; release/rescue keeps its old behavior.
            pulse=math.sin(f/max(1,n-1)*math.pi)
            line([(-1,-9),(1,-9)],shade)
            if pulse>.4:ell(0,-8+pulse*2,1.3,1.2,light)
    if direction<0:im=ImageOps.mirror(im)
    if action=='fall':
        t=f/max(1,n-1);angle=curve([(0,(0,)),(.3,(-12,)),(.75,(-74,)),(1,(-87,))],t)[0]
        body=im.rotate(angle,resample=Image.Resampling.NEAREST,expand=True)
        body=body.crop(body.getbbox());factor=min(1,74/body.width,74/body.height)
        if factor<1:body=body.resize((round(body.width*factor),round(body.height*factor)),Image.Resampling.NEAREST)
        im=Image.new('RGBA',(80,80));im.alpha_composite(body,((80-body.width)//2,77-body.height))
    return im


_colossal=None
def colossal_pose(action,f,n,direction):
    global _colossal
    if _colossal is None:
        spec=importlib.util.spec_from_file_location('colossal_detail',ROOT/'tools/refine-colossal-titan.py')
        _colossal=importlib.util.module_from_spec(spec);spec.loader.exec_module(_colossal)
        _colossal.POSE_RIG=rig
        _colossal.POSE_PROJECT=project_point
    return _colossal.pose(action,f,n,direction)


def miniature(kind,suffix,frame):
    # Fallback for a civilian. Human generator replaces this with the exact
    # saved appearance and uniform for each captive-specific action.
    im=Image.new('RGBA',(12,26));d=ImageDraw.Draw(im)
    d.ellipse((3,0,9,7),fill='#d5aa83');d.rectangle((2,8,9,17),fill='#8c886b')
    d.line((4,18,4,25),fill='#63533e',width=2);d.line((8,18,9,25),fill='#63533e',width=2)
    return im


def eating(folder,variant,direction,frame,captive):
    im=pose(variant,'idle',0,8,direction,grip=frame)
    hx,hy=handpoint(frame);hx=round(hx if direction>=0 else 79-hx);hy=round(hy)
    suffix='_left' if direction<0 else '_right' if direction else ''
    person=miniature(captive,suffix,frame).resize((12,26),Image.Resampling.NEAREST)
    im.alpha_composite(person,(hx-6,hy-14));d=ImageDraw.Draw(im)
    d.rounded_rectangle((hx-5,hy-2,hx+5,hy+3),radius=2,fill=INK)
    d.rectangle((hx-4,hy-1,hx+4,hy+2),fill=SKIN[variant])
    d.line((hx-4,hy-1,hx+3,hy-1),fill=LIGHT[variant])
    d.line((hx-3,hy+2,hx+3,hy+2),fill=SHADE[variant])
    sign=-1 if direction<0 else 1
    d.line((hx+sign*5,hy-3,hx+sign*5,hy+1),fill=LIGHT[variant],width=2)
    return im


def foldername(v):
    return 'titan_colossal' if v==8 else 'titan_attack' if v==7 else 'titan_armored' if v==6 else 'titan'+(f'_v{v}' if v else '')


def main():
    count=0
    for v in range(9):
        actions={**ACTIONS,**EXTRA} if v==8 else {**ACTIONS,'swallow':8} if v<7 else ACTIONS
        for suffix,direction in (('',0),('_left',-1),('_right',1)):
            folder=OUT/(foldername(v)+suffix);folder.mkdir(parents=True,exist_ok=True)
            for action,n in actions.items():
                for f in range(n):pose(v,action,f,n,direction).save(folder/f'{action}_{f}.png');count+=1
            if v<7:
                for captive in ('eat','eat_guard','eat_police','eat_inheritor','eat_civilian'):
                    for f in range(12):eating(folder,v,direction,f,captive).save(folder/f'{captive}_{f}.png');count+=1
    for f in range(4):pose(0,'walk',f*3,12).save(OUT.parent/f'titan/main/walk_{f}.png')
    print(f'Generated {count} titan action and fallback grip frames. No game checks run.')


def style_actions(v):
    names=('jab','hook','uppercut') if v==7 else ('shoulder','rake') if v==6 else \
          ('doubleslam','highswat') if v==8 else ('palm','reach','rake','lunge')
    result={action:STRIKE_FRAMES for name in names for action in (name,name+'windup')}
    result.update({name:8 for name in DEFENSES})
    result['pounceland']=8
    return result


def rebuild_styles():
    count=0
    for v in range(9):
        for suffix,direction in (('',0),('_left',-1),('_right',1)):
            folder=OUT/(foldername(v)+suffix)
            for action,n in style_actions(v).items():
                for f in range(n):pose(v,action,f,n,direction).save(folder/f'{action}_{f}.png');count+=1
    print(f'Generated {count} style-specific attack/defense frames. No game checks run.')


def rebuild_combat():
    count=0
    for v in range(9):
        actions={name:n for name,n in style_actions(v).items() if name not in DEFENSES and name!='pounceland'}
        actions.update(windup=STRIKE_FRAMES,attack=STRIKE_FRAMES)
        if v==8:
            actions.update({name:STRIKE_FRAMES for name in ('kickwindup','kick','stompwindup','stomp','sweepwindup','sweep')})
        for suffix,direction in (('',0),('_left',-1),('_right',1)):
            folder=OUT/(foldername(v)+suffix)
            for action,n in actions.items():
                for f in range(n):pose(v,action,f,n,direction).save(folder/f'{action}_{f}.png');count+=1
    print(f'Generated {count} full-body combat frames. No game checks run.')


def combo_pairs(v):
    if v==8:return (('stomp','sweep'),('sweep','doubleslam'),('highswat','sweep'))
    if v==7:return (('jab','hook'),('hook','uppercut'),('uppercut','hook'))
    if v==6:return (('shoulder','rake'),('rake','shoulder'))
    return (('attack','palm'),('palm','attack'),('reach','rake'),
            ('lunge','rake'),('rake','reach'),('rake','palm'))


def rebuild_combos():
    count=0
    for v in range(9):
        for suffix,direction in (('',0),('_left',-1),('_right',1)):
            folder=OUT/(foldername(v)+suffix)
            for previous,following in combo_pairs(v):
                action=f'chain_{previous}_{following}'
                for f in range(STRIKE_FRAMES):
                    pose(v,action,f,STRIKE_FRAMES,direction).save(folder/f'{action}_{f}.png');count+=1
    print(f'Generated {count} combo transition frames. No game checks run.')


if __name__=='__main__':
    import sys
    if '--combos-only' in sys.argv:rebuild_combos()
    elif '--combat-only' in sys.argv:rebuild_combat()
    elif '--styles-only' in sys.argv:rebuild_styles()
    else:
        main();rebuild_styles();rebuild_combos()
