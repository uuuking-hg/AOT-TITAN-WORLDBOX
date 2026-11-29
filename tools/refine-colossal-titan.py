"""Detailed local pixel remake of the Colossal Titan, at the same world scale.

80 px sprites, flat palette, no external images or image-generation service.
All existing action filenames are retained for the native actor animation path.
"""
from pathlib import Path
from PIL import Image, ImageDraw, ImageOps
import math

ROOT=Path(__file__).resolve().parents[1]
OUT=ROOT/'src/AOT_TITAN_GRAPPLE/GameResources/aot'
ART=ROOT/'artifacts'
ACTIONS={'idle':4,'walk':6,'run':6,'windup':4,'attack':4,'recover':4,'hurt':4,'fall':4,
         'kickwindup':4,'kick':4,'steamwindup':4,'steam':4,
         'stompwindup':4,'stomp':4,'sweepwindup':4,'sweep':4}
SIZE=80
INK='#432c30'
DEEP='#692e35'
SHADOW='#87393d'
RED='#ad4c4c'
MID='#c56358'
LIGHT='#df8b72'
GLOW='#edaa87'
FASCIA='#b9a58a'
TENDON='#ddc9a4'
PALE='#f2dfba'
EYE='#171e1d'
POSE_RIG=None
POSE_PROJECT=None


def pose(action,f,n,direction=0):
    im=Image.new('RGBA',(SIZE,SIZE));d=ImageDraw.Draw(im)
    t=f/max(1,n-1);phase=f*math.tau/n
    original=action
    if action=='fall':action='idle'
    cx,cy=40,34
    if action=='idle':cy+=round(math.sin(phase)*.55)
    if action in ('steam','steamwindup','recover'):cy+=1
    if action=='hurt':cx-=round(1.5*(1-t))
    # Side frames are a three-quarter anatomy, with a far and a near shoulder.
    profile=direction!=0
    width=.86 if profile else 1
    def p(point):return (round(cx+point[0]*width),round(cy+point[1]))
    def poly(points,color):d.polygon([p(point) for point in points],fill=color)
    def line(points,color,thickness=1):d.line([p(point) for point in points],fill=color,width=thickness)
    def ellipse(x,y,rx,ry,color):
        d.ellipse((round(cx+(x-rx)*width),round(cy+y-ry),round(cx+(x+rx)*width),round(cy+y+ry)),fill=color)
    ell=ellipse
    stride=math.sin(phase)*(2.9 if action=='run' else 2.2) if action in ('walk','run') else 0
    legs=[[(-4,15),(-6-stride,28),(-6-stride,40)],[(4,15),(6+stride,28),(6+stride,40)]]
    if action=='kickwindup':legs[1]=[(4,15),(9+4*t,14-5*t),(11+4*t,26-6*t)]
    elif action in ('kick','attack'):
        reach=math.sin((.25+t*.6)*math.pi)
        legs[1]=[(4,15),(12+7*reach,16),(16+10*reach,20+4*t)]
    elif action=='recover':legs[1]=[(4,15),(9-3*t,24),(11-5*t,40)]
    elif action=='stompwindup':legs[1]=[(4,15),(10+3*t,14-5*t),(13+3*t,25-9*t)]
    elif action=='stomp':
        old_frame=min(3,int(t*4))
        legs[1]=[(4,15),[(14,10),(15,22),(12,30),(9,28)][old_frame],[(17,19),(20,33),(18,40),(13,40)][old_frame]]
    arms=[[(-11,-4),(-16,7),(-17,20)],[(11,-4),(16,7),(17,20)]]
    if action in ('walk','run'):
        arms[0][-1]=(-17,19+math.cos(phase)*3);arms[1][-1]=(17,19-math.cos(phase)*3)
    if action in ('steamwindup','windup'):
        arms=[[(-11,-4),(-16,-2-3*t),(-20,-1-7*t)],[(11,-4),(16,-2-3*t),(20,-1-7*t)]]
    elif action=='steam':arms=[[(-11,-4),(-18,-3),(-23,-1+f%2)],[(11,-4),(18,-3),(23,-1+f%2)]]
    elif action in ('kickwindup','kick','attack'):
        arms[0][-1]=(-21,8);arms[1][-1]=(18,-2)
    elif action in ('stompwindup','stomp'):
        arms=[[(-11,-4),(-17,1),(-20,7)],[(11,-4),(17,0),(21,-2)]]
    elif action=='sweepwindup':
        arms[1]=[(11,-4),(17,-8-3*t),(20-3*t,-6-10*t)]
    elif action=='sweep':
        hand=[(23,-12),(28,-3),(17,3),(-2,6)][min(3,int(t*4))]
        arms[1]=[(11,-4),((11+hand[0])/2,-2),hand]

    lean=0
    if POSE_RIG is not None:
        rig=POSE_RIG(action,f,n,True)
        cx,cy=40,34+rig['bob'];lean=rig['lean']
        legs,arms=rig['legs'],rig['arms']
    def p(v):
        if POSE_PROJECT is not None and POSE_RIG is not None:return POSE_PROJECT(v,rig,cx,cy,width)
        return round(cx+v[0]*width+lean*max(0,(18-v[1])/28)),round(cy+v[1])
    def poly(points,color):d.polygon([p(q) for q in points],fill=color)
    def line(points,color,w=1):d.line([p(q) for q in points],fill=color,width=w)
    def ellipse(x,y,rx,ry,color):
        if POSE_RIG is not None and 'body_angle' in rig:
            ex,ey=p((x,y));d.ellipse((ex-rx*width,ey-ry,ex+rx*width,ey+ry),fill=color)
        else:d.ellipse((p((x-rx,y-ry)),p((x+rx,y+ry))),fill=color)
    def segment(a,b,ra,rb,color):
        dx,dy=b[0]-a[0],b[1]-a[1];length=max(.01,math.hypot(dx,dy));nx,ny=-dy/length,dx/length
        poly([(a[0]+nx*ra,a[1]+ny*ra),(b[0]+nx*rb,b[1]+ny*rb),
              (b[0]-nx*rb,b[1]-ny*rb),(a[0]-nx*ra,a[1]-ny*ra)],color)
        ellipse(*a,ra,ra,color);ellipse(*b,rb,rb,color)

    def muscle(a,b,ra,rb,far=False):
        segment(a,b,ra+.8,rb+.6,INK)
        segment(a,b,ra,rb,SHADOW if far else RED)
        dx,dy=b[0]-a[0],b[1]-a[1];length=max(.1,math.hypot(dx,dy));nx,ny=-dy/length,dx/length
        def along(t,offset):return (a[0]+dx*t+nx*offset,a[1]+dy*t+ny*offset)
        # Elongated muscle fibres follow each articulated bone, never a
        # static texture painted over a moving elbow or knee.
        for offset in (-ra*.48,ra*.12,ra*.55):
            line([along(.15,offset),along(.53,offset*.9),along(.85,offset*.6)],MID if far else LIGHT)
        line([along(.18,-ra*.85),along(.72,-rb*.85)],DEEP)
        line([along(.78,0),along(.98,0)],FASCIA)

    def leg(points,far=False):
        hip,knee,ankle=points
        muscle(hip,knee,3.8,2.8,far);muscle(knee,ankle,2.8,1.5,far)
        ellipse(knee[0],knee[1],1.45,1.7,FASCIA)
        line([(knee[0],knee[1]-1),(knee[0],knee[1]+1)],TENDON)
        # Tibial strip and Achilles tendons break up the red calf.
        line([(knee[0]+.8,knee[1]+3),(ankle[0]+.5,ankle[1]-2)],FASCIA)
        foot=[(ankle[0]-1.6,ankle[1]-1),(ankle[0]+2,ankle[1]-1),
              (ankle[0]+3.6,ankle[1]+1),(ankle[0]+3,ankle[1]+2),(ankle[0]-1.6,ankle[1]+2)]
        poly(foot,INK);line([(ankle[0]-1,ankle[1]),(ankle[0]+2,ankle[1])],MID,2)
        for i in range(3):d.point(p((ankle[0]+i,ankle[1]+1)),fill=TENDON if i%2==0 else RED)

    def arm(points,far=False):
        shoulder,elbow,hand=points
        muscle(shoulder,elbow,3.3,2.1,far);muscle(elbow,hand,2.25,1.3,far)
        ellipse(shoulder[0],shoulder[1],3.6,3.6,SHADOW if far else MID)
        line([(shoulder[0]-1,shoulder[1]-2),(shoulder[0]+1,shoulder[1]+1)],LIGHT)
        ellipse(elbow[0],elbow[1],1.1,1.1,FASCIA)
        ellipse(hand[0],hand[1]+1,1.9,2.6,INK)
        ellipse(hand[0],hand[1]+.6,1.4,2,MID if not far else RED)
        for finger in (-1,0,1):line([(hand[0]+finger,hand[1]+1),(hand[0]+finger,hand[1]+3)],FASCIA if finger==0 else SHADOW)
        line([(hand[0]-1,hand[1]),(hand[0]-2,hand[1]+1)],LIGHT)

    leg(legs[0],profile);leg(legs[1])
    # Far arm belongs behind the chest, near deltoid is rendered after it.
    arm(arms[0],profile)
    torso=[(-4,-9),(-10,-7),(-12,-3),(-11,3),(-7,10),(-6,15),(-7,18),(-3,21),
           (3,21),(7,18),(6,15),(7,10),(11,3),(12,-3),(10,-7),(4,-9)]
    poly(torso,INK)
    poly([(x*.92,y) for x,y in torso],RED)
    for sign in (-1,1):
        def mirrored(points):return [(sign*x,y) for x,y in points]
        # Pectorals are two broad fan muscles, not a pale rib-cage plate.
        poly(mirrored([(1,-6),(6,-7),(10,-5),(11,-2),(9,2),(2,1),(1,-2)]),MID if sign==1 or not profile else RED)
        line(mirrored([(2,-5),(6,-5),(9,-3)]),LIGHT)
        line(mirrored([(2,-3),(6,-3),(9,-2)]),RED)
        line(mirrored([(2,-1),(5,0),(9,-1)]),LIGHT)
        line(mirrored([(1,2),(7,3),(10,1)]),DEEP)
        # Serratus/ribs and obliques turn around the flank.
        for row in range(4):
            yy=3+row*2
            line(mirrored([(9-row*.55,yy),(6-row*.3,yy+2)]),TENDON if row%2==0 else FASCIA)
        line(mirrored([(7,7),(5,13),(6,16)]),SHADOW,2)
        line(mirrored([(6,9),(4,15)]),LIGHT)
        line(mirrored([(6,16),(2,19)]),FASCIA)
        # Four paired abdominal bellies, separated by dark tendon grooves.
        for row in range(4):
            yy=4+row*3.1
            poly(mirrored([(.9,yy),(3.4,yy-.1),(4,yy+1.5),(2.9,yy+2.4),(.9,yy+2)]),MID)
            line(mirrored([(1.3,yy+.4),(3,yy+.2)]),LIGHT)
            line(mirrored([(1,yy+2.4),(3.2,yy+2.7)]),DEEP)
    line([(0,-7),(0,15)],DEEP)
    line([(0,-7),(0,-1)],FASCIA)
    poly([(-5,16),(0,19),(5,16),(4,20),(0,22),(-4,20)],SHADOW)
    line([(-3,18),(0,20),(3,18)],MID)
    # Trapezius, clavicles and long exposed neck tendons.
    poly([(-4,-14),(4,-14),(5,-9),(10,-6),(4,-7),(0,-4),(-4,-7),(-10,-6),(-5,-9)],SHADOW)
    for sign in (-1,1):
        line([(sign*3,-14),(sign*2,-10),(sign*5,-7)],TENDON)
        line([(sign*4,-12),(sign*5,-9),(sign*9,-7)],LIGHT)
        line([(sign*.9,-13),(sign*.7,-7)],MID)
    line([(-1,-8),(0,-6),(1,-8)],FASCIA)
    arm(arms[1])

    # Anime silhouette: hairless scalp, inset dark eye sockets, cheek fibres,
    # exposed teeth without lips, narrow jaw; no skull mask over the muscles.
    hx,hy=p((1 if profile else 0,-20))
    face_angle=math.radians(rig.get('body_angle',0)) if POSE_RIG is not None else 0
    def fp(q):
        x,y=q
        return round(hx+x*math.cos(face_angle)-y*math.sin(face_angle)),round(hy+y*math.cos(face_angle)+x*math.sin(face_angle))
    def face_poly(points,color):d.polygon([fp(q) for q in points],fill=color)
    def face_line(points,color,w=1):d.line([fp(q) for q in points],fill=color,width=w)
    outline=[(-4,-9),(3,-9),(6,-7),(7,-3),(7,4),(4,8),(1,10),(-3,9),(-6,5),(-7,-2),(-6,-6)]
    if profile:outline=[(-4,-9),(2,-9),(5,-7),(6,-3),(5,0),(6.5,2),(6,4),(5,6),(3,9),(-1,10),(-5,7),(-6,1),(-6,-5)]
    face_poly(outline,INK)
    face_poly([(x*.85,y*.93) for x,y in outline],RED)
    face_poly([(-4,-7),(-1,-8),(2,-7),(4,-4),(2,-2),(-2,-2),(-5,-4)],MID)
    face_line([(-4,-6),(-3,-3)],LIGHT)
    face_line([(-1,-7),(-1,-3)],LIGHT)
    face_line([(2,-7),(3,-3)],LIGHT)
    face_line([(-5,-4),(-3,-3)],FASCIA)
    face_line([(2,-4),(4,-3)],FASCIA)
    if profile:
        face_poly([(0,-1),(3.5,-1),(4,1),(1,1)],DEEP)
        face_line([(1,0),(3,0)],EYE)
        face_line([(0,-2),(3,-2),(4,-1)],SHADOW)
        face_line([(4,0),(4.5,2),(5.5,3)],MID)
        face_line([(1,2),(0,4),(-1,7)],LIGHT)
        face_line([(-4,0),(-3,4),(-1,7)],DEEP)
        face_line([(-3,1),(-2,5)],MID)
        face_line([(-2,2),(-1,5)],FASCIA)
        face_line([(3,2),(2,4)],LIGHT)
        mouth=[(0,4),(5,4),(5,7),(1,8),(-1,6)]
    else:
        for sign in (-1,1):
            face_poly([(sign*1,-1),(sign*5,-1),(sign*5,1),(sign*2,1)],DEEP)
            face_line([(sign*2,0),(sign*4,0)],EYE)
            face_line([(sign*1,-2),(sign*4,-2),(sign*5,-1)],SHADOW)
            face_line([(sign*5,2),(sign*3,4)],LIGHT)
            face_line([(sign*5,3),(sign*3,6)],SHADOW)
            face_line([(sign*6,3),(sign*5,6),(sign*3,8)],LIGHT)
            face_line([(sign*6,0),(sign*6,3)],MID)
        face_line([(0,0),(-.5,2),(1,3)],MID)
        d.point(fp((0,2)),fill=FASCIA)
        d.point(fp((0,3)),fill=DEEP)
        mouth=[(-4,4),(4,4),(5,6),(3,8),(-3,8),(-5,6)]
    face_poly(mouth,DEEP)
    left,right=(0,4) if profile else (-4,4)
    face_line([(left,5),(right,5)],TENDON)
    face_line([(left+1,7),(right-1,7)],FASCIA)
    # Individual teeth alternate with one dark separator, over a dark slit.
    for x in range(left+1,right,2):
        d.point(fp((x,5)),fill=PALE)
        d.point(fp((x,6)),fill=DEEP)
        d.point(fp((x,7)),fill=TENDON)
    face_line([(-1,9),(2,9)],FASCIA)
    if action in ('napecover','guard','brace'):
        # Defensive forearms must sit in front of the neck/head just as they
        # do in the regular titan renderer, not disappear behind the face.
        arm(arms[0]);arm(arms[1])
    if action in ('steamwindup','steam'):
        # Expanded ribcage/neck warmth uses the same palette; actual steam
        # remains the game's existing effect instead of opaque white pixels.
        line([(-9,-5),(-7,-6),(-4,-6)],GLOW)
        line([(4,-6),(7,-6),(9,-5)],GLOW)
    if action=='hurt':
        pix=im.load()
        for yy in range(SIZE):
            for xx in range(SIZE):
                r,g,b,a=pix[xx,yy]
                if a and (r,g,b)!=tuple(int(EYE[i:i+2],16) for i in (1,3,5)):
                    pix[xx,yy]=min(255,r+12),g,b,a
    if direction<0:im=ImageOps.mirror(im)
    if original=='fall':
        im=im.rotate(-85*t,resample=Image.Resampling.NEAREST,expand=True)
        body=im.crop(im.getbbox())
        factor=min(1,74/body.width,74/body.height)
        if factor<1:body=body.resize((round(body.width*factor),round(body.height*factor)),Image.Resampling.NEAREST)
        im=Image.new('RGBA',(SIZE,SIZE));im.alpha_composite(body,((SIZE-body.width)//2,76-body.height))
    return im


def main():
    count=0
    for suffix,direction in (('',0),('_left',-1),('_right',1)):
        folder=OUT/'animation'/('titan_colossal'+suffix)
        folder.mkdir(parents=True,exist_ok=True)
        for action,n in ACTIONS.items():
            for f in range(n):
                pose(action,f,n,direction).save(folder/f'{action}_{f}.png');count+=1
    face=pose('idle',0,4,0).crop((29,3,51,30))
    icon=Image.new('RGBA',(32,32));icon.alpha_composite(face,(5,2))
    icon.save(OUT/'icons/colossal.png')
    ART.mkdir(exist_ok=True)
    preview=Image.new('RGBA',(720,620),'#354435');draw=ImageDraw.Draw(preview)
    draw.text((16,12),'COLOSSAL TITAN / EXPOSED MUSCLE / LOCAL PIXEL ART',fill=PALE)
    for col,(name,direction) in enumerate((('LEFT',-1),('FRONT',0),('RIGHT',1))):
        preview.alpha_composite(pose('idle',0,4,direction).resize((240,240),Image.Resampling.NEAREST),(col*240,36))
        draw.text((col*240+92,282),name,fill=TENDON)
    for col,(name,frame) in enumerate((('STEAM',2),('KICK',2),('SWEEP',2))):
        preview.alpha_composite(pose(name.lower(),frame,4,1).resize((240,240),Image.Resampling.NEAREST),(col*240,310))
        draw.text((col*240+92,558),name,fill=TENDON)
    draw.text((16,594),'80 PX / 3 DIRECTIONS / SAME IN-GAME SCALE / ALL ACTIONS',fill=TENDON)
    preview.convert('RGB').save(ART/'colossal-0.9.27.png')
    print(f'Generated {count} Colossal Titan action frames and icon. No game checks run.')


if __name__=='__main__':main()
