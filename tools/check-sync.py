import hashlib
import pathlib

inst = pathlib.Path(r'E:\OWL\gameversion\worldbox-904015500c9d\mods\AOT_TITAN_GRAPPLE')
src = pathlib.Path('src/AOT_TITAN_GRAPPLE')


def digest(path):
    if not path.exists():
        return '-'
    return hashlib.sha256(path.read_bytes()).hexdigest()[:12]


for rel in ('mod.json', 'settings.json', 'Code/Main.cs', 'Code/SurveyExpedition.cs',
            'Code/Campaign.cs', 'Code/Hud.cs'):
    a = src / rel
    b = inst / rel
    same = a.exists() and b.exists() and digest(a) == digest(b)
    print('  {:34} src={}  installed={}  match={}'.format(rel, digest(a), digest(b), same))

print()
print('Code file count: src={} installed={}'.format(
    len(list((src / 'Code').glob('*.cs'))),
    len(list((inst / 'Code').glob('*.cs')))))
