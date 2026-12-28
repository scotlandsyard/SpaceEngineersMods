"""Shared helpers for building Space Engineers models in Blender (run headless with blender -b -P)."""
import bpy, re, math, os
from mathutils import Vector

MAT_SUFFIX = re.compile(r"\.\d{3}$")

def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)

def import_fbx(path):
    bpy.ops.import_scene.fbx(filepath=path, use_custom_props=True)

def clean_materials():
    """Blender renames duplicate materials to 'Name.001'. MwmBuilder matches materials by name,
    so map every slot back to the base name and drop slots no face uses."""
    for ob in bpy.data.objects:
        if ob.type != 'MESH':
            continue
        for slot in ob.material_slots:
            m = slot.material
            if m and MAT_SUFFIX.search(m.name):
                base = MAT_SUFFIX.sub("", m.name)
                target = bpy.data.materials.get(base) or m
                if target is m:
                    m.name = base
                slot.material = target
        used = {p.material_index for p in ob.data.polygons}
        for i in reversed(range(len(ob.material_slots))):
            if i not in used:
                ob.active_material_index = i
                bpy.context.view_layer.objects.active = ob
                bpy.ops.object.material_slot_remove()

def export_fbx(path):
    bpy.ops.export_scene.fbx(filepath=path, use_custom_props=True, object_types={'EMPTY', 'MESH'},
                             mesh_smooth_type='FACE', use_tspace=True, add_leaf_bones=False, bake_anim=False)

# Preview colors per SE material name (render only, never exported).
PREVIEW = [
    ("Grating", (0.25, 0.25, 0.27)), ("Rubber", (0.06, 0.06, 0.06)), ("Construction", (0.7, 0.7, 0.72)),
    ("_Red", (0.75, 0.08, 0.06)), ("PlasticWhite", (0.92, 0.92, 0.9)), ("BlackMatte", (0.05, 0.05, 0.05)),
    ("Emissive", (0.1, 0.9, 1.0)), ("Yellow", (0.9, 0.7, 0.05)), ("Chrome", (0.85, 0.85, 0.9)),
    ("Darker", (0.18, 0.18, 0.2)), ("VeryDark", (0.08, 0.08, 0.09)), ("Colorable", (0.55, 0.57, 0.6)),
    ("Text", (0.9, 0.9, 0.9)), ("Conveyor", (0.3, 0.3, 0.32)), ("Metal", (0.45, 0.45, 0.48)),
    ("Warning", (0.95, 0.75, 0.05)),
]

def preview_color(name):
    for key, col in PREVIEW:
        if key.lower() in name.lower():
            return col
    return (0.6, 0.4, 0.6)

def render_views(outdir, prefix, views=((35, 25), (145, 20), (-90, 10), (35, 70)), res=700, textures=None,
                 dist=1.9, transparent=False, colors=None):
    """Workbench preview renders. textures: {material name: png path} shown as real textures,
    everything else gets a flat preview color."""
    os.makedirs(outdir, exist_ok=True)
    textures = textures or {}
    colors = colors or {}  # {material name: (r, g, b)} overrides the preview color
    for m in bpy.data.materials:
        m.diffuse_color = (*preview_color(m.name), 1)
        m.use_nodes = True
        nt = m.node_tree
        bsdf = next((n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED'), None) or nt.nodes.new('ShaderNodeBsdfPrincipled')
        out = next((n for n in nt.nodes if n.type == 'OUTPUT_MATERIAL'), None) or nt.nodes.new('ShaderNodeOutputMaterial')
        nt.links.new(bsdf.outputs[0], out.inputs[0])
        if m.name in textures and m.name not in colors:
            tex = nt.nodes.new('ShaderNodeTexImage')
            tex.image = bpy.data.images.load(textures[m.name])
            nt.links.new(tex.outputs['Color'], bsdf.inputs['Base Color'])
            nt.nodes.active = tex
        else:
            # Workbench TEXTURE mode falls back to a flat color: use a 1x1 image of the preview color.
            img = bpy.data.images.new(f"pv_{m.name}", 1, 1)
            img.pixels = [*colors.get(m.name, preview_color(m.name)), 1.0]
            tex = nt.nodes.new('ShaderNodeTexImage'); tex.image = img
            nt.links.new(tex.outputs['Color'], bsdf.inputs['Base Color'])
            nt.nodes.active = tex
    scene = bpy.context.scene
    scene.render.engine = 'BLENDER_WORKBENCH'
    scene.display.shading.light = 'STUDIO'
    scene.display.shading.color_type = 'TEXTURE'
    scene.display.shading.show_cavity = True
    scene.display.shading.show_object_outline = True
    scene.render.resolution_x = scene.render.resolution_y = res
    scene.render.film_transparent = transparent
    scene.world = scene.world or bpy.data.worlds.new("w")
    # bounding box of all meshes in world space
    pts = [ob.matrix_world @ Vector(c) for ob in bpy.data.objects if ob.type == 'MESH' for c in ob.bound_box]
    lo = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    hi = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    center, size = (lo + hi) / 2, (hi - lo).length
    cam_data = bpy.data.cameras.new("cam"); cam_data.lens = 50
    cam = bpy.data.objects.new("cam", cam_data); scene.collection.objects.link(cam); scene.camera = cam
    files = []
    for i, (az, el) in enumerate(views):
        a, e, d = math.radians(az), math.radians(el), size * dist
        cam.location = center + Vector((d * math.cos(e) * math.cos(a), d * math.cos(e) * math.sin(a), d * math.sin(e)))
        cam.rotation_euler = (center - cam.location).to_track_quat('-Z', 'Y').to_euler()
        scene.render.filepath = os.path.join(outdir, f"{prefix}_{i}.png")
        bpy.ops.render.render(write_still=True)
        files.append(scene.render.filepath)
    return files
