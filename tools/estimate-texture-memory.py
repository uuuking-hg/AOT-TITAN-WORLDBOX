"""Estimate the mod's texture memory footprint.

Every PNG the mod ships is turned into a Texture2D at runtime. They are all
uncompressed RGBA32 with mipmaps disabled, so VRAM cost is width*height*4 bytes
each - nothing is shared and nothing is compressed.
"""
from pathlib import Path
import struct

root = Path(r'E:\Attack On Titan MOD\src\AOT_TITAN_GRAPPLE\GameResources\aot')

total_bytes = 0
count = 0
by_dir = {}
big = []

for png in root.rglob('*.png'):
    try:
        with open(png, 'rb') as handle:
            head = handle.read(33)
        width, height = struct.unpack('>II', head[16:24])
    except Exception:
        continue
    cost = width * height * 4
    total_bytes += cost
    count += 1
    top = png.relative_to(root).parts[0]
    agg = by_dir.setdefault(top, [0, 0])
    agg[0] += 1
    agg[1] += cost
    big.append((cost, width, height, str(png.relative_to(root))))

print('PNG files           :', count)
print('estimated VRAM      : {:.0f} MB'.format(total_bytes / (1024 * 1024)))
print()
print('By folder:')
for name, (n, cost) in sorted(by_dir.items(), key=lambda kv: -kv[1][1]):
    print('  {:12} {:6} files  {:7.1f} MB'.format(name, n, cost / (1024 * 1024)))
print()
print('Largest single textures:')
for cost, w, h, rel in sorted(big, reverse=True)[:10]:
    print('  {:5}x{:<5} {:6.2f} MB  {}'.format(w, h, cost / (1024 * 1024), rel))
