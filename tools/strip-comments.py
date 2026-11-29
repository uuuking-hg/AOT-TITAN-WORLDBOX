"""Strip comments from the mod's C# sources for the release build.

The source ships as readable `.cs` because NeoModLoader compiles it at runtime,
so the comments - which explain every design decision, the bug each guard exists
for, and how the systems fit together - travel with the download. Removing them
for the published copy raises the effort of reading the code without touching a
single line of behaviour.

Nothing in the tree uses verbatim (`@"...") or interpolated (`$"..."`) strings, and
the only `//` inside a string is the Bilibili URL, so a character-level scanner is
enough; it still handles quoted strings and char literals properly rather than
running a regex over the text.

Run with:  python tools/strip-comments.py [--check]
Output:    src/AOT_TITAN_GRAPPLE_Release/  (copy of the mod, comments removed)
"""
from pathlib import Path
import shutil
import sys

root = Path(__file__).resolve().parent.parent
source = root / 'src/AOT_TITAN_GRAPPLE'
target = root / 'src/AOT_TITAN_GRAPPLE_Release'


def strip(text):
    """Return the file with // and /* */ comments removed, strings intact."""
    out = []
    i = 0
    n = len(text)
    while i < n:
        ch = text[i]
        nxt = text[i + 1] if i + 1 < n else ''

        # Line comment: drop to end of line, keep the newline.
        if ch == '/' and nxt == '/':
            i += 2
            while i < n and text[i] != '\n':
                i += 1
            continue

        # Block comment: drop entirely, but preserve the line breaks so line
        # numbers in the compiled output still line up with the source.
        if ch == '/' and nxt == '*':
            i += 2
            while i < n and not (text[i] == '*' and i + 1 < n and text[i + 1] == '/'):
                if text[i] == '\n':
                    out.append('\n')
                i += 1
            i += 2
            continue

        # Regular or verbatim string: copy verbatim so // inside it survives.
        if ch == '"' or (ch == '@' and nxt == '"'):
            verbatim = ch == '@'
            out.append(ch)
            if verbatim:
                out.append('"')
                i += 2
            else:
                i += 1
            while i < n:
                c = text[i]
                out.append(c)
                if verbatim:
                    if c == '"':
                        if i + 1 < n and text[i + 1] == '"':
                            out.append('"')
                            i += 2
                            continue
                        i += 1
                        break
                else:
                    if c == '\\' and i + 1 < n:
                        out.append(text[i + 1])
                        i += 2
                        continue
                    if c == '"':
                        i += 1
                        break
                i += 1
            continue

        # Character literal, which may contain a quote or a slash.
        if ch == "'":
            out.append(ch)
            i += 1
            while i < n:
                c = text[i]
                out.append(c)
                if c == '\\' and i + 1 < n:
                    out.append(text[i + 1])
                    i += 2
                    continue
                if c == "'":
                    i += 1
                    break
                i += 1
            continue

        out.append(ch)
        i += 1
    return ''.join(out)


def tidy(text):
    """Collapse the blank runs that stripping leaves behind."""
    lines = text.split('\n')
    result = []
    blank = 0
    for line in lines:
        bare = line.strip()
        if not bare:
            blank += 1
            # Two consecutive blank lines is the most a source file needs.
            if blank > 2:
                continue
        else:
            blank = 0
        result.append(line.rstrip())
    return '\n'.join(result).rstrip() + '\n'


def main():
    check = '--check' in sys.argv
    if target.exists():
        shutil.rmtree(target)
    shutil.copytree(source, target)

    changed = 0
    saved = 0
    for path in sorted((target / 'Code').glob('*.cs')):
        original = path.read_text(encoding='utf-8-sig')
        cleaned = tidy(strip(original))
        if cleaned != original:
            changed += 1
            saved += len(original) - len(cleaned)
            if not check:
                path.write_text(cleaned, encoding='utf-8-sig')
        elif not check:
            # Rewriting every file stamps it, so the copy's newest mtime always
            # post-dates the working tree and the packaging staleness check is
            # meaningful. Files copytree left alone keep the source timestamp.
            path.write_text(original, encoding='utf-8-sig')

    files = len(list((target / 'Code').glob('*.cs')))
    print('files      :', files)
    print('changed    :', changed)
    print('chars saved:', saved)
    print('target     :', target)
    if check:
        print('(check only, nothing written to disk inside the copy)')


if __name__ == '__main__':
    main()
