"""Stamp the release copy with the tamper-detection manifest.

Two things happen here, in this order:

1. The release copy is regenerated from the working tree and stripped of comments
   (tools/strip-comments.py), then its Chinese file headers are added back
   (tools/add-headers.py).
2. Every released `.cs` gets a SHA-256 fingerprint written into Integrity.cs.

Order matters: the manifest hashes the final text of each file, so it has to run
after headers are inserted and comments removed. Re-running only the manifest step
after editing a header would leave the checksum describing the old text.

Integrity.cs itself is excluded from the manifest - a file cannot hold its own
hash - so editing it is not detected. That is a known limit, not an oversight: the
scheme stops casual edits and re-badged copies, not someone already inside the
source.

Run with:  python tools/seal-release.py
Output:    src/AOT_TITAN_GRAPPLE_Release/ sealed and ready for packaging
"""
from pathlib import Path
import hashlib
import re
import subprocess
import sys

root = Path(__file__).resolve().parent.parent
release = root / 'src/AOT_TITAN_GRAPPLE_Release/Code'
target = release / 'Integrity.cs'
SELF = 'Integrity.cs'


def run(script):
    result = subprocess.run([sys.executable, str(root / 'tools' / script)],
                            capture_output=True, text=True, encoding='utf-8', errors='replace')
    print('  ' + script + ': ' + (result.stdout or '').strip().replace('\n', ' | '))
    if result.returncode != 0:
        print('    ' + (result.stderr or '')[:400])
        raise SystemExit(script + ' failed')


# 1. Regenerate the release copy. The working tree keeps the full comments; the
#    release copy is what ships.
run('strip-comments.py')

# 2. Restore the short Chinese orientation headers.
run('add-headers.py')

# 3. Collapse the blank runs that inserting headers and stripping comments leave.
for path in release.glob('*.cs'):
    text = path.read_text(encoding='utf-8-sig')
    path.write_text(re.sub(r'\n{3,}', '\n\n', text), encoding='utf-8-sig')

# 4. Hash everything except the file that carries the hashes.
rows = []
for path in sorted(release.glob('*.cs')):
    if path.name == SELF:
        continue
    rows.append(path.name + '\t' + hashlib.sha256(path.read_bytes()).hexdigest())
manifest = '\n'.join(rows)

text = target.read_text(encoding='utf-8-sig')
pattern = re.compile(r'private const string Manifest = @".*?";', re.DOTALL)
replacement = 'private const string Manifest = @"\n' + manifest.replace('"', '""') + '\n";'
if not pattern.search(text):
    raise SystemExit('Manifest constant not found in Integrity.cs')
target.write_text(pattern.sub(lambda _: replacement, text, count=1), encoding='utf-8-sig')

print()
print('sealed files  :', len(rows))
print('manifest chars:', len(manifest))
print('excluded      :', SELF, '(holds the hashes)')
