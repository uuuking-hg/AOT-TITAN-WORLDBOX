"""Local, editable cel animation artwork. No API, downloaded art, or image model.

Draw paths at 4x sampling, export editable SVG masters plus 192x224 RGBA frames.
The logical 96x112 canvas and original filenames preserve animation/world scale.
"""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont
import math
import re
import json

ROOT = Path(__file__).resolve().parents[1]
DEST = ROOT / 'src/AOT_TITAN_GRAPPLE/GameResources/aot'
MASTERS = ROOT / 'art/cast-0.5.1'
ART = ROOT / 'artifacts'
VERSION = '0.5.1'
INK = '#25272b'
SCOUT = {'idle': 4, 'run': 6, 'launch': 4, 'flight': 4, 'boost': 4,
         'slash1': 6, 'slash2': 6, 'land': 4}
TITAN = {'idle': 4, 'walk': 6, 'windup': 4, 'attack': 4,
         'recover': 4, 'hurt': 4, 'fall': 4}


class Paint:
    def __init__(self):
        self.im = Image.new('RGBA', (576, 672))
        self.draw = ImageDraw.Draw(self.im)
        self.svg = []
        self.maps = [lambda x, y: (x + 48, y)]

    def xy(self, x, y):
        return self.maps[-1](x, y)

    def path(self, data, fill=None, stroke=INK, width=.55):
        tokens = re.findall(r'[MLCQZ]|[-+]?(?:\d*\.\d+|\d+)', data)
        points = []; i = 0; current = (0, 0); closed = False
        while i < len(tokens):
            command = tokens[i]; i += 1
            if command == 'Z':
                closed = True; continue
            count = {'M': 2, 'L': 2, 'C': 6, 'Q': 4}[command]
            v = list(map(float, tokens[i:i+count])); i += count
            if command in ('M', 'L'):
                current = tuple(v); points.append(current)
            else:
                a = current
                for n in range(1, 17):
                    t = n/16; u = 1-t
                    if command == 'C':
                        x = u**3*a[0]+3*u*u*t*v[0]+3*u*t*t*v[2]+t**3*v[4]
                        y = u**3*a[1]+3*u*u*t*v[1]+3*u*t*t*v[3]+t**3*v[5]
                    else:
                        x = u*u*a[0]+2*u*t*v[0]+t*t*v[2]
                        y = u*u*a[1]+2*u*t*v[1]+t*t*v[3]
                    points.append((x, y))
                current = tuple(v[-2:])
        mapped = [self.xy(x,y) for x,y in points]
        raster = [(round(x*6),round(y*6)) for x,y in mapped]
        if fill: self.draw.polygon(raster, fill=fill)
        if stroke and len(raster)>1:
            line = raster + ([raster[0]] if closed else [])
            self.draw.line(line, fill=stroke, width=max(1,round(width*6)), joint='curve')
        # Export sampled cubic outlines: editable nodes retain the exact raster geometry.
        vertices=' '.join(f'{x:.3f},{y:.3f}' for x,y in mapped)
        tag='polygon' if closed else 'polyline'
        self.svg.append(f'<{tag} points="{vertices}" fill="{fill or "none"}" stroke="{stroke or "none"}" stroke-width="{width}" stroke-linejoin="round" stroke-linecap="round"/>')

    def line(self, data, color, width=.45): self.path(data, None, color, width)

    def ellipse(self,x,y,rx,ry,fill,stroke=None,width=.5):
        points=[(x+rx*math.cos(a*math.tau/48),y+ry*math.sin(a*math.tau/48)) for a in range(48)]
        self.path('M '+' L '.join(f'{a} {b}' for a,b in points)+' Z',fill,stroke,width)

    def push(self, fn):
        parent=self.maps[-1]
        self.maps.append(lambda x,y:parent(*fn(x,y)))

    def pop(self): self.maps.pop()

    def segment(self,a,b,fn):
        dx,dy=b[0]-a[0],b[1]-a[1]; length=math.hypot(dx,dy)
        self.push(lambda x,y:(a[0]+dy*x/length+dx*y/length,a[1]-dx*x/length+dy*y/length))
        fn(length)
        self.pop()

    def export(self,path):
        path.parent.mkdir(parents=True,exist_ok=True)
        path.with_suffix('.svg').write_text('<svg xmlns="http://www.w3.org/2000/svg" width="192" height="224" viewBox="0 0 96 112">'+''.join(self.svg)+'</svg>',encoding='utf-8')

    def image(self): return self.im.resize((192,224),Image.Resampling.LANCZOS)


def sleeve(p,a,b,w,end,near=True):
    base = '#aa7850' if near else '#79583f'
    def draw(l):
        p.path(f'M {-w} 0 Q {-w-1} {l*.34} {-end} {l} L {end} {l} Q {w+1} {l*.3} {w} 0 Z',base)
        p.path(f'M {w*.2} 1 Q {w*.8} {l*.45} {end*.7} {l-1} L {end} {l} Q {w+1} {l*.3} {w} 0 Z','#6c503f',None)
        p.line(f'M {-w*.6} 2 Q {-w*.7} {l*.55} {-end*.4} {l-2}','#d4ac76',.6)
        p.line(f'M {-end} {l-2} Q 0 {l-3} {end} {l-1}','#493b32',.5)
    p.segment(a,b,draw)


def pants(p,a,b,w,end,near):
    def draw(l):
        p.path(f'M {-w} 0 C {-w-1} {l*.25} {-end-1} {l*.75} {-end} {l} L {end} {l} C {end+1} {l*.8} {w} {l*.25} {w} 0 Z','#e1ddcd' if near else '#b1b3a5')
        p.path(f'M {w*.3} 0 Q {w*.7} {l*.5} 0 {l} L {end} {l} Q {end+1} {l*.4} {w} 0 Z','#8d998e',None)
        p.line(f'M {-w*.6} 2 Q {-w*.75} {l*.4} {-end*.5} {l-2}','#fff5d9',.8)
        p.path(f'M {-w-.2} {l*.26} L {w+.1} {l*.36} L {w} {l*.43} L {-w-.1} {l*.33} Z','#54473d',None)
        p.line(f'M {-w*.3} 0 L {-end*.7} {l}','#665749',.8)
        p.line(f'M {-end} {l-3} L {end} {l-2}','#50463e',1)
    p.segment(a,b,draw)


def boot(p,a,b,near):
    def draw(l):
        p.path(f'M -2.8 0 Q -3.4 {l*.25} -1.9 {l-1} Q -2 {l+1} 3.5 {l+1} L 5.2 {l+.4} Q 5.2 {l-1} 2.1 {l-2} L 2.4 0 Z','#493e37' if near else '#313832')
        p.path(f'M -1.7 1 Q -2.2 {l*.5} -.5 {l-1} L 1.4 {l-1} Q .6 {l*.4} .8 1 Z','#8d7355' if near else '#5a6352',None)
        p.line(f'M -2 1 L 2 1','#c2a47a',.55)
        p.line(f'M -1.7 {l+1} L 5 {l+1}','#242d29',1)
    p.segment(a,b,draw)


def muscle(p,a,b,w,end,skin,shade,light,forearm=False):
    def draw(l):
        # Organic contours have changing cross-sections rather than capsule joints.
        p.path(f'M {-w*.65} 0 C {-w*1.5} {l*.2} {-w*.9} {l*.53} {-end} {l} Q 0 {l+1} {end} {l} C {end+.6} {l*.7} {w*1.4} {l*.23} {w*.7} 0 Z',skin,INK,.65)
        p.path(f'M {w*.3} .5 C {w*1.2} {l*.25} {w*.7} {l*.55} {end*.3} {l} L {end} {l} C {end+.6} {l*.7} {w*1.4} {l*.23} {w*.7} 0 Z',shade,None)
        p.path(f'M {-w*.4} 1 Q {-w*.9} {l*.2} {-w*.5} {l*.58} Q {-w*.15} {l*.48} {-w*.05} {l*.25} Z',light,None)
        p.line(f'M {w*.4} {l*.3} Q {-w*.15} {l*.55} 0 {l*.84}',shade,.6)
        if forearm:
            p.line(f'M {-w*.45} {l*.24} Q {-end*.1} {l*.7} {-end*.2} {l-.5}',shade,.5)
    p.segment(a,b,draw)


def sword(p,hand,angle,length=22):
    def draw(l):
        p.path(f'M -1.05 -1 L -1 {l-2} L 0 {l+1} L 1.05 {l-2} L .9 -1 Z','#c3d7d7',INK,.5)
        p.path(f'M -.8 1 L -.65 {l-2} L 0 {l} L 0 0 Z','#f4ffff',None)
        for y in range(4,round(l)-1,3):p.line(f'M -.8 {y} L .8 {y+.5}','#708b93',.3)
        p.path('M -1.8 -6 L 1.2 -6 L 1.2 -1 L 3 -1 L 3 .3 L -2 .3 Z','#444d4b')
        p.line('M -.5 -5 L -.5 -1','#bac3b8',.6)
    target=(hand[0]+math.cos(angle)*length, hand[1]+math.sin(angle)*length)
    p.segment(hand,target,draw)


def wings(p,x,y,s=1):
    p.push(lambda a,b:(x+a*s,y+b*s))
    p.path('M -3 -4 L 0 -3 L 3 -4 L 3 2 L 0 4 L -3 2 Z','#304443','#adbaa5',.3)
    for side,col in [(-1,'#e4e5d5'),(1,'#8dacc3')]:
        for k in range(4):
            p.path(f'M 0 {2-k*.7} Q {side*(3.6-k*.35)} {-1-k*.9} {side*2} {-3.2+k*.45} L {side*.2} {2.5-k*.7} Z',col,None)
    p.line('M 0 -2.7 L 0 3','#e9e9d2',.35);p.pop()


def scout_head(p,variant,tilt):
    p.push(lambda x,y:(x+y*tilt,y))
    p.path('M -2.8 24 L -3 29 L -6 31 L 4 32 L 3.3 25 Z','#d7ae84')
    p.path('M -.7 25 L 3.3 24 L 3 29 L 0 30 Z','#98795f',None)
    if variant==1:
        p.path('M -5 13 C -14 17 -10 30 -14 33 C -6 32 -7 25 -6 22 Z','#703b26')
    p.path('M -5.8 15 C -5.4 9.4 4.3 10 5.6 15.5 L 5.2 21 L 6.1 22.2 L 4.7 23.1 L 3.8 26 L .5 28 L -3.4 25.4 L -4.6 21 Z','#e6c29a',INK,.55)
    p.path('M -5 17 L -3.8 22 L -1.8 23 L -1 26.8 L .5 28 L -3.4 25.4 L -5.5 21 Z','#b48b6c',None)
    p.ellipse(-5.3,20,1.2,1.9,'#c29d78',INK,.35)
    p.line('M -5.4 19 L -4.8 21','#775c4b',.4)
    p.path('M -2.5 19.7 Q -.8 19 .6 19.9 L -.1 20.6 L -1.8 20.6 Z','#dedfc9',INK,.35)
    p.path('M 2.1 19.8 L 4.7 19.3 L 4.1 20.3 L 2.5 20.4 Z','#dedfca',INK,.35)
    p.line('M -.1 19.4 L -.1 20.5','#3b5b52',.65);p.line('M 3.4 19.5 L 3.4 20.4','#3b5b52',.65)
    p.line('M -2.8 18.5 L .6 18.8','#453830',.65);p.line('M 2.1 18.9 L 4.7 18.2','#453830',.65)
    p.line('M 2.1 20.6 L 2 22.7 L 3 23','#a27b61',.45)
    p.line('M .1 25 L 2.8 24.8','#78584b',.4)
    hair=['#282c2b','#753e27','#a48c54'][variant]
    p.path('M -6.2 20.4 L -7 17 L -6.7 12.3 L -3.2 9.7 L -.7 10.5 L 1.6 9.5 L 5.2 11 L 6.5 14.6 L 5.2 18.9 L 4.2 14.6 L 2.9 18 L 1.1 14.4 L -.8 17.5 L -1.5 13.8 L -3.9 17.9 L -4.4 22 Z',hair,INK,.55)
    p.line('M -5.3 13 Q -.7 10.2 3.9 12.6','#695c43' if variant==0 else '#bc965e',.6)
    p.line('M -4 13.7 L -4.5 16.1','#807051' if variant==0 else '#bb8c51',.4)
    p.pop()


def titan_head(p,variant,t):
    skin=['#c29d7f','#b9ad91','#b88970'][variant]
    shade=['#8b6959','#797b69','#835745'][variant]
    light=['#e2c09a','#d5cbb0','#d5a584'][variant]
    p.path('M -5 23 Q -5 28 -9 32 L 10 33 Q 5 28 6 22 Z',skin)
    p.path('M 1 24 Q 0 29 -3 32 L 8 31 L 5 24 Z',shade,None)
    # Receding forehead, wide jaw and asymmetric cheeks make this distinct from a scaled human.
    p.path('M -8 13 C -7 7.2 4 6.2 8 11 L 8.4 18.3 L 10 21 L 8.3 23.6 Q 8 28 3.4 29.4 L -1.7 29.1 L -7 25 L -8.4 20 Z',skin,INK,.75)
    p.path('M -7.8 15 Q -5.5 18 -6.2 21.8 L -3.8 23.5 L -4 27 L -7 25 L -8.4 20 Z',shade,None)
    p.path('M -2 10 Q 3 8 6.4 12 L 7.2 17 L 2.6 16 Z',light,None)
    p.path('M -5.8 16.3 Q -3 14.3 -.7 16.8 L -.7 19 L -5.4 19.2 Z','#5b5149',None)
    p.path('M 2.2 16.6 Q 5 14.9 7.8 15.8 L 7 18.3 L 2.4 19 Z','#4b4940',None)
    p.path('M -5.1 17.1 Q -3.2 16 -.9 17.4 Q -3.2 18.5 -5 17.9 Z','#ede5cc',None)
    p.path('M 2.8 17.3 Q 5.2 15.9 7 16.6 L 6.8 17.8 L 3.2 18.4 Z','#eee9d0',None)
    p.ellipse(-2.6,17.5,.55,.8,'#33332c');p.ellipse(5.3,17.1,.55,.8,'#33332c')
    p.line('M 1.6 17 L .6 20.2 L 2 21.1 L 4.1 20.5',shade,.75)
    p.path('M -6.4 20 Q -4.6 22.2 -1.3 22.6 L 3 22.9 Q 7 22 8 20.3 L 7 25.3 Q 1 28.5 -4.7 25.7 Z','#593f35',INK,.45)
    p.path('M -5.1 21.9 Q .9 24.3 7 21.5 L 6.4 24 Q .6 25.6 -4.3 24 Z','#e8dcc0',None)
    p.path('M -3.6 25.2 Q 1 26.7 6 24.8 L 5.4 25.8 Q 1.3 27.2 -2.7 26 Z','#c7b79d',None)
    for x in (-3,-1,1,3,5):p.line(f'M {x} 23.1 L {x+.2} 24.2','#8e8670',.32)
    p.line('M -6.7 19.1 Q -7.3 20.5 -5.4 22.4',shade,.65)
    p.line('M 7.4 18.9 L 8.1 20.2',shade,.55)
    p.line('M -3 27.8 Q 1.5 29 5 27.7',light,.5)
    hair=['#332c27','#77735f','#4b2d24'][variant]
    if variant==1:
        p.path('M -8.8 19 L -9 12 Q -6.8 6.3 -1 6.5 L 5.3 7.5 L 8.5 11 L 9 14 L 6.2 11 L 3 10.2 L -.4 11.8 L -5 11.8 L -6.8 15.5 L -7.1 20 Z',hair)
    else:
        p.path('M -8.4 24 L -10 21 L -10 13 L -8 9 L -5 7 L -1 7.7 L 1.7 5.8 L 6.8 8.1 L 9 12 L 9.2 19 L 7 16 L 5.8 11.7 L 4 14.9 L 1 10.8 L -1.8 15.7 L -3 11.7 L -5.1 16 L -6.3 14.5 L -6.4 22 Z',hair,INK,.7)
        if variant==2:
            p.path('M -9.7 13 Q -12 24 -9.5 31 L -7.2 28 L -5.2 30 L -6 24 L -6.5 16 Z',hair)
            p.path('M 8.4 12 Q 12 19 10.7 30 L 8.3 27 L 7 28 L 7.5 22 L 7 17 Z',hair)
    p.line('M -7.7 11.4 Q -3 7.8 .3 9.8','#77664c',.65)
    if variant==2:p.line('M -5.8 19.8 L -3.5 21.6','#77513f',.7)
    return skin,shade,light


def pose(kind,action,f,n,variant=0,export=False):
    p=Paint(); titan=kind=='titan'; t=f/max(1,n-1); wave=f*math.tau/n
    if titan and variant==1:
        # Stooped broad torso, shorter legs and off-level shoulders.
        p.push(lambda x,y:(x*1.08+(y-55)*.02, 9+(y-9)*.96 if y<67 else 64.7+(y-67)*1.04))
    elif titan and variant==2:
        # Lean long-limbed silhouette; not a palette swap of the stock titan.
        p.push(lambda x,y:(x*.89, y if y<32 else 32+(y-32)*.98))
    elif not titan and variant==1:
        p.push(lambda x,y:(x*.94,y))
    stride=math.sin(wave) if action in ('run','walk') else 0
    airborne=action in ('flight','boost','launch')
    crouch=(5*(1-t) if action=='land' else 5*(1-t) if action=='launch' else 4*math.sin(t*math.pi) if action=='recover' else 0)
    breath=math.sin(wave)*.45 if action=='idle' else 0
    lean=(2.5*stride if action=='run' else -3*t if action=='windup' else 5*math.sin(t*math.pi) if action=='attack' else 5 if airborne else 0)
    if action=='boost':lean=10
    if action=='launch':lean=1+5*t
    if action=='hurt':lean=-4*(1-t)
    if action.startswith('slash'):lean=math.sin(t*math.pi)*5
    p.push(lambda x,y:(x+(68-y)*lean/65,y+crouch+(110-y)*breath/100))
    if action=='fall':
        angle=math.radians(-72*t); depth=1-.24*t
        p.push(lambda x,y:(-2*t+depth*(x*math.cos(angle)-(y-58)*math.sin(angle)),58+depth*(x*math.sin(angle)+(y-58)*math.cos(angle))))
    skin=['#c29d7f','#b9ad91','#b88970'][variant] if titan else '#dbb58a'
    shade=['#8b6959','#797b69','#835745'][variant] if titan else '#a88163'
    light=['#e2c09a','#d5cbb0','#d5a584'][variant] if titan else '#f3d5ac'
    if not titan:
        flutter=math.sin(wave)*2
        trail=11 if airborne or action.startswith('slash') else 0
        p.path(f'M -8 28 C -16 29 -15 42 -18 52 L {-21-trail} {68+flutter} Q -13 67 -11 72 Q -5 71 -3 74 L {16+trail} {66+flutter} Q 11 47 10 30 Z','#223d36',INK,.65)
        p.path(f'M -8 31 Q -14 43 {-17-trail} {66+flutter} L -9 65 L -4 69 L {10+trail} {64+flutter} Q 8 48 8 32 Z','#3e5d47',None)
        p.path(f'M 1 33 Q -3 49 {10+trail} {64+flutter} L {16+trail} {66+flutter} Q 11 47 10 30 Z','#182f2c',None)
        p.line(f'M -9 35 Q -10 49 {-14-trail} {62+flutter}','#6f8058',.7)
        wings(p,-10,43,.85)
    # Far and near legs with distinct foreshortened strides.
    for sign in (-1,1):
        hip=(sign*(5.8 if titan else 3.6),66)
        knee=(sign*(7.6 if titan else 5)+stride*sign*5,85+stride*sign*4)
        ankle=(sign*(9 if titan else 5)+stride*sign*9,(102 if titan else 105)-stride*sign*3)
        if airborne:
            knee=(sign*10,81-sign*3+math.sin(wave)*1.2)
            ankle=(sign*17,94-sign*8)
            if action=='boost':knee=(sign*12,78-sign*2);ankle=(sign*18,88-sign*4)
            if action=='launch':knee=(sign*(5+5*t),82-sign*3*t);ankle=(sign*(6+11*t),101-t*(7+sign*8))
        if action=='land':knee=(sign*12,84-crouch);ankle=(sign*15,106-crouch)
        if action.startswith('slash'):knee=(sign*10,82+sign*2);ankle=(sign*19,99+sign*3)
        if titan:
            muscle(p,hip,knee,5.5,2.7,skin,shade,light)
            p.path(f'M {knee[0]-2.2} {knee[1]-2} Q {knee[0]} {knee[1]-4} {knee[0]+2.1} {knee[1]-1} L {knee[0]+1.7} {knee[1]+2} L {knee[0]-1.3} {knee[1]+2} Z',shade,None)
            muscle(p,knee,ankle,3.1,1.4,skin,shade,light,True)
            p.path(f'M {ankle[0]-1.7} {ankle[1]-2} Q {ankle[0]-3} {ankle[1]+1} {ankle[0]-2.2} {ankle[1]+3} L {ankle[0]+5.8} {ankle[1]+3} Q {ankle[0]+6.7} {ankle[1]+1} {ankle[0]+1.7} {ankle[1]} L {ankle[0]+1.5} {ankle[1]-2} Z',skin)
            for dx in (2,3.4,4.8):p.line(f'M {ankle[0]+dx} {ankle[1]+1.1} L {ankle[0]+dx+.2} {ankle[1]+2.5}',shade,.35)
        else:
            pants(p,hip,knee,3.6,2.2,sign==1)
            boot(p,knee,ankle,sign==1)
    if titan:
        p.path('M -4 27 Q -11 28 -16 31 C -20 32 -20 39 -16.5 43 L -12 48 Q -10 58 -10.6 65 L -6 72 L 5.7 72 L 10.8 65 Q 9.5 56 12 48 L 17.7 41 Q 21 33 15 31 L 5 27 Z',skin,INK,.8)
        p.path('M 7 31 Q 15 33 16 39 L 11 46 Q 9 56 9.8 64 L 5 70 L 1 66 Q 5 56 4 46 Z',shade,None)
        p.path('M -15.5 35 Q -9 31 -.5 35 L -1 42 Q -8 45 -14.7 40 Z',light,None)
        p.path('M 1 35 Q 9 31.5 15 35 L 14 40 Q 8 44 1 42 Z',light,None)
        p.line('M -15 40 Q -8 44.8 -.5 42.5 L -.3 35',shade,.75)
        p.line('M 1 42.5 Q 9 44 15 40',shade,.7)
        p.line('M -8 30.5 L -.5 33 L 7 30',shade,.65)
        for sign in (-1,1):
            for k,y in enumerate((46,51,56)):
                p.path(f'M {sign*.8} {y-1} Q {sign*3} {y-2} {sign*4.4} {y} L {sign*3.6} {y+3} L {sign*.8} {y+3.1} Z',light,None)
                p.line(f'M {sign*.8} {y+3.5} L {sign*3.6} {y+3.1}',shade,.5)
            p.line(f'M {sign*11.2} 46 Q {sign*7.6} 49 {sign*6.7} 54 L {sign*6} 60',shade,.65)
            for k in range(3):p.line(f'M {sign*(10.8-k*.6)} {46+k*2.7} L {sign*(7.3-k*.2)} {48+k*2.7}',shade,.45)
        p.line('M -.2 44 L -.2 59',shade,.4)
        # Continuous, featureless lower anatomy, without a shorts-shaped contour.
        p.path('M -9.3 60 Q -4 62 0 62 Q 5 62 9.5 60 L 9.9 65 L 5.2 71.3 L -5.4 71.3 L -9.8 65 Z',skin,None)
        p.line('M -8.8 59 Q -6.5 62 -3.3 64',shade,.5)
        p.line('M 8.7 59 Q 7 61.5 4.5 63',shade,.5)
        p.ellipse(.3,60.3,.5,.6,shade)
    else:
        # Short open jacket, shirt, hip wrap, harness and chest pockets.
        p.path('M -3 28 L -10 30 L -12 34 L -9 48 L -7 52 L 8 52 L 10 45 L 10 32 L 4 28 Z','#e5dec9',INK,.6)
        p.path('M -1 31 L 3.8 31 L 4.7 48 L 1 51 L -1.3 46 Z','#b5b9a8',None)
        p.path('M -10 30 L -3.4 28 L -4.3 38 L -1 45 L -4 48 L -9.7 46 L -11.5 35 Z','#ac8053')
        p.path('M 3 28 L 9 30 L 11 35 L 8.4 47 L 3.5 48 L 1 45 L 4.6 38 Z','#987046')
        p.path('M 7 31 L 10.2 33 L 8.4 46 L 5.6 46 Z','#674f38',None)
        p.path('M -3.4 28 L -7.3 31 L -5.8 35.5 L -8 36.8 L -4.2 41 L -3.3 36 Z','#dbc18a',INK,.4)
        p.path('M 3 28 L 6.6 31 L 5 35.5 L 7.3 37 L 3.9 41 L 3.2 36 Z','#c7a571',INK,.4)
        p.path('M -9.4 37.2 L -5.1 37.2 L -5.4 41 L -8.9 41 Z','#89643f',INK,.4)
        p.line('M -8.9 38 L -5.4 38','#dbc39a',.4)
        p.path('M 5.3 37.2 L 8.7 37 L 8.2 41 L 5.1 41 Z','#bc945e',INK,.35)
        p.ellipse(-7,38.5,.35,.35,'#dfcd9e');p.ellipse(6.7,38.4,.35,.35,'#e2d09e')
        p.path('M -7.2 49 L 6.6 49 L 8.5 65 L -7.4 66 L -8.7 58 Z','#5e5144')
        p.path('M -7.7 51 L 6.9 51 L 7.5 56 L -8 56 Z','#94806a',None)
        p.line('M -7 57 L 6.8 57','#b29a77',.6)
        p.path('M -7.5 45 L 6.5 59 L 5.4 60 L -8.5 46 Z','#3e3933',None)
        p.path('M 7.1 45 L -6 60 L -4.8 61 L 8.2 46 Z','#514438',None)
        p.path('M -8.5 59 L 8 59 L 8 61.3 L -8.2 61.3 Z','#2f3530',INK,.3)
        p.path('M -1.2 58.5 L 2.1 58.5 L 2.1 61.6 L -1.2 61.6 Z','#baa77e',INK,.35)
        p.path('M -.4 59.2 L 1.4 59.2 L 1.4 60.8 L -.4 60.8 Z','#414540',None)
        # Perspective blade racks and cylindrical gas bottles, separate from body silhouette.
        for side in (-1,1):
            p.push(lambda x,y:(x*side,y))
            p.path('M 8 56 L 12 56 L 17 73 L 12.5 75 L 7.5 59 Z','#364747',INK,.55)
            p.path('M 9.1 58 L 11.4 58 L 15.3 72.2 L 13.4 73 Z','#9fafaa',None)
            for dx in (0,1):p.line(f'M {9.5+dx} 59 L {13.4+dx} 72','#dce3d5',.3)
            p.path('M 11.7 55.3 Q 14.8 53.8 15.8 56.4 L 18 64.8 Q 17.9 66.7 15.5 66.8 L 12 58 Z','#687d78',INK,.45)
            p.line('M 13 56 L 16 64.7','#e0e2c8',.7)
            p.line('M 9 58 L 6 59','#c7c6aa',.65);p.pop()
    hands=[(-18.8,67),(18.5,63)] if titan else [(-15.5,57),(15,54)]
    elbows=[(-20,48),(20,44)] if titan else [(-15.8,44),(16,42)]
    if action=='run':
        hands=[(-14,44-stride*10),(14,44+stride*10)];elbows=[(-17,42),(16,43)]
    if airborne:
        hands=[(-25,37),(22,34)];elbows=[(-17,35),(15,39)]
        if action=='boost':hands=[(-18,48),(20,31)];elbows=[(-17,37),(15,39)]
        if action=='launch':hands=[(-19-6*t,54-17*t),(19+3*t,53-19*t)];elbows=[(-16,41),(16,40)]
    if action=='windup':
        hands=[(-25,45-30*t),(26,37-25*t)];elbows=[(-24,34),(24,30)]
    if action=='attack':
        hands=[(-24+19*t,13+58*t),(26-22*t,12+55*t)];elbows=[(-25+10*t,31+17*t),(24-8*t,30+19*t)]
    if action=='hurt':hands=[(-25,43),(24,41)];elbows=[(-20,39),(20,37)]
    if action=='land':hands=[(-23,59),(21,57)];elbows=[(-17,44),(16,44)]
    if action.startswith('slash'):
        ang=(-2.6+t*4.7)*(1 if action=='slash1' else -1)
        hands=[(math.cos(ang)*23,44+math.sin(ang)*20),(-math.cos(ang)*23,44+math.sin(ang+.6)*19)]
        elbows=[(-16,37+(hands[0][1]-37)*.4),(16,37+(hands[1][1]-37)*.4)]
    for j,side in enumerate((-1,1)):
        shoulder=(side*(16.5 if titan else 10),34)
        elbow=elbows[j];hand=hands[j]
        if titan:
            muscle(p,shoulder,elbow,4.6,2.3,skin,shade,light)
            muscle(p,elbow,hand,3.4,1.4,skin,shade,light,True)
            p.path(f'M {hand[0]-1.7} {hand[1]-1} Q {hand[0]-3.5} {hand[1]+.5} {hand[0]-3.3} {hand[1]+2.4} L {hand[0]-2.2} {hand[1]+2.1} L {hand[0]-2.1} {hand[1]+5.7} L {hand[0]-1.1} {hand[1]+6.3} L {hand[0]-.4} {hand[1]+5.7} L {hand[0]+.2} {hand[1]+6.2} L {hand[0]+1} {hand[1]+5.5} L {hand[0]+1.7} {hand[1]+5.7} L {hand[0]+2.3} {hand[1]+3.6} L {hand[0]+1.5} {hand[1]-1} Z',skin,INK,.45)
            for dx in (-1.1,0,1):p.line(f'M {hand[0]+dx} {hand[1]+1.8} L {hand[0]+dx+.1} {hand[1]+5.3}',shade,.35)
        else:
            sleeve(p,shoulder,elbow,3.2,2.6,j==1);sleeve(p,elbow,hand,2.6,1.6,j==1)
            p.ellipse(hand[0],hand[1],1.7,2.1,'#ceb08b',INK,.45)
            blade_angle=-2.05 if side<0 else -1.15
            if airborne:blade_angle=-2.45 if side<0 else -.55
            if action.startswith('slash'):blade_angle=ang+(.2 if j==0 else 2.8)
            sword(p,hand,blade_angle,18 if action.startswith('slash') or action=='boost' else 22)
            if j==0:wings(p,shoulder[0]-1,shoulder[1]+4,.42)
    if titan:titan_head(p,variant,t)
    else:
        p.path('M -4 28 L 0 30 L 3.8 28 L 5.2 31.5 L .3 33 L -5.4 31 Z','#2d453c',INK,.5)
        scout_head(p,variant,.025 if action!='hurt' else -.04)
    if action=='fall':p.pop()
    p.pop()
    if variant in (1,2) and titan or variant==1 and not titan:p.pop()
    if export:p.export(MASTERS/kind/(f'v{variant}_{action}_{f}.svg'))
    return p.image()


def font(size):
    try:return ImageFont.truetype('C:/Windows/Fonts/segoeui.ttf',size)
    except OSError:return ImageFont.load_default()


def main():
    ART.mkdir(exist_ok=True)
    for kind,actions in [('scout',SCOUT),('titan',TITAN)]:
        for variant in range(3):
            folder=DEST/'animation'/kind if variant==0 else DEST/'animation'/(kind+'_v'+str(variant))
            folder.mkdir(parents=True,exist_ok=True)
            for action,n in actions.items():
                for f in range(n):pose(kind,action,f,n,variant,True).save(folder/f'{action}_{f}.png')
    for f in range(4):pose('titan','walk',f,4).save(DEST/f'titan/main/walk_{f}.png')
    # Side-by-side proof: same rendered size, no mock-up filters.
    cover=Image.new('RGB',(1440,850),'#111c23');d=ImageDraw.Draw(cover)
    d.text((48,27),'WINGS OF FREEDOM  /  CAST REDRAW',font=font(28),fill='#e9ddbc')
    d.text((48,72),'LOCAL CEL ART  ·  192 × 224 RGBA  ·  THREE SCOUTS / THREE PURE TITANS',font=font(16),fill='#8fa3a7')
    for i,(kind,var,label) in enumerate([('scout',0,'SCOUT / SHORT HAIR'),('scout',1,'SCOUT / PONYTAIL'),('scout',2,'SCOUT / BLOND'),('titan',0,'PURE / GRIN'),('titan',1,'PURE / HOLLOW'),('titan',2,'PURE / LONG HAIR')]):
        x=30+i*235
        d.rounded_rectangle((x,120,x+220,530),radius=9,fill='#203139',outline='#33494d')
        im=pose(kind,'idle',0,4,var).resize((288,336),Image.Resampling.LANCZOS)
        cover.paste(im,(x-34,159),im)
        d.text((x+13,495),label,font=font(12),fill='#c5c8b4')
    for i,(kind,action,f,n) in enumerate([('scout','flight',2,4),('scout','slash1',2,6),('scout','land',0,4),('titan','windup',3,4),('titan','attack',2,4),('titan','walk',2,6)]):
        x=40+i*235;im=pose(kind,action,f,n)
        cover.paste(im,(x+8,560),im);d.text((x+30,799),action.upper(),font=font(14),fill='#a4b3ad')
    cover.save(ART/f'cast-redraw-{VERSION}.png')
    before=Image.open(ROOT/'artifacts/figures-0.5.0.png')
    compare=Image.new('RGB',(1200,630),'#142329');dr=ImageDraw.Draw(compare)
    dr.text((40,25),'PREVIOUS',font=font(22),fill='#9ca7a0');dr.text((630,25),'REDRAW  0.5.1',font=font(22),fill='#e6cf91')
    for x,crop in [(55,(10,100,202,324)),(325,(604,100,796,324))]:
        old=before.crop(crop).resize((288,336),Image.Resampling.LANCZOS);compare.paste(old,(x,140))
    for x,kind in [(620,'scout'),(905,'titan')]:
        im=pose(kind,'idle',0,4).resize((288,336),Image.Resampling.LANCZOS);compare.paste(im,(x,140),im)
    compare.save(ART/f'cast-comparison-{VERSION}.png')
    # One sheet per actor keeps action labels and all base frames easy to inspect.
    for kind,actions in [('scout',SCOUT),('titan',TITAN)]:
        sheet=Image.new('RGB',(1280,80+len(actions)*248),'#142329');ds=ImageDraw.Draw(sheet)
        ds.text((28,20),kind.upper()+' / ALL BASE ACTION FRAMES',font=font(23),fill='#e7d6aa')
        for row,(action,n) in enumerate(actions.items()):
            ds.text((15,100+row*248),action,font=font(13),fill='#b4bfb2')
            for f in range(n):
                im=pose(kind,action,f,n);sheet.paste(im,(110+f*192,84+row*248),im)
        sheet.save(ART/f'{kind}-actions-{VERSION}.png')
    frames=list((DEST/'animation').rglob('*.png'))
    clipped=[]
    for path in frames:
        im=Image.open(path);bounds=im.getbbox()
        assert im.mode=='RGBA' and im.size==(192,224) and bounds, path
        if bounds[0]==0 or bounds[1]==0 or bounds[2]==192 or bounds[3]==224:
            clipped.append(path.relative_to(DEST).as_posix())
    audit={'action_frames':len(frames),'size':[192,224],'clipped':clipped,
           'variants':{p.name:len(list(p.glob('*.png'))) for p in (DEST/'animation').iterdir() if p.is_dir()}}
    (ART/f'cast-asset-audit-{VERSION}.json').write_text(json.dumps(audit,indent=2),encoding='utf-8')
    assert len(frames)==204 and not clipped, audit
    print('204 unclipped action frames + 4 native fallbacks; 204 editable SVG masters; art previews written.')


if __name__=='__main__':main()
