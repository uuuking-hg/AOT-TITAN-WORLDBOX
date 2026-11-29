"""Compact WorldBox soldiers: cohesive shapes, three-quarter faces and soft palettes."""
from pathlib import Path
from PIL import Image, ImageDraw, ImageOps
import importlib.util
import math

ROOT=Path(__file__).resolve().parents[1]
VERSION='0.9.33'
LOOKS=12
INK='#343b35';DEEP='#263b32';STEEL='#b4c5b8';SHINE='#e8e4c8'
SKIN=['#d5a37a','#bf906a','#e6bb90','#dbac85','#a87b5b','#c9a47e']
LIT=['#edc49a','#d8b089','#f5d5aa','#edc7a0','#c29b78','#e0c39d']
SHADE=['#ad7958','#986b4e','#c09269','#b98261','#805940','#a17d5c']
HAIR=['#303c36','#634738','#c6ad6e','#684734','#443e32','#7c8476']
HAIR_LIT=['#52604d','#8c6748','#e1cb8b','#916448','#6c654b','#a4aa93']
JACKET=['#a98a5c','#ad8059','#8b8c69','#a08b63']
JACKET_LIT=['#cfb47e','#cea36c','#b8b58a','#c9b780']
JACKET_DARK=['#756448','#7c5d44','#61674f','#706346']
CAPE=['#45674c','#785747','#3e6159','#3d6550']
CAPE_LIT=['#66885b','#a07959','#618176','#5a855f']
CAPE_DARK=['#2e4939','#513f35','#293f3b','#294b38']


def mix(a,b,t):return a+(b-a)*t


def curve(keys,t):
    """Pose-space easing: joints travel through arcs instead of frame jumps."""
    for (at,a),(bt,b) in zip(keys,keys[1:]):
        if t<=bt:
            u=max(0,min(1,(t-at)/(bt-at)));u=u*u*(3-2*u)
            return tuple(mix(x,y,u) for x,y in zip(a,b))
    return keys[-1][1]


def rig(action,f,n):
    phase=f*math.tau/n;t=f/max(1,n-1)
    rest=(0,0,-3,16,-3,24,3,16,3,24,-8,8,8,8,0,0)
    def flying(strength=0):
        sway=math.sin(phase);lag=math.sin(phase-.7)
        return (1,-1+.35*math.cos(phase),-4+lag*.4,14, -7+lag*.5,20,
                5+lag*.4,12-strength,6+lag*.5,18-strength,
                -9+sway*.4,1+lag*.5+strength,10+sway*.4,-3+lag*.5,
                .4,-.2*lag)
    v=rest;blade=(1.89,1.25)
    if action=='idle':
        v=(0,.45*math.sin(phase),*rest[2:14],0,-.3*math.sin(phase-.5))
    elif action in ('run','jog','step'):
        amount={'run':1,'jog':.65,'step':.3}[action]
        # Contact -> compression -> passing -> lift. Each leg follows its own
        # bent-knee arc; the planted foot travels backward under the body.
        legs=[];bob=-abs(math.sin(phase))*1.1*amount
        for sign,offset in ((-1,0),(1,math.pi)):
            p=phase+offset;s=math.cos(p);lift=max(0,math.sin(p))*5*amount
            # Foot supports the body for half a cycle, then bends back and
            # clears the ground. Body bounce never moves the planted sole.
            legs.extend((sign*3+s*2.8*amount,16-lift*.45-bob*.5,
                         sign*3+s*5.2*amount,24-lift-bob))
        swing=math.sin(phase)*amount
        v=(.8*amount,bob,*legs,
           -8+swing*1.8,5+swing*4,8-swing*1.8,5-swing*4,
           .3*amount,-.2*math.sin(phase-.25)*amount)
    elif action in ('flight','flightmid','boost'):
        v=flying({'flight':0,'flightmid':.5,'boost':1}[action]);blade=(-.85,-1.05)
    elif action=='launch':
        # The first/last poses meet standing and the first glide pose exactly.
        end=flying()
        v=curve([(0,rest),(.25,(0,2,-4,16,-3,22,4,16,3,22,-8,9,8,9,0,.4)),
                 (.6,(1,0,-4,13,-6,21,4,13,6,20,-9,0,10,-3,.4,.2)),(1,end)],t)
        blade=(mix(1.89,-.85,t),mix(1.25,-1.05,t))
    elif action=='land':
        start=flying()
        v=curve([(0,start),(.38,(0,3,-5,16,-4,21,5,16,4,21,-9,7,9,7,0,.5)),
                 (.7,(0,1,-4,16,-3,23,4,16,3,23,-8,8,8,8,0,-.2)),(1,rest)],t)
        blade=(mix(-.85,1.89,t),mix(-1.05,1.25,t))
    elif action.startswith('slash'):
        airborne='air' in action;base=flying() if airborne else rest
        combo=-1 if action.endswith('2') else 1
        # Blade crosses the target at normalized .32. Runtime maps that pose
        # to the existing player .10 s / AI .14 s hit, then gives recovery room.
        arm=curve([(0,(-8,8,8,8,1.89,1.25,0)),
                   (.18,(-9,-6,8,-8,-2.1,-1.3,-.5)),
                   (.32,(-3,-2,13,0,-.1,.3,.7)),
                   (.55,(-2,7,9,10,.8,1.3,1)),
                   (.8,(-7,8,8,9,1.7,1.4,.3)),
                   (1,(-8,8,8,8,1.89,1.25,0))],t)
        if airborne:
            # Recover to the current flight phase, including its bent legs.
            weight=math.sin(math.pi*t)**.5
            hands=tuple(mix(base[10+i],arm[i],weight) for i in range(4))
            blade=tuple(mix(a,b,weight) for a,b in zip((-.85,-1.05),arm[4:6]))
        else:hands=arm[:4];blade=arm[4:6]
        if combo<0 and not airborne:
            hands=(-hands[2],hands[3],-hands[0],hands[1]);blade=(math.pi-blade[1],math.pi-blade[0])
        elif combo<0:
            # Alternate the leading blade while retaining a forward flight
            # stance; mirroring the whole arm pair caused endpoint snapping.
            w=math.sin(math.pi*t)
            hands=(hands[0]-w*2,hands[1]+w*2,hands[2]-w*2,hands[3]-w*2)
        v=(*base[:10],*hands,arm[6]*combo,base[15])
    elif action=='caught':
        v=(0,.4*math.sin(phase),-5,16,-6,23,5,15,7,22,
           -9,-1+2*math.sin(phase),9,1-2*math.sin(phase),0,.4*math.sin(phase-.4))
    elif action=='gunner':
        v=(0,.2*math.sin(phase),*rest[2:10],10,.6*math.sin(phase),12,4+.6*math.sin(phase-.5),.4,0)
    return v,blade


def levi_face(draw, center, turned, strained):
    """Draw the head at its in-game resolution, with separate fringe and undercut."""
    cx, cy = center

    def points(coords):
        return [(cx + x, cy + y) for x, y in coords]

    def poly(coords, color):
        draw.polygon(points(coords), fill=color)

    def line(coords, color, width=1):
        draw.line(points(coords), fill=color, width=width)

    edge = '#1a1a22'
    skin = '#d6b39f'
    shade = '#a88379'
    light = '#eacbb4'
    turn = int(turned)
    # Narrow cheek and a flat chin. The near side of the undercut stays visible
    # between the temple, the ear and the heavier fringe.
    poly([(-7,-5),(5,-6),(7,-2),(7,3),(5,6),(2,8),(-2,8),(-5,6),(-7,2)],edge)
    poly([(-6,-4),(5,-4),(6,0),(6,3),(4,6),(2,7),(-2,7),(-4,5),(-6,2)], skin)
    poly([(-6,-4),(-4,-2),(-4,3),(-2,6),(1,7),(-2,7),(-4,5),(-6,2)],shade)
    poly([(0,-4),(4,-4),(5,-1),(4,0),(1,-1),(-1,-1)],light)
    line([(-6,0),(-6,2),(-5,3)], '#73666a')
    line([(-5,1),(-5,2)], '#be9689')
    if turned:
        line([(5,1),(6,2),(5,3)],light)
    line([(turn,0),(turn+1,2),(turn+1,3)],light)
    line([(turn+1,3),(turn+2,3)],shade)
    # Heavy upper lids with a single cool iris pixel in each eye.
    line([(-4,-1),(-2,-1),(-1,0)],'#524a50')
    line([(1,0),(3,-1),(5,-1)],'#524a50')
    line([(-4,1),(-1,1)],'#24252d')
    line([(2,1),(5,1)],'#24252d')
    draw.point((cx-2, cy+1), fill='#939da1')
    draw.point((cx+3+turn, cy+1), fill='#939da1')
    line([(-3,2),(-1,2)],shade)
    line([(2,2),(4,2)],shade)
    line([(turn-2,5),(turn+1,5)],'#715557',2 if strained else 1)
    # Two locks break away from a tight centre part into distinct points.
    poly([(-8,-4),(-7,-7),(-4,-9),(-1,-9),(0,-8),(1,-9),(4,-9),(7,-7),
          (8,-4),(7,0),(6,2),(5,-1),(2,-2),(0,-6),(-2,-2),(-5,0),(-6,2),(-8,0)],edge)
    poly([(-7,-4),(-5,-7),(-2,-8),(-1,-7),(-3,-4),(-5,-2),(-6,0)],'#2e303a')
    poly([(1,-8),(4,-8),(6,-6),(7,-3),(6,0),(4,-2),(2,-3)],'#31343f')
    line([(-6,-4),(-4,-6),(-2,-7)],'#515564')
    line([(1,-7),(4,-6),(5,-4)],'#4b5060')
    draw.point((cx,cy-7),fill='#8c7471')


def pose(role,look,action,f,n,direction=0,*,levi=False):
    im=Image.new('RGBA',(64,64));d=ImageDraw.Draw(im)
    phase=f*math.tau/n;t=f/max(1,n-1)
    v,blade=rig(action,f,n)
    c,y=32+v[0],32+v[1]
    identity=look;look=identity%6
    skin,light,shade=SKIN[look],LIT[look],SHADE[look]
    hair,hl=HAIR[look],HAIR_LIT[look]
    if levi:
        skin,light,shade='#d6b39f','#eacbb4','#a88379'
    coat,cl,cd=JACKET[role],JACKET_LIT[role],JACKET_DARK[role]
    cape,capelit,capedark=CAPE[role],CAPE_LIT[role],CAPE_DARK[role]
    twist=(math.sin(t*math.pi)*.9*(1 if action.endswith('1') else -1)) if action.startswith('slash') else .25*math.sin(phase) if action in ('run','jog') else 0
    lean=1.2 if action in ('flight','flightmid','boost') or 'air' in action else .7 if action in ('run','jog') else 0
    if levi:
        coat,cl,cd='#8b704f','#ad8f65','#65503d'
        cape,capelit,capedark='#385b47','#62876b','#253d32'
        if action in ('flight','flightmid','boost') or 'air' in action:
            lean += 1.5

    def p(q):
        x, yy = q
        # Keep the sole baseline and equipment alignment while shortening his
        # torso and narrowing the silhouette around the shoulders.
        if levi:
            x *= .90
            yy += max(0, 24 - yy) * .085
        return (round(c+x+lean*max(0,(9-q[1])/20)+twist*max(0,(8-q[1])/16)), round(y+yy))
    def poly(q,col):d.polygon([p(v) for v in q],fill=col)
    def line(q,col,w=1):d.line([p(v) for v in q],fill=col,width=w)
    def box(x0,y0,x1,y1,col):d.rectangle((*p((x0,y0)),*p((x1,y1))),fill=col)
    def joint(a,b,width,col,highlight=None):
        line([a,b],INK,width+2);line([a,b],col,width)
        if highlight:line([(a[0]-1,a[1]),(b[0]-1,b[1])],highlight)

    # Large calm masses: one green cloak, short tan jacket and two cream legs.
    flutter=math.sin(phase-.8)*1.3
    tail=(3+math.sin(phase-1)) if action in ('flight','flightmid','boost','run','jog','step') or 'air' in action else 0
    if levi:
        drift = tail * 1.35
        poly([(-8,-9),(5,-9),(10,-3),(9,6),(5,13),(0,12),(-6-drift,16),
              (-13-drift,13+flutter),(-11-drift,4),(-10,-4)], '#26332f')
        poly([(-8,-8),(2,-8),(7,-4),(4,2),(-1,6),(-5-drift,13),
              (-11-drift,12+flutter),(-10-drift,4),(-10,-3)], cape)
        poly([(-8,-7),(-3,-7),(-4,-3),(-8,0),(-10-drift,7),(-10-drift,3)], capelit)
        line([(-8,2),(-7-drift,9),(-6-drift,13)], capedark)
        if drift > 0:
            # Two small feather marks on the part of the cape that fans out.
            x = -10 - drift
            poly([(x,4),(x+3,6),(x+4,9),(x+2,8)], '#bac7bb')
            poly([(x+4,4),(x+6,3),(x+6,6),(x+4,9)], '#8caaa8')
    elif role in (0,3):
        poly([(-7,-9),(7,-9),(10,0),(10+flutter,13),(5,16),(-1,14),(-12-tail,16),(-12-tail,2)],INK)
        poly([(-7,-8),(6,-8),(8,0),(8+flutter,12),(4,14),(-2,12),(-10-tail,14),(-10-tail,1)],capedark)
        poly([(-7,-7),(0,-7),(-3,4),(-2,10),(-9-tail,12),(-10-tail,2)],cape)
        line([(-8,-5),(-9-tail,3),(-7-tail,10)],capelit)
    else:
        poly([(-8,-9),(7,-9),(10,-2),(8,8),(-9,8),(-11,0)],capedark)
        poly([(-7,-8),(6,-8),(8,-2),(6,5),(-8,6),(-9,0)],cape)

    # Legs are deliberately shorter and a little wider than the rejected cast.
    for i,sign in enumerate((-1,1)):
        knee=v[2+i*4:4+i*4];foot=v[4+i*4:6+i*4]
        joint((sign*3,8),knee,5,'#d8d5b9','#efead0')
        line([(sign*3,10),(knee[0],knee[1]-2)],'#74664c')
        line([(knee[0]-2,knee[1]),(knee[0]+2,knee[1])],'#675d47')
        joint(knee,foot,5,'#66533d','#91764e')
        line([(foot[0]-2,foot[1]),(foot[0]+3,foot[1])],INK,2)
        line([(foot[0]-1,foot[1]-1),(foot[0]+2,foot[1]-1)],'#ab8d59')
    poly([(-6,-8),(6,-8),(8,-4),(6,5),(5,9),(-5,9),(-6,5),(-8,-4)],INK)
    poly([(-5,-7),(5,-7),(6,-3),(4,7),(-4,7),(-6,-3)],coat)
    # Shirt stays a quiet centre triangle instead of several bright straps.
    poly([(-2,-7),(2,-7),(2,0),(0,4),(-2,0)],'#e7e2c5')
    poly([(-6,-7),(-2,-8),(-3,-3),(-1,0),(-5,1)],cl)
    poly([(2,-8),(6,-7),(5,1),(1,0),(3,-3)],cd)
    line([(-5,-6),(-4,-3),(-2,-2)],'#e3cca0')
    line([(-5,2),(-3,2)],cd);line([(3,2),(5,2)],cd)
    line([(-4,-1),(3,6)],'#665941');line([(4,-1),(-3,6)],'#665941')
    box(-5,6,5,8,'#493f32');box(-1,6,1,8,'#c1b181');d.point(p((0,7)),fill='#66563e')
    # Collar directly joins the neck/head, fixing the previous floating head.
    box(-2,-11,2,-8,skin)
    scarf='#4b7b60' if role==3 else '#865044' if look==2 else '#e4dfc3'
    line([(-4,-9),(0,-7),(4,-9)],scarf,2)
    if role==3:line([(2,-7),(3,-4)],'#355c45',2)
    # Compact dark equipment, pale highlights on just one outer edge.
    if action!='caught':
        for sign in (-1,1):
            x=sign*7
            box(x-2,6,x+1,14,INK);box(x-1,7,x,13,'#728579')
            line([(x-1,7),(x-1,12)],STEEL)
            line([(x+sign*2,6),(x+sign*2,14)],'#526257',2)
            d.point(p((x,6)),fill='#d0d4b7')

    left,right=v[10:12],v[12:14]
    for sign,hand in ((-1,left),(1,right)):
        shoulder=(sign*6,-5)
        dx,dy=hand[0]-shoulder[0],hand[1]-shoulder[1]
        length=max(1,math.hypot(dx,dy))
        # A compact upper arm hangs down, then the forearm bends towards its
        # grip. The former outward IK solution made both elbows look dislocated.
        elbow=(sign*7.2+(hand[0]-sign*8)*.24,
               1.5+min(0,hand[1]-1)*.48)
        if action=='gunner':elbow=(sign*4+3,3 if sign<0 else 5)
        joint(shoulder,elbow,4,coat,cl);joint(elbow,hand,4,coat,cl)
        line([(hand[0]-1,hand[1]),(hand[0]+1,hand[1])],cd,2)
        box(round(hand[0])-1,round(hand[1]),round(hand[0])+1,round(hand[1])+2,skin)
        d.point(p((hand[0],hand[1])),fill=light)
        # Blades rest downward when idle; wide splayed white sticks looked stiff.
        if action not in ('caught','gunner'):
            if action.startswith('slash') or action in ('flight','flightmid','boost','launch','land'):
                a=blade[0 if sign<0 else 1];dx,dy=math.cos(a)*9,math.sin(a)*9
            else:dx,dy=sign*3,9
            if levi and action in ('flight','flightmid','boost','slashair1','slashair2'):
                dx,dy=-dx*1.15,-dy*1.15
            start=(hand[0],hand[1]+1);end=(hand[0]+dx,hand[1]+dy)
            line([start,end],INK,2);line([start,end],STEEL)
            d.point(p((hand[0]+dx*.55,hand[1]+dy*.55)),fill='#71877b')
            line([(hand[0]-1,hand[1]+1),(hand[0]+1,hand[1]+1)],'#b6aa7d')
    # Small sleeve shields, keeping the face as the strongest contrast.
    x=-6
    box(x-1,-5,x+1,-2,cd)
    if role in (0,3):line([(x-1,-4),(x,-2)],'#c4d3be');line([(x+1,-4),(x,-3)],'#6d998c')
    elif role==1:d.point(p((x,-4)),fill='#cf9b87');d.point(p((x,-3)),fill='#a65f52');d.point(p((x,-2)),fill='#7b8c60')
    else:line([(x,-4),(x+1,-4),(x,-2)],'#c8d7bb')

    # Western animation-inspired facial planes, kept at the same pixel scale.
    # Both eyes stay readable in three-quarter views; the bridge is modelled
    # inside the face rather than as an oversized projecting profile nose.
    hx,hy=p((v[14],-17+v[15]))
    if levi:
        # Pale cravat hangs in front of the dark lapels and holds its shape
        # when the arms and cape move in front of or behind the torso.
        poly([(-5,-9),(-1,-9),(1,-8),(4,-9),(4,-5),(2,-3),(1,2),(-3,4),(-3,0),(-2,-4)],
             '#3c3733')
        poly([(-4,-8),(-1,-8),(0,-7),(4,-8),(3,-5),(2,-4),(0,1),(-3,3),(-2,-2),(-1,-5)],
             '#ddd9cf')
        line([(-3,-8),(-1,-6),(2,-6),(3,-7)], '#fff7e4')
        line([(1,-4),(-1,-1),(-2,1)], '#fff7e4')
        line([(2,-3),(1,0),(0,1)], '#a6a9a8')
        levi_face(d, (hx,hy), bool(direction), action=='caught')
        return ImageOps.mirror(im) if direction<0 else im
    # Face geometry, independent of hair: narrow/round/angular/heart/long/
    # mature jaws, with six second-family proportions and feature layouts.
    face_width=[.94,1.06,.94,.96,1.02,1.08,.98,.92,1.05,1,.92,1.04][identity]
    face_height=[1.08,1.02,1.02,1.07,1.1,1.04,1.12,1.08,.98,1.04,1.12,1.1][identity]
    def facep(q):return round(hx+q[0]*face_width),round(hy+q[1]*face_height)
    def hp(points,col):d.polygon([facep(q) for q in points],fill=col)
    def hlp(points,col,w=1):d.line([facep(q) for q in points],fill=col,width=w)
    def rect(a,b,col):d.rectangle((*facep(a),*facep(b)),fill=col)
    if look==2:hp([(-7,-5),(6,-5),(8,3),(7,8),(3,9),(-6,9),(-8,5)],hair)
    if look==3:
        hp([(-6,-5),(-9,-3),(-10,6),(-8,10),(-6,8),(-7,1)],hair)
        hlp([(-9,1),(-8,6)],hl)
    if look==4:hp([(-7,-5),(6,-5),(8,0),(7,6),(-7,7),(-8,1)],hair)
    jaw=[(3,9,-3,9),(4,8,-4,8),(2,8,-2,8),(3,9,-3,8),(4,9,-4,8),(4,8,-4,8),
         (2,9,-2,9),(3,8,-3,8),(4,8,-4,8),(2,9,-3,8),(3,10,-3,9),(4,9,-4,9)][identity]
    cheek=6 if identity in (0,1,4,5,8,11) else 5
    outline=[(-4,-7),(4,-7),(6,-5),(7,-2),(7,2),(cheek,5),(jaw[0],jaw[1]),
             (jaw[2],jaw[3]),(-cheek,5),(-7,1),(-7,-2),(-6,-5)]
    hp(outline,INK)
    hp([(x*.85,yy*.88) for x,yy in outline],skin)
    # Forehead, cheekbone and lower cheek use separate flat colour planes;
    # broad circular face highlights made every identity look baby-faced.
    hp([(-3,-5),(3,-5),(5,-3),(4,-1),(-3,-1),(-4,-3)],light)
    hp([(-4,2),(-2,2),(-2,3),(-4,4),(-5,3)],light)
    hp([(3,2),(5,1),(5,3),(3,4)],light)
    hlp([(-6,1),(-5,4),(-4,5)],shade)
    hlp([(-4,6),(-3,7),(-1,8)],shade)
    hlp([(4,5),(3,7)],shade)
    if look==0:
        hp([(-6,-5),(-5,-7),(-1,-9),(3,-9),(6,-7),(7,-4),(5,-1),(2,-3),(0,-1),(-2,-3),(-5,0),(-6,2)],hair)
        hp([(-4,-6),(-1,-7),(3,-7),(5,-5),(2,-5),(0,-4)],hl)
    elif look==1:
        hp([(-7,-4),(-6,-7),(-2,-9),(3,-9),(6,-7),(7,-4),(5,-1),(3,-3),(1,-5),(-2,-2),(-5,-1),(-6,2)],hair)
        hlp([(-4,-6),(-1,-7),(2,-7)],hl,2);hlp([(1,-6),(-3,-3)],hl)
    elif look==2:
        hp([(-7,-4),(-6,-7),(-3,-8),(3,-8),(6,-6),(7,-2),(6,3),(4,1),(3,-4),(0,-2),(-2,-3),(-5,1),(-6,5)],hair)
        hlp([(-5,-5),(-3,-6),(0,-6)],hl,2);hlp([(2,-6),(4,-5),(5,-2)],'#e9d89a')
    elif look==3:
        hp([(-7,-3),(-6,-6),(-3,-8),(3,-8),(6,-6),(7,-3),(5,-1),(3,-4),(0,-5),(-3,-3),(-5,0),(-6,3)],hair)
        hlp([(-4,-5),(-1,-6),(3,-6),(5,-4)],hl,2)
        rect((-8,-2),(-6,-1),'#b4aa7a')
    elif look==4:
        hp([(-7,-2),(-8,-5),(-5,-6),(-5,-8),(-2,-7),(0,-10),(2,-8),(4,-9),(5,-6),(7,-6),(8,-2),(5,-1),(3,-3),(0,-1),(-2,-3),(-5,1)],hair)
        hlp([(-4,-5),(-2,-5),(-1,-6)],hl,2);hlp([(1,-6),(3,-5),(5,-4)],hl)
    else:
        hp([(-7,-2),(-6,-6),(-3,-8),(2,-8),(5,-6),(6,-3),(4,-2),(2,-4),(-2,-3),(-5,0),(-6,3)],hair)
        hlp([(-4,-5),(-1,-6),(3,-5)],hl,2)
        hp([(-5,3),(-3,5),(1,5),(4,3),(4,6),(1,8),(-2,7),(-4,6)],hair)
        hlp([(-2,6),(1,6)],hl)
    # Pixel eyes have a real silhouette: warm whites, a dark pupil column and
    # an upper lid. Keep the far eye narrower in the three-quarter view.
    turn=1 if direction else 0
    spacing=[2.6,2.8,2.6,2.5,2.7,2.9,2.4,2.6,2.9,2.5,2.4,2.8][identity]
    eye_y=[0,0,0,0,-1,0,0,0,0,0,-1,0][identity]
    ex0,ex1=-spacing+turn,spacing+turn
    focused=action.startswith('slash') or action in ('boost','gunner')
    for eye,ex in enumerate((ex0,ex1)):
        far=eye==0 and direction!=0
        x0,x1=ex-1,ex if far else ex+1
        eye_h=1
        # Recessed sockets and a brow ridge frame an actual two-row eye.
        # Whites and dark pupil columns remain visible at ordinary zoom.
        hlp([(x0,eye_y-2),(x1,eye_y-2)],shade)
        rect((x0,eye_y),(x1,eye_y+eye_h),'#ede4ca')
        rect((ex,eye_y),(ex,eye_y+eye_h),'#272d29')
        hlp([(x0,eye_y-1),(x1,eye_y-1)],'#4a4035')
        if identity in (0,4,5,6,10,11):
            # Narrower eyes keep a second row of whites instead of collapsing
            # to the single-pixel dots the player asked us to replace.
            d.point(facep((x0,eye_y)),fill=shade)
        # Brows remain distinct from the lid, with a skin pixel gap. Their
        # slope changes on the strike, rather than changing the saved face.
        brow_y=eye_y-3
        inner_y=eye_y-2 if focused or identity in (0,4,6,10) else eye_y-3
        points=[(x0,brow_y),(x1,inner_y)] if eye==0 else [(x0,inner_y),(x1,brow_y)]
        hlp(points,'#7c6546' if look==2 else '#514536')
        if identity in (0,4,5,6,10,11):
            d.point(facep((x0,brow_y-1)),fill=hair if look!=2 else '#937849')
    # A longer lit bridge, shaded side plane and short nostril establish the
    # nose in three-quarter view. Each identity keeps its own length/width.
    nose=1 if identity in (0,1,4,5,6,10,11) else 0
    bridge=turn
    hlp([(bridge,-1),(bridge,2+nose)],light)
    hlp([(bridge+1,0),(bridge+1,2+nose)],shade)
    hlp([(bridge,3+nose),(bridge+1,3+nose)],skin)
    d.point(facep((bridge+2,3+nose)),fill=shade)
    if identity in (1,5,8,11):d.point(facep((bridge-1,3+nose)),fill=shade)
    mouth='#815b46' if look!=4 else '#674c3b'
    if action=='caught':
        rect((turn-1,5),(turn+1,6),mouth)
        d.point((hx+turn,hy+5),fill='#e7d6b6')
    else:
        mouth_width=2 if identity in (0,1,4,5,6,8,10,11) else 1
        mouth_y=6
        hlp([(turn-mouth_width,mouth_y),(turn+1,mouth_y)],mouth)
        hlp([(turn,mouth_y+1),(turn+1,mouth_y+1)],light)
        hlp([(turn-1,8),(turn+1,8)],skin)
        if identity in (0,4,6,10,11):d.point(facep((turn,9)),fill=light)
    # Restrained cheek/ear planes give the small face depth without adding
    # outlines around every feature or turning the eyes into white goggles.
    hlp([(-5,1),(-5,2)],skin)
    d.point((hx-4,hy+3),fill=shade)
    d.point((hx+4,hy+3),fill=skin)
    if look in (2,3):d.point(facep((-3,3)),fill='#d29a7b')
    if look==1:
        d.point((hx-3,hy+3),fill=shade)
        d.point((hx-2,hy+4),fill=shade)
    if look==4:hlp([(-3,2),(-2,3)],shade)
    if look==5:
        hlp([(-4,2),(-3,2)],shade)
        hlp([(3,2),(4,2)],shade)
    if direction<0:im=ImageOps.mirror(im)
    return im


if __name__=='__main__':
    spec=importlib.util.spec_from_file_location('human',ROOT/'tools/refine-human-cast.py')
    module=importlib.util.module_from_spec(spec);spec.loader.exec_module(module)
    module.pose=pose
    module.main(VERSION)
    # Compact presentation at exact integer pixel scaling.
    preview=Image.new('RGBA',(768,412),'#354435');draw=ImageDraw.Draw(preview)
    draw.text((16,12),'REVISED HUMAN CAST / 12 SAVED IDENTITIES',fill=SHINE)
    for look in range(LOOKS):
        preview.alpha_composite(pose(0,look,'idle',0,8,1).resize((128,128),Image.Resampling.NEAREST),((look%6)*128,30+(look//6)*130))
    for col,(role,action,f,n) in enumerate(((0,'flight',1,12),(1,'idle',0,8),(2,'idle',0,8),(3,'idle',0,8),(0,'slash1',4,12),(0,'gunner',4,8))):
        preview.alpha_composite(pose(role,3,action,f,n,-1).resize((96,96),Image.Resampling.NEAREST),(col*128+16,299))
    preview.convert('RGB').save(ROOT/f'artifacts/humans-{VERSION}.png')
