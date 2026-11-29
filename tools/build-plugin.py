"""Build the mod as a BepInEx plugin.

Compiles Code/*.cs into a single AotWings.dll and lays out the plugin folder the
way BepInEx expects:

    BepInEx/plugins/AotWings/
        AotWings.dll
        settings.json
        GameResources/aot/...

Nothing readable ships: there is no Code/ folder and no source in the download.

Run with:  python tools/build-plugin.py [--install]
"""
from pathlib import Path
import json
import os
import shutil
import subprocess
import sys

root = Path(__file__).resolve().parent.parent
source = root / 'src/AOT_TITAN_GRAPPLE'
out = root / 'artifacts/plugin'
game = Path(r'E:\OWL\gameversion\worldbox-904015500c9d')
managed = game / 'worldbox_Data/Managed'
nl = game / 'worldbox_Data/StreamingAssets/mods/NeoModLoader.dll'
harmony = game / 'BepInEx/core/0Harmony.dll'
bepinex = game / 'BepInEx/core/BepInEx.dll'
csc = root / 'tools/roslyn/tasks/netcore/bincore/csc.dll'


def build():
    out.mkdir(parents=True, exist_ok=True)
    refs = ['/reference:"' + str(p) + '"' for p in sorted(managed.glob('*.dll'))]
    facades = managed / 'Facades'
    if facades.is_dir():
        refs += ['/reference:"' + str(p) + '"' for p in sorted(facades.glob('*.dll'))]
    refs += [
        '/reference:"' + str(nl) + '"',
        '/reference:"' + str(harmony) + '"',
        # NML embeds its own BepInEx base types, so the real assembly needs an
        # alias or BaseUnityPlugin / BepInPlugin become ambiguous.
        '/reference:bep="' + str(bepinex) + '"',
    ]
    sources = ['"' + str(p) + '"' for p in sorted((source / 'Code').glob('*.cs'))]
    rsp = out / 'build.rsp'
    rsp.write_text('\n'.join([
        '/nologo', '/target:library', '/langversion:9', '/nostdlib+', '/utf8output',
        '/optimize+', '/debug-',
        '/out:"' + str(out / 'AotWings.dll') + '"',
    ] + refs + sources), encoding='utf-8')

    result = subprocess.run(['dotnet', str(csc), '@' + str(rsp)],
                            capture_output=True, text=True,
                            encoding='utf-8', errors='replace')
    output = (result.stdout or '') + (result.stderr or '')
    errors = [ln for ln in output.splitlines() if 'error CS' in ln]
    if result.returncode != 0:
        for line in errors[:15]:
            print('  ' + line.strip())
        raise SystemExit('DLL compile failed')
    dll = out / 'AotWings.dll'
    print(f'built {dll} ({dll.stat().st_size // 1024} KB)')
    return dll


def stage(dll):
    """Copy everything BepInEx needs into artifacts/plugin/AotWings."""
    plugin = out / 'AotWings'
    if plugin.exists():
        shutil.rmtree(plugin)
    plugin.mkdir(parents=True)
    shutil.copy2(dll, plugin / 'AotWings.dll')
    shutil.copy2(source / 'settings.json', plugin / 'settings.json')
    shutil.copytree(source / 'GameResources', plugin / 'GameResources')
    print(f'staged {plugin}')
    return plugin


def install(plugin):
    dest = game / 'BepInEx/plugins/AotWings'
    if dest.exists():
        shutil.rmtree(dest)
    shutil.copytree(plugin, dest)
    print(f'installed {dest}')


def main():
    dll = build()
    plugin = stage(dll)
    if '--install' in sys.argv:
        install(plugin)


if __name__ == '__main__':
    main()
