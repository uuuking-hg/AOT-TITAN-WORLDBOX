"""Break down texture memory by folder, to find what actually costs the most.

`animation` is 99% of the footprint, but not all of it is equally reachable:
`scout_detail_*` folders are 240 variants that only load when a specific
appearance is drawn. This separates the always-loaded groups from the
appearance-dependent ones so the cost is attributable.
"""
from pathlib import Path
import struct

root = Path(r'E:\Attack On Titan MOD\src\AOT_TITAN_GRAPPLE\GameResources\aot/animation')

groups = {
    'titan base (always)': [],
    'titan variants (per look)': [],
    'scout base (always)': [],
    'scout_detail (per appearance)': [],
    'other': [],
}

for folder in sorted(root.iterdir()):
    if not folder.is_dir():
        continue
    name = folder.name
    frames = list(folder.glob('*.png'))
    cost = 0
    for f in frames:
        head = open(f, 'rb').read(33)
        w, h = struct.unpack('>II', head[16:24])
        cost += w * h * 4
    if name.startswith('scout_detail') or name.startswith('eat_detail'):
        groups['scout_detail (per appearance)'].append((name, len(frames), cost))
    elif name.startswith('titan'):
        key = 'titan base (always)' if name in ('titan', 'titan_left', 'titan_right') else 'titan variants (per look)'
        groups[key].append((name, len(frames), cost))
    elif name.startswith('scout'):
        key = 'scout base (always)' if name in ('scout', 'scout_left', 'scout_right') else 'scout_detail (per appearance)'
        groups[key].append((name, len(frames), cost))
    else:
        groups['other'].append((name, len(frames), cost))

print('{:32} {:>4} {:>7} {:>9}'.format('group', 'dirs', 'frames', 'MB'))
print('-' * 58)
for key, entries in groups.items():
    dirs = len(entries)
    frames = sum(e[1] for e in entries)
    cost = sum(e[2] for e in entries)
    print('{:32} {:>4} {:>7} {:>9.1f}'.format(key, dirs, frames, cost / (1024 * 1024)))
