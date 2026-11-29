param([switch]$SurveyGates, [switch]$Levi, [switch]$SurveyLanes)
$ErrorActionPreference = 'Stop'
$managed = 'E:\OWL\gameversion\worldbox-904015500c9d\worldbox_Data\Managed'
$compiler = Join-Path $PSScriptRoot 'tools\roslyn\tasks\netcore\bincore\csc.dll'
$output = Join-Path $PSScriptRoot 'artifacts\CorpsAiBehaviorTests.exe'
$files = @('CampaignModel.cs','CampaignFood.cs','CorpsRecruitment.cs','Corps.cs','Commanders.cs','Levi.cs','HorseHerd.cs','CorpsFlow.cs','CorpsOrders.cs','GuardGroundRoute.cs','SurveyExpedition.cs','SurveyFlare.cs','ScenarioGates.cs','ScenarioLayout.cs','WallPlan.cs','WallPatrolRoute.cs','Ramparts.cs','CorpsDoctrine.cs','ScoutCombat.cs','OdmTerrain.cs','OdmGeometry.cs','CombatMath.cs') | ForEach-Object { Join-Path $PSScriptRoot ('src\AOT_TITAN_GRAPPLE\Code\' + $_) }
& dotnet $compiler /nologo /define:RECRUITMENT_TESTS /target:exe /langversion:9 /nostdlib+ ('/reference:' + (Join-Path $managed 'mscorlib.dll')) ('/reference:' + (Join-Path $managed 'System.dll')) ('/reference:' + (Join-Path $managed 'System.Core.dll')) ('/out:' + $output) $files (Join-Path $PSScriptRoot 'tests\CorpsAiEnvironment.cs') (Join-Path $PSScriptRoot 'tests\CorpsAiBehaviorTests.cs')
if ($LASTEXITCODE -ne 0) { throw 'Corps AI test compilation failed' }
if ($Levi) { & $output --levi } elseif ($SurveyGates) { & $output --survey-gates } elseif ($SurveyLanes) { & $output --survey-lanes } else { & $output }
if ($LASTEXITCODE -ne 0) { throw 'Corps AI behavior tests failed' }
