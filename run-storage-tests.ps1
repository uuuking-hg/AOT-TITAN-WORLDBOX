$ErrorActionPreference = 'Stop'
$managed = 'E:\OWL\gameversion\worldbox-904015500c9d\worldbox_Data\Managed'
$compiler = Join-Path $PSScriptRoot 'tools\roslyn\tasks\netcore\bincore\csc.dll'
$output = Join-Path $PSScriptRoot 'artifacts\CampaignStorageTests.exe'
& dotnet $compiler /nologo /target:exe /nostdlib+ ('/reference:' + (Join-Path $managed 'mscorlib.dll')) ('/out:' + $output) (Join-Path $PSScriptRoot 'src\AOT_TITAN_GRAPPLE\Code\CampaignStorage.cs') (Join-Path $PSScriptRoot 'tests\CampaignStorageTests.cs')
if ($LASTEXITCODE -ne 0) { throw 'Campaign storage test compilation failed' }
& $output
if ($LASTEXITCODE -ne 0) { throw 'Campaign storage tests failed' }
