# Copies the mod's game files (and nothing else) to the game's local Mods folder, for testing and for publishing.
# Publish (and publish updates) from there in game. The game keeps the workshop id in modinfo.sbmi in that folder;
# this script never touches it. It holds the publisher's Steam ID, so it isn't kept in this repo.
#   powershell -ExecutionPolicy Bypass -File Stage-Mod.ps1
$ErrorActionPreference = 'Stop'
$source = $PSScriptRoot
$target = Join-Path $env:AppData 'SpaceEngineers\Mods\UpgradableShipTools'

New-Item -ItemType Directory -Force $target | Out-Null
foreach ($folder in 'Data', 'Models', 'Textures') {
    if (-not (Test-Path (Join-Path $source $folder))) { continue }
    $path = Join-Path $target $folder
    if (Test-Path $path) { Remove-Item $path -Recurse -Force -Confirm:$false }
    Copy-Item (Join-Path $source $folder) $path -Recurse
}
if (Test-Path (Join-Path $source 'thumb.jpg')) { Copy-Item (Join-Path $source 'thumb.jpg') $target -Force }

if (-not (Test-Path (Join-Path $target 'modinfo.sbmi'))) {
    Write-Warning 'modinfo.sbmi is missing: publishing now creates a NEW workshop item. Fine for the first upload; after that, restore it from SpaceEngineers-Private\Mods\UpgradableShipTools first.'
}
Write-Host "Staged to $target"
