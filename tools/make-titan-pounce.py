"""Derive pixel pounce poses from the existing cast; keep its palette and size."""
from pathlib import Path
import json
from PIL import Image

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / 'src/AOT_TITAN_GRAPPLE/GameResources/aot/animation'

def pose(source, squash, lean, direction, lift=0):
    result = Image.new('RGBA', source.size)
    box = source.getbbox()
    bottom = box[3] - 1
    for y in range(box[1], box[3]):
        # Feet stay planted in the warning. In flight the native actor height
        # raises the entire sprite and preserves normal world sorting.
        dest_y = round(bottom - (bottom-y)*squash) - lift
        shift = round(lean*(bottom-y)/(bottom-box[1]))*direction
        result.alpha_composite(source.crop((0,y,40,y+1)), (shift,dest_y))
    return result

def main():
    audit=[]
    preview=Image.new('RGBA',(10*160,7*160),'#344538')
    for row,base in enumerate(['titan']+[f'titan_v{i}' for i in range(1,6)]+['titan_attack']):
        for suffix,direction in [('',1),('_left',-1),('_right',1)]:
            folder=OUT/(base+suffix)
            for action,frames in [('pouncewindup',4),('pounce',6)]:
                distinct=set()
                for f in range(frames):
                    if action=='pouncewindup':
                        source=Image.open(folder/'idle_0.png').convert('RGBA')
                        im=pose(source,1-.065*f,f,direction)
                    else:
                        source=Image.open(folder/f'run_{f}.png').convert('RGBA')
                        lean=[5,8,10,10,7,4][f]
                        im=pose(source,[.88,.82,.76,.76,.82,.90][f],lean,direction,1)
                    box=im.getbbox()
                    assert box and 0<box[0]<box[2]<40 and 0<box[1]<box[3]<40,(folder,action,f,box)
                    assert set(im.getchannel('A').get_flattened_data()) <= {0,255}
                    distinct.add(im.tobytes())
                    im.save(folder/f'{action}_{f}.png')
                    if suffix=='_right':
                        col=f+(4 if action=='pounce' else 0)
                        preview.alpha_composite(im.resize((160,160),Image.Resampling.NEAREST),(col*160,row*160))
                assert len(distinct)==frames,(folder,action,len(distinct))
                audit.append({'folder':folder.name,'action':action,'frames':frames,'distinct':len(distinct),'unclipped':True})
    preview.convert('RGB').save(ROOT/'artifacts/titan-pounce-preview.png')
    (ROOT/'artifacts/titan-pounce-audit.json').write_text(json.dumps(audit,indent=2),encoding='utf-8')
    print('Generated',sum(a['frames'] for a in audit),'pounce frames for',len(audit)//2,'directional appearances')

if __name__=='__main__':main()
