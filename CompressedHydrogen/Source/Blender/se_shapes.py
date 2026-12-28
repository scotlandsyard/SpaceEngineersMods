"""Primitive shapes for scratch-built Space Engineers models.

All coordinates are meters in Blender axes. Every shape gets UVs (1 UV unit = 1 m, so tiled SE materials
look right and MwmBuilder can compute tangents). Caps and side faces use separate vertices, so smooth
sides never blend their normals into flat caps.

Usage:
    p = Parts()
    p.cylinder((0, 0, 0), (1, 0, 0), 0.1, 0.4, "PaintedMetal_Darker")
    p.emit("Body", parent=None)
"""
import math
import bpy, bmesh
from mathutils import Vector, Matrix


def link_dummy_texture(m):
    """MwmBuilder only accepts an FBX material that references a diffuse texture; the real
    textures come from the material library (MaterialRef in the model XML)."""
    m.use_nodes = True
    nt = m.node_tree
    bsdf = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED')
    img = bpy.data.images.new(m.name + "_cm", 4, 4)
    img.filepath_raw = "//" + m.name + "_cm.dds"
    tex = nt.nodes.new('ShaderNodeTexImage')
    tex.image = img
    nt.links.new(tex.outputs['Color'], bsdf.inputs['Base Color'])


def material(name):
    m = bpy.data.materials.get(name)
    if m is None:
        m = bpy.data.materials.new(name)
        link_dummy_texture(m)
    return m


# Vanilla detail decals (DECAL_CUTOUT materials, base game). UV rectangles (u0, v0, u1, v1), v=1 is the top.
# Atlas3_*: single greebles, use with Atlas3_Colorable / Atlas3_Darker.
ATLAS3 = {
    "vent_grid":  (0.380, 0.443, 0.615, 0.682),  # square panel with a vent grid
    "louvre":     (0.688, 0.443, 0.805, 0.682),  # tall panel with vertical slits
    "hatch":      (0.188, 0.255, 0.365, 0.433),  # square service hatch
    "panel_dial": (0.620, 0.255, 0.748, 0.433),  # panel with a small dial
    "panel_tall": (0.760, 0.255, 0.858, 0.433),  # plain tall panel with screws
    "fan_grille": (0.750, 0.817, 0.930, 0.997),  # round grille
    "bolt_plate": (0.752, 0.692, 0.928, 0.808),  # plate with six bolts
    "round_cap":  (0.252, 0.692, 0.365, 0.808),  # round cap with a cross
    "perforated": (0.500, 0.130, 0.617, 0.243),  # dotted square
    "long_bar":   (0.005, 0.188, 0.487, 0.250),  # long chamfered bar
}
# Atlas4_*: horizontal trim strips, tile along u (0..1 = one repeat).
ATLAS4 = {
    "bolt_bar": (0.565, 0.670),
    "grooves":  (0.475, 0.520),
    "perf_band": (0.165, 0.260),
    "rib_bar":  (0.010, 0.105),
}


def basis(axis):
    """Orthonormal frame (u, v, w) with w along axis."""
    w = Vector(axis).normalized()
    helper = Vector((0, 0, 1)) if abs(w.z) < 0.9 else Vector((1, 0, 0))
    u = w.cross(helper).normalized()
    v = w.cross(u)
    return u, v, w


class Parts:
    """Collects faces per material into one bmesh; emit() turns it into a single object."""

    def __init__(self):
        self.bm = bmesh.new()
        self.uv = self.bm.loops.layers.uv.new("UVMap")
        self.mats = []

    def _mat(self, name):
        if name not in self.mats:
            self.mats.append(name)
        return self.mats.index(name)

    def face(self, pts, uvs, mat, smooth=False):
        vs = [self.bm.verts.new(p) for p in pts]
        f = self.bm.faces.new(vs)
        f.material_index = self._mat(mat)
        f.smooth = smooth
        for loop, uv in zip(f.loops, uvs):
            loop[self.uv].uv = uv
        return f

    def quad(self, center, normal, up, w, h, mat, uv_rect=None):
        """Flat rectangle facing along normal. uv_rect = (u0, v0, u1, v1), default 1 UV = 1 m."""
        n = Vector(normal).normalized()
        up = Vector(up).normalized()
        right = up.cross(n)
        c = Vector(center)
        pts = [c - right * w / 2 - up * h / 2, c + right * w / 2 - up * h / 2,
               c + right * w / 2 + up * h / 2, c - right * w / 2 + up * h / 2]
        u0, v0, u1, v1 = uv_rect or (0, 0, w, h)
        return self.face(pts, [(u0, v0), (u1, v0), (u1, v1), (u0, v1)], mat)

    def decal(self, center, normal, up, w, h, mat, name, offset=0.002):
        """Atlas3 greeble quad floating `offset` above a surface."""
        c = Vector(center) + Vector(normal).normalized() * offset
        return self.quad(c, normal, up, w, h, mat, ATLAS3[name])

    def strip(self, center, normal, along, length, h, mat, name, repeat=1.0, offset=0.002):
        """Atlas4 trim strip; `repeat` = length in m of one texture repeat."""
        v0, v1 = ATLAS4[name]
        n, a = Vector(normal).normalized(), Vector(along).normalized()
        up = n.cross(a)  # quad() puts "right" = up x normal = along
        c = Vector(center) + n * offset
        return self.quad(c, n, up, length, h, mat, (0, v0, length / repeat, v1))

    def cbox(self, lo, hi, chamfer, axis="y", mat="PaintedMetal_Colorable"):
        """Box whose four edges parallel to `axis` are chamfered (octagonal profile)."""
        lo, hi = Vector(lo), Vector(hi)
        i = "xyz".index(axis)
        j, k = [n for n in range(3) if n != i]
        a0, a1, b0, b1, c = lo[j], hi[j], lo[k], hi[k], chamfer
        prof = [(a0 + c, b0), (a1 - c, b0), (a1, b0 + c), (a1, b1 - c), (a1 - c, b1), (a0 + c, b1), (a0, b1 - c), (a0, b0 + c)]
        pts = []
        for pa, pb in prof:
            v = Vector((0, 0, 0)); v[i] = lo[i]; v[j] = pa; v[k] = pb
            pts.append(v)
        d = Vector((0, 0, 0)); d[i] = hi[i] - lo[i]
        self.extrude(pts, d, mat)

    def box(self, lo, hi, mat):
        x0, y0, z0 = lo
        x1, y1, z1 = hi
        # (normal axis, sign, corner list) - corners ordered counter-clockwise seen from outside
        sides = [
            ([(x0, y0, z0), (x0, y1, z0), (x1, y1, z0), (x1, y0, z0)], (0, 1)),  # bottom
            ([(x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)], (0, 1)),  # top
            ([(x0, y0, z0), (x1, y0, z0), (x1, y0, z1), (x0, y0, z1)], (0, 2)),  # front -y
            ([(x1, y1, z0), (x0, y1, z0), (x0, y1, z1), (x1, y1, z1)], (0, 2)),  # back +y
            ([(x0, y1, z0), (x0, y0, z0), (x0, y0, z1), (x0, y1, z1)], (1, 2)),  # left -x
            ([(x1, y0, z0), (x1, y1, z0), (x1, y1, z1), (x1, y0, z1)], (1, 2)),  # right +x
        ]
        for pts, (a, b) in sides:
            self.face(pts, [(p[a], p[b]) for p in pts], mat)

    def tube(self, start, axis, length, r_out, r_in, segs, mat, caps=True, end_mat=None, smooth=True, angle=(0, 360)):
        """Cylinder (r_in = 0) or hollow tube from start along axis. angle limits it to an arc."""
        u, v, w = basis(axis)
        s = Vector(start)
        e = s + w * length
        a0, a1 = math.radians(angle[0]), math.radians(angle[1])
        full = angle[1] - angle[0] >= 360
        n = segs if full else max(1, round(segs * (angle[1] - angle[0]) / 360))
        angs = [a0 + (a1 - a0) * i / n for i in range(n + 1)]

        def ringpts(c, r):
            return [c + (u * math.cos(a) + v * math.sin(a)) * r for a in angs]

        def side(r, outward):
            ps, pe = ringpts(s, r), ringpts(e, r)
            for i in range(n):
                ua, ub = r * (angs[i] - a0), r * (angs[i + 1] - a0)
                quad = [ps[i], ps[i + 1], pe[i + 1], pe[i]]
                uvs = [(ua, 0), (ub, 0), (ub, length), (ua, length)]
                if not outward:
                    quad.reverse(); uvs.reverse()
                self.face(quad, uvs, mat, smooth)

        side(r_out, True)
        if r_in > 0:
            side(r_in, False)
        if caps:
            cm = end_mat or mat
            for c, sign in ((s, -1), (e, 1)):
                po, pi = ringpts(c, r_out), (ringpts(c, r_in) if r_in > 0 else None)
                if r_in > 0:
                    for i in range(n):
                        quad = [po[i], po[i + 1], pi[i + 1], pi[i]]  # faces +w
                        if sign < 0:
                            quad.reverse()
                        self.face(quad, [((p - c).dot(u), (p - c).dot(v)) for p in quad], cm)
                else:
                    pts = po[:-1] if full else po + [c]
                    if sign < 0:
                        pts = list(reversed(pts))
                    self.face(pts, [((p - c).dot(u), (p - c).dot(v)) for p in pts], cm)
        if not full and caps:
            # close the cut faces of an arc
            for a in (a0, a1):
                d = u * math.cos(a) + v * math.sin(a)
                quad = [s + d * r_in, s + d * r_out, e + d * r_out, e + d * r_in]
                if a == a1:
                    quad.reverse()
                self.face(quad, [(0, 0), (r_out - r_in, 0), (r_out - r_in, length), (0, length)], end_mat or mat)

    def cylinder(self, center, axis, r, length, mat, segs=24, **kw):
        """Cylinder centered on center."""
        w = Vector(axis).normalized()
        self.tube(Vector(center) - w * length / 2, w, length, r, 0, segs, mat, **kw)

    def torus(self, center, axis, R, r, mat, segs=32, tube_segs=8):
        u, v, w = basis(axis)
        c = Vector(center)
        grid = []
        for i in range(segs + 1):
            a = 2 * math.pi * i / segs
            d = u * math.cos(a) + v * math.sin(a)
            row = []
            for j in range(tube_segs + 1):
                b = 2 * math.pi * j / tube_segs
                row.append(c + d * (R + r * math.cos(b)) + w * (r * math.sin(b)))
            grid.append(row)
        for i in range(segs):
            for j in range(tube_segs):
                quad = [grid[i][j], grid[i + 1][j], grid[i + 1][j + 1], grid[i][j + 1]]
                uvs = [(R * 2 * math.pi * i / segs, r * 2 * math.pi * j / tube_segs),
                       (R * 2 * math.pi * (i + 1) / segs, r * 2 * math.pi * j / tube_segs),
                       (R * 2 * math.pi * (i + 1) / segs, r * 2 * math.pi * (j + 1) / tube_segs),
                       (R * 2 * math.pi * i / segs, r * 2 * math.pi * (j + 1) / tube_segs)]
                self.face(quad, uvs, mat, smooth=True)

    def rod(self, a, b, r, mat, segs=8, caps=True):
        """Cylinder between two points."""
        a, b = Vector(a), Vector(b)
        self.tube(a, b - a, (b - a).length, r, 0, segs, mat, caps=caps)

    def pipe_path(self, pts, r, mat, segs=12):
        """Pipe through a list of points; every corner gets a slightly thicker ball joint."""
        pts = [Vector(p) for p in pts]
        for a, b in zip(pts, pts[1:]):
            self.rod(a, b, r, mat, segs)
        for p in pts[1:-1]:
            self.sphere(p, r * 1.15, mat, segs=segs)

    def sphere(self, center, r, mat, segs=16, rings=None):
        rings = rings or max(4, segs // 2)
        c = Vector(center)
        grid = []
        for j in range(rings + 1):
            t = math.pi * j / rings
            grid.append([c + Vector((r * math.sin(t) * math.cos(2 * math.pi * i / segs),
                                     r * math.sin(t) * math.sin(2 * math.pi * i / segs),
                                     r * math.cos(t))) for i in range(segs + 1)])
        for j in range(rings):
            for i in range(segs):
                quad = [grid[j][i], grid[j + 1][i], grid[j + 1][i + 1], grid[j][i + 1]]
                uvs = [(r * 2 * math.pi * i / segs, r * math.pi * j / rings),
                       (r * 2 * math.pi * i / segs, r * math.pi * (j + 1) / rings),
                       (r * 2 * math.pi * (i + 1) / segs, r * math.pi * (j + 1) / rings),
                       (r * 2 * math.pi * (i + 1) / segs, r * math.pi * j / rings)]
                if j == 0:
                    tri = [quad[0], quad[1], quad[2]]
                    self.face(tri, uvs[:3], mat, smooth=True)
                elif j == rings - 1:
                    tri = [quad[0], quad[1], quad[3]]
                    self.face(tri, [uvs[0], uvs[1], uvs[3]], mat, smooth=True)
                else:
                    self.face(quad, uvs, mat, smooth=True)

    def extrude(self, pts, vec, mat):
        """Flat polygon pts (convex, any winding) swept along vec into a closed prism."""
        pts = [Vector(q) for q in pts]
        vec = Vector(vec)
        normal = (pts[1] - pts[0]).cross(pts[2] - pts[1])
        if normal.dot(vec) > 0:
            pts.reverse()  # base must face away from vec
        top = [q + vec for q in pts]
        self.face(pts, [(q.x + q.z, q.y + q.z) for q in pts], mat)
        self.face(list(reversed(top)), [(q.x + q.z, q.y + q.z) for q in reversed(top)], mat)
        n = len(pts)
        for i in range(n):
            j = (i + 1) % n
            quad = [pts[j], pts[i], top[i], top[j]]
            ln = (pts[j] - pts[i]).length
            self.face(quad, [(ln, 0), (0, 0), (0, vec.length), (ln, vec.length)], mat)

    def emit(self, name, parent=None, bevel=0.0, smooth_angle=35.0, bevel_angle=50.0):
        """Turns the collected faces into one object.

        Coincident vertices are welded, then edges sharper than smooth_angle stay hard and everything else
        is shaded smooth. bevel > 0 adds a small chamfer (2 segments, hardened normals) to every edge sharper
        than bevel_angle, which gives the soft highlights along edges that SE models usually have.
        Then weighted normals keep large flat faces flat next to the chamfers.
        """
        bmesh.ops.remove_doubles(self.bm, verts=self.bm.verts, dist=1e-5)
        for f in self.bm.faces:
            f.smooth = True
        me = bpy.data.meshes.new(name)
        self.bm.to_mesh(me)
        self.bm.free()
        for m in self.mats:
            me.materials.append(material(m))
        me.set_sharp_from_angle(angle=math.radians(smooth_angle))
        ob = bpy.data.objects.new(name, me)
        bpy.context.scene.collection.objects.link(ob)
        if bevel > 0:
            mod = ob.modifiers.new("bevel", 'BEVEL')
            mod.width = bevel
            mod.segments = 2
            mod.limit_method = 'ANGLE'
            mod.angle_limit = math.radians(bevel_angle)
            mod.harden_normals = True
            mod.use_clamp_overlap = True
            mod.miter_outer = 'MITER_ARC'
        wn = ob.modifiers.new("weighted", 'WEIGHTED_NORMAL')
        wn.keep_sharp = True
        wn.mode = 'FACE_AREA'
        dg = bpy.context.evaluated_depsgraph_get()
        baked = bpy.data.meshes.new_from_object(ob.evaluated_get(dg), preserve_all_data_layers=True, depsgraph=dg)
        ob.modifiers.clear()
        old = ob.data
        ob.data = baked
        bpy.data.meshes.remove(old)
        baked.name = name
        if parent is not None:
            baked.transform(parent.matrix_world.inverted())
            ob.parent = parent
        return ob
