"""Add six-frame runs to every existing titan appearance without redrawing other poses."""
from pathlib import Path
import importlib.util
import json
from PIL import Image

ROOT=Path(__file__).resolve().parents[1]
OUT=ROOT/'src/AOT_TITAN_GRAPPLE/GameResources/aot/animation'

def load(name, filename):
    spec=importlib.util.spec_from_file_location(name,ROOT/'tools'/filename)
    module=importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module

if __name__=='__main__':
    cast=load('running_cast','polish-first-pixel-cast.py')
    armor=load('running_armor','make-armored-titan.py')
    audit=[]
    sheet=Image.new('RGBA',(6*160,7*160),'#334535')
    for v in range(7):
        base='titan_armored' if v==6 else 'titan'+('_v'+str(v) if v else '')
        for suffix,direction in [('',0),('_left',-1),('_right',1)]:
            folder=OUT/(base+suffix)
            folder.mkdir(parents=True,exist_ok=True)
            unique=set()
            for f in range(6):
                im=armor.pose('run',f,6,direction) if v==6 else cast.pose('titan','run',f,6,v,direction)
                assert im.size==(40,40)
                box=im.getbbox()
                assert box and box[0]>0 and box[1]>0 and box[2]<40 and box[3]<40,(folder,f,box)
                assert set(im.getchannel('A').get_flattened_data())<={0,255}
                assert im.tobytes()!=Image.open(folder/f'walk_{f}.png').convert('RGBA').tobytes()
                unique.add(im.tobytes())
                im.save(folder/f'run_{f}.png')
                if direction==1:sheet.alpha_composite(im.resize((160,160),Image.Resampling.NEAREST),(f*160,v*160))
            assert len(unique)>=4,(folder,len(unique))
            audit.append({'folder':folder.name,'frames':6,'distinct_frames':len(unique),'unclipped':True})
    sheet.convert('RGB').save(ROOT/'artifacts/titan-running-preview.png')
    (ROOT/'artifacts/titan-running-audit.json').write_text(json.dumps(audit,indent=2),encoding='utf-8')
    print(f'Generated and validated {len(audit)*6} run frames in {len(audit)} folders')
