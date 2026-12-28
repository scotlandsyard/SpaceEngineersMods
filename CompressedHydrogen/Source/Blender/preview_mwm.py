"""Renders previews of compiled .mwm models with their real SE textures (color/metal map only).

    blender -b --factory-startup -P preview_mwm.py -- <out dir> <prefix> <model.mwm> [<subpart.mwm>@x,y,z ...]

Texture paths inside the mwm are relative to a Content folder; they are searched in the mod folder the model
belongs to (parent of "Models") and in the game's Content folder.
"""
import sys, os, math
import bpy

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import se_common as se
import mwm_import
from preview_mwm_lib import textures_for

args = sys.argv[sys.argv.index("--") + 1:]
OUT, PREFIX, MODEL = args[0], args[1], args[2]
EXTRA = args[3:]

se.reset()
ob, data = mwm_import.load(MODEL, "model")
for spec in EXTRA:
    path, _, pos = spec.partition("@")
    sub, _ = mwm_import.load(path, os.path.basename(path))
    if pos:
        sub.location = [float(v) for v in pos.split(",")]

textures = textures_for(MODEL, decal_normals=True)
print("PARTS", [(p[0], len(p[2]) // 3) for p in data.get("parts", [])])
print("TEXTURES", {k: os.path.basename(v) for k, v in textures.items()})
print("TRIS", sum(len(p[2]) // 3 for p in data.get("parts", [])))
print("RENDERS", se.render_views(OUT, PREFIX, textures=textures, res=int(os.environ.get("RES", "900")),
                                 views=[tuple(map(float, v.split(","))) for v in os.environ.get("VIEWS", "50,25;130,25;-60,20;-130,30").split(";")]))
