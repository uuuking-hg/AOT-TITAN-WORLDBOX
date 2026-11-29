"""Check the sealed release would actually catch edits.

Simulates the runtime check against the sealed copy, then against a copy with one
character changed, to prove the manifest is neither trivially permissive nor
permanently failing.
"""
from pathlib import Path
import hashlib
import re
import shutil
import tempfile

root = Path(r'E:\Attack On Titan MOD')
release = root / 'src/AOT_TITAN_GRAPPLE_Release/Code'
SELF = 'Integrity.cs'

text = (release / SELF).read_text(encoding='utf-8-sig')
match = re.search(r'private const string Manifest = @"(.*?)";', text, re.DOTALL)
if not match:
    raise SystemExit('manifest constant not found')
manifest = match.group(1).replace('""', '"')

expected = {}
for row in manifest.split('\n'):
    row = row.strip()
    if not row:
        continue
    name, _, digest = row.partition('\t')
    expected[name] = digest.strip()


def verify(folder):
    problems = []
    for name, digest in expected.items():
        path = folder / name
        if not path.is_file():
            problems.append('missing ' + name)
            continue
        actual = hashlib.sha256(path.read_bytes()).hexdigest()
        if actual != digest:
            problems.append('changed ' + name)
    for path in folder.glob('*.cs'):
        if path.name not in expected and path.name != SELF:
            problems.append('extra ' + path.name)
    return problems


print('manifest entries :', len(expected))

clean = verify(release)
print('sealed copy      :', 'PASS' if not clean else 'FAIL ' + str(clean[:3]))

# Now tamper with a throwaway copy.
with tempfile.TemporaryDirectory() as tmp:
    work = Path(tmp) / 'Code'
    shutil.copytree(release, work)
    victim = work / 'CombatMath.cs'
    victim.write_text(victim.read_text(encoding='utf-8-sig') + '\n// edited\n',
                      encoding='utf-8-sig')
    tampered = verify(work)
    print('one file edited  :', 'DETECTED' if tampered else 'MISSED')
    print('  ->', tampered[:3])

    # And an added file, which a naive check would ignore.
    (work / 'Extra.cs').write_text('namespace AotWings { internal static class Extra {} }\n',
                                   encoding='utf-8-sig')
    added = verify(work)
    print('extra file added :', 'DETECTED' if any('extra' in p for p in added) else 'MISSED')

    # And a deleted file.
    (work / 'Extra.cs').unlink()
    (work / 'Levi.cs').unlink()
    removed = verify(work)
    print('file removed     :', 'DETECTED' if any('missing' in p for p in removed) else 'MISSED')
