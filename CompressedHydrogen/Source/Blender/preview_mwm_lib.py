"""Texture lookup for compiled .mwm models (shared by preview_mwm.py and render_icons.py)."""
import ast
import os
import bpy

GAME_CONTENT = os.environ.get("SE_CONTENT") or (r"C:\Program Files (x86)\Steam\steamapps\common\SpaceEngineers\Content" if os.name == "nt" else os.path.expanduser("~/.steam/steam/steamapps/common/SpaceEngineers/Content"))


def mod_root(path):
    p = os.path.abspath(path)
    while os.path.dirname(p) != p and os.path.basename(p) != "Models":
        p = os.path.dirname(p)
    return os.path.dirname(p)


def find_texture(rel, roots):
    rel = rel.replace("\\", "/")
    for root in roots:
        cand = os.path.join(root, rel)
        if os.path.exists(cand):
            return cand
        d, ok = root, True  # case-insensitive fallback (files come from Windows)
        for part in rel.split("/"):
            try:
                hit = next((e for e in os.listdir(d) if e.lower() == part.lower()), None)
            except OSError:
                hit = None
            if hit is None:
                ok = False
                break
            d = os.path.join(d, hit)
        if ok:
            return d
    return None


def textures_for(model_path, decal_normals=False):
    """{material name: color texture path} for all materials in the scene (imported with mwm_import)."""
    roots = [mod_root(model_path), GAME_CONTENT]
    out = {}
    for m in bpy.data.materials:
        tex = ast.literal_eval(m.get("se_textures", "{}"))
        cm = tex.get("ColorMetalTexture") or tex.get("DiffuseTexture")
        if decal_normals and m.name.startswith("Atlas") and tex.get("NormalGlossTexture"):
            cm = tex["NormalGlossTexture"]  # decal details live in the normal map
        path = find_texture(cm, roots) if cm else None
        if path:
            out[m.name] = path
    return out
