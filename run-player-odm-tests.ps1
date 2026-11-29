$ErrorActionPreference = 'Stop'
$managed = 'E:\OWL\gameversion\worldbox-904015500c9d\worldbox_Data\Managed'
$compiler = Join-Path $PSScriptRoot 'tools\roslyn\tasks\netcore\bincore\csc.dll'
$output = Join-Path $PSScriptRoot 'artifacts\PlayerOdmBehaviorTests.exe'
$files = @('GrappleSystem.cs','Corps.cs','Levi.cs','HorseHerd.cs','CorpsFlow.cs','CorpsOrders.cs','GuardGroundRoute.cs','SurveyExpedition.cs','SurveyFlare.cs','ScenarioGates.cs','ScenarioLayout.cs','WallPlan.cs','WallPatrolRoute.cs','CorpsDoctrine.cs','ScoutCombat.cs','OdmTerrain.cs','OdmGeometry.cs','CombatMath.cs') | ForEach-Object { Join-Path $PSScriptRoot ('src\AOT_TITAN_GRAPPLE\Code\' + $_) }
& dotnet $compiler /nologo /target:exe /langversion:9 /define:PLAYER_ODM /nostdlib+ ('/reference:' + (Join-Path $managed 'mscorlib.dll')) ('/reference:' + (Join-Path $managed 'System.dll')) ('/reference:' + (Join-Path $managed 'System.Core.dll')) ('/out:' + $output) $files (Join-Path $PSScriptRoot 'tests\CorpsAiEnvironment.cs') (Join-Path $PSScriptRoot 'tests\PlayerOdmEnvironment.cs') (Join-Path $PSScriptRoot 'tests\PlayerOdmBehaviorTests.cs')
if ($LASTEXITCODE -ne 0) { throw 'Player ODM test compilation failed' }
& $output
if ($LASTEXITCODE -ne 0) { throw 'Player ODM behavior tests failed' }
