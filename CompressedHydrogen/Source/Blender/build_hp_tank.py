"""Builds the High Pressure Hydrogen Tank model (all LODs) from the vanilla small grid small hydrogen tank.

Run headless:
    blender -b --factory-startup -P build_hp_tank.py -- <SDK OriginalContent dir> <output Content dir> [render dir]

Changes to the vanilla model:
- four dark reinforcement bands around the pressure cylinder
- a glowing strip in each band, using the tank's fill-level materials Emissive0..3,
  so the strips light up one after another as the tank fills (no script needed)
- an "EXPLOSIVE DANGER" warning sign (vanilla WarningSigns1 texture) on the front and back panel
- the "HYDROGEN" lettering on the cylinder becomes two lines, "COMPRESSED" above "HYDROGEN"
"""
import sys, os, math
import bpy, bmesh
from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import se_common as se

args = sys.argv[sys.argv.index("--") + 1:]
SDK_CONTENT, OUT_CONTENT = args[0], args[1]
RENDER_DIR = args[2] if len(args) > 2 else None

SRC = os.path.join(SDK_CONTENT, "Models", "Cubes", "small", "HydrogenTankSmall{}.fbx")
OUT_DIR = os.path.join(OUT_CONTENT, "Models", "CH")
OUT = os.path.join(OUT_DIR, "HighPressureTankSmall{}.fbx")

# Pressure cylinder: axis along X, measured from the vanilla model (meters, Blender axes).
AXIS_Z = 0.259
CYL_R = 0.215

# (x center, emissive material) - left to right, Emissive0 lights first.
BANDS = [(-0.375, "Emissive0"), (-0.105, "Emissive1"), (0.035, "Emissive2"), (0.36, "Emissive3")]
BAND_WIDTH = 0.04
BAND_R_OUT = 0.234
STRIP_WIDTH = 0.012
STRIP_R = 0.2365

# Warning sign: flat area of the lower panel (|y| = 0.230), sign sits 1.5 mm in front of it.
SIGN_Y = 0.2315
SIGN_X = (-0.14, 0.14)
SIGN_Z = (-0.297, -0.113)
# "CAUTION - EXPLOSIVE DANGER" in WarningSigns_cm.dds (UV, Blender convention: v=1 is the top).
SIGN_UV = (0.542, 0.731, 0.942, 0.995)

# Lettering on the cylinder (vanilla TextAtlasDark glyphs). Measured from the vanilla "HYDROGEN":
# glyph quads 23.7 mm wide, 25.2 mm pitch, spanning 9.2 degrees of the cylinder.
TEXT_LINES = [("HYDROGEN", 15.0), ("COMPRESSED", 26.5)]  # (text, lower edge in degrees above horizontal)
TEXT_CENTER_X = 0.19
TEXT_RADIUS = 0.2162
GLYPH_W, GLYPH_PITCH, GLYPH_DEG = 0.0237, 0.0252, 9.2
# Glyph centers in TextAtlas (u) and row centers (v); every glyph box is 0.117 x 0.16 UV.
GLYPH_U = {'A': .0586, 'B': .2095, 'C': .3594, 'D': .5024, 'E': .6494, 'F': .7876, 'G': .9214,
           'H': .0557, 'I': .1753, 'J': .2798, 'K': .4224, 'L': .5503, 'M': .6919, 'N': .854,
           'O': .0586, 'P': .2085, 'Q': .3564, 'R': .5049, 'S': .6558, 'T': .7959, 'U': .936,
           'V': .0566, 'W': .2251, 'X': .394, 'Y': .5381, 'Z': .6836}
GLYPH_ROW_V = [0.922, 0.752, 0.586, 0.420]
GLYPH_ROWS = ["ABCDEFG", "HIJKLMN", "OPQRSTU", "VWXYZ"]
GLYPH_BOX = (0.117, 0.16)

# Segment count per LOD (0 = skip the part in that LOD).
LODS = {"": 48, "_LOD1": 32, "_LOD2": 16, "_LOD3": 8}


def material(name):
    m = bpy.data.materials.get(name)
    if m is None:
        m = bpy.data.materials.new(name)
        link_dummy_texture(m)
    return m


def link_dummy_texture(m):
    """MwmBuilder only accepts an FBX material that references a diffuse texture; the real
    textures then come from the material library (MaterialRef in the model XML)."""
    m.use_nodes = True
    nt = m.node_tree
    bsdf = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED')
    img = bpy.data.images.new(m.name + "_cm", 4, 4)
    img.filepath_raw = "//" + m.name + "_cm.dds"
    tex = nt.nodes.new('ShaderNodeTexImage')
    tex.image = img
    nt.links.new(tex.outputs['Color'], bsdf.inputs['Base Color'])


def add_object(name, bm, mats, root):
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    for m in mats:
        me.materials.append(material(m))
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    ob.parent = root
    ob.matrix_parent_inverse = root.matrix_world.inverted()
    return ob


def ring(bm, x, width, r_in, r_out, segs, mat_index):
    """Closed tube segment around the X axis. Outer face smooth, side faces flat."""
    rings = []
    for (dx, r) in ((-width / 2, r_out), (width / 2, r_out), (width / 2, r_in), (-width / 2, r_in)):
        loop = []
        for i in range(segs):
            a = 2 * math.pi * i / segs
            loop.append(bm.verts.new((x + dx, r * math.cos(a), AXIS_Z + r * math.sin(a))))
        rings.append(loop)
    uv = bm.loops.layers.uv.active or bm.loops.layers.uv.new("UVMap")
    # Simple cylindrical mapping (1 UV unit = 1 m) so tiled SE materials and tangents work.
    circ = 2 * math.pi * r_out
    offsets = (0.0, width, width + (r_out - r_in), 2 * width + (r_out - r_in))
    faces = []
    for k in range(4):
        a, b = rings[k], rings[(k + 1) % 4]
        for i in range(segs):
            j = (i + 1) % segs
            f = bm.faces.new((a[i], a[j], b[j], b[i]))
            f.material_index = mat_index
            f.smooth = k in (0, 2)  # outer and inner surface
            u_i, u_j = circ * i / segs, circ * (i + 1) / segs
            v_a, v_b = offsets[k], offsets[k] + (width if k % 2 == 0 else (r_out - r_in))
            for loop, (u, v) in zip(f.loops, ((u_i, v_a), (u_j, v_a), (u_j, v_b), (u_i, v_b))):
                loop[uv].uv = (u, v)
            faces.append(f)
    bmesh.ops.recalc_face_normals(bm, faces=faces)
    for e in bm.edges:
        if len(e.link_faces) == 2 and e.link_faces[0].smooth != e.link_faces[1].smooth:
            e.smooth = False


def build_bands(root, segs):
    bm = bmesh.new()
    for x, _ in BANDS:
        ring(bm, x, BAND_WIDTH, CYL_R - 0.004, BAND_R_OUT, segs, 0)
    add_object("CH_Bands", bm, ["PaintedMetal_Darker"], root)

    bm = bmesh.new()
    mats = [m for _, m in BANDS]
    for idx, (x, _) in enumerate(BANDS):
        ring(bm, x, STRIP_WIDTH, BAND_R_OUT - 0.003, STRIP_R, segs, idx)
    add_object("CH_EmissiveStrips", bm, mats, root)


def build_signs(root):
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")
    u0, v0, u1, v1 = SIGN_UV
    x0, x1 = SIGN_X
    z0, z1 = SIGN_Z
    for side in (-1, 1):
        y = side * SIGN_Y
        # Seen from outside, the sign's left edge is at -x on the front (-y) and +x on the back (+y).
        xl, xr = (x0, x1) if side < 0 else (x1, x0)
        vs = [bm.verts.new((xl, y, z0)), bm.verts.new((xr, y, z0)), bm.verts.new((xr, y, z1)), bm.verts.new((xl, y, z1))]
        f = bm.faces.new(vs if side < 0 else list(reversed(vs)))
        coords = {vs[0]: (u0, v0), vs[1]: (u1, v0), vs[2]: (u1, v1), vs[3]: (u0, v1)}
        for loop in f.loops:
            loop[uv].uv = coords[loop.vert]
    add_object("CH_WarningSigns", bm, ["WarningSigns1"], root)


def build_lettering(root):
    """Replaces the vanilla lettering with TEXT_LINES on both sides of the cylinder."""
    for ob in list(bpy.data.objects):
        if ob.type == 'MESH' and any(s.material and s.material.name.startswith("TextAtlas") for s in ob.material_slots):
            bpy.data.objects.remove(ob)
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")
    bw, bh = GLYPH_BOX
    for text, deg0 in TEXT_LINES:
        a0, a1 = math.radians(deg0), math.radians(deg0 + GLYPH_DEG)
        start = TEXT_CENTER_X - (len(text) * GLYPH_PITCH - (GLYPH_PITCH - GLYPH_W)) / 2
        for side in (1, -1):
            for i, ch in enumerate(text):
                if ch == " ":
                    continue
                # Reading order runs towards -x on the +y side and towards +x on the -y side.
                xa = start + i * GLYPH_PITCH
                xb = xa + GLYPH_W
                if side > 0:
                    xa, xb = 2 * TEXT_CENTER_X - xa, 2 * TEXT_CENTER_X - xb
                def p(x, a):
                    return (x, side * TEXT_RADIUS * math.cos(a), AXIS_Z + TEXT_RADIUS * math.sin(a))
                vs = [bm.verts.new(p(xa, a0)), bm.verts.new(p(xb, a0)), bm.verts.new(p(xb, a1)), bm.verts.new(p(xa, a1))]
                f = bm.faces.new(vs if side < 0 else list(reversed(vs)))
                row = next(r for r, letters in enumerate(GLYPH_ROWS) if ch in letters)
                u, v = GLYPH_U[ch], GLYPH_ROW_V[row]
                coords = {vs[0]: (u - bw / 2, v - bh / 2), vs[1]: (u + bw / 2, v - bh / 2),
                          vs[2]: (u + bw / 2, v + bh / 2), vs[3]: (u - bw / 2, v + bh / 2)}
                for loop in f.loops:
                    loop[uv].uv = coords[loop.vert]
    add_object("CH_Lettering", bm, ["TextAtlasDark"], root)


# SIC badge (mod material CH_SIC, left half of the texture) on the cylinder, front and back, in the bay
# between the two left bands, at the height of the lettering.
BADGE_X, BADGE_DEG, BADGE_SIZE, BADGE_SEGS = -0.24, 25.0, 0.14, 8


def build_badge(root):
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")
    half = BADGE_SIZE / 2
    span = BADGE_SIZE / TEXT_RADIUS                      # radians covered by the badge's height
    a_mid = math.radians(BADGE_DEG)
    for side in (1, -1):
        def p(x, a):
            return (x, side * TEXT_RADIUS * math.cos(a), AXIS_Z + TEXT_RADIUS * math.sin(a))
        # Seen from outside, image left is at -x on the -y side and at +x on the +y side.
        xl, xr = (BADGE_X - half, BADGE_X + half) if side < 0 else (BADGE_X + half, BADGE_X - half)
        for k in range(BADGE_SEGS):
            t0, t1 = k / BADGE_SEGS, (k + 1) / BADGE_SEGS
            a0, a1 = a_mid - span / 2 + span * t0, a_mid - span / 2 + span * t1
            vs = [bm.verts.new(p(xl, a0)), bm.verts.new(p(xr, a0)), bm.verts.new(p(xr, a1)), bm.verts.new(p(xl, a1))]
            f = bm.faces.new(vs if side < 0 else list(reversed(vs)))
            coords = {vs[0]: (0.0, t0), vs[1]: (0.5, t0), vs[2]: (0.5, t1), vs[3]: (0.0, t1)}
            for loop in f.loops:
                loop[uv].uv = coords[loop.vert]
    add_object("CH_SICBadge", bm, ["CH_SIC"], root)


def find_root():
    for ob in bpy.data.objects:
        if ob.parent is None and ob.type == 'MESH':
            return ob
    raise RuntimeError("no root mesh found")


os.makedirs(OUT_DIR, exist_ok=True)
for lod, segs in LODS.items():
    se.reset()
    se.import_fbx(SRC.format(lod))
    se.clean_materials()
    root = find_root()
    build_bands(root, segs)
    if lod in ("", "_LOD1"):
        build_signs(root)
    if lod == "":
        build_lettering(root)
        build_badge(root)
    se.export_fbx(OUT.format(lod))
    print("EXPORTED", OUT.format(lod))
    if RENDER_DIR and lod == "":
        tex = {}
        for mat, png in (("WarningSigns1", "warningsigns.png"), ("TextAtlasDark", "textatlas_alpha.png"), ("CH_SIC", "sic.png")):
            if os.path.exists(os.path.join(RENDER_DIR, png)):
                tex[mat] = os.path.join(RENDER_DIR, png)
        print("RENDERS", se.render_views(RENDER_DIR, "hptank", textures=tex,
                                         views=((35, 25), (-60, 15), (-90, 5), (90, 5), (35, 70))))
