"""Local 32/40 px inheritor and Attack Titan, sharing the established cast rig."""
from pathlib import Path
from PIL import Image, ImageDraw
import importlib.util
import math
import json

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT/'src/AOT_TITAN_GRAPPLE/GameResources/aot'
ART = ROOT/'artifacts'
spec = importlib.util.spec_from_file_location('cast',ROOT/'tools/polish-first-pixel-cast.py')
cast = importlib.util.module_from_spec(spec)
spec.loader.exec_module(cast)
TITAN = {'idle':4,'walk':6,'run':6,'windup':4,'attack':4,'recover':4,'hurt':4,'fall':4}
HUMAN = cast.SCOUT


def pose(kind, action, f, n, direction):
    titan = kind=='titan_attack'
    base_action = 'idle' if action=='fall' else action
    frame = 0 if action=='fall' else f
    im = cast.pose('titan' if titan else 'scout',base_action,frame,4 if action=='fall' else n,2 if titan else 0,direction)
    d = ImageDraw.Draw(im)
    t = f/max(1,n-1)
    c,y = (20,18) if titan else (16,15)
    if action=='idle' and f==1:y+=1
    if action=='recover':y+=round(1-t)
    if action=='hurt':c-=1
    if action=='run':c+=2 if titan else 1
    if action=='attack':c+=round(2*math.sin(t*math.pi))
    if not titan:
        # The same ordinary scout body and gear, distinguished by a small
        # emerald neck scarf; no permanently changed name/item silhouette.
        if action in ('flight','boost'):y-=1
        if action=='launch':y+=round(2*(1-t))
        if action=='land':y+=round(2*(1-t))
        if action.startswith('slash'):pass
        d.line((c-2,y-5,c+2,y-5),fill='#38745e')
        d.line((c+1,y-4,c+2,y-2),fill='#245647')
    else:
        # Keep the original body/limbs. Just redraw the small head as the
        # Attack Titan: swept long dark hair, pointed ears, exposed tooth jaw.
        hy=y-10
        d.rectangle((c-5,hy-4,c+5,hy+6),fill=(0,0,0,0))
        hair,shade,skin='#353331','#8c5946','#b67d5d'
        d.polygon([(c-3,hy-4),(c+2,hy-4),(c+4,hy-2),(c+5,hy+5),
                   (c+2,hy+6),(c-4,hy+5),(c-5,hy)],fill=hair)
        d.polygon([(c-3,hy-1),(c+3,hy-1),(c+3,hy+2),(c+1,hy+4),
                   (c-1,hy+4),(c-3,hy+2)],fill=skin)
        d.line((c-3,hy-2,c+2,hy-3),fill=hair,width=2)
        if direction:
            front=c+direction*3
            d.point((front,hy),fill='#171717')
            d.point((front+direction,hy+1),fill=skin)
            d.line((front-direction*2,hy+2,front,hy+2),fill='#e3d5b1')
            d.point((front-direction,hy+3),fill=shade)
            rear=c-direction*3
            d.point((rear-direction,hy),fill=skin)
            d.point((rear-direction*2,hy-1),fill=shade)
        else:
            d.point((c-2,hy),fill='#171717');d.point((c+2,hy),fill='#171717')
            d.line((c-3,hy+2,c+3,hy+2),fill='#e3d5b1')
            d.point((c,hy+2),fill=shade)
            d.line((c-1,hy+3,c+1,hy+3),fill=shade)
            d.point((c-5,hy),fill=skin);d.point((c+5,hy),fill=skin)
        # Shoulder and abdominal highlights read as a trained fighter at map zoom.
        d.line((c-4,y-2,c-1,y-2),fill='#cf9e76')
        d.line((c+1,y-2,c+4,y-2),fill='#cf9e76')
        if action=='hurt':
            px=im.load()
            for yy in range(40):
                for xx in range(40):
                    r,g,b,a=px[xx,yy]
                    if a and (r,g,b)!=(23,23,23):px[xx,yy]=(min(255,r+10),g,b,255)
        if action=='fall':im=im.rotate(-90*t,resample=Image.Resampling.NEAREST,center=(20,20))
    return im


def main():
    counts={}
    for kind,actions in (('titan_attack',TITAN),('scout_inheritor',HUMAN)):
        for suffix,direction in (('',0),('_left',-1),('_right',1)):
            folder=OUT/'animation'/(kind+suffix);folder.mkdir(parents=True,exist_ok=True)
            counts[folder.name]=0
            for action,n in actions.items():
                for f in range(n):
                    im=pose(kind,action,f,n,direction)
                    box=im.getbbox();assert box
                    assert box[0]>0 and box[1]>0 and box[2]<im.width and box[3]<im.height,(kind,action,f,box)
                    assert {p[3] for p in im.get_flattened_data()}<={0,255}
                    im.save(folder/f'{action}_{f}.png');counts[folder.name]+=1
    icon=Image.new('RGBA',(32,32));d=ImageDraw.Draw(icon)
    d.polygon([(7,28),(8,20),(12,17),(20,17),(24,20),(25,28)],fill='#493b32')
    d.polygon([(9,27),(10,21),(14,18),(18,18),(22,21),(23,27)],fill='#b67d5d')
    d.polygon([(10,5),(21,5),(24,10),(24,21),(20,20),(12,20),(8,21),(8,10)],fill='#353331')
    d.polygon([(11,10),(21,9),(21,16),(18,20),(14,20),(11,16)],fill='#b67d5d')
    d.point((12,12),fill='#171717');d.point((20,12),fill='#171717')
    d.line((12,16,20,16),fill='#e3d5b1',width=2)
    d.line((16,16,16,17),fill='#8c5946')
    d.polygon([(18,2),(14,9),(17,9),(15,14),(23,6),(19,6)],fill='#e5c16a')
    icon.save(OUT/'icons/attack.png')
    flash=Image.new('RGBA',(32,64));d=ImageDraw.Draw(flash)
    d.polygon([(19,1),(8,26),(14,26),(7,48),(17,37),(13,63),(26,29),(20,31),(26,10),(20,15)],fill='#bc813b')
    d.polygon([(19,3),(11,25),(17,24),(11,43),(20,33),(16,55),(23,32),(18,34),(23,15),(18,20)],fill='#efd08a')
    d.line([(19,8),(15,24),(19,23),(15,37),(20,33)],fill='#fff0c0',width=2)
    (OUT/'effects').mkdir(exist_ok=True);flash.save(OUT/'effects/shift_lightning.png')
    sheet=Image.new('RGBA',(950,600),'#334535');d=ImageDraw.Draw(sheet)
    d.text((20,15),'ATTACK TITAN / SPECIAL HUMAN INHERITOR / LOCAL PIXEL CAST',fill='#e3d5b1')
    for row,kind in enumerate(('scout_inheritor','titan_attack')):
        for col,direction in enumerate((-1,0,1)):
            im=pose(kind,'idle',0,4,direction).resize((160,160),Image.Resampling.NEAREST)
            sheet.alpha_composite(im,(20+col*190,45+row*190))
        d.text((610,110+row*190),kind.upper(),fill='#e3d5b1')
    sheet.alpha_composite(icon.resize((96,96),Image.Resampling.NEAREST),(630,380))
    sheet.alpha_composite(flash.resize((64,128),Image.Resampling.NEAREST),(790,80))
    for i,action in enumerate(('idle','walk','run','windup','attack','recover','hurt','fall')):
        sheet.alpha_composite(pose('titan_attack',action,2,TITAN[action],1).resize((80,80),Image.Resampling.NEAREST),(15+i*115,455))
        d.text((20+i*115,550),action.upper(),fill='#e3d5b1')
    sheet.convert('RGB').save(ART/'attack-shifter-preview.png')
    audit={'frames':sum(counts.values()),'counts':counts,'sizes':[32,40],'alpha':'binary','clipped':[],
           'source':'local drawing on established cast','effect':'pixel lightning','preview':'attack-shifter-preview.png'}
    (ART/'attack-shifter-audit.json').write_text(json.dumps(audit,indent=2),encoding='utf-8')
    print(json.dumps(audit))

if __name__=='__main__':main()
