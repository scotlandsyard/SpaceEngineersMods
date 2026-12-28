"""Builds the inline High Pressure Valve (small grid, 1x1x2, closed sci-fi housing).

Run headless:
    blender -b --factory-startup -P build_valve_inline.py -- <SDK OriginalContent dir> <output Content dir> [render dir]

Layout (Blender axes, meters; block spans x +-0.25, y +-0.5, z +-0.25; ports on both ends, +-Y):
- octagonal main housing with chamfered end collars, vents and trim strips (vanilla Atlas3/Atlas4 decals)
- four glowing level rings around the middle: Emissive0..3. The game treats the valve as a gas tank and lights
  them with its fill level, which the script keeps equal to the HP reserve.
- conveyor ports and detector dummies copied from the vanilla small conveyor (its +Y and -Y ports)
"""
import sys, os, math
import bpy
from mathutils import Vector, Matrix

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import se_common as se
from se_shapes import Parts

args = sys.argv[sys.argv.index("--") + 1:]
SDK_CONTENT, OUT_CONTENT = args[0], args[1]
RENDER_DIR = args[2] if len(args) > 2 else None

SRC = os.path.join(SDK_CONTENT, "Models", "Cubes", "small", "Conveyor.FBX")
OUT_DIR = os.path.join(OUT_CONTENT, "Models", "CH")
NAME = "HighPressureValveInline"

# Vanilla conveyor parts on its +Y / -Y faces -> moved to the ends of the 2-block housing.
PORTS = {+1: ["detector_conveyorline_small_001", "dummy_detector_conveyorline_small_005", "SmallFrame_001"],
         -1: ["detector_conveyorline_small_002", "dummy_detector_conveyorline_small_002", "SmallFrame_003"]}

# (suffix, detail, switch distance in m)
LODS = [("", 2, None), ("_LOD1", 1, 4), ("_LOD2", 0, 10)]

COLOR = "PaintedMetal_Colorable"
DARK = "PaintedMetal_Darker"
VDARK = "PaintedMetal_VeryDark"
ATL3 = "Atlas3_Darker"
ATL3C = "Atlas3_Colorable"
ATL4 = "Atlas4_Darker"
LED_MATS = ["Emissive0", "Emissive1", "Emissive2", "Emissive3"]
OFS = 0.0007  # decal offset above the surface

BODY_R, BODY_C, BODY_Y = 0.19, 0.06, 0.36     # half width, chamfer, half length of the main housing
COLLAR_R, COLLAR_C, COLLAR_Y = 0.215, 0.055, (0.362, 0.452)
RING_Y = [-0.105, -0.035, 0.035, 0.105]       # level rings, Emissive0 at -y


def octa(p, half, chamfer, y0, y1, mat):
    p.cbox((-half, y0, -half), (half, y1, half), chamfer, "y", mat)


def build_housing(detail):
    p = Parts()
    octa(p, BODY_R, BODY_C, -BODY_Y, BODY_Y, COLOR)
    for s in (-1, 1):
        y0, y1 = sorted((s * COLLAR_Y[0], s * COLLAR_Y[1]))
        octa(p, COLLAR_R, COLLAR_C, y0, y1, DARK)
        y0, y1 = sorted((s * 0.335, s * 0.362))
        octa(p, 0.2, 0.062, y0, y1, VDARK)               # neck between housing and collar
    # dark band that carries the level rings
    octa(p, BODY_R + 0.004, BODY_C + 0.001, RING_Y[0] - 0.03, RING_Y[-1] + 0.03, VDARK)
    for y in RING_Y[:-1]:                                  # separators between the rings
        octa(p, BODY_R + 0.008, BODY_C + 0.002, y + 0.031, y + 0.039, DARK)
    for y in (RING_Y[0] - 0.034, RING_Y[-1] + 0.034):      # end rims of the band
        octa(p, BODY_R + 0.01, BODY_C + 0.003, y - 0.006, y + 0.006, DARK)

    if detail >= 1:
        flat = BODY_R
        diag = (BODY_R - BODY_C / 2)  # center of a chamfer face
        for s in (-1, 1):
            yc = s * 0.235
            for side in (-1, 1):
                # vents on the side faces, tall axis along the housing
                p.decal((side * flat, yc, 0), (side, 0, 0), (0, 1, 0), 0.085, 0.17, ATL3, "louvre", OFS)
            # top: vent grid, bottom: hatch
            p.decal((0, yc, flat), (0, 0, 1), (0, 1, 0), 0.16, 0.16, ATL3C, "vent_grid", OFS)
            p.decal((0, yc, -flat), (0, 0, -1), (0, 1, 0), 0.16, 0.16, ATL3, "hatch", OFS)
            # bolt strips on the four chamfer faces
            for cx, cz in ((1, 1), (1, -1), (-1, 1), (-1, -1)):
                n = Vector((cx, 0, cz)).normalized()
                p.strip((cx * diag, yc, cz * diag), n, (0, 1, 0), 0.17, 0.028, ATL4, "bolt_bar", repeat=0.22, offset=OFS)
            # collar faces: small bolt plates on top and sides
            ym = s * sum(COLLAR_Y) / 2
            p.decal((0, ym, COLLAR_R), (0, 0, 1), (1, 0, 0), 0.06, 0.09, ATL3, "bolt_plate", OFS)
            for side in (-1, 1):
                p.decal((side * COLLAR_R, ym, 0), (side, 0, 0), (0, 0, 1), 0.06, 0.09, ATL3, "bolt_plate", OFS)
    return p


def build_rings():
    """Glowing level rings, slightly proud of the dark band (no chamfer, crisp edges)."""
    p = Parts()
    for y, mat in zip(RING_Y, LED_MATS):
        octa(p, BODY_R + 0.006, BODY_C + 0.0015, y - 0.012, y + 0.012, mat)
    return p


def build_construction(stage):
    p = Parts()
    for s in (-1, 1):
        y0, y1 = sorted((s * COLLAR_Y[0], s * COLLAR_Y[1]))
        octa(p, COLLAR_R, COLLAR_C, y0, y1, DARK)
    if stage >= 2:
        octa(p, BODY_R, BODY_C, -BODY_Y, BODY_Y, "Construction")
    else:
        for x in (-0.15, 0.15):
            for z in (-0.15, 0.15):
                p.box((x - 0.012, -0.362, z - 0.012), (x + 0.012, 0.362, z + 0.012), "Construction")
    return p


def place_ports():
    """Keeps the +-Y vanilla ports and moves them 0.25 m outwards to the ends of the 2-block housing."""
    for ob in bpy.data.objects:
        if ob.parent is not None:
            mw = ob.matrix_world.copy()
            ob.parent = None
            ob.matrix_world = mw
    keep = {name: s for s, names in PORTS.items() for name in names}
    for ob in list(bpy.data.objects):
        if ob.name not in keep:
            bpy.data.objects.remove(ob)
    for ob in bpy.data.objects:
        ob.matrix_world = Matrix.Translation((0, keep[ob.name] * 0.25, 0)) @ ob.matrix_world


def used_materials():
    used = []
    for ob in bpy.data.objects:
        if ob.type == 'MESH':
            for poly in ob.data.polygons:
                name = ob.material_slots[poly.material_index].material.name
                if name not in used:
                    used.append(name)
    return used


def write_xml(path, mats, lods):
    lines = ['<?xml version="1.0"?>', '<Model Name="Default">',
             '  <Parameter Name="Centered">false</Parameter>',
             '  <Parameter Name="RescaleFactor">0.01</Parameter>',
             '  <Parameter Name="RescaleToLengthInMeters">false</Parameter>']
    lines += [f'  <MaterialRef Name="{m}" />' for m in mats]
    for suffix, dist in lods:
        lines += [f'  <LOD Distance="{dist}">', f'    <Model>Models\\CH\\{NAME}{suffix}</Model>', '  </LOD>']
    lines.append('</Model>')
    with open(path, "w", encoding="utf-8") as f:
        f.write("\n".join(lines) + "\n")


os.makedirs(OUT_DIR, exist_ok=True)
for suffix, detail, _ in LODS:
    se.reset()
    se.import_fbx(SRC)
    place_ports()
    se.clean_materials()
    build_housing(detail).emit(NAME, bevel=0.004 if detail >= 2 else 0.0)
    build_rings().emit("LevelRings")
    fbx = os.path.join(OUT_DIR, f"{NAME}{suffix}.fbx")
    se.export_fbx(fbx)
    write_xml(os.path.join(OUT_DIR, f"{NAME}{suffix}.xml"), used_materials(),
              [(s, d) for s, _, d in LODS[1:]] if suffix == "" else [])
    print("EXPORTED", fbx)
    if RENDER_DIR and suffix == "":
        print("RENDERS", se.render_views(RENDER_DIR, "valve_inline",
                                         views=((35, 25), (-60, 20), (120, 30), (-90, 60))))

for stage in (1, 2):
    se.reset()
    build_construction(stage).emit(f"{NAME}_Construction{stage}", bevel=0.004)
    se.export_fbx(os.path.join(OUT_DIR, f"{NAME}_Construction{stage}.fbx"))
    write_xml(os.path.join(OUT_DIR, f"{NAME}_Construction{stage}.xml"), used_materials(), [])
    print("EXPORTED", f"{NAME}_Construction{stage}")
