import re
from pathlib import Path

src = Path('src/AOT_TITAN_GRAPPLE/Code')
lit = re.compile(r'"((?:[^"\\]|\\.)*)"')
words = set()
for p in src.glob('*.cs'):
    t = p.read_text(encoding='utf-8-sig')
    for m in lit.finditer(t):
        for w in re.findall(r'[A-Za-z_]\w*', m.group(1)):
            words.add(w)

print('distinct words inside string literals:', len(words))
cap = sorted(w for w in words if w and w[0].isupper())
print('capitalized count:', len(cap))
print('sample:', cap[:40])

# These are the dangerous ones: capitalized words in strings that look like
# identifiers we would rename.
import json
decl = set()
for p in src.glob('*.cs'):
    t = p.read_text(encoding='utf-8-sig')
    for m in re.finditer(r'\b(?:class|struct|enum|interface)\s+([A-Za-z_]\w*)', t):
        decl.add(m.group(1))
    for m in re.finditer(r'\b(?:private|internal|protected)\s+(?:static\s+)?(?:readonly\s+)?[\w<>\[\],\.\? ]+?\s+([A-Za-z_]\w*)\s*[=;({]', t):
        decl.add(m.group(1))

risk = sorted(w for w in cap if w in decl)
print('RISK: capitalized string words matching declarations:', len(risk))
print(risk[:60])
