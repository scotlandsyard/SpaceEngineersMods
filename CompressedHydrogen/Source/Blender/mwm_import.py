"""Minimal .mwm reader for Blender (reference/preview only): geometry, normals, UVs, materials, dummies.

Format follows VRageRender.Import.MyModelImporter (tag index, version >= 1066002).
SE axes are converted to Blender axes: Blender (x, y, z) = SE (x, -z, y).

    import mwm_import; mwm_import.load(path, name)  -> list of created objects
"""
import struct
import bpy


class Reader:
    def __init__(self, data):
        self.d, self.p = data, 0

    def u(self, fmt):
        v = struct.unpack_from("<" + fmt, self.d, self.p)
        self.p += struct.calcsize("<" + fmt)
        return v if len(v) > 1 else v[0]

    def string(self):
        n, shift = 0, 0
        while True:
            b = self.d[self.p]; self.p += 1
            n |= (b & 0x7F) << shift
            shift += 7
            if not b & 0x80:
                break
        s = self.d[self.p:self.p + n].decode("utf-8", "replace")
        self.p += n
        return s


def se_to_blender(x, y, z):
    return (x, -z, y)


def read(path):
    r = Reader(open(path, "rb").read())
    r.string()                                   # "Debug"
    debug = [r.string() for _ in range(r.u("i"))]
    version = int(debug[0].replace("Version:", "")) if debug and "Version:" in debug[0] else 0
    assert version >= 1066002, f"old mwm version {version}"
    index = {}
    for _ in range(r.u("i")):
        k = r.string(); index[k] = r.u("i")
    out = {"version": version}

    def seek(tag):
        if tag not in index:
            return False
        r.p = index[tag]; r.string()
        return True

    if seek("Vertices"):
        n = r.u("i")
        verts = []
        for _ in range(n):
            x, y, z, w = struct.unpack_from("<4e", r.d, r.p); r.p += 8
            verts.append(se_to_blender(x * w, y * w, z * w))
        out["verts"] = verts
    if seek("Normals"):
        n = r.u("i")
        normals = []
        for _ in range(n):
            bx, by, bz, bw = struct.unpack_from("<4B", r.d, r.p); r.p += 4
            sign = 1.0 if by > 127.5 else -1.0
            if sign > 0:
                by -= 128
            a = (bx + 256 * by) / 32767.0 * 2 - 1
            b = (bz + 256 * bw) / 32767.0 * 2 - 1
            c = sign * max(0.0, 1 - a * a - b * b) ** 0.5
            normals.append(se_to_blender(a, b, c))
        out["normals"] = normals
    if seek("TexCoords0"):
        n = r.u("i")
        uvs = []
        for _ in range(n):
            u, v = struct.unpack_from("<2e", r.d, r.p); r.p += 4
            uvs.append((u, 1 - v))
        out["uvs"] = uvs
    if seek("MeshParts"):
        parts = []
        for _ in range(r.u("i")):
            r.u("i")                             # material hash
            if version < 1052001:
                r.u("i")
            idx = list(struct.unpack_from(f"<{r.u('i')}i", r.d, r.p)); r.p += 4 * len(idx)
            name, tex = None, {}
            if r.u("?"):
                name = r.string()
                for _ in range(r.u("i")):
                    k = r.string(); tex[k] = r.string()
                if version >= 1068001:
                    for _ in range(r.u("i")):
                        r.string(); r.string()
                if version < 1157001:
                    r.p += 4 * 7
                technique = r.string()
                if technique == "GLASS":
                    r.string(); r.string(); r.u("?")
            parts.append((name, tex, idx))
        out["parts"] = parts
    if seek("Dummies"):
        dummies = []
        for _ in range(r.u("i")):
            name = r.string()
            m = r.u("16f")
            props = {}
            for _ in range(r.u("i")):
                k = r.string(); props[k] = r.string()
            dummies.append((name, m, props))
        out["dummies"] = dummies
    return out


def load(path, name="mwm", textures=None):
    """Creates one mesh object (one material slot per mesh part). textures: callable(material name,
    texture dict) -> image path or None, used to attach a preview texture."""
    data = read(path)
    verts, parts = data.get("verts", []), data.get("parts", [])
    me = bpy.data.meshes.new(name)
    faces, mat_idx = [], []
    for i, (mname, tex, idx) in enumerate(parts):
        for t in range(0, len(idx) - 2, 3):
            faces.append((idx[t], idx[t + 2], idx[t + 1]))  # SE is clockwise; flip for the axis change
            mat_idx.append(i)
    me.from_pydata(verts, [], faces)
    me.polygons.foreach_set("material_index", mat_idx)
    if "uvs" in data:
        uv = me.uv_layers.new(name="UVMap")
        for poly in me.polygons:
            for li in poly.loop_indices:
                uv.data[li].uv = data["uvs"][me.loops[li].vertex_index]
    me.validate(clean_customdata=False)  # drops degenerate triangles, which crash the custom normal setter
    if "normals" in data and len(me.vertices) == len(data["normals"]):
        me.normals_split_custom_set_from_vertices(data["normals"])
    for mname, tex, _ in parts:
        mname = mname or "unnamed"
        m = bpy.data.materials.get(mname) or bpy.data.materials.new(mname)
        m["se_textures"] = str(tex)
        me.materials.append(m)
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    ob["dummies"] = str([(n, p) for n, _, p in data.get("dummies", [])])
    return ob, data
