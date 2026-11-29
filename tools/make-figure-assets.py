"""Editable anatomical figures with articulated joints and anime-inspired costumes."""
from pathlib import Path
from PIL import Image, ImageDraw
import math
ROOT=Path(__file__).resolve().parents[1]
OUT=ROOT/'src/AOT_TITAN_GRAPPLE/GameResources/aot'
S=3
INK='#302b2c'

def pose(kind,action,f,n):
    titan=kind=='titan'; im=Image.new('RGBA',(96*S,112*S));d=ImageDraw.Draw(im)
    t=f/max(1,n-1); phase=f*math.tau/n
    stride=math.sin(phase) if action in ('walk','run') else 0
    crouch=math.sin(phase)*.7 if action=='idle' else 0;lean=0
    if action=='windup':lean=-3*t
    if action=='attack':lean=5*math.sin(t*math.pi)
    if action in ('land','recover'):crouch=(7 if action=='land' else 4)*(1-t)
    if action=='launch':crouch=7*(1-t);lean=4*t
    if action in ('flight','boost'):lean=6;crouch=-2
    if action=='hurt':lean=-5*(1-t)
    ox,oy=48+lean,crouch
    def p(v):return(round((ox+v[0])*S),round((oy+v[1])*S))
    def poly(v,fill):d.polygon([p(q) for q in v],fill=fill)
    def line(v,c,w=1):d.line([p(q) for q in v],fill=c,width=max(1,round(w*S)),joint='curve')
    def ell(x,y,rx,ry,c):d.ellipse((p((x-rx,y-ry)),p((x+rx,y+ry))),fill=c)
    def seg(a,b,ra,rb,c,lit=None):
        dx,dy=b[0]-a[0],b[1]-a[1];l=max(.01,math.hypot(dx,dy));nx,ny=-dy/l,dx/l
        poly([(a[0]+nx*ra,a[1]+ny*ra),(b[0]+nx*rb,b[1]+ny*rb),(b[0]-nx*rb,b[1]-ny*rb),(a[0]-nx*ra,a[1]-ny*ra)],c)
        ell(*a,ra,ra,c);ell(*b,rb,rb,c)
        if lit:line([(a[0]-ra*.35,a[1]),(b[0]-rb*.35,b[1])],lit,max(1,ra*.3))
    def limb(a,k,b,ra,rk,rb,c,lit):
        seg(a,k,ra+1,rk+1,INK);seg(k,b,rk+1,rb+1,INK);seg(a,k,ra,rk,c,lit);seg(k,b,rk,rb,c,lit)
    skin='#c58d73' if titan else '#e5ba98';shade='#925b50' if titan else '#b98670';light='#e0ac8b' if titan else '#f6d6b5'
    for sign in (-1,1):
        hip=(sign*5,66);knee=(sign*(7+abs(stride)*2),84+stride*sign*5);foot=(sign*8+stride*sign*7,103-stride*sign*3)
        if action in ('flight','boost','launch'):knee=(sign*12,82-sign*3);foot=(sign*18,91-sign*6)
        if action=='land':knee=(sign*13,83-crouch*.8);foot=(sign*17,103-crouch)
        limb(hip,knee,foot,5.5 if titan else 3.6,3.8 if titan else 3,2.6 if titan else 2.2,skin if titan else '#d3ccba',light if titan else '#f4eedc')
        if titan:ell(knee[0],knee[1]+1,2.3,2.7,shade)
        else:
            seg((foot[0],foot[1]-9),foot,2.8,2.6,'#49372e','#71513c')
            line([(sign*4,69),(knee[0]-sign,81)],'#51473c',1.4);line([(knee[0]-3,knee[1]),(knee[0]+3,knee[1]+1)],'#655344',1.5)
        poly([(foot[0]-3,foot[1]-1),(foot[0]+3,foot[1]-1),(foot[0]+5,foot[1]+2),(foot[0]+4,foot[1]+3),(foot[0]-3,foot[1]+3)],skin if titan else '#342d29')
    if not titan:
        flutter=math.sin(phase)*3;trail=9 if action in ('flight','boost') else 0
        poly([(-11,30),(7,29),(16+trail,45),(18+flutter+trail,65),(7+trail,73),(-2,68),(-14+flutter,72),(-18,59),(-14,43)],'#243b30')
        poly([(-10,32),(6,31),(11+trail,48),(15+flutter+trail,65),(5+trail,69),(-4,64),(-13+flutter,68),(-14,51)],'#3f6044')
        line([(-9,37),(-11,52),(-6,65)],'#6c7d52',1.3);line([(7,38),(10+trail,55),(9+trail,65)],'#1d332a',1.5)
    torso=[(-4,28),(-11,31),(-15,36),(-13,45),(-9,52),(-7,61),(-9,66),(-5,70),(5,70),(9,66),(7,61),(9,52),(13,45),(15,36),(10,31),(4,28)]
    poly(torso,INK);poly([(x*.91,y) for x,y in torso],skin if titan else '#9e7953')
    if titan:
        for sign in (-1,1):
            ell(sign*6,39,6,5,light);line([(sign*1,43),(sign*7,45),(sign*11,42)],shade,1.1);line([(sign*11,47),(sign*7,51),(sign*5,60)],shade,1.3)
            for ay in (48,54,60):ell(sign*2.6,ay,2.1,2.3,'#d6a080');line([(sign*.8,ay+2),(sign*4.2,ay+2)],shade,.7)
        line([(0,34),(0,62)],shade,.8);poly([(-7,63),(0,66),(7,63),(5,70),(-5,70)],'#ad7966')
    else:
        poly([(-4,31),(-6,52),(0,59),(5,51),(4,31)],'#e1d7be')
        poly([(-11,32),(-5,30),(-6,43),(-3,53),(-10,55),(-13,43)],'#b39769');poly([(5,30),(11,33),(13,43),(9,55),(3,53),(6,42)],'#866444')
        line([(-7,33),(-9,39),(-5,43)],'#ddd0a2',1.2);line([(7,33),(9,39),(5,43)],'#c3a57a',1.1)
        line([(-7,43),(5,59)],'#54463c',1.5);line([(7,43),(-5,59)],'#54463c',1.5);seg((-8,60),(8,60),1.7,1.7,'#493e32')
        poly([(-2,58),(2,58),(2,62),(-2,62)],'#c7bda0')
        for sign in (-1,1):
            poly([(sign*8,58),(sign*13,60),(sign*14,74),(sign*10,75),(sign*8,62)],INK)
            poly([(sign*9,59),(sign*12,61),(sign*13,72),(sign*11,73)],'#7a8b89')
            line([(sign*10,61),(sign*11,71)],'#d1d8cc',1.2);line([(sign*13,60),(sign*15,72)],'#3d4e4f',2)
    hands=[(-19,61),(19,60)]
    if action=='windup':hands=[(-23,40-24*t),(23,39-24*t)]
    if action=='attack':hands=[(-23+17*t,15+52*t),(23-17*t,15+52*t)]
    if action=='hurt':hands=[(-23,45),(24,40)]
    if action in ('flight','boost'):hands=[(-26,35),(25,30)]
    if action=='launch':hands=[(-22,55-19*t),(22,55-19*t)]
    if action=='land':hands=[(-24,56),(24,56)]
    if action.startswith('slash'):
        angle=(-2.4+t*4.7)*(1 if action=='slash1' else -1)
        hands=[(math.cos(angle)*29,44+math.sin(angle)*25),(-math.cos(angle)*26,44+math.sin(angle+.5)*22)]
    for i,sign in enumerate((-1,1)):
        shoulder=(sign*12,35);hand=hands[i];elbow=(sign*20+(hand[0]-sign*20)*.25,44+(hand[1]-44)*.42)
        limb(shoulder,elbow,hand,4.8 if titan else 3.3,3 if titan else 2.6,2.3 if titan else 1.8,skin if titan else '#9e7c54',light if titan else '#c5a576')
        ell(hand[0],hand[1]+1,2.7 if titan else 2,3.1 if titan else 2.6,skin)
        if titan:line([(hand[0]-1,hand[1]),(hand[0]-1,hand[1]+3)],shade,.7)
        else:
            angle=(-.9 if sign>0 else -2.25)
            if action.startswith('slash'):angle=(-2.3+t*4.8)*(1 if action=='slash1' else -1)+i*1.3
            end=(hand[0]+math.cos(angle)*20,hand[1]+math.sin(angle)*20)
            line([hand,end],INK,2.5);line([hand,end],'#dae9e4',1.4);line([(hand[0]-2,hand[1]-1),(hand[0]+2,hand[1]+1)],'#927349',2)
    seg((0,27),(0,33),3.1,4.1,skin,light)
    ell(0,20,8 if titan else 6.7,9 if titan else 7.8,INK);ell(-.4,20,7 if titan else 5.9,8 if titan else 6.9,skin)
    poly([(-6,21),(-4,27),(0,30),(5,26),(6,21)],skin);ell(-6.7,21,1.3,2,shade);ell(6.7,21,1.3,2,shade)
    poly([(-7,19),(-8,15),(-5,10),(-1,11),(2,9),(6,12),(8,16),(6,21),(4,15),(2,17),(0,14),(-3,17),(-5,15)],'#3b302b')
    line([(-5,14),(-2,12),(1,13)],'#69513d',1.1);line([(-4,20),(-1.5,19.5)],'#49352e',1);line([(1.8,19.5),(4.5,20)],'#49352e',1)
    line([(-4,21),(-2,21)],'#e9e6ce',.8);line([(2,21),(4,21)],'#e9e6ce',.8);ell(-2.7,21,.55,.8,'#394139');ell(3.1,21,.55,.8,'#394139')
    line([(1,21),(2,24),(.3,24)],shade,.7)
    if titan:
        d.arc((p((-4,23)),p((5,28))),0,180,fill='#633d39',width=2*S);line([(-3,25),(3.5,25)],'#e6d9b7',1);line([(-5,22),(-4,24)],shade,.7)
    else:line([(-1.5,26),(2,26)],'#7e5650',.7);poly([(-5,29),(1,31),(6,28),(5,34),(-4,34)],'#c8c0a5')
    if action=='hurt':
        tint=Image.new('RGBA',im.size,(240,110,80,0));tint.putalpha(im.getchannel('A').point(lambda x:int(x*.13)));im=Image.alpha_composite(im,tint)
    if action=='fall':im=im.rotate(-84*t,resample=Image.Resampling.BICUBIC,center=(48*S,67*S))
    return im.resize((96,112),Image.Resampling.LANCZOS)

if __name__=='__main__':
    rows=[]
    for kind,actions in [('scout',{'idle':4,'run':6,'launch':4,'flight':4,'boost':4,'slash1':6,'slash2':6,'land':4}),('titan',{'idle':4,'walk':6,'windup':4,'attack':4,'recover':4,'hurt':4,'fall':4})]:
        folder=OUT/'animation'/kind;folder.mkdir(parents=True,exist_ok=True)
        for action,n in actions.items():
            row=Image.new('RGBA',(640,120));ImageDraw.Draw(row).text((4,3),kind+' '+action,fill='#e4d8b9')
            for f in range(n):
                im=pose(kind,action,f,n);im.save(folder/f'{action}_{f}.png');row.alpha_composite(im,(64+f*96,4))
            rows.append(row)
    for f in range(4):pose('titan','walk',f,4).save(OUT/f'titan/main/walk_{f}.png')
    sheet=Image.new('RGBA',(640,120*len(rows)),'#263331')
    for i,row in enumerate(rows):sheet.alpha_composite(row,(0,i*120))
    sheet.save(ROOT/'artifacts/action-sprites-0.5.0.png')
    cover=Image.new('RGBA',(1000,440),'#243733');dr=ImageDraw.Draw(cover)
    dr.text((40,25),'WINGS OF FREEDOM / FIGURE STUDY 0.5.0',fill='#e1d2ac')
    for i,(kind,action,f,n) in enumerate([('scout','idle',0,4),('scout','flight',1,4),('scout','slash1',2,6),('titan','idle',0,4),('titan','windup',3,4)]):
        cover.alpha_composite(pose(kind,action,f,n).resize((192,224),Image.Resampling.LANCZOS),(10+i*198,100));dr.text((40+i*198,365),kind+' / '+action,fill='#d5c7a7')
    cover.save(ROOT/'artifacts/figures-0.5.0.png')
    print('Rebuilt 68 articulated action frames and four native titan frames.')
