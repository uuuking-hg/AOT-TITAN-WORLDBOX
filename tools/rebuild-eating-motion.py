"""Rebuild just eating assets with saved captive appearances. No game launch."""
from pathlib import Path
from PIL import Image,ImageDraw
import importlib.util

ROOT=Path(__file__).resolve().parents[1]
def load(name,file):
    spec=importlib.util.spec_from_file_location(name,ROOT/'tools'/file)
    module=importlib.util.module_from_spec(spec);spec.loader.exec_module(module);return module
human=load('eat_human','redraw-human-style.py')
titan=load('eat_titan','redraw-titan-motion.py')
VERSION=titan.VERSION

def main():
    count=0
    fallback=titan.miniature
    for v in range(7):
        for suffix,direction in (('',0),('_left',-1),('_right',1)):
            folder=titan.OUT/(titan.foldername(v)+suffix)
            for f in range(8):titan.pose(v,'swallow',f,8,direction).save(folder/f'swallow_{f}.png');count+=1
            titan.miniature=fallback
            for captive in ('eat','eat_guard','eat_police','eat_inheritor','eat_civilian'):
                for f in range(12):titan.eating(folder,v,direction,f,captive).save(folder/f'{captive}_{f}.png');count+=1
            for role in range(4):
                for look in range(human.LOOKS):
                    def miniature(kind,suffix,frame):
                        source=human.pose(role,look,'caught',round(frame*8/12)%8,8,direction)
                        return source.crop(source.getbbox()).resize((12,26),Image.Resampling.NEAREST)
                    titan.miniature=miniature
                    for f in range(12):
                        titan.eating(folder,v,direction,f,'detail').save(folder/f'eat_detail_{role}_{look}_{f}.png');count+=1
    # Static contact sheet and animated source playback, without game capture.
    sheet=Image.new('RGBA',(960,242),'#354435');d=ImageDraw.Draw(sheet)
    d.text((12,8),VERSION+' / RAISE - OPEN - BITE - SWALLOW / SOURCE ART',fill=human.SHINE)
    titan.miniature=lambda kind,suffix,frame:human.pose(0,2,'caught',round(frame*8/12)%8,8,1).crop((17,4,47,58)).resize((12,26),Image.Resampling.NEAREST)
    for col,f in enumerate((0,3,5,7,9,11)):
        sheet.alpha_composite(titan.eating(None,0,1,f,'detail').resize((160,160),Image.Resampling.NEAREST),(col*160,26))
    for col,f in enumerate((0,3,5,7)):
        sheet.alpha_composite(titan.pose(0,'swallow',f,8,1).crop((28,0,55,31)).resize((54,62),Image.Resampling.NEAREST),(640+col*80,178))
    sheet.convert('RGB').save(ROOT/'artifacts'/f'titan-eating-{VERSION}.png')
    frames=[]
    for step in range(70):
        t=step*.1
        canvas=Image.new('RGBA',(672,290),'#354435');draw=ImageDraw.Draw(canvas)
        draw.text((12,10),VERSION+' / EATING SOURCE ANIMATION / NOT GAME FOOTAGE',fill=human.SHINE)
        for col,v in enumerate((0,3,6)):
            if t<5.2:im=titan.eating(None,v,1,min(11,round(t/5.2*11)),'detail')
            elif t<5.9:im=titan.pose(v,'swallow',min(7,round((t-5.2)/.7*7)),8,1)
            else:im=titan.pose(v,'idle',int(t*6)%8,8,1)
            canvas.alpha_composite(im.resize((224,224),Image.Resampling.NEAREST),(col*224,36))
        frames.append(canvas.convert('RGB'))
    frames[0].save(ROOT/'artifacts'/f'titan-eating-{VERSION}.gif',save_all=True,append_images=frames[1:],duration=100,loop=0,optimize=False,disposal=2)
    print(f'Rebuilt {count} eating/swallow frames and source previews. No game checks run.')

if __name__=='__main__':main()
