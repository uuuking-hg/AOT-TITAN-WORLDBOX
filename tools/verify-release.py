"""Verify what actually landed in the release archive.

Checks the shipped Code folder against the manifest embedded in the shipped
Integrity.cs, so a mismatch introduced between sealing and zipping is caught here
rather than by a player whose game refuses to start.
"""
from pathlib import Path
import hashlib
import re
import zipfile

root = Path(r'E:\Attack On Titan MOD')
archive = zipfile.ZipFile(root / 'artifacts/AOT_TITAN_GRAPPLE-1.0.0.zip')
names = archive.namelist()
SELF = 'Integrity.cs'

code = [n for n in names if n.startswith('Code/') and n.endswith('.cs')]
print('archive     :', (root / 'artifacts/AOT_TITAN_GRAPPLE-1.0.0.zip').name)
print('entries     :', len(names))
print('Code files  :', len(code))

text = archive.read('Code/' + SELF).decode('utf-8-sig')
match = re.search(r'private const string Manifest = @"(.*?)";', text, re.DOTALL)
manifest = match.group(1).replace('""', '"') if match else ''
expected = {}
for row in manifest.split('\n'):
    row = row.strip()
    if not row:
        continue
    name, _, digest = row.partition('\t')
    expected[name] = digest.strip()

print('manifest    :', len(expected), 'entries')

problems = []
for name, digest in expected.items():
    data = archive.read('Code/' + name)
    actual = hashlib.sha256(data).hexdigest()
    if actual != digest:
        problems.append('changed ' + name)
for name in code:
    short = name[len('Code/'):]
    if short not in expected and short != SELF:
        problems.append('unlisted ' + short)
for name in expected:
    if 'Code/' + name not in names:
        problems.append('missing ' + name)

print('self-check  :', 'PASS' if not problems else 'FAIL')
for p in problems[:10]:
    print('   ', p)

# Comments and headers.
comment_lines = 0
header_lines = 0
for name in code:
    body = archive.read(name).decode('utf-8-sig')
    for line in body.split('\n'):
        s = line.strip()
        if s.startswith('//') and '=====' in s:
            header_lines += 1
        elif s.startswith('//'):
            comment_lines += 1
print()
print('file headers:', header_lines)
print('other comments:', comment_lines)

print()
print('sample header:')
sample = archive.read('Code/Motions.cs').decode('utf-8-sig')
for line in sample.split('\n')[:8]:
    if line.strip():
        print('  ', line)

# Integrity wiring in Main.cs.
main = archive.read('Code/Main.cs').decode('utf-8-sig')
print()
print('Integrity.Check in Main :', 'Integrity.Check()' in main)
print('Integrity.Abort in Main :', 'Integrity.Abort()' in main)
