"""Package the mod for release.

Builds a plain zip of the installable mod folder: Code, GameResources,
mod.json and settings.json at the archive root, which is the layout the mod
loader expects when the zip is unpacked into `mods/`. Documentation travels
alongside so a player who downloads the zip can read what it does.

The Code that ships is the comment-free copy produced by strip-comments.py, not
the working tree: the working sources carry the design rationale for every guard
in the mod, and that is not something to hand out with the download. Behaviour is
identical - only comments differ - and this script refuses to package a release
copy that is stale or missing.

Run tools/strip-comments.py first, then: python tools/package-release.py
Output: artifacts/AOT_TITAN_GRAPPLE-<version>.zip
"""
from pathlib import Path
import json
import sys
import zipfile

root = Path(__file__).resolve().parent.parent
source = root / 'src/AOT_TITAN_GRAPPLE'
release = root / 'src/AOT_TITAN_GRAPPLE_Release'
artifacts = root / 'artifacts'
assets = ('GameResources', 'mod.json', 'settings.json')
# Kept at the repository root, copied into the archive root next to mod.json.
docs = ('README.md', 'CHANGELOG.md', 'LICENSE.txt')

if not (release / 'Code').is_dir():
    raise SystemExit('Missing release source. Run tools/strip-comments.py first.')

# The release copy must be at least as new as the working tree, or it is stale
# and would ship old code with new comments stripped. strip-comments.py rewrites
# every file in the copy, so all of its timestamps post-date the copy step and
# the oldest one is still newer than any working source.
newest_source = max(p.stat().st_mtime for p in (source / 'Code').glob('*.cs'))
oldest_release = min(p.stat().st_mtime for p in (release / 'Code').glob('*.cs'))
if newest_source > oldest_release:
    raise SystemExit('Release copy is stale. Re-run tools/strip-comments.py.')

meta = json.loads((source / 'mod.json').read_text(encoding='utf-8-sig'))
version = meta['version']
name = meta['name']
author = meta['author']

artifacts.mkdir(parents=True, exist_ok=True)
target = artifacts / f'AOT_TITAN_GRAPPLE-{version}.zip'

files = [(p, 'Code') for p in (release / 'Code').glob('*.cs')]
for entry in assets:
    path = source / entry
    if path.is_dir():
        files.extend((p, entry) for p in path.rglob('*') if p.is_file())
    elif path.is_file():
        files.append((path, entry))

skip = {'.DS_Store', 'Thumbs.db'}
files = [(p, r) for p, r in files
         if p.name not in skip and not p.name.endswith(('.tmp', '.bak', '.orig'))]

with zipfile.ZipFile(target, 'w', zipfile.ZIP_DEFLATED, compresslevel=6) as archive:
    for path, base in sorted(files):
        if base == 'Code':
            archive.write(path, 'Code/' + path.name)
        else:
            archive.write(path, path.relative_to(source).as_posix())
    for doc in docs:
        path = root / doc
        if path.is_file():
            archive.write(path, doc)

size = target.stat().st_size
print(f'name     : {name}')
print(f'author   : {author}')
print(f'version  : {version}')
print(f'code     : comment-free copy ({len(list((release / "Code").glob("*.cs")))} files)')
print(f'files    : {len(files)}')
print(f'docs     : {", ".join(d for d in docs if (root / d).is_file())}')
print(f'archive  : {target}')
print(f'size     : {size / (1024 * 1024):.1f} MB')
