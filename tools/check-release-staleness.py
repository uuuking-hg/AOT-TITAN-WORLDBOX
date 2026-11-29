"""Recover the newest source mtime, ignoring the copy's own timestamps.

`copytree` preserves the source mtimes, so comparing newest-source against
oldest-release is meaningless straight after a copy - they are equal by
construction. What actually matters is whether any working source is newer than
the moment the release copy was produced. The copy directory's own mtime records
that moment, so compare against it instead.
"""
from pathlib import Path

root = Path(r'E:\Attack On Titan MOD')
source = root / 'src/AOT_TITAN_GRAPPLE/Code'
release = root / 'src/AOT_TITAN_GRAPPLE_Release'

newest = max(p.stat().st_mtime for p in source.glob('*.cs'))
built = release.stat().st_mtime
print('newest source :', newest)
print('release built :', built)
print('stale         :', newest > built)
