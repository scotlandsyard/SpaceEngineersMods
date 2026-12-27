# Copies the mod's game files (and nothing else) to the game's local Mods folder, for testing and for publishing.
# Publish (and publish updates) from there in game. The game keeps the workshop id in modinfo.sbmi in that folder;
# this script never touches it. It holds the publisher's Steam ID, so it isn't kept in this repo.
#   powershell -ExecutionPolicy Bypass -File Stage-Mod.ps1
$ErrorActionPreference = 'Stop'
$source = $PSScriptRoot
$target = Join-Path $env:AppData 'SpaceEngineers\Mods\EconomyMod'

New-Item -ItemType Directory -Force $target | Out-Null
foreach ($folder in 'Data', 'Textures') {
    $from = Join-Path $source $folder
    if (-not (Test-Path $from)) { continue }
    $path = Join-Path $target $folder
    if (Test-Path $path) { Remove-Item $path -Recurse -Force -Confirm:$false }
    Copy-Item $from $path -Recurse
}
$thumb = Join-Path $source 'thumb.jpg'
if (Test-Path $thumb) { Copy-Item $thumb $target -Force }
Write-Host "Staged to $target"
