"""Builds the Upgradable Ship Tools models from the vanilla ship tool models in Keen's ModSDK.

Run headless (Build-Models.ps1 does this):
    blender -b --factory-startup -P build_ust.py -- <SDK OriginalContent dir> <output Content dir> <tool> [render dir]
tool: welder, grinder or drill.

Layout, in game axes (forward = -Z, up = +Y, metres, origin = block centre):
- the vanilla tool moves 1.25 m forward, so the new block is one block longer at the back;
- the back two block spaces get a housing with 8 upgrade ports, 2 on each side, placed like the assembler's;
- the vanilla back end (conveyor port and its frame) moves to the back of the housing;
- SIC badge on the back face, armored SIC lettering on a band around the front of the housing.
Blender axes are game axes turned: Blender (x, y, z) = game (x, -z, y).
"""
import sys, os, math
import bpy, bmesh
from mathutils import Vector

args = sys.argv[sys.argv.index("--") + 1:]
SDK, OUT, TOOL = args[0], args[1], args[2]
RENDERS = args[3] if len(args) > 3 else None
SRC = os.path.join(SDK, "Models", "Cubes", "large")
OUT_DIR = os.path.join(OUT, "Models", "UST")

# Vanilla name, vanilla length in blocks.
TOOLS = {"welder": ("Welder", 2), "grinder": ("Grinder", 2), "drill": ("Drill", 3)}
VANILLA, CELLS = TOOLS[TOOL]
NAME = "UST_Large" + VANILLA
H = (CELLS + 1) * 1.25           # new half length
SHIFT = -1.25                    # vanilla model moves forward
HOUSE = 2.5                      # the vanilla back end moves back by this much
ZB = H - 5.0                     # front of the ported section (back two block spaces)
OLD_BACK = CELLS * 1.25 + SHIFT  # vanilla back face after the shift
CAP = 0.35                       # depth of the vanilla back end that moves to the housing's back
BAND = 0.32                      # lettering band in front of the ported section
HALF = 1.25

COLOR, DARK, VDARK, SIC = "PaintedMetal_Colorable", "PaintedMetal_Darker", "PaintedMetal_VeryDark", "UST_SIC"
BADGE_UV = (0.0, 0.0, 0.5, 1.0)
WORDMARK_UV = (0.506, 0.248, 0.994, 0.752)   # from Build-Logo.ps1 (armored wordmark), aspect 1.94 : 1
WORDMARK_ASPECT = 1.94


def b(p):
    """Game axes -> Blender axes."""
    return Vector((p[0], -p[2], p[1]))


def g(p):
    """Blender axes -> game axes."""
    return Vector((p[0], p[2], -p[1]))


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def material(name):
    return bpy.data.materials.get(name) or bpy.data.materials.new(name)


def import_vanilla(fbx):
    """Imports a vanilla FBX and puts it where MwmBuilder put it in the vanilla .mwm: no parents, scale applied.

    The vanilla roots carry a node translation (Lcl) and a geometric offset (GeometricTranslation, which FBX doesn't
    pass on to children). Blender places everything at its true FBX position; MwmBuilder doesn't: it leaves the root
    mesh offset by its Lcl and every child offset by the root's geometric offset. Checked against the vanilla .mwm
    dummies and bounding boxes of the welder, grinder and drill."""
    from io_scene_fbx import parse_fbx
    bpy.ops.import_scene.fbx(filepath=fbx, use_custom_props=True)
    roots = [o for o in bpy.data.objects if o.parent is None]
    assert len(roots) == 1, f"{fbx}: expected one root, found {[o.name for o in roots]}"
    root = roots[0]
    geo = Vector((0, 0, 0))
    tree, _ = parse_fbx.parse(fbx)
    for e in next(x for x in tree.elems if x.id == b'Objects').elems:
        if e.id == b'Model' and e.props[1].split(b'\x00')[0].decode() == root.name:
            for p in next((x for x in e.elems if x.id == b'Properties70'), None).elems:
                if p.props[0] == b'GeometricTranslation':
                    geo = Vector(p.props[4:7])
    geo_w = root.matrix_world.to_3x3() @ geo
    lcl_w = root.matrix_world.translation - geo_w
    for ob in bpy.data.objects:
        mw = ob.matrix_world.copy()
        ob.parent = None
        mw.translation -= lcl_w if ob is root else geo_w
        ob.matrix_world = mw
    bpy.ops.object.select_all(action='DESELECT')
    for ob in bpy.data.objects:
        if ob.type == 'MESH':
            ob.select_set(True)
            bpy.context.view_layer.objects.active = ob
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    # Blender renames clashing materials to "Name.001"; MwmBuilder matches materials by name.
    for m in list(bpy.data.materials):
        base = m.name.split(".")[0]
        if base != m.name:
            target = bpy.data.materials.get(base)
            if target is None:
                m.name = base
            else:
                for ob in bpy.data.objects:
                    for slot in getattr(ob, "material_slots", []):
                        if slot.material == m:
                            slot.material = target


def move_game(ob, dz):
    ob.location = ob.location + b((0, 0, dz))


def rework_vanilla():
    """Shifts the vanilla model forward, moves its back end to the housing's back and removes what the housing covers."""
    for ob in bpy.data.objects:
        move_game(ob, SHIFT)
    bpy.context.view_layer.update()
    for ob in list(bpy.data.objects):
        if ob.type == 'EMPTY':
            z = g(ob.matrix_world.translation).z
            if ob.name.startswith("detector_conveyor") and z > OLD_BACK - CAP:
                move_game(ob, HOUSE)                      # the back conveyor port
                if "highlight" in ob.keys():
                    del ob["highlight"]
            elif z > ZB or "upgrade" in ob.name:
                bpy.data.objects.remove(ob)               # side ports, terminals and anything else under the housing
            continue
        if ob.type != 'MESH':
            continue
        if ob.name.startswith("detector_") and "section" in ob.name:
            bpy.data.objects.remove(ob)                   # highlight sections: their detectors are gone or moved
            continue
        mw = ob.matrix_world
        zs = [g(mw @ v.co).z for v in ob.data.vertices]
        if not zs:
            continue
        if min(zs) > OLD_BACK - CAP:
            move_game(ob, HOUSE)                          # wholly in the back end: move it
            continue
        bm = bmesh.new()
        bm.from_mesh(ob.data)
        cap_faces = [f for f in bm.faces if all(g(mw @ v.co).z > OLD_BACK - CAP for v in f.verts)]
        if cap_faces:                                     # part of the back end: copy those faces to the back
            cap = ob.copy()
            cap.data = ob.data.copy()
            cap.name = ob.name + "_back"
            bpy.context.scene.collection.objects.link(cap)
            cbm = bmesh.new()
            cbm.from_mesh(cap.data)
            bmesh.ops.delete(cbm, geom=[f for f in cbm.faces if not all(g(mw @ v.co).z > OLD_BACK - CAP for v in f.verts)], context='FACES')
            cbm.to_mesh(cap.data)
            cbm.free()
            move_game(cap, HOUSE)
        covered = [f for f in bm.faces if all(g(mw @ v.co).z > ZB + 0.01 for v in f.verts)]
        bmesh.ops.delete(bm, geom=covered, context='FACES')
        bm.to_mesh(ob.data)
        bm.free()
        if not ob.data.polygons:
            bpy.data.objects.remove(ob)


class Mesh:
    """Collects quads in game axes and turns them into one object."""

    def __init__(self):
        self.bm = bmesh.new()
        self.uv = self.bm.loops.layers.uv.new("UVMap")
        self.mats = []

    def quad(self, c, n, u, w, h, mat, uv=None):
        """Rectangle w x h centred on c, facing n, with its width along u (game axes)."""
        c, n, u = Vector(c), Vector(n).normalized(), Vector(u).normalized()
        v = n.cross(u)
        pts = [c - u * w / 2 - v * h / 2, c + u * w / 2 - v * h / 2, c + u * w / 2 + v * h / 2, c - u * w / 2 + v * h / 2]
        if uv is None:   # tiling materials: 1 texture per 2.5 m
            uvs = [((p.dot(u)) / 2.5, (p.dot(v)) / 2.5) for p in pts]
        else:
            u0, v0, u1, v1 = uv
            uvs = [(u0, v0), (u1, v0), (u1, v1), (u0, v1)]
        if mat not in self.mats:
            self.mats.append(mat)
        f = self.bm.faces.new([self.bm.verts.new(b(p)) for p in pts])
        f.material_index = self.mats.index(mat)
        for loop, t in zip(f.loops, uvs):
            loop[self.uv].uv = t

    def box(self, lo, hi, mat, skip=()):
        lo, hi = Vector(lo), Vector(hi)
        c, s = (lo + hi) / 2, hi - lo
        faces = {"+x": ((hi.x, c.y, c.z), (1, 0, 0), (0, 0, -1), s.z, s.y), "-x": ((lo.x, c.y, c.z), (-1, 0, 0), (0, 0, 1), s.z, s.y),
                 "+y": ((c.x, hi.y, c.z), (0, 1, 0), (1, 0, 0), s.x, s.z), "-y": ((c.x, lo.y, c.z), (0, -1, 0), (1, 0, 0), s.x, s.z),
                 "+z": ((c.x, c.y, hi.z), (0, 0, 1), (1, 0, 0), s.x, s.y), "-z": ((c.x, c.y, lo.z), (0, 0, -1), (-1, 0, 0), s.x, s.y)}
        for k, (fc, n, u, w, h) in faces.items():
            if k not in skip:
                self.quad(fc, n, u, w, h, mat)

    def emit(self, name, bevel=0.0):
        bmesh.ops.remove_doubles(self.bm, verts=self.bm.verts, dist=1e-5)
        me = bpy.data.meshes.new(name)
        self.bm.to_mesh(me)
        self.bm.free()
        for m in self.mats:
            me.materials.append(material(m))
        ob = bpy.data.objects.new(name, me)
        bpy.context.scene.collection.objects.link(ob)
        if bevel > 0:
            mod = ob.modifiers.new("bevel", 'BEVEL')
            mod.width, mod.segments, mod.limit_method = bevel, 2, 'ANGLE'
            mod.angle_limit, mod.harden_normals = math.radians(50), True
        return ob


# Faces around the tool's long axis: (normal, width direction for lettering read from outside).
SIDES = [((1, 0, 0), (0, 0, -1)), ((-1, 0, 0), (0, 0, 1)), ((0, 1, 0), (1, 0, 0)), ((0, -1, 0), (-1, 0, 0))]
CELL_CENTRES = [ZB + 1.25, ZB + 3.75]


def back_surface(x, y, r):
    """Game z of the outermost back-end surface near (x, y), so the badge sits on it."""
    best = H - 0.05
    for ob in bpy.data.objects:
        if ob.type == 'MESH' and not ob.name.startswith("UST_"):
            mw = ob.matrix_world
            for v in ob.data.vertices:
                p = g(mw @ v.co)
                if abs(p.x - x) < r and abs(p.y - y) < r and p.z > best:
                    best = p.z
    return best


def build_housing(stage, lod):
    """stage 3 = finished; 1 and 2 = construction stages. lod 0 has the details, higher LODs are plainer."""
    m = Mesh()
    back = H - CAP + 0.02
    if stage == 1:   # frame only
        t = 0.12
        for sx in (-1, 1):
            for sy in (-1, 1):
                x, y = sx * (HALF - t / 2), sy * (HALF - t / 2)
                m.box((x - t / 2, y - t / 2, ZB - BAND), (x + t / 2, y + t / 2, back), DARK)
        return m.emit(f"UST_housing_s{stage}")
    m.box((-HALF, -HALF, ZB), (HALF, HALF, back), COLOR if stage == 3 else DARK, skip=("-z",))
    m.box((-HALF, -HALF, ZB - BAND), (HALF, HALF, ZB), VDARK, skip=("+z",))
    if stage == 3 and lod <= 1:
        # port pads, one per port, slightly raised
        for n, u in SIDES:
            n = Vector(n)
            for zc in CELL_CENTRES:
                m.quad(n * (HALF + 0.004) + Vector((0, 0, zc)), n, u, 1.5, 1.5, DARK)
    if stage == 3 and lod == 0:
        # armored SIC lettering on the band, all four sides
        hgt = 0.22
        for n, u in SIDES:
            n = Vector(n)
            m.quad(n * (HALF + 0.003) + Vector((0, 0, ZB - BAND / 2)), n, u_for_band(n), hgt * WORDMARK_ASPECT, hgt, SIC, WORDMARK_UV)
        # round badge on the back face, top-left corner as seen from behind
        bx, by, r = -0.975, 0.975, 0.23
        z = back_surface(bx, by, r) + 0.003
        m.quad((bx, by, z), (0, 0, 1), (1, 0, 0), 2 * r, 2 * r, SIC, BADGE_UV)
    return m.emit(f"UST_housing_s{stage}_l{lod}", bevel=0.02 if lod == 0 and stage == 3 else 0.0)


def u_for_band(n):
    """Width direction of the lettering on each band face, so it reads left to right from outside."""
    if n.x > 0.5:
        return Vector((0, 0, -1))   # read towards the front
    if n.x < -0.5:
        return Vector((0, 0, 1))
    if n.y > 0.5:
        return Vector((1, 0, 0))
    return Vector((-1, 0, 0))


def add_ports():
    k = 1
    for n, _ in SIDES:
        for zc in CELL_CENTRES:
            e = bpy.data.objects.new(f"detector_upgrade_{k:03d}", None)
            e.empty_display_type = 'CUBE'
            e.location = b(Vector(n) * 1.0 + Vector((0, 0, zc)))
            e.scale = (0.536, 0.536, 0.536)
            bpy.context.scene.collection.objects.link(e)
            k += 1


def used_materials():
    names = []
    for ob in bpy.data.objects:
        if ob.type == 'MESH':
            used = {p.material_index for p in ob.data.polygons}
            for i, slot in enumerate(ob.material_slots):
                if slot.material and i in used and slot.material.name not in names:
                    names.append(slot.material.name)
    return names


def drop_unused_slots():
    for ob in bpy.data.objects:
        if ob.type != 'MESH':
            continue
        used = {p.material_index for p in ob.data.polygons}
        for i in reversed(range(len(ob.material_slots))):
            if i not in used:
                ob.active_material_index = i
                bpy.context.view_layer.objects.active = ob
                bpy.ops.object.material_slot_remove()


def export(name):
    drop_unused_slots()
    path = os.path.join(OUT_DIR, name + ".fbx")
    bpy.ops.export_scene.fbx(filepath=path, use_custom_props=True, object_types={'EMPTY', 'MESH'}, mesh_smooth_type='FACE',
                             use_tspace=True, add_leaf_bones=False, bake_anim=False)
    print("EXPORTED", name)


def write_xml(name, lods):
    mats = used_materials()
    lines = ['<?xml version="1.0"?>', '<Model Name="Default">',
             '  <Parameter Name="RescaleFactor">0.01</Parameter>', '  <Parameter Name="Centered">false</Parameter>',
             '  <Parameter Name="NoDiffuseTexture">true</Parameter>']
    lines += [f'  <MaterialRef Name="{m}" />' for m in mats if not m.startswith("SE_Blocks")]
    for suffix, dist in lods:
        lines += [f'  <LOD Distance="{dist}">', f'    <Model>Models\\UST\\{name}{suffix}</Model>', '  </LOD>']
    lines.append('</Model>')
    with open(os.path.join(OUT_DIR, name + ".xml"), "w", encoding="utf-8") as f:
        f.write("\n".join(lines) + "\n")


def lod_distances(xml):
    import re
    text = open(os.path.join(SRC, xml), encoding="utf-8").read()
    return [float(d) for d in re.findall(r'LOD Distance="([\d.]+)"', text)]


def find(base):
    for ext in (".FBX", ".fbx"):
        if os.path.exists(os.path.join(SRC, base + ext)):
            return os.path.join(SRC, base + ext)
    return None


os.makedirs(OUT_DIR, exist_ok=True)
summary = []

# Finished model and its LODs.
dists = lod_distances(VANILLA + ".xml")
for lod in range(len(dists) + 1):
    suffix = "" if lod == 0 else f"_LOD{lod}"
    reset()
    import_vanilla(find(VANILLA + suffix))
    rework_vanilla()
    build_housing(3, lod)
    if lod == 0:
        add_ports()
    export(NAME + suffix)
    write_xml(NAME + suffix, [(f"_LOD{i + 1}", d) for i, d in enumerate(dists)] if lod == 0 else [])
    if lod == 0:
        for ob in bpy.data.objects:
            if ob.type == 'EMPTY':
                summary.append(f"DUMMY {ob.name} {tuple(round(c, 3) for c in g(ob.location))}")

# Build stages (vanilla stage + a housing stage), each with one LOD like vanilla.
for stage in (1, 2, 3):
    base = f"{VANILLA}Construction_{stage}"
    for lod in (0, 1):
        src = find(base + ("" if lod == 0 else "_LOD1"))
        if src is None:
            continue
        name = f"{NAME}_Construction{stage}" + ("" if lod == 0 else "_LOD1")
        reset()
        import_vanilla(src)
        rework_vanilla()
        build_housing(min(stage, 2), 1 if lod else 0)
        export(name)
        write_xml(name, [("_LOD1", 5)] if lod == 0 and find(base + "_LOD1") else [])

for line in summary:
    print(line)

if RENDERS:
    reset()
    import_vanilla(find(VANILLA))
    rework_vanilla()
    build_housing(3, 0)
    add_ports()
    scene = bpy.context.scene
    scene.render.engine = 'BLENDER_WORKBENCH'
    scene.display.shading.color_type = 'MATERIAL'
    scene.render.resolution_x = scene.render.resolution_y = 700
    pal = {"Colorable": (0.55, 0.57, 0.6), "Darker": (0.18, 0.18, 0.2), "VeryDark": (0.08, 0.08, 0.09), "UST_SIC": (0.1, 0.9, 1.0)}
    for mat in bpy.data.materials:
        mat.diffuse_color = (*next((c for k, c in pal.items() if k in mat.name), (0.4, 0.4, 0.42)), 1)
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    scene.collection.objects.link(cam)
    scene.camera = cam
    os.makedirs(RENDERS, exist_ok=True)
    for i, (az, el) in enumerate(((35, 25), (-145, 25), (-90, 5))):
        a, e, d = math.radians(az), math.radians(el), H * 3.2
        cam.location = Vector((d * math.cos(e) * math.cos(a), d * math.cos(e) * math.sin(a), d * math.sin(e)))
        cam.rotation_euler = (-cam.location).to_track_quat('-Z', 'Y').to_euler()
        scene.render.filepath = os.path.join(RENDERS, f"{NAME}_{i}.png")
        bpy.ops.render.render(write_still=True)
    print("RENDERS", RENDERS)
