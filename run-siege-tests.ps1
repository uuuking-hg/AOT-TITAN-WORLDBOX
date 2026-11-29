param([string]$GameRoot = 'E:\OWL\gameversion\worldbox-904015500c9d')
$ErrorActionPreference = 'Stop'
$managed = Join-Path $GameRoot 'worldbox_Data\Managed'
$compiler = Join-Path $PSScriptRoot 'tools\roslyn\tasks\netcore\bincore\csc.dll'
$output = Join-Path $PSScriptRoot 'artifacts\SiegePressureTests.exe'
& dotnet $compiler /nologo /target:exe /nostdlib+ ('/reference:' + (Join-Path $managed 'mscorlib.dll')) ('/reference:' + (Join-Path $managed 'Newtonsoft.Json.dll')) ('/reference:' + (Join-Path $managed 'netstandard.dll')) ('/out:' + $output) (Join-Path $PSScriptRoot 'src\AOT_TITAN_GRAPPLE\Code\SiegePressure.cs') (Join-Path $PSScriptRoot 'tests\SiegePressureTests.cs')
if ($LASTEXITCODE -ne 0) { throw 'Siege tests failed to compile' }
Copy-Item -LiteralPath (Join-Path $managed 'Newtonsoft.Json.dll') -Destination (Split-Path -Parent $output) -Force
& $output
if ($LASTEXITCODE -ne 0) { throw 'Siege tests failed' }
