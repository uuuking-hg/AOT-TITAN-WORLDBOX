"""Detailed, varied local pixel soldiers; deterministic saved faces in HumanLooks.

64 px source sprites retain the 32 px cast's world footprint through Motions.
Six people per corps plus six inheritors; all frames share the same face rig.
"""
from pathlib import Path
from PIL import Image, ImageDraw, ImageOps
import math
import importlib.util

ROOT=Path(__file__).resolve().parents[1]
OUT=ROOT/'src/AOT_TITAN_GRAPPLE/GameResources/aot/animation'
ART=ROOT/'artifacts'
ACTIONS={'idle':8,'step':12,'jog':12,'run':12,'launch':8,
         'flight':12,'flightmid':12,'boost':12,'slash1':12,'slash2':12,
         'slashair1':12,'slashair2':12,'land':8,'caught':8,'gunner':8}
INK='#34312e';STRAP='#504437';METAL='#84978d';STEEL='#c9d8c7';SHINE='#e9e9cd'
SKINS=['#d7ab85','#c28d67','#edc6a0','#ce9e7c','#aa7759','#d0a687']
SHADES=['#a97555','#915c43','#ba8b66','#9c6f53','#79513f','#a17a60']
LIGHTS=['#f0c9a0','#ddb08a','#f8dbb4','#e9c3a0','#c79977','#e5c4a1']
HAIR=['#35342f','#684b35','#c5aa67','#4d3930','#42372d','#898a7a']
HAIR_LIGHT=['#595b48','#8e7049','#dfcc89','#79583f','#695846','#b6b19a']
COATS=['#ae8b58','#a47c54','#9e8863','#9d7c57']
CAPE=['#3c6045','#775340','#344e4b','#325b47']
CAPE_DARK=['#273f32','#523b31','#243a39','#244232']
LABELS=['SURVEY CORPS','GARRISON','MILITARY POLICE','INHERITORS']


def pose(role,look,action,f,n,direction=0):
    im=Image.new('RGBA',(64,64));d=ImageDraw.Draw(im)
    t=f/max(1,n-1);phase=f*math.tau/n
    c,y=32,29
    if action=='idle':y+=round(math.sin(phase)*.7)
    if action in ('flight','boost'):y-=2;c+=2
    if action=='run':c+=1
    if action in ('launch','land'):y+=round(3*(1-t))
    if action=='caught':y+=1
    profile=direction!=0
    skin,shade,light=SKINS[look],SHADES[look],LIGHTS[look]
    hair,hair_light=HAIR[look],HAIR_LIGHT[look]
    coat=COATS[role];cape=CAPE[role];cape_dark=CAPE_DARK[role]
    coat_light=['#c9ac78','#c09c70','#bdab84','#bba074'][role]
    coat_dark=['#81633f','#79583e','#71694c','#735b40'][role]

    def pt(p):return (round(c+p[0]),round(y+p[1]))
    def poly(points,color):d.polygon([pt(p) for p in points],fill=color)
    def line(points,color,width=1):d.line([pt(p) for p in points],fill=color,width=width)
    def ellipse(x,yy,rx,ry,color):d.ellipse((round(c+x-rx),round(y+yy-ry),round(c+x+rx),round(y+yy+ry)),fill=color)
    def segment(a,b,width,color,highlight=None):
        line([a,b],INK,width+2);line([a,b],color,width)
        if highlight:line([(a[0]-1,a[1]),(b[0]-1,b[1])],highlight)

    stride=math.sin(phase)*3 if action=='run' else 0
    bend=6 if action in ('flight','boost') else 4 if action in ('launch','land') else 2 if action.startswith('slash') else 0
    if action=='caught':stride=math.sin(phase)*1.5
    for sign in (-1,1):
        hip=(sign*3,11);knee=(sign*5+stride*sign,19-bend);foot=(sign*5+stride*sign,27-bend)
        # Cream riding trousers, crossing thigh and knee harnesses, tall boots.
        segment(hip,knee,4,'#ddd6bd','#f0e8cb')
        segment(knee,foot,4,'#65513d','#8d7050')
        line([(sign*2,12),(knee[0]+sign,18-bend)],STRAP)
        line([(knee[0]-2,knee[1]),(knee[0]+2,knee[1])],STRAP)
        line([(foot[0]-2,foot[1]),(foot[0]+3,foot[1])],INK,2)
        line([(foot[0]-1,foot[1]-1),(foot[0]+2,foot[1]-1)],'#8b7151')

    flutter=math.sin(phase)*1.7
    if role in (0,3):
        trail=2 if action in ('flight','boost','run') else 0
        poly([(-7,-8),(6,-8),(10+flutter,4),(10+flutter,14),(4,17),(-2,14),(-12-trail,16),(-13-trail,4)],INK)
        poly([(-6,-7),(5,-7),(8+flutter,5),(8+flutter,13),(3,14),(-2,12),(-10-trail,14),(-11-trail,3)],cape_dark)
        poly([(-6,-6),(1,-6),(3+flutter,11),(-2,10),(-9-trail,12),(-9-trail,2)],cape)
        line([(-8-trail,-2),(-9-trail,7),(-7-trail,10)],'#678063')
        line([(5,-4),(6+flutter,8),(4,12)],'#243c30')
    elif role==1:
        # A short mantle leaves the duty belt and tools visible on the wall.
        poly([(-7,-8),(6,-8),(9,4),(5,9),(-8,8)],cape_dark)
        poly([(-6,-7),(4,-7),(6,4),(-6,6)],cape)
    else:
        poly([(-7,-8),(6,-8),(8,4),(6,8),(-7,8)],cape_dark)
        line([(-6,-6),(-7,5)],cape,2)

    # Narrow waist, cropped jacket, open shirt and two independent lapels.
    poly([(-5,-10),(5,-10),(8,-6),(7,2),(5,8),(5,11),(-5,11),(-5,7),(-7,2),(-8,-6)],INK)
    poly([(-4,-9),(4,-9),(6,-5),(5,6),(4,10),(-4,10),(-5,6),(-6,-5)],coat)
    poly([(-2,-9),(2,-9),(2,3),(0,7),(-2,3)],'#eee4c6')
    poly([(-5,-9),(-2,-10),(-3,-4),(-1,1),(-5,3),(-6,-4)],coat_light)
    poly([(2,-10),(5,-9),(6,-4),(5,3),(1,1),(3,-4)],coat_dark)
    line([(-4,-8),(-5,-5),(-2,-3)],'#e2cda0')
    line([(4,-8),(5,-5),(2,-3)],coat_light)
    # Welt pockets, a few seams/buttons, harness crossing over the shirt.
    line([(-5,0),(-3,0)],coat_dark)
    line([(3,0),(5,0)],coat_dark)
    line([(-5,4),(-3,4)],coat_light)
    line([(3,4),(5,4)],coat_dark)
    line([(-5,-3),(4,8)],STRAP,2)
    line([(5,-3),(-4,8)],STRAP,2)
    line([(-4,-3),(4,7)],'#877658')
    line([(-5,9),(5,9)],INK,3)
    line([(-4,9),(4,9)],'#6f593d')
    poly([(-1,8),(1,8),(1,10),(-1,10)],'#c6b285')
    d.point(pt((0,9)),fill=STRAP)
    # Corps identification has a consistent location and palette on every pose.
    emblem_x=4 if not profile else -4
    d.rectangle((c+emblem_x-1,y-5,c+emblem_x+1,y-2),fill='#d5d2b7')
    if role in (0,3):
        line([(emblem_x-1,-4),(emblem_x,-2)],'#4c7382')
        d.point(pt((emblem_x+1,-4)),fill='#8c9b94')
    elif role==1:
        d.point(pt((emblem_x,-4)),fill='#97524c');line([(emblem_x,-3),(emblem_x,-2)],'#526647')
    else:
        line([(emblem_x,-4),(emblem_x,-2)],'#3c6b5c');d.point(pt((emblem_x+1,-4)),fill='#3c6b5c')
    if role==3:
        line([(-3,-10),(3,-10)],'#3c7c68',2)
        poly([(1,-9),(3,-9),(4,-5),(2,-6)],'#2c5e50')
    else:
        line([(-2,-10),(2,-10)],'#e5d8ba')
    # Light individual wear/accessories, with no implied new combat attributes.
    if look==1:line([(-5,6),(-3,7)],coat_dark)
    elif look==3:line([(4,5),(5,6)],'#d7b98a')
    elif look==5:line([(-6,-7),(-3,-7)],'#dbc49a')
    if look==2 and role!=3:
        line([(-2,-9),(2,-9)],'#7c4a3f',2)
        line([(-1,-8),(-1,-6)],'#9b6450')
    if role==3:
        line([(-2,-9),(2,-9)],'#3c765b',2)
        line([(1,-8),(2,-5)],'#274c3c',2)

    gear=action not in ('caught','gunner')
    if action!='caught':
        for sign in (-1,1):
            x=sign*7
            # Gas cylinder, trigger housing, spool and separate blade sheath.
            poly([(x-2,7),(x+2,7),(x+2,16),(x-1,17),(x-2,15)],INK)
            poly([(x-1,8),(x+1,8),(x+1,15),(x-1,16)],METAL)
            line([(x-1,9),(x-1,14)],STEEL)
            line([(x-2,9),(x+2,9)],'#647567')
            ellipse(x,7,2,1.6,'#a6b5a0')
            d.point(pt((x,7)),fill=INK)
            line([(x+sign*3,8),(x+sign*3,17)],'#48564e',3)
            line([(x+sign*3,9),(x+sign*3,16)],STEEL)
            line([(sign*5,6),(x,7)],STRAP)

    left,right=(-14,5),(14,5)
    if action=='run':left=(-13,3+math.cos(phase)*4);right=(13,3-math.cos(phase)*4)
    if action=='launch':left=(-14,6-12*t);right=(14,6-12*t)
    if action in ('flight','boost'):left=(-16,-5 if action=='flight' else 1);right=(15,-9)
    if action=='land':left=(-16,5);right=(16,5)
    angle=0
    if action.startswith('slash'):
        angle=(-2.3+t*4.5)*(1 if action=='slash1' else -1)
        left=(math.cos(angle)*16,math.sin(angle)*12)
        right=(-math.cos(angle)*16,math.sin(angle+.6)*12)
    if action=='caught':left=(-10,0+math.sin(phase)*2);right=(10,2-math.sin(phase)*2)
    if action=='gunner':left=(11,1+f%2);right=(13,5-f%2)
    for sign,hand in ((-1,left),(1,right)):
        shoulder=(sign*6,-6)
        elbow=(sign*10,(hand[1]-5)/2)
        if action=='gunner':elbow=(sign*6+5,-1 if sign<0 else 3)
        segment(shoulder,elbow,4,coat,coat_light)
        segment(elbow,hand,3,coat,coat_light)
        line([(hand[0]-.6,hand[1]-1),(hand[0]+.6,hand[1]+1)],coat_dark,3)
        ellipse(hand[0],hand[1],1.2,1.3,skin)
        d.point(pt((hand[0],hand[1]-1)),fill=light)
        if gear:
            if action.startswith('slash'):
                a=angle if sign<0 else angle+2.5;dx,dy=math.cos(a)*9,math.sin(a)*9
            else:dx,dy=sign*4,-9
            end=(hand[0]+dx,hand[1]+dy)
            line([hand,end],INK,3);line([hand,end],STEEL)
            # Segmented replaceable blade, not a solid white stick.
            for frac in (.35,.65):d.point(pt((hand[0]+dx*frac,hand[1]+dy*frac)),fill=METAL)
            line([(hand[0]-1,hand[1]+1),(hand[0]+1,hand[1]+1)],'#9e997b')

    # Sleeve patches and a cape emblem, drawn after articulated sleeves. The
    # Tiny motifs distinguish wings, roses and the police's pale horse crest.
    for sign in (-1,1):
        x=sign*6
        poly([(x-1,-7),(x+1,-7),(x+1,-4),(x-1,-4)],'#514f3f')
        if role in (0,3):
            line([(x-1,-6),(x,-5)],'#bacbb6');line([(x+1,-6),(x,-4)],'#72968c')
        elif role==1:
            d.point(pt((x,-6)),fill='#cf9b7b');d.point(pt((x,-5)),fill='#8d4b44')
            d.point(pt((x,-4)),fill='#6d8055')
        else:
            line([(x,-6),(x+1,-6),(x,-4)],'#d6d5b5')
    if role in (0,3):
        line([(-10,4),(-9,8),(-8,4)],'#b8c9ac')
        line([(-9,5),(-7,7),(-7,4)],'#719b8f')

    hy=y-19
    # Long styles have a rear layer below the face instead of a pasted fringe.
    if look==2:
        d.polygon([(c-6,hy-4),(c+5,hy-4),(c+7,hy+7),(c+3,hy+10),(c-5,hy+8),(c-7,hy+4)],fill=hair)
        d.line((c-5,hy-2,c-5,hy+6),fill=hair_light)
    elif look==3:
        d.polygon([(c-5,hy-5),(c-9,hy-1),(c-9,hy+8),(c-7,hy+11),(c-5,hy+8),(c-6,hy+1)],fill=hair)
        d.line((c-8,hy+1,c-7,hy+7),fill=hair_light)
    elif look==4:
        d.polygon([(c-6,hy-4),(c+5,hy-4),(c+7,hy+2),(c+6,hy+8),(c-6,hy+8),(c-7,hy+2)],fill=hair)
    head=[(-3,-6),(3,-6),(5,-4),(5,3),(3,6),(-2,6),(-5,3),(-5,-3)]
    if profile:head=[(-3,-6),(2,-6),(4,-4),(4,0),(6,2),(5,3),(4,4),(2,6),(-2,6),(-5,3),(-5,-3)]
    def hp(points,color):d.polygon([(round(c+x),round(hy+yy)) for x,yy in points],fill=color)
    def hl(points,color,width=1):d.line([(round(c+x),round(hy+yy)) for x,yy in points],fill=color,width=width)
    hp(head,INK);hp([(x*.82,yy*.88) for x,yy in head],skin)
    hl([(-3,0),(-3,3),(-1,5)],shade)
    hl([(0,-2),(2,-1)],light)
    # Six distinct silhouettes, retained through every flight/slash/caught pose.
    if look==0:  # dark undercut, a short forward fringe
        hp([(-4,-6),(-2,-8),(2,-8),(5,-5),(3,-2),(-1,-3),(-3,0),(-5,-2)],hair)
        hl([(-2,-6),(1,-6),(3,-5)],hair_light)
        hl([(-4,-1),(-4,2)],hair_light)
    elif look==1:  # parted chestnut hair
        hp([(-5,-5),(-2,-7),(3,-7),(5,-4),(4,-1),(1,-4),(-3,-1),(-4,1)],hair)
        hl([(-3,-5),(0,-6),(2,-5)],hair_light)
        hl([(1,-5),(-2,-2)],hair_light)
    elif look==2:  # blond bob with split fringe
        hp([(-5,-5),(-2,-7),(3,-7),(5,-4),(4,0),(1,-3),(-1,-2),(-4,0)],hair)
        hl([(-3,-5),(-1,-5)],hair_light);hl([(1,-5),(3,-4)],'#f0dc9c')
    elif look==3:  # ponytail, open forehead
        hp([(-5,-4),(-2,-7),(3,-7),(5,-4),(4,-2),(2,-4),(-2,-4),(-4,-1)],hair)
        hl([(-2,-6),(2,-6),(4,-4)],hair_light)
        d.point((c-6,hy-1),fill='#b6a176')
    elif look==4:  # short wavy / tousled
        hp([(-6,-3),(-5,-6),(-3,-5),(-2,-8),(0,-6),(2,-7),(3,-5),(5,-6),(6,-2),(3,-1),(1,-3),(-2,-1),(-4,-2)],hair)
        hl([(-3,-5),(-1,-5)],hair_light);hl([(1,-5),(3,-4)],hair_light)
    else:  # older close crop with beard
        hp([(-4,-5),(-2,-7),(2,-7),(4,-5),(4,-3),(-4,-3)],hair)
        hl([(-2,-6),(1,-6)],hair_light)
        hp([(-4,2),(-2,4),(2,4),(4,2),(3,5),(1,6),(-2,5)],hair)
        hl([(-1,5),(1,5)],hair_light)
    if profile:
        hl([(-4,-2),(-4,2)],hair,2)
        d.point((c+3,hy),fill='#252b27');d.point((c+4,hy+2),fill=light)
        hl([(1,3),(3,3)],shade)
        d.point((c-3,hy+1),fill=light)
    else:
        for sign in (-1,1):
            d.point((c+sign*2,hy),fill='#252b27')
            d.point((c+sign*2,hy-1),fill=shade)
        d.point((c,hy+1),fill=light)
        hl([(-1,3),(1,3)],shade)
    if look==1:hl([(-1,1),(0,2)],shade)
    if look==5:hl([(-3,-1),(-1,-1)],shade)
    if direction<0:im=ImageOps.mirror(im)
    return im


LOOKS=12


def main(version='0.9.32'):
    frames=0
    for role in range(4):
        for look in range(LOOKS):
            for suffix,direction in (('',0),('_left',-1),('_right',1)):
                folder=OUT/f'scout_detail_{role}_{look}{suffix}';folder.mkdir(parents=True,exist_ok=True)
                for action,n in ACTIONS.items():
                    for f in range(n):pose(role,look,action,f,n,direction).save(folder/f'{action}_{f}.png');frames+=1
    ART.mkdir(exist_ok=True)
    sheet=Image.new('RGBA',(LOOKS*128,4*150+36),'#354435');d=ImageDraw.Draw(sheet)
    d.text((16,10),'48 PEOPLE / TWELVE FACE GEOMETRIES PER CORPS / LOCAL PIXEL ART',fill=SHINE)
    for role in range(4):
        for look in range(LOOKS):
            frame=pose(role,look,'idle',0,ACTIONS['idle'],1)
            sheet.alpha_composite(frame.resize((128,128),Image.Resampling.NEAREST),(look*128,36+role*150))
        d.text((12,36+role*150+129),LABELS[role],fill=SHINE)
    sheet.convert('RGB').save(ART/f'human-roster-{version}.png')
    motion=Image.new('RGBA',(960,360),'#354435');d=ImageDraw.Draw(motion)
    for col,(action,f) in enumerate((('idle',0),('run',3),('flight',3),('slashair1',4),('caught',2),('gunner',4))):
        n=ACTIONS[action]
        for row,direction in enumerate((-1,1)):
            motion.alpha_composite(pose(0,3,action,f,n,direction).resize((160,160),Image.Resampling.NEAREST),(col*160,row*180))
        d.text((col*160+12,162),action.upper(),fill=SHINE)
    motion.convert('RGB').save(ART/f'human-actions-{version}.png')
    # Existing giant grip art encloses a miniature person in the fingers. Draw
    # all saved people into these poses too, so capture cannot change the face.
    spec=importlib.util.spec_from_file_location('grip',ROOT/'tools/redraw-titan-motion.py')
    grip=importlib.util.module_from_spec(spec);spec.loader.exec_module(grip)
    grip_frames=0
    for role in range(4):
        for look in range(LOOKS):
            def miniature(kind,suffix,frame):
                direction=-1 if suffix=='_left' else 1 if suffix=='_right' else 0
                source=pose(role,look,'caught',round(frame*ACTIONS['caught']/12)%ACTIONS['caught'],ACTIONS['caught'],direction)
                return source.crop(source.getbbox()).resize((12,26),Image.Resampling.NEAREST)
            grip.miniature=miniature
            for variant in range(7):
                base='titan_armored' if variant==6 else 'titan'+(f'_v{variant}' if variant else '')
                for suffix,direction in (('',0),('_left',-1),('_right',1)):
                    folder=OUT/(base+suffix)
                    for f in range(12):
                        grip.eating(folder,variant,direction,f,'detail').save(folder/f'eat_detail_{role}_{look}_{f}.png');grip_frames+=1
    print(f'Generated {frames} human action frames and {grip_frames} matching miniature grip frames. No game checks run.')


if __name__=='__main__':
    # Normal rebuilds use the current style; retain this older rig only as
    # history and the shared file/grip generator imported by the new drawer.
    import runpy
    runpy.run_path(str(ROOT/'tools/redraw-human-style.py'),run_name='__main__')
