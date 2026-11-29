"""Check the action/frame split against the real file names.

Frame() now groups frames at load time by splitting "<action>_<frame>" on the
last underscore. If any folder uses a name that does not fit that shape, the
frames for that action would silently vanish, so verify every folder.
"""
from pathlib import Path

root = Path(r'E:\Attack On Titan MOD\src\AOT_TITAN_GRAPPLE\GameResources\aot/animation')

bad = []
actions = set()
total = 0

for folder in sorted(root.iterdir()):
    if not folder.is_dir():
        continue
    stems = [f.stem for f in folder.glob('*.png')]
    total += len(stems)
    for stem in stems:
        cut = stem.rfind('_')
        if cut <= 0:
            bad.append((folder.name, stem, 'no underscore'))
            continue
        tail = stem[cut + 1:]
        if not tail.isdigit():
            bad.append((folder.name, stem, 'tail not numeric: ' + tail))
            continue
        actions.add(stem[:cut])

print('folders checked :', len([d for d in root.iterdir() if d.is_dir()]))
print('files checked   :', total)
print('distinct actions:', len(actions))
print('unparsable      :', len(bad))
for entry in bad[:20]:
    print('   ', entry)

print()
print('sample actions:', sorted(actions)[:25])
