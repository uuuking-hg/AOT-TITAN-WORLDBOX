$ErrorActionPreference = 'Stop'
$managed = 'E:\OWL\gameversion\worldbox-904015500c9d\worldbox_Data\Managed'
$compiler = Join-Path $PSScriptRoot 'tools\roslyn\tasks\netcore\bincore\csc.dll'
$output = Join-Path $PSScriptRoot 'artifacts\TitanAssaultBehaviorTests.exe'
$production = @('TitanState.cs','TitanTactics.cs','TitanNavigation.cs','TitanAssault.cs','TitanLooks.cs','TitanAllegiance.cs','TitanGrab.cs','TitanFlow.cs','TitanQueries.cs','TitanStyles.cs','TitanCombos.cs','TitanFootwork.cs','CoordinatePower.cs') | ForEach-Object { Join-Path $PSScriptRoot ('src\AOT_TITAN_GRAPPLE\Code\' + $_) }
& dotnet $compiler /nologo /target:exe /nostdlib+ ('/reference:' + (Join-Path $managed 'mscorlib.dll')) ('/reference:' + (Join-Path $managed 'System.Core.dll')) ('/out:' + $output) $production (Join-Path $PSScriptRoot 'tests\TitanAssaultEnvironment.cs') (Join-Path $PSScriptRoot 'tests\TitanAssaultBehaviorTests.cs')
if ($LASTEXITCODE -ne 0) { throw 'Titan assault test compilation failed' }
& $output
if ($LASTEXITCODE -ne 0) { throw 'Titan assault behavior tests failed' }
