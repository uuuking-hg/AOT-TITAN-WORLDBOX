param([string]$GameRoot = 'E:\OWL\gameversion\worldbox-904015500c9d')
$ErrorActionPreference = 'Stop'
$source = Join-Path $PSScriptRoot 'src\AOT_TITAN_GRAPPLE'
$destination = Join-Path $GameRoot 'mods\AOT_TITAN_GRAPPLE'
if (!(Test-Path -LiteralPath (Join-Path $GameRoot 'worldbox.exe'))) { throw "WorldBox not found: $GameRoot" }
if (!(Test-Path -LiteralPath (Join-Path $source 'Code\Main.cs'))) { throw 'Missing source files' }
New-Item -ItemType Directory -Path $destination -Force | Out-Null
# Remove retired campaign scripts from earlier mod releases.
foreach ($name in @('Story.cs','StoryMap.cs','StoryChapters.cs','StoryOpening.cs','StoryProgress.cs')) {
    $legacyFile = Join-Path (Join-Path $destination 'Code') $name
    if ((Test-Path -LiteralPath $legacyFile -PathType Leaf) -and
        !(Test-Path -LiteralPath (Join-Path (Join-Path $source 'Code') $name))) {
        Remove-Item -LiteralPath $legacyFile
    }
}

foreach ($entry in @('mod.json', 'settings.json', 'Code', 'GameResources')) {
    Copy-Item -LiteralPath (Join-Path $source $entry) -Destination $destination -Recurse -Force
}
$manifest = Get-ChildItem -LiteralPath $source -Recurse -File | ForEach-Object {
    [PSCustomObject]@{ Path = $_.FullName.Substring($source.Length + 1); SHA256 = (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash }
}
$manifest | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $destination 'source-manifest.json') -Encoding UTF8
Write-Output "Synced $($manifest.Count) source/resource files to $destination"
Write-Output 'NML compiles Code/*.cs on the next game launch. Restart required for source changes.'
