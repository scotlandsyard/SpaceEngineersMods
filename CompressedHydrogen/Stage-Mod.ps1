# Copies the mod's game files to the game's local Mods folder for testing and publishing, as one of two variants:
#   TDU     -> Mods\CompressedHydrogen         needs TDU Server Mod Pack v2 (Caisirium, ResistCell, EchoFragments)
#   Vanilla -> Mods\CompressedHydrogenVanilla  no other mods; oxygen replaces Caisirium, vanilla tank components
# Data, Models, Textures are shared; Variants\<name>\Data is copied over Data, then the definition text below is
# swapped in for Vanilla. Never touches modinfo.sbmi there (it holds the publisher's Steam ID).
#   powershell -ExecutionPolicy Bypass -File Stage-Mod.ps1 [-Variant TDU|Vanilla]
param([ValidateSet('TDU', 'Vanilla')][string]$Variant = 'TDU')
$ErrorActionPreference = 'Stop'
$source = $PSScriptRoot
$name = if ($Variant -eq 'TDU') { 'CompressedHydrogen' } else { 'CompressedHydrogenVanilla' }
$target = Join-Path $env:AppData "SpaceEngineers\Mods\$name"

New-Item -ItemType Directory -Force $target | Out-Null
foreach ($folder in 'Data', 'Models', 'Textures') {
    $path = Join-Path $target $folder
    if (Test-Path $path) { Remove-Item $path -Recurse -Force -Confirm:$false }
    Copy-Item (Join-Path $source $folder) $path -Recurse
}
Copy-Item (Join-Path $source "Variants\$Variant\Data\*") (Join-Path $target 'Data') -Recurse -Force

if ($Variant -eq 'Vanilla') {
    # Each pair must match exactly once, so a changed definition fails here instead of shipping TDU parts.
    $swaps = @(
        @(('  The special components (ResistCell, EchoFragments) and Caisirium gas come from' + "`n" +
           '  TDU Server Mod Pack v2 (Workshop 3730259538), which this mod requires as a dependency.'),
          '  Vanilla variant: needs no other mods. The compressor uses oxygen as its additive gas.'),
        @('Draws hydrogen and Caisirium gas from connected tanks', 'Draws hydrogen and oxygen from connected tanks'),
        @('(+1 SteelPlate, +3 ResistCell, +2 EchoFragments) = 1.45x', '(+1 SteelPlate, +2 MetalGrid, +1 Superconductor) = 1.43x'),
        @('<Component Subtype="ResistCell" Count="3" />', '<Component Subtype="MetalGrid" Count="2" />'),
        @('<Component Subtype="EchoFragments" Count="2" />', '<Component Subtype="Superconductor" Count="1" />')
    )
    $file = Join-Path $target 'Data\CH_CubeBlocks.sbc'
    $text = [IO.File]::ReadAllText($file).Replace("`r`n", "`n")
    foreach ($s in $swaps) {
        $count = ([regex]::Matches($text, [regex]::Escape($s[0]))).Count
        if ($count -ne 1) { throw "Vanilla swap matched $count times (expected 1): $($s[0])" }
        $text = $text.Replace($s[0], $s[1])
    }
    [IO.File]::WriteAllText($file, $text, (New-Object Text.UTF8Encoding $false))
    # Comments in the shared scripts may name Caisirium; anything else TDU-specific is an error.
    $left = Get-ChildItem (Join-Path $target 'Data') -Recurse -File -Include *.sbc, *.cs |
        Select-String -Pattern 'Caisirium|ResistCell|EchoFragments|3730259538' |
        Where-Object { $_.Line -notmatch '^\s*(//|///|\*)' }
    if ($left) { $left | ForEach-Object { "$($_.Filename):$($_.LineNumber): $($_.Line.Trim())" }; throw 'TDU references left in the Vanilla variant' }
}

$thumb = Join-Path $source 'thumb.jpg'
if (Test-Path $thumb) { Copy-Item $thumb $target -Force }
Copy-Item (Join-Path $source 'LICENSE') $target -Force
Write-Host "Staged $Variant variant to $target"
