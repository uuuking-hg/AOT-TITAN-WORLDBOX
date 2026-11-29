$ErrorActionPreference = 'Stop'
$gameManaged = 'E:\OWL\gameversion\worldbox-904015500c9d\worldbox_Data\Managed'
$compiler = Join-Path $PSScriptRoot 'tools\roslyn\tasks\netcore\bincore\csc.dll'
$output = Join-Path $PSScriptRoot 'artifacts\CombatGeometryTests.exe'
& dotnet $compiler /nologo /target:exe /nostdlib+ ('/reference:' + (Join-Path $gameManaged 'mscorlib.dll')) ('/out:' + $output) (Join-Path $PSScriptRoot 'src\AOT_TITAN_GRAPPLE\Code\CombatMath.cs') (Join-Path $PSScriptRoot 'tests\CombatGeometryTests.cs')
if ($LASTEXITCODE -ne 0) { throw 'Test compilation failed' }
& $output
if ($LASTEXITCODE -ne 0) { throw 'Tests failed' }
