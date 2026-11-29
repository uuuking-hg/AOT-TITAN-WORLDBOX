$ErrorActionPreference = 'Stop'
$managed = 'E:\OWL\gameversion\worldbox-904015500c9d\worldbox_Data\Managed'
$compiler = Join-Path $PSScriptRoot 'tools\roslyn\tasks\netcore\bincore\csc.dll'
$output = Join-Path $PSScriptRoot 'artifacts\WallPlanTests.exe'
& dotnet $compiler /nologo /target:exe /nostdlib+ ('/reference:' + (Join-Path $managed 'mscorlib.dll')) ('/reference:' + (Join-Path $managed 'System.Core.dll')) ('/out:' + $output) (Join-Path $PSScriptRoot 'src\AOT_TITAN_GRAPPLE\Code\WallPlan.cs') (Join-Path $PSScriptRoot 'tests\WallPlanTests.cs')
if ($LASTEXITCODE -ne 0) { throw 'Wall test compilation failed' }
& $output
if ($LASTEXITCODE -ne 0) { throw 'Wall plan tests failed' }
