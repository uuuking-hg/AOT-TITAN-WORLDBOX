$ErrorActionPreference = 'Stop'
$managed = 'E:\OWL\gameversion\worldbox-904015500c9d\worldbox_Data\Managed'
$compiler = Join-Path $PSScriptRoot 'tools\roslyn\tasks\netcore\bincore\csc.dll'
$output = Join-Path $PSScriptRoot 'artifacts\TitanVitalsBehaviorTests.exe'
& dotnet $compiler /nologo /target:exe /nostdlib+ ('/reference:' + (Join-Path $managed 'mscorlib.dll')) ('/out:' + $output) (Join-Path $PSScriptRoot 'src\AOT_TITAN_GRAPPLE\Code\TitanVitals.cs') (Join-Path $PSScriptRoot 'src\AOT_TITAN_GRAPPLE\Code\TitanLooks.cs') (Join-Path $PSScriptRoot 'tests\TitanVitalsBehaviorTests.cs')
if ($LASTEXITCODE -ne 0) { throw 'Titan health test compilation failed' }
& $output
if ($LASTEXITCODE -ne 0) { throw 'Titan health behavior tests failed' }
