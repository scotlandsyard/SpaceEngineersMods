#!/bin/bash
# Builds the mod's .mwm models (Blender scripts -> FBX -> MwmBuilder under Wine -> ../Models/CH)
# and renders the block icons (-> ../Textures/GUI/Icons/CH).
#
# Requirements: blender, wine, Space Engineers ModSDK (Steam tool), .NET SDK ("dotnet" or DOTNET=<path>).
# Everything generated (Wine prefix, staging folders) goes to Source/.build and can be deleted at any time.
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
MOD="$(dirname "$HERE")"
SDK="${SDK:-$HOME/.steam/steam/steamapps/common/SpaceEngineersModSDK}"
ORIG="$SDK/OriginalContent"
EDITOR="$SDK/Tools/VRageEditor"
DOTNET="${DOTNET:-dotnet}"
BUILD="$HERE/.build"
CONTENT="$BUILD/Content"
OUT="$MOD/Models/CH"
RENDERS="${RENDERS:-$BUILD/renders}"
export WINEPREFIX="$BUILD/wineprefix" WINEDEBUG=-all

mkdir -p "$CONTENT/Materials" "$CONTENT/Models/CH" "$OUT" "$RENDERS"

# 1. MwmBuilder + wrapper. Keen's console MwmBuilder never initializes the VRage platform and
#    crashes; MwmWrap does that first. It needs the 32-bit editor binaries next to MwmBuilder.
if [ ! -f "$BUILD/mwmb/MwmWrap.exe" ]; then
    mkdir -p "$BUILD/mwmb"
    cp -r "$EDITOR/Bin/." "$BUILD/mwmb/"
    cp -r "$EDITOR/Plugins/ModelBuilder/." "$BUILD/mwmb/"
    "$DOTNET" build "$HERE/Tools/MwmWrap/MwmWrap.csproj" -c Release -nologo -v q \
        -p:MwmBin="$BUILD/mwmb" -o "$BUILD/mwmwrap-out"
    cp "$BUILD/mwmwrap-out/MwmWrap.exe" "$BUILD/mwmb/"
fi
[ -d "$WINEPREFIX" ] || wineboot -i >/dev/null 2>&1

# 2. Material library and Blender export.
cp "$ORIG/Materials/"*.xml "$CONTENT/Materials/"
[ -f "$RENDERS/warningsigns.png" ] || magick "$SDK/../SpaceEngineers/Content/Textures/Models/Cubes/WarningSigns_cm.DDS" \
    -alpha off -resize 1024x1024 "$RENDERS/warningsigns.png" 2>/dev/null || true
if [ ! -f "$RENDERS/textatlas_alpha.png" ]; then  # preview only: glyph mask (BC4, ImageMagick cannot read it)
    python3 -I "$HERE/Tools/bc4_to_pgm.py" "$SDK/../SpaceEngineers/Content/Textures/Models/Cubes/TextAtlas_alphamask.dds" "$RENDERS/textatlas_alpha.pgm" \
        && magick "$RENDERS/textatlas_alpha.pgm" "$RENDERS/textatlas_alpha.png" || true
fi
blender -b --factory-startup -P "$HERE/Blender/build_hp_tank.py" -- "$ORIG" "$CONTENT" "$RENDERS" 2>&1 \
    | grep -E 'EXPORTED|RENDERS|Error|Traceback' | grep -v 'could not find any file' || true
blender -b --factory-startup -P "$HERE/Blender/build_compressor.py" -- "$ORIG" "$CONTENT" "$RENDERS" 2>&1 \
    | grep -E 'EXPORTED|RENDERS|Error|Traceback' | grep -v 'could not find any file' || true
blender -b --factory-startup -P "$HERE/Blender/build_valve_inline.py" -- "$ORIG" "$CONTENT" "$RENDERS" 2>&1 \
    | grep -E 'EXPORTED|RENDERS|Error|Traceback' | grep -v 'could not find any file' || true

# 3. Tank model XMLs (materials list from the vanilla tank + the warning sign) and collision.
#    Scratch-built models (valves, compressor) write their own XML in the Blender script.
for lod in "" _LOD1 _LOD2 _LOD3; do
    python3 -I - "$ORIG/Models/Cubes/small/HydrogenTankSmall$lod.xml" "$CONTENT/Models/CH/HighPressureTankSmall$lod.xml" <<'PY'
import re, sys
src, dst = sys.argv[1], sys.argv[2]
t = open(src, encoding="utf-8-sig").read().replace("\r\n", "\n")
t = t.replace("Models\\Cubes\\small\\HydrogenTankSmall_", "Models\\CH\\HighPressureTankSmall_")
if "WarningSigns1" not in t:
    t = re.sub(r"(<Model Name=\"Default\">\n)", r'\1  <MaterialRef Name="WarningSigns1" />\n', t, count=1)
open(dst, "w", encoding="utf-8").write(t)
PY
done
cp "$ORIG/Models/Cubes/small/HydrogenTankSmall.hkt" "$CONTENT/Models/CH/HighPressureTankSmall.hkt"

# 4. Convert. Missing-texture messages are expected: textures are looked up in the staging folder,
#    the game finds them in its own Content folder.
(cd "$BUILD/mwmb" && wine MwmWrap.exe "/s:Z:$CONTENT/Models/CH" "/o:Z:$OUT" "/l:Z:$BUILD/mwmbuilder.log" /f /g >/dev/null 2>&1) || true
if grep -v -e 'does not exist' -e 'ERROR: $' "$BUILD/mwmbuilder.log" | grep -q 'ERROR'; then
    grep -v -e 'does not exist' -e 'ERROR: $' "$BUILD/mwmbuilder.log" | grep -A3 'ERROR'
    exit 1
fi
# 5. Block icons: rendered from the compiled models, stored as DDS (DXT5 with alpha) like vanilla icons.
ICONS="$MOD/Textures/GUI/Icons/CH"
mkdir -p "$ICONS" "$BUILD/icons"
blender -b --factory-startup -P "$HERE/Blender/render_icons.py" -- "$MOD" "$BUILD/icons" 2>&1 | grep -E '^ICON|Error|Traceback' || true
for f in "$BUILD/icons/"*.png; do
    magick "$f" -resize 256x256 -define dds:compression=dxt5 -define dds:mipmaps=0 "$ICONS/$(basename "$f" .png).dds"
done
ls -la "$OUT" "$ICONS"
