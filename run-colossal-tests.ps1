$ErrorActionPreference = 'Stop'
$managed = 'E:\OWL\gameversion\worldbox-904015500c9d\worldbox_Data\Managed'
$compiler = Join-Path $PSScriptRoot 'tools\roslyn\tasks\netcore\bincore\csc.dll'
$output = Join-Path $PSScriptRoot 'artifacts\ColossalBehaviorTests.exe'
$code = Join-Path $PSScriptRoot 'src\AOT_TITAN_GRAPPLE\Code'
$sources = @('Colossal.cs','ColossalMelee.cs','ColossalCombos.cs','ColossalSiege.cs','TitanLooks.cs','TitanState.cs','ShiftFire.cs') | ForEach-Object { Join-Path $code $_ }
& dotnet $compiler /nologo /target:exe /nostdlib+ ('/reference:' + (Join-Path $managed 'mscorlib.dll')) ('/reference:' + (Join-Path $managed 'System.Core.dll')) ('/out:' + $output) @sources (Join-Path $PSScriptRoot 'tests\ColossalBehaviorTests.cs')
if ($LASTEXITCODE -ne 0) { throw 'Colossal test compilation failed' }
& $output
if ($LASTEXITCODE -ne 0) { throw 'Colossal behavior tests failed' }
