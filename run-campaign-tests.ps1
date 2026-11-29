$ErrorActionPreference = 'Stop'
$gameManaged = 'E:\OWL\gameversion\worldbox-904015500c9d\worldbox_Data\Managed'
$compiler = Join-Path $PSScriptRoot 'tools\roslyn\tasks\netcore\bincore\csc.dll'
$output = Join-Path $PSScriptRoot 'artifacts\CampaignModelTests.exe'
& dotnet $compiler /nologo /target:exe /langversion:9 /nostdlib+ ('/reference:' + (Join-Path $gameManaged 'mscorlib.dll')) ('/out:' + $output) (Join-Path $PSScriptRoot 'src\AOT_TITAN_GRAPPLE\Code\CampaignModel.cs') (Join-Path $PSScriptRoot 'tests\CampaignModelTests.cs')
if ($LASTEXITCODE -ne 0) { throw 'Campaign test compilation failed' }
& $output
if ($LASTEXITCODE -ne 0) { throw 'Campaign tests failed' }
