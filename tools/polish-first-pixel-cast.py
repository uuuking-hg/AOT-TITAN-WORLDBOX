"""Small edits to the first 32/40 px cast: no smoothing or illustration detail."""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont
import importlib.util
import math
import json

ROOT=Path(__file__).resolve().parents[1]
OUT=ROOT/'src/AOT_TITAN_GRAPPLE/GameResources/aot'
ART=ROOT/'artifacts'
VERSION='0.7.0'
SCOUT={'idle':4,'run':6,'launch':4,'flight':4,'boost':4,'slash1':6,'slash2':6,'land':4}
TITAN={'idle':4,'walk':6,'run':6,'windup':4,'attack':4,'recover':4,'hurt':4,'fall':4}


def pose(kind,action,f,n,variant=0,direction=0):
    titan=kind=='titan';size=40 if titan else 32
    im=Image.new('RGBA',(size,size));d=ImageDraw.Draw(im)
    c=size//2;y=18 if titan else 15;t=f/max(1,n-1);phase=f*math.tau/n
    ink='#3c3432';skin=('#c99470','#c0a181','#b67d5d','#d3ac87','#b88d70','#c79a79')[variant]
    shade=('#a56d53','#938065','#8c5946','#ad8567','#936b56','#a3745a')[variant];light=('#e2af85','#d8bc96','#cf9e76','#e7c49c','#d0a58a','#dfb28b')[variant]
    jacket='#a88a58';jacketshade='#806344';cape='#3e6040';darkcape='#2c4836';steel='#bdcfcb'
    if not titan:
        jacket=('#a88a58','#a97d64','#697a77')[variant]
        cape=('#3e6040','#8d4840','#324c50')[variant]
        darkcape=('#2c4836','#583735','#24383c')[variant]
    stride=math.sin(phase)*(2 if titan else 1.5) if action in ('walk','run') else 0
    lean=1 if action in ('run','flight','boost') else 0
    left=(-10,8) if titan else (-7,3);right=(10,7) if titan else (7,3)
    if action=='idle':y+=1 if f==1 else 0
    bend=0
    if titan and action=='run':
        stride=math.sin(phase)*3.5;lean=2;bend=1
        left=(-9,2+math.cos(phase)*5);right=(9,2-math.cos(phase)*5)
    if action=='windup':left=(-11,-3-7*t);right=(11,-3-7*t)
    if action=='attack':left=(-11+8*t,-10+19*t);right=(11-7*t,-10+18*t);lean=round(2*math.sin(t*math.pi))
    if action=='recover':y+=round(1-t);left=(-10,8);right=(10,8)
    if action=='hurt':lean=-1;left=(-11,1);right=(10,0)
    if action=='launch':y+=round(2*(1-t));bend=3;left=(-7,3-6*t);right=(7,3-6*t)
    if action in ('flight','boost'):
        y-=1;bend=4;left=(-8,-2);right=(7,-4);stride=1
        if action=='boost':left=(-7,1);right=(8,-4);bend=5
    if action=='land':y+=round(2*(1-t));bend=3;left=(-8,3);right=(8,3)
    if action.startswith('slash'):
        angle=(-2.3+t*4.5)*(1 if action=='slash1' else -1)
        left=(math.cos(angle)*8,math.sin(angle)*6);right=(-math.cos(angle)*8,math.sin(angle+.6)*6);bend=2
    c+=lean
    def pt(x,dy):return(round(c+x),round(y+dy))
    def line(points,color,width=1):d.line([pt(*p) for p in points],fill=color,width=width)
    def poly(points,color):d.polygon([pt(*p) for p in points],fill=color)
    def limb(points,color,width):
        line(points,ink,width+1);line(points,color,width)
    # Preserve the original small figure silhouette and two-colour limbs.
    for sign in (-1,1):
        knee=sign*(3+abs(stride)*.5)+stride*sign
        foot=sign*3+stride*sign
        leg=16 if titan else 13
        limb([(sign*2,5),(knee,9-bend),(foot,leg-bend)],skin if titan else '#ddd6b8',3 if titan else 2)
        if titan:
            line([(foot,leg-bend-4),(foot,leg-bend)],shade)
            line([(foot-1,leg-bend),(foot+1,leg-bend)],shade,2)
        else:
            line([(foot,leg-bend-4),(foot,leg-bend)],'#66513b',2)
            line([(foot-1,leg-bend),(foot+1,leg-bend)],'#453e32')
    if not titan:
        flutter=(0,1,0,-1)[f%4]
        poly([(-4,-4),(3,-4),(7+flutter,7),(-5,8),(-6,3)],darkcape)
        poly([(-3,-3),(2,-3),(5+flutter,6),(-4,6)],cape)
        line([(-3,-2),(-4,4)],'#678056')
    w=6 if titan else 4
    poly([(-w+1,-5),(w-1,-5),(w,-3),(w-1,3),(3,7),(-3,7),(-w+1,3),(-w,-3)],ink)
    poly([(-w+1,-4),(w-1,-4),(w-1,1),(2,6),(-2,6),(-w+1,1)],skin if titan else jacket)
    if titan:
        line([(-4,-2),(-1,-2)],light,2);line([(1,-2),(4,-2)],light,2)
        line([(-3,1),(3,1)],shade);line([(0,0),(0,5)],shade)
        line([(-2,4),(2,4)],shade)
    else:
        # A light shirt, two straps and a dark belt read at ordinary map zoom.
        poly([(-1,-4),(1,-4),(1,2),(0,3),(-1,1)],'#e5ddbc')
        line([(-3,-2),(2,4)],'#594d37');line([(3,-2),(-2,4)],'#594d37')
        line([(-3,5),(3,5)],'#493f30',2);d.point(pt(0,5),fill='#c6b98b')
    for sign,hand in ((-1,left),(1,right)):
        elbow=(sign*(8 if titan else 5), (hand[1]-3)/2)
        limb([(sign*(w-1),-3),elbow,hand],skin if titan else jacket,3 if titan else 2)
        if titan:
            d.point(pt(*hand),fill=light)
        else:
            hx,hy=pt(*hand);d.point((hx,hy),fill=skin)
            if action.startswith('slash'):
                a=angle if sign<0 else angle+2.5;dx=round(math.cos(a)*5);dy=round(math.sin(a)*5)
            else:dx=sign*3;dy=-5
            d.line((hx,hy,hx+dx,hy+dy),fill=ink,width=2)
            d.line((hx,hy,hx+dx,hy+dy),fill=steel,width=1)
            # Keep the first version's compact two side canisters.
            x=round(c+sign*5)
            d.rectangle((x-1,y+5,x+1,y+9),fill='#728d83')
            d.line((x-1,y+5,x-1,y+8),fill=steel)
    # One-pixel cut corners soften the old rectangular head, without new detail.
    hy=y-10
    headw=4 if titan else 3
    hair=('#40372e','#765039','#353331','#826349','#554235','#282927')[variant]
    if titan and variant in (2,5):
        d.rectangle((c-5,hy-2,c-3,hy+6),fill=hair)
        d.rectangle((c+3,hy-2,c+5,hy+6),fill=hair)
    d.polygon([(c-headw+1,hy-3),(c+headw-1,hy-3),(c+headw,hy-2),(c+headw,hy+2),(c+headw-1,hy+3),(c-headw+1,hy+3),(c-headw,hy+2),(c-headw,hy-2)],fill=ink)
    d.rectangle((c-headw+1,hy-2,c+headw-1,hy+2),fill=skin)
    d.line((c-1,hy+3,c+1,hy+3),fill=shade)
    d.line((c-1,hy+4,c+1,hy+4),fill=skin)
    if not titan:
        d.line((c-headw+1,hy-3,c+headw-1,hy-3),fill=hair,width=2)
        d.point((c-headw,hy-1),fill=hair);d.point((c+1,hy-1),fill=hair)
    elif variant==0: # short cropped hair
        d.line((c-3,hy-3,c+3,hy-3),fill=hair,width=2)
        d.point((c-4,hy-1),fill=hair)
    elif variant==1: # untidy tufts
        d.polygon([(c-4,hy-2),(c-4,hy-4),(c-2,hy-3),(c-1,hy-5),(c+1,hy-3),(c+3,hy-4),(c+4,hy-1)],fill=hair)
    elif variant==2: # long straight hair
        d.line((c-4,hy-3,c+4,hy-3),fill=hair,width=2)
        d.line((c-3,hy-2,c-1,hy-1),fill=hair)
    elif variant==3: # bald crown and side hair
        d.line((c-4,hy-1,c-4,hy+2),fill=hair,width=1)
        d.line((c+4,hy-1,c+4,hy+2),fill=hair,width=1)
        d.line((c-1,hy-2,c+1,hy-2),fill=light)
    elif variant==4: # side-parted fringe
        d.line((c-3,hy-3,c+3,hy-3),fill=hair,width=2)
        d.polygon([(c-3,hy-2),(c+2,hy-2),(c-3,hy+1)],fill=hair)
    else: # thick shoulder-length curls
        d.line((c-4,hy-3,c+4,hy-3),fill=hair,width=2)
        for xx in (-4,-2,1,3):d.point((c+xx,hy-4),fill=hair)
        d.point((c-5,hy+4),fill=hair);d.point((c+5,hy+4),fill=hair)
    if not titan:
        d.point((c+1,hy),fill='#453c2e')
        d.point((c-1,hy-1),fill=light)
        if variant==1:d.line((c-headw,hy-1,c-headw-1,hy+3),fill=hair)
    else:
        d.point((c-2,hy),fill='#171717');d.point((c+2,hy),fill='#171717')
        d.line((c-2,hy+2,c+2,hy+2),fill='#74493c')
        d.line((c-1,hy+2,c+1,hy+2),fill='#e8d7b0')
    if direction:
        # Draw a side profile with nose, single eye and the rear hairline.
        # These are explicit direction frames, not a runtime flip of a front face.
        d.rectangle((c-headw,hy-1,c+headw,hy+2),fill=skin)
        rear=c-direction*(headw-1);front=c+direction*(headw-1)
        d.line((rear,hy-2,rear,hy+2),fill=hair if variant!=3 or not titan else shade,width=2)
        d.point((front,hy),fill='#171717')
        d.point((front+direction,hy+1),fill=skin)
        d.line((front-direction,hy+2,front,hy+2),fill=shade)
        # Side strap and leading shoulder distinguish the body turn too.
        if not titan:
            line([(direction*2,-3),(direction*2,4)],'#514535')
            line([(-direction*4,0),(-direction*5,5)],cape,2)
    if action=='hurt':
        # Binary alpha and a palette swap keep hit frames pixel-crisp.
        px=im.load()
        for yy in range(size):
            for xx in range(size):
                r,g,b,a=px[xx,yy]
                if a and (r,g,b)!=(23,23,23):px[xx,yy]=(min(255,r+22),max(0,g-10),max(0,b-10),255)
    if action=='fall':im=im.rotate(-90*t,resample=Image.Resampling.NEAREST,center=(size//2,size//2))
    return im


def main():
    spec=importlib.util.spec_from_file_location('first_pixel',ROOT/'tools/make-action-assets.py')
    first=importlib.util.module_from_spec(spec);spec.loader.exec_module(first)
    counts={};clipped=[]
    for kind,actions in [('scout',SCOUT),('titan',TITAN)]:
        for variant in range(6 if kind=='titan' else 3):
            base=kind if variant==0 else kind+'_v'+str(variant)
            for suffix,direction in [('',0),('_left',-1),('_right',1)]:
                name=base+suffix
                folder=OUT/'animation'/name;folder.mkdir(parents=True,exist_ok=True);counts[name]=0
                for action,n in actions.items():
                    for f in range(n):
                        im=pose(kind,action,f,n,variant,direction);im.save(folder/f'{action}_{f}.png');counts[name]+=1
                        b=im.getbbox();assert b
                        if b[0]==0 or b[1]==0 or b[2]==im.width or b[3]==im.height:clipped.append(name+'/'+action+'_'+str(f))
                        assert {px[3] for px in im.get_flattened_data()}<={0,255}
    for f in range(4):pose('titan','walk',f,4).save(OUT/f'titan/main/walk_{f}.png')
    # All enlargement here is nearest-neighbour; the installed assets remain 32/40 px.
    cover=Image.new('RGBA',(1000,510),'#334535');d=ImageDraw.Draw(cover)
    d.text((30,22),'FIRST PIXEL CAST / SMALL POLISH / '+VERSION,fill='#edddae')
    for row,(kind,action,f,n) in enumerate([('scout','idle',0,4),('titan','idle',0,4)]):
        y=60+row*220
        for col,(label,im) in enumerate([('FIRST',first.pose(kind,action,f,n)),('POLISHED',pose(kind,action,f,n)),('FLIGHT / WINDUP',pose(kind,'windup' if kind=='titan' else 'flight',3,4)),('WALK / SLASH',pose(kind,'walk' if kind=='titan' else 'slash1',2,6))]):
            scale=4;im=im.resize((im.width*scale,im.height*scale),Image.Resampling.NEAREST)
            cover.alpha_composite(im,(50+col*245,y));d.text((50+col*245,y+170),kind.upper()+' / '+label,fill='#d4cca4')
    cover.convert('RGB').save(ART/f'pixel-polish-{VERSION}.png')
    lineup=Image.new('RGBA',(1080,300),'#334535');ld=ImageDraw.Draw(lineup)
    ld.text((20,14),'SIX TITANS / BLACK EYES / STABLE HEIGHTS',fill='#edddae')
    names=['CROPPED','TOUSLED','LONG','BALDING','SIDE PART','CURLY']
    for v in range(6):
        factor=.78+.12*v;im=pose('titan','idle',0,4,v)
        scale=round(40*4*factor);im=im.resize((scale,scale),Image.Resampling.NEAREST)
        # Align the soles rather than transparent canvas tops.
        box=im.getbbox();sprite=im.crop(box)
        lineup.alpha_composite(sprite,(15+v*178+(150-sprite.width)//2,250-sprite.height))
        ld.text((20+v*178,269),names[v]+' / '+str(round(factor,2))+'x',fill='#edddae')
    lineup.convert('RGB').save(ART/f'titan-lineup-{VERSION}.png')
    roster=Image.new('RGBA',(960,500),'#334535');rd=ImageDraw.Draw(roster)
    for row,(kind,total) in enumerate([('scout',3),('titan',6)]):
        for v in range(total):
            for col,direction in enumerate([-1,1]):
                im=pose(kind,'idle',0,4,v,direction).resize((128,128),Image.Resampling.NEAREST)
                xx=15+v*155+col*64;yy=30+row*230
                roster.alpha_composite(im,(xx,yy))
            rd.text((22+v*155,190+row*230),(['SCOUT','GARRISON','ELITE'][v] if kind=='scout' else names[v]),fill='#edddae')
    roster.convert('RGB').save(ART/f'directional-roster-{VERSION}.png')
    for kind,actions in [('scout',SCOUT),('titan',TITAN)]:
        sheet=Image.new('RGBA',(300,32+len(actions)*46),'#334535');ds=ImageDraw.Draw(sheet)
        ds.text((8,8),kind.upper()+' ACTIONS',fill='#edddae')
        for row,(action,n) in enumerate(actions.items()):
            for f in range(n):sheet.alpha_composite(pose(kind,action,f,n),(16+f*46,32+row*46))
        sheet.resize((900,sheet.height*3),Image.Resampling.NEAREST).convert('RGB').save(ART/f'pixel-{kind}-actions-{VERSION}.png')
    audit={'version':VERSION,'style':'first pixel cast, limited palette, binary alpha','scout_size':[32,32],'titan_size':[40,40],'frames':sum(counts.values()),'counts':counts,'clipped':clipped}
    (ART/f'pixel-asset-audit-{VERSION}.json').write_text(json.dumps(audit,indent=2),encoding='utf-8')
    assert not clipped,clipped
    print(json.dumps(audit))


if __name__=='__main__':main()
