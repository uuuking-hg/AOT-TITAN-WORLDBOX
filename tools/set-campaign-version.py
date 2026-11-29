from pathlib import Path
import json
root=Path(__file__).resolve().parents[1]
mod=root/'src/AOT_TITAN_GRAPPLE'
for name in ['Code/Main.cs','Code/Hud.cs','Code/Diagnostics.cs','mod.json']:
    p=mod/name
    p.write_text(p.read_text(encoding='utf-8-sig').replace('0.8.3','0.9.0'),encoding='utf-8')
p=mod/'mod.json'
data=json.loads(p.read_text(encoding='utf-8'))
data['description']='WorldBox 0.51.2: campaign economy, facilities, research, veteran corps, field expeditions and native world-save progress. F8: campaign command.'
p.write_text(json.dumps(data,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
print('Campaign milestone version 0.9.0')
