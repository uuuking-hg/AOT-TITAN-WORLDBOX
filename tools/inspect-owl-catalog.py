import json
import pathlib

catalog = pathlib.Path(r'E:\OWL\config\cache\wb-v2-client\builtin\catalog.json')
data = json.loads(catalog.read_text(encoding='utf-8'))
mods = data['categories']['mods']

print('total mods:', len(mods))
print()
first = mods[0]
print('entry fields:', list(first.keys()))
print()
print(json.dumps(first, ensure_ascii=False, indent=2)[:1200])
print()

# Any steam references at all?
blob = json.dumps(mods, ensure_ascii=False)
for needle in ('steam', 'Steam', 'workshop', 'Workshop', 'steamworks'):
    print('contains', needle, ':', needle in blob)
