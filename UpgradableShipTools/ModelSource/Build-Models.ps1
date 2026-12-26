# Builds the mod's models: build_ust.py (Blender, headless) turns the vanilla tool FBX files from the ModSDK into the
# upgradable layout, then Keen's MwmBuilder makes ..\Models\UST\*.mwm. The drill head and grinder disk subparts are
# rebuilt unchanged from the ModSDK (the game looks for subparts next to the model).
# Needs: Blender (portable is fine), the Space Engineers ModSDK, .NET SDK. Build files go to .build (safe to delete).
#   powershell -ExecutionPolicy Bypass -File Build-Models.ps1 [-Tools welder,grinder,drill] [-Renders] [-OutDir <folder>]
param(
    [string[]]$Tools = @('welder', 'grinder', 'drill'),
    [switch]$Renders,
    [string]$OutDir,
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
$models = Join-Path $content 'Models\UST'
if (-not $OutDir) { $OutDir = Join-Path $mod 'Models\UST' }
if (-not (Test-Path $Blender)) { throw "Blender not found: $Blender" }
if (Test-Path $models) { Remove-Item $models -Recurse -Force -Confirm:$false }
foreach ($d in "$content\Materials", $models, $OutDir) { New-Item -ItemType Directory -Force $d | Out-Null }

# Native tools write to stderr, which Windows PowerShell turns into errors: collect all output as text instead.
function Invoke-Native([scriptblock]$Command) {
    $ErrorActionPreference = 'Continue'
    & $Command 2>&1 | ForEach-Object { "$_" } | Out-String
}

# 1. MwmBuilder from the ModSDK, run through MwmWrap (see MwmWrap\Program.cs).
$mwmb = Join-Path $build 'mwmb'
if (-not (Test-Path "$mwmb\MwmWrap.exe")) {
    New-Item -ItemType Directory -Force $mwmb | Out-Null
    Copy-Item "$editor\Bin\*" $mwmb -Recurse -Force
    Copy-Item "$editor\Plugins\ModelBuilder\*" $mwmb -Recurse -Force
    Copy-Item "$editor\Bin\System.*.dll" $mwmb -Force   # keep the editor's newer System.* (see MwmWrap\App.config)
    dotnet build "$here\MwmWrap\MwmWrap.csproj" -c Release -nologo -v q "-p:MwmBin=$mwmb" -o "$build\mwmwrap-out"
    if ($LASTEXITCODE) { throw 'MwmWrap build failed' }
    Copy-Item "$build\mwmwrap-out\MwmWrap.exe", "$build\mwmwrap-out\MwmWrap.exe.config" $mwmb -Force
}

# 2. Materials: the vanilla library plus the SIC decal (textures in ..\Textures\Models\UST).
Copy-Item "$orig\Materials\*.xml" "$content\Materials" -Force
@'
<?xml version="1.0"?>
<MaterialsLib Name="Upgradable Ship Tools">
  <Material Name="UST_SIC">
    <Parameter Name="Technique">ALPHA_MASKED</Parameter>
    <Parameter Name="ColorMetalTexture">Textures\Models\UST\SIC_cm.dds</Parameter>
    <Parameter Name="NormalGlossTexture">Textures\Models\UST\SIC_ng.dds</Parameter>
    <Parameter Name="AddMapsTexture">Textures\Models\UST\SIC_add.dds</Parameter>
    <Parameter Name="AlphamaskTexture">Textures\Models\UST\SIC_alphamask.dds</Parameter>
  </Material>
</MaterialsLib>
'@ | Set-Content "$content\Materials\UST.xml" -Encoding UTF8

# 3. Tool models.
foreach ($tool in $Tools) {
    $extra = @(); if ($Renders) { $extra = @((Join-Path $build 'renders')) }
    $out = Invoke-Native { & $Blender -b --factory-startup -P "$here\build_ust.py" -- $orig $content $tool @extra }
    $out -split "`n" | Where-Object { $_ -match '^(EXPORTED|DUMMY|RENDERS)|Error|Traceback' }
    if ($out -match 'Traceback') { $out; throw "build_ust.py $tool failed" }
}

# 4. Subparts, unchanged: drill head and grinder disk with their LODs.
$large = Join-Path $orig 'Models\Cubes\large'
$subparts = @()
if ($Tools -contains 'drill') { $subparts += 'DrillHead' }
if ($Tools -contains 'grinder') { $subparts += 'GrinderDisk' }
foreach ($part in $subparts) {
    foreach ($f in Get-ChildItem $large | Where-Object { $_.Name -match "^$part(_LOD\d)?\.(fbx|xml)$" }) {
        if ($f.Extension -eq '.xml') {
            $t = [IO.File]::ReadAllText($f.FullName).Replace("Models\Cubes\large\$part", "Models\UST\$part")
            [IO.File]::WriteAllText((Join-Path $models $f.Name), $t, (New-Object Text.UTF8Encoding $false))
        } else {
            Copy-Item $f.FullName (Join-Path $models $f.Name) -Force
        }
    }
}

# 5. Convert. "does not exist" texture messages are expected: the game finds vanilla textures itself.
$log = Join-Path $build 'mwmbuilder.log'
if (Test-Path $log) { Remove-Item $log -Force -Confirm:$false }
Push-Location $mwmb
try { Invoke-Native { & .\MwmWrap.exe "/s:$models" "/o:$OutDir" "/l:$log" /f /g } | Out-Null } finally { Pop-Location }
$degenerate = @(Get-Content $log | Where-Object { $_ -match 'degenerated triangle' }).Count
if ($degenerate) { Write-Warning "$degenerate degenerated triangles reported (not fatal; see $log)" }
# Also expected: "has no diffuse texture" (vanilla PBR materials have none; the vanilla XMLs set NoDiffuseTexture
# for that) and "already defined in the processor" (one material used by several models in one run).
$errors = Get-Content $log | Where-Object { $_ -match 'ERROR' -and $_ -notmatch 'does not exist|ERROR: $|degenerated triangle|has no diffuse texture|already defined in the processor' }
if ($errors) { $errors; throw 'MwmBuilder reported errors' }
Get-ChildItem $OutDir | Select-Object Name, Length
