"""Package the mod as a BepInEx plugin.

The download contains no source: one compiled assembly plus its assets.

    AotWings/
        AotWings.dll
        settings.json
        README.md
        LICENSE.txt
        GameResources/aot/...

Install by extracting `AotWings` into `BepInEx/plugins/`.

Run tools/build-plugin.py first.

Output: artifacts/AOT_TITAN_GRAPPLE-<version>-plugin.zip
"""
from pathlib import Path
import json
import zipfile

root = Path(__file__).resolve().parent.parent
source = root / 'src/AOT_TITAN_GRAPPLE'
plugin = root / 'artifacts/plugin/AotWings'
artifacts = root / 'artifacts'

if not (plugin / 'AotWings.dll').is_file():
    raise SystemExit('Missing artifacts/plugin/AotWings. Run tools/build-plugin.py first.')

meta = json.loads((source / 'mod.json').read_text(encoding='utf-8-sig'))
version = meta['version']
target = artifacts / f'AOT_TITAN_GRAPPLE-{version}-plugin.zip'

files = [p for p in plugin.rglob('*') if p.is_file()]
files = [p for p in files if p.name not in {'.DS_Store', 'Thumbs.db'}]

with zipfile.ZipFile(target, 'w', zipfile.ZIP_DEFLATED, compresslevel=6) as archive:
    for path in sorted(files):
        archive.write(path, path.relative_to(plugin.parent).as_posix())
    for doc in ('README.md', 'CHANGELOG.md', 'LICENSE.txt'):
        path = root / doc
        if path.is_file():
            archive.write(path, f'AotWings/{doc}')

size = target.stat().st_size
print(f'version : {version}')
print(f'files   : {len(files)}')
print(f'archive : {target}')
print(f'size    : {size / (1024 * 1024):.1f} MB')
print()
print('Layout inside the zip:')
print('  AotWings/AotWings.dll        <- all code, compiled')
print('  AotWings/GameResources/      <- art and audio')
print('  AotWings/settings.json')
print('  AotWings/README.md, LICENSE.txt')
