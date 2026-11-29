import pathlib
import re

game = pathlib.Path(r'E:\OWL\gameversion\worldbox-904015500c9d')
dll = game / 'worldbox_Data/StreamingAssets/mods/NeoModLoader.dll'
data = dll.read_bytes()

marker = '模组'.encode('utf-8')
i = data.find(marker)
start = data.rfind(b'{', max(0, i - 3000), i)
end = data.find(b'}', i) + 1
chunk = data[start:end].decode('utf-8', 'replace')

out = pathlib.Path(r'E:\Attack On Titan MOD\artifacts')
out.mkdir(parents=True, exist_ok=True)
target = out / 'nml-zh-locale.json'
target.write_text(chunk, encoding='utf-8')
print('saved', target, len(chunk), 'chars')

import json
try:
    entries = json.loads(chunk)
except Exception as exc:
    print('not valid json:', exc)
    raise SystemExit

for key, value in list(entries.items())[:25]:
    print('  {:32} {}'.format(key, str(value).replace('\n', ' ')[:64]))
