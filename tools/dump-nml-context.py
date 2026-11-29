import pathlib
import re

game = pathlib.Path(r'E:\OWL\gameversion\worldbox-904015500c9d')
data = (game / 'worldbox_Data/StreamingAssets/mods/NeoModLoader.dll').read_bytes()

out = pathlib.Path(r'E:\Attack On Titan MOD\artifacts')
out.mkdir(parents=True, exist_ok=True)

needle = b'nml_mods_list'
for m in re.finditer(re.escape(needle), data):
    i = m.start()
    start = max(0, i - 800)
    end = min(len(data), i + 2500)
    chunk = data[start:end].decode('utf-8', 'replace')
    target = out / 'nml-locale-context.txt'
    target.write_text(chunk, encoding='utf-8')
    print('wrote', target, len(chunk))
    break
