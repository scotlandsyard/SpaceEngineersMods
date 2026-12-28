"""Renders the block icons (transparent PNG) from the compiled models with their real textures.

    blender -b --factory-startup -P render_icons.py -- <mod dir> <out dir>

Decal materials (Atlas*, ButtonsAtlas*) are left out: without their alpha mask they would show as solid
rectangles. Glowing parts get a flat glow color, the LCD a dark blue.
"""
import sys, os
import bpy, bmesh

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import se_common as se
import mwm_import
from preview_mwm_lib import textures_for

args = sys.argv[sys.argv.index("--") + 1:]
MOD, OUT = args[0], args[1]
M = os.path.join(MOD, "Models", "CH")

# (icon name, model, [(subpart model, location)], view (azimuth, elevation))
ICONS = [
    ("HydrogenCompressor", "HydrogenCompressor_LOD0.mwm", [("HydrogenCompressorFan_LOD0.mwm", (1.25, 1.9, 1.95))], (-135, 28)),
    ("HighPressureTankSmall", "HighPressureTankSmall_LOD0.mwm", [], (-50, 25)),
    ("HighPressureValve", "HighPressureValveInline_LOD0.mwm", [], (40, 25)),
]
GLOW = {"Emissive": (0.3, 1.0, 0.45), "Emissive0": (0.2, 0.8, 1.0), "Emissive1": (0.2, 0.8, 1.0),
        "Emissive2": (0.2, 0.8, 1.0), "Emissive3": (0.2, 0.8, 1.0), "CockpitScreen_01": (0.05, 0.2, 0.4),
        "PlasticWhite": (0.92, 0.92, 0.9)}

for name, model, subparts, view in ICONS:
    se.reset()
    objs = [mwm_import.load(os.path.join(M, model), "model")[0]]
    for sub, loc in subparts:
        ob, _ = mwm_import.load(os.path.join(M, sub), sub)
        ob.location = loc
        objs.append(ob)
    for ob in objs:
        bm = bmesh.new(); bm.from_mesh(ob.data)
        drop = [f for f in bm.faces if ob.material_slots[f.material_index].material.name.startswith(("Atlas", "ButtonsAtlas"))]
        bmesh.ops.delete(bm, geom=drop, context='FACES'); bm.to_mesh(ob.data); bm.free()
    tex = textures_for(os.path.join(M, model))
    se.render_views(OUT, name, views=(view,), res=512, textures=tex, dist=1.45, transparent=True, colors=GLOW)
    os.replace(os.path.join(OUT, f"{name}_0.png"), os.path.join(OUT, f"{name}.png"))
    print("ICON", name)
