import os
import subprocess
import sys

ROOT = r'E:\Attack On Titan MOD'
RT = r'C:\Program Files\dotnet\shared\Microsoft.NETCore.App\8.0.11'
CSC = os.path.join(ROOT, r'tools\roslyn\tasks\netcore\bincore\csc.dll')
OUT = os.path.join(ROOT, r'artifacts\obtool')
os.makedirs(OUT, exist_ok=True)

# Only assemblies that actually carry .NET metadata can be referenced.
refs = []
for name in sorted(os.listdir(RT)):
    if not name.endswith('.dll'):
        continue
    path = os.path.join(RT, name)
    with open(path, 'rb') as handle:
        head = handle.read(8192)
    if b'BSJB' not in head:
        continue
    refs.append('/reference:"' + path + '"')

src = os.path.join(OUT, 'probe.cs')
with open(src, 'w', encoding='utf-8') as handle:
    handle.write(
        'using System;\n'
        'class Probe { static void Main() { Console.WriteLine("probe-ok"); } }\n')

rsp = os.path.join(OUT, 'probe.rsp')
with open(rsp, 'w', encoding='utf-8') as handle:
    handle.write('\n'.join([
        '/nologo', '/target:exe', '/langversion:9', '/nostdlib+',
        '/out:"' + os.path.join(OUT, 'probe.dll') + '"',
    ] + refs + ['"' + src + '"']))

result = subprocess.run(['dotnet', CSC, '@' + rsp], capture_output=True, text=True)
print('compile rc =', result.returncode)
for line in (result.stdout + result.stderr).splitlines():
    if 'error' in line.lower():
        print('  ', line.strip())
        break

dll = os.path.join(OUT, 'probe.dll')
print('probe.dll built:', os.path.exists(dll))

# dotnet needs a runtimeconfig to run a bare assembly.
with open(os.path.join(OUT, 'probe.runtimeconfig.json'), 'w', encoding='utf-8') as handle:
    handle.write('{"runtimeOptions":{"tfm":"net8.0",'
                 '"framework":{"name":"Microsoft.NETCore.App","version":"8.0.11"}}}')

if os.path.exists(dll):
    run = subprocess.run(['dotnet', dll], capture_output=True, text=True)
    print('run rc =', run.returncode, '| out =', run.stdout.strip(), '| err =', run.stderr.strip()[:200])
