"""Enlarged source faces and whole soldiers; no game launch or tests."""
from pathlib import Path
from PIL import Image,ImageDraw
import importlib.util

ROOT=Path(__file__).resolve().parents[1]
spec=importlib.util.spec_from_file_location('human_style',ROOT/'tools/redraw-human-style.py')
human=importlib.util.module_from_spec(spec);spec.loader.exec_module(human)
sheet=Image.new('RGBA',(768,684),'#354435');d=ImageDraw.Draw(sheet)
d.text((16,12),human.VERSION+' / TWELVE FACE GEOMETRIES / SOURCE ART',fill=human.SHINE)
for look in range(human.LOOKS):
    col,row=look%6,look//6
    front=human.pose(0,look,'idle',0,8,0)
    sheet.alpha_composite(front.crop((20,4,44,29)).resize((120,125),Image.Resampling.NEAREST),(col*128+4,36+row*310))
    left=human.pose(0,look,'idle',0,8,-1)
    sheet.alpha_composite(left.crop((20,4,44,29)).resize((96,100),Image.Resampling.NEAREST),(col*128+16,166+row*310))
    whole=human.pose(0,look,'flight',2,12,1)
    sheet.alpha_composite(whole.resize((80,80),Image.Resampling.NEAREST),(col*128+24,260+row*310))
sheet.convert('RGB').save(ROOT/'artifacts'/f'human-faces-{human.VERSION}.png')
print('Saved human face source preview.')
