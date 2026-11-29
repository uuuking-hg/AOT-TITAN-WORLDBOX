$ErrorActionPreference = 'Stop'
$gameManaged = 'E:\OWL\gameversion\worldbox-904015500c9d\worldbox_Data\Managed'
$compiler = Join-Path $PSScriptRoot 'tools\roslyn\tasks\netcore\bincore\csc.dll'
$output = Join-Path $PSScriptRoot 'artifacts\CampaignPlannerTests.exe'
& dotnet $compiler /nologo /target:exe /langversion:9 /nostdlib+ ('/reference:' + (Join-Path $gameManaged 'mscorlib.dll')) ('/out:' + $output) (Join-Path $PSScriptRoot 'src\AOT_TITAN_GRAPPLE\Code\CampaignModel.cs') (Join-Path $PSScriptRoot 'src\AOT_TITAN_GRAPPLE\Code\CampaignPlanner.cs') (Join-Path $PSScriptRoot 'tests\CampaignPlannerTests.cs')
if ($LASTEXITCODE -ne 0) { throw 'Director test compilation failed' }
& $output
if ($LASTEXITCODE -ne 0) { throw 'Director tests failed' }
