"""Articulated, original pixel poses rendered through WorldBox's actor pipeline."""
from pathlib import Path
from PIL import Image, ImageDraw
import math
ROOT=Path(__file__).resolve().parents[1]/'src/AOT_TITAN_GRAPPLE/GameResources/aot/animation'

def pose(kind,action,f,n):
    titan=kind=='titan'; size=40 if titan else 32
    im=Image.new('RGBA',(size,size)); d=ImageDraw.Draw(im)
    c=size//2; t=f/max(1,n-1); phase=f*math.tau/n
    skin='#ce9a79'; shade='#98604f'; ink='#302a2e'; steel='#d7e7e6'
    y=18 if titan else 16; stride=0; lean=0; crouch=0
    left=(-10,8) if titan else (-8,3); right=(10,8) if titan else (8,3)
    if action in ('walk','run'): stride=math.sin(phase)*(4 if titan else 3); lean=1 if not titan else 0
    if action=='idle': y+=round(math.sin(phase)*.6)
    if action=='windup': left=(-10,-2-9*t); right=(10,-2-9*t); lean=-2*t
    if action=='attack': left=(-12+12*t,-10+20*t);right=(12-12*t,-10+20*t);lean=3*math.sin(t*math.pi)
    if action=='recover': crouch=2*(1-t);left=(-9,10);right=(9,10)
    if action=='hurt': lean=-3*(1-t);left=(-11,0);right=(11,1)
    if action=='fall': crouch=9; lean=6
    if action=='launch': crouch=3*(1-t);left=(-7,-6*t);right=(7,-6*t);lean=2*t
    if action in ('flight','boost'): crouch=-1;lean=3;left=(-10,-3);right=(9,-6);stride=2
    if action=='land': crouch=4*(1-t);left=(-9,3);right=(9,3)
    if action.startswith('slash'):
        a=(-2.3+t*4.5)*(1 if action=='slash1' else -1)
        left=(math.cos(a)*11,math.sin(a)*10);right=(-math.cos(a)*10,math.sin(a+.6)*9);lean=math.sin(a)*2
    y+=round(crouch);c+=round(lean)
    torsoW=6 if titan else 4; torsoH=10 if titan else 7
    def pt(x,dy):return (round(c+x),round(y+dy))
    def limb(points,color,width):
        q=[pt(*p) for p in points];d.line(q,fill=ink,width=width+2);d.line(q,fill=color,width=width)
    # Feet, hips and knees: alternating gait, bent knees during launch and flight.
    leg=11 if titan else 8
    for sign in (-1,1):
        bend=(3 if action in ('flight','boost','launch','land') else 0)
        limb([(sign*2,6),(sign*3+stride*sign,10-bend),(sign*3+stride*sign,leg+6-bend)],skin if titan else '#705343',4 if titan else 3)
        foot=pt(sign*3+stride*sign,leg+6-bend);d.line((foot[0]-2,foot[1],foot[0]+2,foot[1]),fill=shade if titan else '#362f2d',width=2)
    # Cape moves with stride and gas flow, rather than being a fixed rectangle.
    if not titan:
        flutter=round(math.sin(phase)*2)
        d.polygon([pt(-5,-5),pt(4,-5),pt(8+flutter,9),pt(-7,8+flutter)],fill=ink)
        d.polygon([pt(-4,-4),pt(3,-4),pt(6+flutter,8),pt(-6,7+flutter)],fill='#34543d')
    d.polygon([pt(-torsoW,-5),pt(torsoW,-5),pt(torsoW-1,5),pt(3,8),pt(-3,8),pt(-torsoW+1,5)],fill=ink)
    d.polygon([pt(-torsoW+1,-4),pt(torsoW-1,-4),pt(torsoW-2,5),pt(2,7),pt(-2,7)],fill=skin if titan else '#a1855b')
    if titan:
        d.line([pt(0,-4),pt(0,6)],fill=shade);d.line([pt(-4,1),pt(4,1)],fill='#ad6559');d.line([pt(-3,4),pt(3,4)],fill=shade)
        d.line([pt(-4,-2),pt(-1,-2)],fill='#e9b99a',width=2);d.line([pt(1,-2),pt(4,-2)],fill='#e9b99a',width=2)
    else:
        d.line([pt(-3,-3),pt(3,4)],fill='#493f35');d.line([pt(3,-3),pt(-3,4)],fill='#493f35')
        d.line([pt(-4,5),pt(4,5)],fill=ink,width=2)
    for sign,hand in ((-1,left),(1,right)):
        elbow=(sign*(8 if titan else 6), (hand[1]-3)/2)
        limb([(sign*torsoW,-3),elbow,hand],skin if titan else '#a58b64',4 if titan else 2)
        if not titan:
            hx,hy=pt(*hand);dx=sign*5;dy=-7 if not action.startswith('slash') else -4+round(t*8)
            d.line((hx,hy,hx+dx,hy+dy),fill=ink,width=3);d.line((hx,hy,hx+dx,hy+dy),fill=steel,width=1)
            d.rectangle((c+sign*6-1,y+5,c+sign*6+1,y+11),fill='#93a5a7');d.point((c+sign*6,y+6),fill=steel)
    # Expressive complete head, included in each frame.
    hy=y-10
    d.rectangle((c-4,hy-4,c+4,hy+3),fill=ink);d.rectangle((c-3,hy-3,c+3,hy+2),fill=skin)
    d.rectangle((c-4,hy-4,c+4,hy-2),fill='#46352e')
    if titan:
        d.point((c-2,hy),fill='#faf2dd');d.point((c+2,hy),fill='#faf2dd');d.line((c-2,hy+2,c+2,hy+2),fill='#6d3537')
    else:d.point((c+2,hy),fill=ink)
    if action=='hurt':
        overlay=Image.new('RGBA',im.size,(255,70,50,0));od=ImageDraw.Draw(overlay);od.rectangle(im.getbbox(),fill=(255,70,50,55));overlay.putalpha(Image.composite(overlay.getchannel('A'),Image.new('L',im.size),im.getchannel('A')));im=Image.alpha_composite(im,overlay)
    if action=='fall': im=im.rotate(-85*t, resample=Image.Resampling.NEAREST, center=(size//2,size//2))
    return im

if __name__=='__main__':
    rows=[]
    for kind,actions in [('scout',{'idle':4,'run':6,'launch':4,'flight':4,'boost':4,'slash1':6,'slash2':6,'land':4}),('titan',{'idle':4,'walk':6,'windup':4,'attack':4,'recover':4,'hurt':4,'fall':4})]:
        folder=ROOT/kind;folder.mkdir(parents=True,exist_ok=True)
        for action,n in actions.items():
            row=Image.new('RGBA',(6*40,40))
            for f in range(n):
                im=pose(kind,action,f,n);im.save(folder/f'{action}_{f}.png');row.alpha_composite(im,(f*40,0))
            rows.append(row)
    sheet=Image.new('RGBA',(240,40*len(rows)), '#243139')
    for i,row in enumerate(rows):sheet.alpha_composite(row,(0,i*40))
    sheet.resize((720,sheet.height*3),Image.Resampling.NEAREST).save(ROOT.parents[4]/'artifacts/action-sprites.png')
    print('Generated',sum(1 for p in ROOT.rglob('*.png')),'action frames')
