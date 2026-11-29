$ErrorActionPreference = 'Stop'
$managed = 'E:\OWL\gameversion\worldbox-904015500c9d\worldbox_Data\Managed'
$compiler = Join-Path $PSScriptRoot 'tools\roslyn\tasks\netcore\bincore\csc.dll'
$output = Join-Path $PSScriptRoot 'artifacts\ShifterBehaviorTests.exe'
& dotnet $compiler /nologo /target:exe /nostdlib+ ('/reference:' + (Join-Path $managed 'mscorlib.dll')) ('/reference:' + (Join-Path $managed 'System.Core.dll')) ('/out:' + $output) (Join-Path $PSScriptRoot 'src\AOT_TITAN_GRAPPLE\Code\Shifters.cs') (Join-Path $PSScriptRoot 'src\AOT_TITAN_GRAPPLE\Code\TitanHeat.cs') (Join-Path $PSScriptRoot 'src\AOT_TITAN_GRAPPLE\Code\ShiftFire.cs') (Join-Path $PSScriptRoot 'src\AOT_TITAN_GRAPPLE\Code\TitanAllegiance.cs') (Join-Path $PSScriptRoot 'src\AOT_TITAN_GRAPPLE\Code\ScoutCombat.cs') (Join-Path $PSScriptRoot 'tests\ShifterTestEnvironment.cs') (Join-Path $PSScriptRoot 'tests\ShifterBehaviorTests.cs')
if ($LASTEXITCODE -ne 0) { throw 'Shifter test compilation failed' }
& $output
if ($LASTEXITCODE -ne 0) { throw 'Shifter behavior tests failed' }
