"""Review source rigs at pixel scale. These are not in-game captures."""
from pathlib import Path
from PIL import Image,ImageDraw
import importlib.util
import math

ROOT=Path(__file__).resolve().parents[1];ART=ROOT/'artifacts'
def load(name,path):
    spec=importlib.util.spec_from_file_location(name,ROOT/'tools'/path)
    module=importlib.util.module_from_spec(spec);spec.loader.exec_module(module);return module
human=load('cast_human','redraw-human-style.py')
titan=load('cast_titan','redraw-titan-motion.py')
VERSION=human.VERSION
LABELS=['CROPPED / LEAN','TOUSLED / NARROW','LONG / SLENDER','BALD / BROAD',
        'PARTED / LONG JAW','CURLY / HEAVY','ARMORED / PLATES','ATTACK / FIGHTER','COLOSSAL / MUSCLE']
sheet=Image.new('RGBA',(1080,508),'#354435');d=ImageDraw.Draw(sheet)
d.text((16,10),VERSION+' / TITAN SOURCE MODELS / NOT GAME FOOTAGE',fill=human.SHINE)
for v in range(9):
    col,row=v%5,v//5
    im=titan.pose(v,'idle',0,8,1).resize((216,216),Image.Resampling.NEAREST)
    sheet.alpha_composite(im,(col*216,30+row*238))
    d.text((col*216+12,30+row*238+215),LABELS[v],fill=human.SHINE)
sheet.convert('RGB').save(ART/f'titan-models-{VERSION}.png')

sheet=Image.new('RGBA',(1152,568),'#354435');d=ImageDraw.Draw(sheet)
for row,(kind,action,n) in enumerate((('human','run',12),('human','slashair1',12),('titan','walk',12),('titan','pounce',12))):
    d.text((10,row*142+4),kind.upper()+' / '+action.upper(),fill=human.SHINE)
    for f in range(n):
        im=human.pose(0,1,action,f,n,1) if kind=='human' else titan.pose(0,action,f,n,1)
        sheet.alpha_composite(im.resize((112,112),Image.Resampling.NEAREST),(f*96-8,row*142+23))
sheet.convert('RGB').save(ART/f'cast-motion-frames-{VERSION}.png')

frames=[]
for f in range(96):
    t=f*.05
    im=Image.new('RGBA',(960,526),'#354435');d=ImageDraw.Draw(im)
    d.text((16,10),VERSION+' / SOURCE ANIMATION PLAYBACK / NOT GAME FOOTAGE',fill=human.SHINE)
    r=int(t*1.3*12)%12;fly=int(t*1.05*12)%12;walk=int(t*.75*12)%12;run=int(t*1.3*12)%12
    a=t%2.4
    if a<.6:act='windup';idx=min(7,round(a/.6*7))
    elif a<1.08:act='attack';idx=min(7,round((a-.6)/.48*7))
    else:act='idle';idx=int(t*6)%8
    b=t%3
    if b<1.4:ca='sweepwindup';ci=min(7,round(b/1.4*7))
    elif b<2.2:ca='sweep';ci=min(7,round((b-1.4)/.8*7))
    else:ca='idle';ci=int(t*4)%8
    cells=[(human.pose(0,1,'run',r,12,1),'HUMAN / RUN'),
           (human.pose(0,7,'flight',fly,12,1),'HUMAN / ODM'),
           (titan.pose(0,'walk',walk,12,1),'PURE / WEIGHT SHIFT'),
           (titan.pose(6,'run',run,12,1),'ARMORED / CHARGE'),
           (titan.pose(7,act,idx,8,1),'ATTACK / WINDUP & STRIKE'),
           (titan.pose(8,ca,ci,8,1),'COLOSSAL / SWEEP')]
    for i,(sprite,label) in enumerate(cells):
        x,y=(i%3)*320,(i//3)*242+30
        size=224
        im.alpha_composite(sprite.resize((size,size),Image.Resampling.NEAREST),(x+48,y))
        d.text((x+18,y+222),label,fill=human.SHINE)
    frames.append(im.convert('RGB'))
frames[0].save(ART/f'cast-motion-{VERSION}.gif',save_all=True,append_images=frames[1:],duration=50,loop=0,disposal=2,optimize=False)
print('Saved titan lineup, action sheet and animated source preview.')
