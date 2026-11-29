$ErrorActionPreference = 'Stop'
$gameManaged = 'E:\OWL\gameversion\worldbox-904015500c9d\worldbox_Data\Managed'
$compiler = Join-Path $PSScriptRoot 'tools\roslyn\tasks\netcore\bincore\csc.dll'
$output = Join-Path $PSScriptRoot 'artifacts\VeteranProgressTests.exe'
& dotnet $compiler /nologo /target:exe /nostdlib+ ('/reference:' + (Join-Path $gameManaged 'mscorlib.dll')) ('/out:' + $output) (Join-Path $PSScriptRoot 'src\AOT_TITAN_GRAPPLE\Code\VeteranProgress.cs') (Join-Path $PSScriptRoot 'tests\VeteranProgressTests.cs')
if ($LASTEXITCODE -ne 0) { throw 'Veteran test compilation failed' }
& $output
if ($LASTEXITCODE -ne 0) { throw 'Veteran tests failed' }
