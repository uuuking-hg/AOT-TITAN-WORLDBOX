param([string]$GameRoot = 'E:\OWL\gameversion\worldbox-904015500c9d')
$ErrorActionPreference = 'Stop'
$managed = Join-Path $GameRoot 'worldbox_Data\Managed'
$compiler = Join-Path $PSScriptRoot 'tools\roslyn\tasks\netcore\bincore\csc.dll'
$output = Join-Path $PSScriptRoot 'artifacts'
New-Item -ItemType Directory -Path $output -Force | Out-Null
$argsFile = Join-Path $output 'compile.rsp'
$refs = @(Get-ChildItem -LiteralPath $managed -Filter '*.dll' -File)
$facades = Join-Path $managed 'Facades'
if (Test-Path -LiteralPath $facades) { $refs += Get-ChildItem -LiteralPath $facades -Filter '*.dll' -File }
$lines = @('/nologo', '/target:library', '/langversion:9', '/nostdlib+', '/utf8output', ('/out:"' + (Join-Path $output 'AotWings.verify.dll') + '"'))
$lines += $refs | ForEach-Object { '/reference:"' + $_.FullName + '"' }
$lines += '/reference:"' + (Join-Path $GameRoot 'worldbox_Data\StreamingAssets\mods\NeoModLoader.dll') + '"'
$lines += '/reference:"' + (Join-Path $GameRoot 'BepInEx\core\0Harmony.dll') + '"'
$lines += Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'src\AOT_TITAN_GRAPPLE\Code') -Filter '*.cs' | ForEach-Object { '"' + $_.FullName + '"' }
$lines | Set-Content -LiteralPath $argsFile -Encoding UTF8
& dotnet $compiler ('@' + $argsFile)
if ($LASTEXITCODE -ne 0) { throw 'Compile verification failed' }
Write-Output 'Compile verification passed against installed WorldBox assemblies.'
