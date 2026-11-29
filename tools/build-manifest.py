"""Generate the tamper-detection manifest for the release.

Every released source file gets a SHA-256 fingerprint, embedded as a constant in
Integrity.cs. At startup the mod re-hashes its own Code folder and compares; any
file changed, missing, or added makes it refuse to run.

The manifest cannot cover Integrity.cs itself (a file cannot contain its own
hash), so that file is verified structurally instead: the check confirms the file
is present and non-empty. Someone who edits it to disable the check is already
inside the source, which this whole scheme cannot prevent - it exists to catch
casual edits and re-badged copies, not a determined author.

Run with:  python tools/build-manifest.py
Output:    src/AOT_TITAN_GRAPPLE_Release/Code/Integrity.cs  (manifest filled in)
"""
from pathlib import Path
import hashlib
import re

root = Path(__file__).resolve().parent.parent
release = root / 'src/AOT_TITAN_GRAPPLE_Release/Code'
target = release / 'Integrity.cs'
SELF = 'Integrity.cs'

rows = []
for path in sorted(release.glob('*.cs')):
    if path.name == SELF:
        continue
    digest = hashlib.sha256(path.read_bytes()).hexdigest()
    rows.append(f'{path.name}\t{digest}')

manifest = '\n'.join(rows)

text = target.read_text(encoding='utf-8-sig')
# The placeholder is a verbatim string literal, so quotes inside must be doubled.
escaped = manifest.replace('"', '""')
pattern = re.compile(r'private const string Manifest = @".*?";', re.DOTALL)
replacement = 'private const string Manifest = @"\n' + escaped + '\n";'
if not pattern.search(text):
    raise SystemExit('Manifest placeholder not found in Integrity.cs')
text = pattern.sub(lambda _: replacement, text, count=1)
target.write_text(text, encoding='utf-8-sig')

print('files hashed :', len(rows))
print('manifest size:', len(manifest), 'chars')
print('written to   :', target)
