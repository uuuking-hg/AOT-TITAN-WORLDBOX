"""Obfuscate the mod's source by renaming private/internal identifiers.

NML only loads `Code/*.cs`; a shipped DLL is ignored (log: "No valid mod
component found in assembly"), so obfuscation must happen at source level.
Renaming private members and internal types is enough to make the code
unreadable while staying loadable.

Two safety rules, both learned from the actual tree:

 1. Never touch a name that appears inside a string literal. 34 declared names
    also occur as string words ("Campaign", "Corps", "WallName", ...); those
    carry semantic meaning (log tags, save keys, lookup tables) and renaming
    them changes behaviour, not just appearance.

 2. Never touch a public member. Public fields on the CampaignSave graph are
    JSON keys, and public methods can be native overrides.

The compiler is the final check: every declaration renamed but a use missed
becomes an error, so a clean build proves the rename is internally consistent.
The script restores the backup if the build fails.

Run with:  python tools/obfuscate.py [--dry-run]
Output:    src/AOT_TITAN_GRAPPLE/Code rewritten in place,
           backup at artifacts/source-backup/
"""
from pathlib import Path
import re
import shutil
import subprocess
import sys

root = Path(__file__).resolve().parent.parent
source = root / 'src/AOT_TITAN_GRAPPLE/Code'
backup = root / 'artifacts/source-backup'

# Harmony resolves patch methods by these exact names; Unity calls message
# methods by name; Main is the entry point the loader instantiates.
KEEP = {
    'Main', 'Prefix', 'Postfix', 'Transpiler', 'Finalizer',
    'Awake', 'Start', 'Update', 'OnGUI', 'OnDestroy',
    'OnEnable', 'OnDisable', 'OnApplicationQuit', 'OnModLoad',
    'Init', 'PostInit', 'OnLoad',
}

TYPE_DECL = re.compile(
    r'^(?P<indent>[ \t]*)'
    r'(?P<access>public|private|internal|protected)\s+'
    r'(?:(?:static|sealed|abstract|partial|unsafe)\s+)*'
    r'(?P<kind>class|struct|enum|interface)\s+'
    r'(?P<name>[A-Za-z_]\w*)',
    re.MULTILINE)

# Member declarations: field, method or property, captured by name.
MEMBER_DECL = re.compile(
    r'^(?P<indent>[ \t]*)'
    r'(?P<access>public|private|internal|protected)\s+'
    r'(?P<rest>(?:(?:static|readonly|const|volatile|virtual|override|sealed|async|new|extern|partial|unsafe)\s+)*'
    r'[A-Za-z_][\w<>,\[\]\.\? ]*?)\s*'
    r'(?P<name>[A-Za-z_]\w*)\s*'
    r'(?:[=;({]|=>)',
    re.MULTILINE)

STRING_LIT = re.compile(r'"(?:[^"\\]|\\.)*"')
COMMENT = re.compile(r'//[^\n]*|/\*.*?\*/', re.DOTALL)
WORD = re.compile(r'[A-Za-z_]\w*')


def read(path):
    return path.read_text(encoding='utf-8-sig')


def strip_noncode(text):
    """Blank out string literals and comments so scanning sees code only."""
    text = COMMENT.sub(lambda m: ' ' * len(m.group(0)), text)
    return STRING_LIT.sub(lambda m: '"' + ' ' * (len(m.group(0)) - 2) + '"', text)


def string_words():
    """Every word that occurs inside a string literal, anywhere in the tree."""
    words = set()
    for path in source.glob('*.cs'):
        text = read(path)
        for literal in STRING_LIT.finditer(text):
            words.update(WORD.findall(literal.group(0)))
    return words


def collect(blocked):
    found = {}
    for path in source.glob('*.cs'):
        code = strip_noncode(read(path))
        for m in TYPE_DECL.finditer(code):
            name = m.group('name')
            if name in KEEP or name in blocked:
                continue
            found.setdefault(name, set()).add((m.group('kind'), m.group('access')))
        for m in MEMBER_DECL.finditer(code):
            name = m.group('name')
            if name in KEEP or name in blocked:
                continue
            found.setdefault(name, set()).add(('member', m.group('access')))
    return found


def build_map(found):
    mapping = {}
    counter = 0
    for name in sorted(found):
        kinds = found[name]
        # Public anywhere means it may be a JSON key or a native override.
        if any(access == 'public' for _, access in kinds):
            continue
        if name.startswith(('get_', 'set_', 'add_', 'remove_', 'op_')):
            continue
        if len(name) <= 3:
            continue
        counter += 1
        mapping[name] = f'_x{counter:x}'
    return mapping


def apply(mapping):
    """Rename in code only: string literals and comments are copied verbatim."""
    if not mapping:
        return 0
    pattern = re.compile(r'\b(?:' + '|'.join(
        re.escape(k) for k in sorted(mapping, key=len, reverse=True)) + r')\b', re.ASCII)

    def rewrite(text):
        out = []
        pos = 0
        for piece in re.finditer(r'"(?:[^"\\]|\\.)*"|//[^\n]*|/\*.*?\*/', text, re.DOTALL):
            out.append(pattern.sub(lambda m: mapping[m.group(0)], text[pos:piece.start()]))
            out.append(piece.group(0))
            pos = piece.end()
        out.append(pattern.sub(lambda m: mapping[m.group(0)], text[pos:]))
        return ''.join(out)

    touched = 0
    for path in sorted(source.glob('*.cs')):
        text = read(path)
        new = rewrite(text)
        if new != text:
            path.write_text(new, encoding='utf-8-sig')
            touched += 1
    return touched


def compile_ok():
    result = subprocess.run(
        ['pwsh', '-NoProfile', '-File', str(root / 'verify-compile.ps1')],
        cwd=root, capture_output=True, text=True)
    return result.returncode == 0, (result.stdout or '') + (result.stderr or '')


def restore():
    for path in sorted(backup.glob('*.cs')):
        shutil.copy2(path, source / path.name)


def main():
    dry = '--dry-run' in sys.argv
    blocked = string_words()
    found = collect(blocked)
    mapping = build_map(found)
    # Report how many declarations were held back purely because the name also
    # occurs inside a string literal: that is the risky class the guard exists
    # for, and its size is worth seeing before trusting a run.
    unprotected = collect(set())
    guarded = len(set(unprotected) - set(found))
    print(f'declarations scanned    : {len(found)}')
    print(f'held back (string word) : {guarded}')
    print(f'identifiers to rename   : {len(mapping)}')
    for name in sorted(mapping)[:12]:
        print(f'  {name} -> {mapping[name]}')
    if dry or not mapping:
        return

    backup.mkdir(parents=True, exist_ok=True)
    for path in sorted(source.glob('*.cs')):
        shutil.copy2(path, backup / path.name)
    print(f'backup -> {backup}')

    touched = apply(mapping)
    print(f'files rewritten: {touched}')

    ok, output = compile_ok()
    if ok:
        print('COMPILE OK -- obfuscated tree is valid')
        return

    errors = [ln for ln in output.splitlines() if 'error CS' in ln][:25]
    print('COMPILE FAILED -- restoring backup')
    for line in errors:
        print('  ' + line.strip())
    restore()
    print('restored')
    sys.exit(1)


if __name__ == '__main__':
    main()
