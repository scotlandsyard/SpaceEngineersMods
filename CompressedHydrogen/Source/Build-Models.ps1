# Windows port of build_models.sh: Blender scripts -> FBX -> Keen MwmBuilder (native, no Wine) -> ..\Models\CH.
# Icons (render_icons.py -> DDS) need ImageMagick; pass -Icons only when it's installed.
# Everything generated goes to Source\.build and can be deleted at any time.
#   powershell -ExecutionPolicy Bypass -File Build-Models.ps1 [-OutDir <folder>] [-Icons]
param(
    [string]$OutDir,
    [switch]$Icons,
    [switch]$Renders,
    [string]$Blender = (Join-Path $env:LOCALAPPDATA 'Programs\blender-5.3.0-windows-x64\blender.exe'),
    [string]$Sdk = 'C:\Program Files (x86)\Steam\steamapps\common\SpaceEngineersModSDK'
)
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
$mod = Split-Path $here
$orig = Join-Path $Sdk 'OriginalContent'
$editor = Join-Path $Sdk 'Tools\VRageEditor'
$build = Join-Path $here '.build'
$content = Join-Path $build 'Content'
$renderDir = Join-Path $build 'renders'
if (-not $OutDir) { $OutDir = Join-Path $mod 'Models\CH' }
foreach ($d in "$content\Materials", "$content\Models\CH", $OutDir, $renderDir) { New-Item -ItemType Directory -Force $d | Out-Null }
if (-not (Test-Path $Blender)) { throw "Blender not found: $Blender" }

# Windows PowerShell turns a native tool's stderr into errors; run tools with that off and return all output as text.
function Invoke-Native([scriptblock]$Command) {
    $ErrorActionPreference = 'Continue'
    & $Command 2>&1 | ForEach-Object { "$_" } | Out-String
}

# 1. MwmBuilder + wrapper (the console MwmBuilder crashes unless the VRage platform is initialized first).
$mwmb = Join-Path $build 'mwmb'
if (-not (Test-Path "$mwmb\MwmWrap.exe.config")) {
    New-Item -ItemType Directory -Force $mwmb | Out-Null
    Copy-Item "$editor\Bin\*" $mwmb -Recurse -Force
    Copy-Item "$editor\Plugins\ModelBuilder\*" $mwmb -Recurse -Force
    # The plugin ships older System.* DLLs than its own Havok wrapper asks for; .NET on Windows (unlike Wine)
    # refuses them, so keep the editor's newer ones (MwmWrap.exe.config redirects to those versions).
    Copy-Item "$editor\Bin\System.*.dll" $mwmb -Force
    dotnet build "$here\Tools\MwmWrap\MwmWrap.csproj" -c Release -nologo -v q "-p:MwmBin=$mwmb" -o "$build\mwmwrap-out"
    if ($LASTEXITCODE) { throw 'MwmWrap build failed' }
    Copy-Item "$build\mwmwrap-out\MwmWrap.exe", "$build\mwmwrap-out\MwmWrap.exe.config" $mwmb -Force
}

# 2. Material library and Blender export.
Copy-Item "$orig\Materials\*.xml" "$content\Materials" -Force
# The mod's own material: SIC badge + lettering (textures from Build-Logo.ps1, in ..\Textures\Models\CH).
@'
<?xml version="1.0"?>
<MaterialsLib Name="Compressed Hydrogen">
  <Material Name="CH_SIC">
    <Parameter Name="Technique">ALPHA_MASKED</Parameter>
    <Parameter Name="ColorMetalTexture">Textures\Models\CH\SIC_cm.dds</Parameter>
    <Parameter Name="NormalGlossTexture">Textures\Models\CH\SIC_ng.dds</Parameter>
    <Parameter Name="AddMapsTexture">Textures\Models\CH\SIC_add.dds</Parameter>
    <Parameter Name="AlphamaskTexture">Textures\Models\CH\SIC_alphamask.dds</Parameter>
  </Material>
</MaterialsLib>
'@ | Set-Content "$content\Materials\CH.xml" -Encoding UTF8
foreach ($script in 'build_hp_tank.py', 'build_compressor.py', 'build_valve_inline.py') {
    # Preview renders only with -Renders (the compressor's needs warningsigns.png, made with ImageMagick).
    $extra = @(); if ($Renders) { $extra = @($renderDir) }
    $out = Invoke-Native { & $Blender -b --factory-startup -P "$here\Blender\$script" -- $orig $content @extra }
    $out -split "`n" | Where-Object { $_ -match 'EXPORTED|RENDERS|Error|Traceback' -and $_ -notmatch 'could not find any file' }
    if ($out -match 'Traceback') { $out; throw "$script failed" }
}

# 3. Tank model XMLs (vanilla tank's material list + the warning sign) and collision.
foreach ($lod in '', '_LOD1', '_LOD2', '_LOD3') {
    $t = [IO.File]::ReadAllText("$orig\Models\Cubes\small\HydrogenTankSmall$lod.xml").Replace("`r`n", "`n")
    $t = $t.Replace('Models\Cubes\small\HydrogenTankSmall_', 'Models\CH\HighPressureTankSmall_')
    if ($t -notmatch 'WarningSigns1') { $t = ([regex]'(<Model Name="Default">\n)').Replace($t, "`$1  <MaterialRef Name=`"WarningSigns1`" />`n", 1) }
    if ($t -notmatch 'CH_SIC') { $t = ([regex]'(<Model Name="Default">\n)').Replace($t, "`$1  <MaterialRef Name=`"CH_SIC`" />`n", 1) }
    [IO.File]::WriteAllText("$content\Models\CH\HighPressureTankSmall$lod.xml", $t, (New-Object Text.UTF8Encoding $false))
}
Copy-Item "$orig\Models\Cubes\small\HydrogenTankSmall.hkt" "$content\Models\CH\HighPressureTankSmall.hkt" -Force

# 4. Convert. "does not exist" texture messages are expected (the game finds vanilla textures itself).
$log = Join-Path $build 'mwmbuilder.log'
Push-Location $mwmb
try { Invoke-Native { & .\MwmWrap.exe "/s:$content\Models\CH" "/o:$OutDir" "/l:$log" /f /g } | Out-Null } finally { Pop-Location }
# "degenerated triangle" is reported as ERROR but the model is still written (same file sizes as the shipped models).
$degenerate = @(Get-Content $log | Where-Object { $_ -match 'degenerated triangle' }).Count
if ($degenerate) { Write-Warning "$degenerate degenerated triangles reported (not fatal; see $log)" }
$errors = Get-Content $log | Where-Object { $_ -match 'ERROR' -and $_ -notmatch 'does not exist|ERROR: $|degenerated triangle' }
if ($errors) { $errors; throw 'MwmBuilder reported errors' }

# 5. Icons.
if ($Icons) {
    $iconDir = Join-Path $mod 'Textures\GUI\Icons\CH'
    New-Item -ItemType Directory -Force "$build\icons" | Out-Null
    (Invoke-Native { & $Blender -b --factory-startup -P "$here\Blender\render_icons.py" -- $mod "$build\icons" }) -split "`n" | Where-Object { $_ -match '^ICON|Error|Traceback' }
    foreach ($png in Get-ChildItem "$build\icons\*.png") {
        magick $png.FullName -resize 256x256 -define dds:compression=dxt5 -define dds:mipmaps=0 (Join-Path $iconDir ($png.BaseName + '.dds'))
    }
}
Get-ChildItem $OutDir | Select-Object Name, Length, LastWriteTime
