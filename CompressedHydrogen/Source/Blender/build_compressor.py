"""Builds the Hydrogen Compressor model (large grid, 2x2x3 blocks, all LODs) and its spinning fan subpart.

Run headless:
    blender -b --factory-startup -P build_compressor.py -- <SDK OriginalContent dir> <output Content dir> [render dir]

Layout (Blender axes, meters; +Y is the block's front, Z is up, block spans x +-2.5, y +-3.75, z +-2.5):
- left half:  two vertical pressure receivers with status rings ("Emissive", the block's working light),
              warning signs, a crossover pipe, and a control console between them: LCD (ScreenArea
              CockpitScreen_01), terminal pad with detector (F opens the control panel), button shelf
- right half: electric motor (front), coupling, three-cylinder piston compressor (back),
              radiator with a big fan on top (subpart "Fan", spun by CH_Compressor.cs)
- piping between ports, compressor, radiator and receivers; skid with hazard stripes
- two large conveyor ports, front and back, lower left cell. Port meshes and dummies are copied from the
  vanilla large Hydrogen Engine, so conveyor connections behave exactly like vanilla.
The script also writes the model XMLs (material list + LOD table).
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

SRC = os.path.join(SDK_CONTENT, "Models", "Cubes", "large", "HydrogenEngine.fbx")
OUT_DIR = os.path.join(OUT_CONTENT, "Models", "CH")
NAME = "HydrogenCompressor"
FAN = "HydrogenCompressorFan"

# Vanilla port parts (port on the +Y face of a 1x1 cell centered on x=0, z=0).
PORT_PARTS = {"detector_conveyor_004": "dummy", "detector_conveyor_section_003": "mesh",
              "LargeConveyorFrame_003": "frame"}
PORT_CELL = (-1.25, -1.25)          # (x, z) of the lower left cell
HALF_Y = 3.75

# (suffix, segments, detail level, switch distance in m) - detail 2 = everything, 0 = basic shapes only
LODS = [("", 32, 2, None), ("_LOD1", 16, 1, 20), ("_LOD2", 8, 0, 60)]

COLOR = "PaintedMetal_Colorable"
DARK = "PaintedMetal_Darker"
VDARK = "PaintedMetal_VeryDark"
CHROME = "Chrome"
PIPE = "Metal_Shiny"
ATL3 = "Atlas3_Darker"
ATL3C = "Atlas3_Colorable"
ATL4 = "Atlas4_Darker"
GRATING = "Grating"
SIGN = "WarningSigns1"
GLOW = "Emissive"
# Mod material (Build-Models.ps1 / Build-Logo.ps1): SIC badge in the left half, script wordmark in the right half.
SIC = "CH_SIC"
SIC_BADGE_UV = (0.0, 0.0, 0.5, 1.0)
SIC_WORDMARK_UV = (0.506, 0.248, 0.994, 0.752)   # printed by Build-Logo.ps1 (armored wordmark), aspect 1.94 : 1
if os.environ.get("CH_WORDMARK_UV"):              # another wordmark (Build-Logo.ps1 -Wordmark ...)
    SIC_WORDMARK_UV = tuple(float(v) for v in os.environ["CH_WORDMARK_UV"].split(","))
# On the receivers, facing the console side (-x), in the band between the status ring and the upper ring.
SIC_Z = 0.84
SIC_BADGE_H = 0.72
SIC_WORDMARK_H = float(os.environ.get("CH_WORDMARK_H", "0.155"))
# Where the script wordmark goes: "receiver" (back receiver, next to the badge) or "console" (lower console body,
# under the vent grid). Override with the CH_WORDMARK environment variable to build the other option.
WORDMARK_SPOT = os.environ.get("CH_WORDMARK", "console")

# WarningSigns_cm.dds regions (u0, v0, u1, v1; v=1 is the top of the texture)
UV_EXPLOSIVE = (0.542, 0.731, 0.942, 0.995)   # "CAUTION - EXPLOSIVE DANGER"
UV_STRIPES = (0.31, 0.147, 0.53, 0.162)       # black/yellow hazard stripes

VESSELS = [(-1.25, 1.5), (-1.25, -1.5)]       # (x, y) of the two receivers
VESSEL_R, VESSEL_Z0, VESSEL_Z1 = 0.85, -2.25, 1.45
CYL_Y = [-2.75, -1.65, -0.55]                 # compressor cylinders, x = 1.25
FAN_POS = Vector((1.25, 1.9, 1.95))
FAN_R = 0.88


def skid(p, detail):
    p.box((-2.45, -3.7, -2.5), (2.45, 3.7, -2.25), DARK)
    for x in (-2.2, 2.2):  # side rails
        p.box((x - 0.12, -3.6, -2.25), (x + 0.12, 3.6, -2.15), COLOR)
    if detail >= 1:
        # hazard stripes around the skid, one tile = 2.45 m x 0.17 m
        h, zc = 0.17, -2.375
        for side in (-1, 1):
            for k in range(3):
                yc = -2.45 + 2.45 * k
                p.quad((side * 2.452, yc, zc), (side, 0, 0), (0, 0, 1), 2.45, h, SIGN, UV_STRIPES)
            for k in range(2):
                xc = -1.225 + 2.45 * k
                p.quad((xc, side * 3.702, zc), (0, side, 0), (0, 0, 1), 2.45, h, SIGN, UV_STRIPES)
            # bolt strips along the long top edges of the skid
            p.strip((side * 2.385, 0, -2.25), (0, 0, 1), (0, 1, 0), 7.2, 0.11, ATL4, "bolt_bar", repeat=1.2)


def port_housings(p):
    x, z = PORT_CELL
    for side in (-1, 1):
        y0, y1 = sorted((side * 2.95, side * 3.48))
        p.cbox((x - 0.95, y0, z - 0.95), (x + 0.95, y1, z + 0.95), 0.2, "y", COLOR)
        ym = (y0 + y1) / 2
        p.decal((x + 0.95, ym, z), (1, 0, 0), (0, 0, 1), 0.28, 0.5, ATL3, "panel_tall")
        p.strip((x, ym, z + 0.95), (0, 0, 1), (1, 0, 0), 1.4, 0.11, ATL4, "bolt_bar", repeat=0.7)


def wrapped_decal(p, vessel, zc, w, h, uv, segs, out=0.005):
    """CH_SIC quad strip wrapped around a receiver, centred on its -x side; w = arc length in m."""
    vx, vy = vessel
    r = VESSEL_R + out
    half = w / 2 / r
    n = max(4, int(segs * (2 * half) / math.tau) * 2 + 2)
    u0, v0, u1, v1 = uv
    for k in range(n):
        t0, t1 = k / n, (k + 1) / n
        # Seen from -x, image left is +y: the angle runs from pi - half to pi + half.
        a0, a1 = math.pi - half + 2 * half * t0, math.pi - half + 2 * half * t1
        q0 = (vx + r * math.cos(a0), vy + r * math.sin(a0))
        q1 = (vx + r * math.cos(a1), vy + r * math.sin(a1))
        pts = [(q0[0], q0[1], zc - h / 2), (q1[0], q1[1], zc - h / 2), (q1[0], q1[1], zc + h / 2), (q0[0], q0[1], zc + h / 2)]
        ua, ub = u0 + (u1 - u0) * t0, u0 + (u1 - u0) * t1
        p.face(pts, [(ua, v0), (ub, v0), (ub, v1), (ua, v1)], SIC)


def vessels(p, segs, detail):
    for vx, vy in VESSELS:
        p.cylinder((vx, vy, -2.15), (0, 0, 1), 0.95, 0.2, DARK, segs)  # foot ring
        p.tube((vx, vy, VESSEL_Z0), (0, 0, 1), VESSEL_Z1 - VESSEL_Z0, VESSEL_R, 0, segs, COLOR, caps=False)
        p.sphere((vx, vy, VESSEL_Z1), VESSEL_R, COLOR, segs)
        for z in (-1.7, -0.3, 1.3):   # the upper ring sits high to leave room for the SIC marks
            p.cylinder((vx, vy, z), (0, 0, 1), VESSEL_R + 0.035, 0.09, DARK, segs)
        # status ring: the block's working light
        p.cylinder((vx, vy, 0.35), (0, 0, 1), VESSEL_R + 0.02, 0.06, GLOW, segs)
        p.cylinder((vx, vy, 0.35), (0, 0, 1), VESSEL_R + 0.01, 0.16, DARK, segs)
        p.cylinder((vx, vy, VESSEL_Z1 + VESSEL_R), (0, 0, 1), 0.18, 0.12, DARK, max(8, segs // 2))  # top nozzle
        if detail >= 1:
            # warning sign on a mounting plate, facing outwards (-x)
            sx = vx - VESSEL_R - 0.08
            p.box((sx, vy - 0.5, -1.25), (vx - 0.55, vy + 0.5, -0.6), DARK)
            p.quad((sx - 0.002, vy, -0.925), (-1, 0, 0), (0, 0, 1), 0.95, 0.62, SIGN, UV_EXPLOSIVE)
            # pressure gauge on the front of each receiver
            d = 1 if vy > 0 else -1  # gauge faces +y on the front receiver, -y on the back one
            p.rod((vx + 0.45, vy + d * 0.6, 0.8), (vx + 0.45, vy + d * 0.95, 0.8), 0.04, CHROME, 8)
            p.cylinder((vx + 0.45, vy + d * 1.0, 0.8), (0, 1, 0), 0.16, 0.1, DARK, max(8, segs // 2))
            p.cylinder((vx + 0.45, vy + d * 1.051, 0.8), (0, 1, 0), 0.135, 0.002, "PlasticWhite", max(8, segs // 2))
            needle = Vector((math.sin(0.8), 0, math.cos(0.8)))
            c = Vector((vx + 0.45, vy + d * 1.054, 0.8)) + needle * 0.05
            p.quad(c, (0, d, 0), needle, 0.012, 0.11, "BlackMattePlastic")
    # SIC badge on the front receiver (+y), script wordmark on the back one, both facing -x
    if detail >= 1:
        u0, v0, u1, v1 = SIC_WORDMARK_UV
        aspect = (u1 - u0) * 2 / (v1 - v0)   # the texture is 2:1
        wrapped_decal(p, VESSELS[0], SIC_Z, SIC_BADGE_H, SIC_BADGE_H, SIC_BADGE_UV, segs)
        if WORDMARK_SPOT == "receiver":
            wrapped_decal(p, VESSELS[1], SIC_Z, SIC_WORDMARK_H * aspect, SIC_WORDMARK_H, SIC_WORDMARK_UV, segs)
    # crossover pipe between the receivers
    p.rod((-1.25, 0.8, 1.9), (-1.25, -0.8, 1.9), 0.14, PIPE, segs // 2)
    if detail >= 1:
        for y in (-0.6, 0.6):
            p.cylinder((-1.25, y, 1.9), (0, 1, 0), 0.2, 0.06, DARK, segs // 2)


# Control console between the receivers, facing -x. The slanted face carries the LCD (material
# CockpitScreen_01 = ScreenArea in the block definition) and a terminal pad (F opens the control panel).
CONSOLE_A, CONSOLE_B = Vector((-2.3, 0, -1.2)), Vector((-2.12, 0, -0.3))   # bottom/top edge of the slant
SLANT_T = (CONSOLE_B - CONSOLE_A).normalized()                               # up along the slant
SLANT_N = Vector((-SLANT_T.z, 0, SLANT_T.x))                                 # outward normal (-x, a bit up)
SCREEN_Y, SCREEN_W, SCREEN_H = 0.12, 0.8, 0.5                                # 16:10
PAD_Y, PAD_W, PAD_H = -0.45, 0.17, 0.325                                    # terminal_panel aspect
PAD_UV = (0, 0, 0.523, 1)  # terminal_panel_cm: the panel fills the left 268 of 512 px, the rest is black
BUTTONS = "ButtonsAtlas_Darker"
SHELF_T, SHELF_N = Vector((0.919, 0, 0.394)), Vector((-0.394, 0, 0.919))


def slant(s, y, out=0.0):
    """Point on the console slant: s = meters up the slant from its bottom edge, y across."""
    return CONSOLE_A + SLANT_T * s + Vector((0, y, 0)) + SLANT_N * out


def console(p, detail):
    p.cbox((-2.3, -0.6, -2.25), (-0.65, 0.6, -1.2), 0.1, "z", COLOR)           # lower body
    head = [Vector((-2.3, -0.6, -1.2)), Vector((-2.12, -0.6, -0.3)), Vector((-1.3, -0.6, -0.3)), Vector((-1.3, -0.6, -1.2))]
    p.extrude(head, (0, 1.2, 0), COLOR)                                        # slanted head
    # screen with a raised bezel
    sc = slant(0.5, SCREEN_Y)
    p.quad(sc + SLANT_N * 0.004, SLANT_N, SLANT_T, SCREEN_W, SCREEN_H, "CockpitScreen_01", (0, 0, 1, 1))
    hw, hh, b = SCREEN_W / 2, SCREEN_H / 2, 0.035
    Y = Vector((0, 1, 0))
    for (y0, y1, s0, s1) in ((-hw - b, hw + b, hh, hh + b), (-hw - b, hw + b, -hh - b, -hh),
                             (-hw - b, -hw, -hh, hh), (hw, hw + b, -hh, hh)):
        pts = [sc + Y * y0 + SLANT_T * s0, sc + Y * y1 + SLANT_T * s0, sc + Y * y1 + SLANT_T * s1, sc + Y * y0 + SLANT_T * s1]
        p.extrude(pts, SLANT_N * 0.018, DARK)
    # keyboard shelf under the screen, top sloping towards the operator
    shelf = [Vector((-2.3, -0.56, -1.32)), Vector((-2.44, -0.56, -1.28)), Vector((-2.44, -0.56, -1.22)), Vector((-2.3, -0.56, -1.16))]
    p.extrude(shelf, (0, 1.12, 0), DARK)
    if detail >= 1:
        top = Vector((-2.37, 0, -1.19)) + SHELF_N * 0.002
        for y, w, h, uv in ((0.3, 0.14, 0.14, (0.25, 0.63, 0.5, 0.875)),      # switches, LEDs, sliders
                            (0.08, 0.14, 0.085, (0.505, 0.88, 0.69, 0.995)),  # F keys
                            (-0.4, 0.09, 0.09, (0.25, 0.5, 0.375, 0.62))):   # emergency stop
            p.quad(top + Vector((0, y, 0)), SHELF_N, SHELF_T, w, h, BUTTONS, uv)
        # working light along the top edge, vents on the lower body
        p.quad((-2.0, 0, -0.298), (0, 0, 1), (1, 0, 0), 1.0, 0.03, GLOW)
        if WORDMARK_SPOT == "console":
            # wordmark centred between the vent grid and the skid rail (top z = -2.15); the vent grid moves up
            # under the shelf only when the wordmark doesn't fit below it at its usual height
            vent_z = -1.75 if SIC_WORDMARK_H <= 0.16 else -1.6
            p.decal((-2.3, 0.0, vent_z), (-1, 0, 0), (0, 0, 1), 0.45, 0.45, ATL3, "vent_grid")
            u0, v0, u1, v1 = SIC_WORDMARK_UV
            aspect = (u1 - u0) * 2 / (v1 - v0)
            wm_z = (vent_z - 0.225 - 2.15) / 2
            p.quad((-2.304, 0.0, wm_z), (-1, 0, 0), (0, 0, 1), SIC_WORDMARK_H * aspect, SIC_WORDMARK_H, SIC, SIC_WORDMARK_UV)
        else:
            p.decal((-2.3, 0.0, -1.75), (-1, 0, 0), (0, 0, 1), 0.45, 0.45, ATL3, "vent_grid")
        p.decal((-2.3, 0.42, -1.75), (-1, 0, 0), (0, 0, 1), 0.1, 0.2, ATL3, "louvre")
        p.decal((-2.3, -0.42, -1.75), (-1, 0, 0), (0, 0, 1), 0.1, 0.2, ATL3, "louvre")


def build_terminal_pad():
    """Terminal access pad next to the screen; its mesh is the highlight of the terminal detector."""
    p = Parts()
    p.quad(slant(0.5, PAD_Y, 0.004), SLANT_N, SLANT_T, PAD_W, PAD_H, "Terminal", PAD_UV)
    return p


def add_terminal_detector():
    """Use box over screen and pad, aligned to the slant. The compressor has no collision model, so the
    grid collides as the full 5 x 5 x 7.5 m box and the console sits inside it: the use box has to reach
    out past the block face (x = -2.5) or the player's look ray only finds the grid."""
    ob = bpy.data.objects.new("detector_terminal_1", None)
    bpy.context.scene.collection.objects.link(ob)
    out0, out1, s0, s1, half_w = -0.03, 0.45, 0.22, 0.78, 0.6
    x, y, z = SLANT_N, Vector((0, -1, 0)), SLANT_T          # right-handed: N x (-Y) = T
    loc = slant((s0 + s1) / 2, 0, (out0 + out1) / 2)              # console is centered at y = 0
    ob.matrix_world = Matrix((
        (x.x * (out1 - out0), y.x * 2 * half_w, z.x * (s1 - s0), loc.x),
        (x.y * (out1 - out0), y.y * 2 * half_w, z.y * (s1 - s0), loc.y),
        (x.z * (out1 - out0), y.z * 2 * half_w, z.z * (s1 - s0), loc.z),
        (0, 0, 0, 1)))
    ob["highlight"] = "detector_terminal_section_1"
    ob["highlighttype"] = "edge"


def motor(p, segs, detail):
    x, z = 1.25, -1.25
    p.cbox((0.5, 0.75, -2.25), (2.0, 3.15, -1.95), 0.1, "y", DARK)  # feet
    p.cylinder((x, 1.95, z), (0, 1, 0), 0.8, 2.6, COLOR, segs)
    p.cylinder((x, 3.32, z), (0, 1, 0), 0.6, 0.15, DARK, segs)  # end cap
    if detail >= 1:
        p.decal((x, 3.395, z), (0, 1, 0), (0, 0, 1), 1.0, 1.0, ATL3, "fan_grille")
    p.cylinder((x, 0.55, z), (0, 1, 0), 0.6, 0.2, DARK, segs)
    if detail >= 1:
        for k in range(9):
            p.cylinder((x, 0.95 + 0.25 * k, z), (0, 1, 0), 0.86, 0.06, DARK, segs)
        p.box((x - 0.3, 1.2, z + 0.78), (x + 0.3, 1.8, z + 0.98), DARK)  # terminal box
        p.rod((x, 1.5, z + 0.98), (x, 1.5, -0.05), 0.07, "Rubber", 8)    # power cable to the radiator deck
    p.cylinder((x, 0.3, z), (0, 1, 0), 0.32, 0.3, CHROME, max(8, segs // 2))  # coupling


def compressor(p, segs, detail):
    x = 1.25
    p.cbox((0.35, -3.45, -2.25), (2.15, 0.15, -0.65), 0.18, "y", COLOR)  # crankcase
    if detail >= 1:
        for y in (-3.0, -1.1, 0.0):
            p.box((2.15, y - 0.08, -2.05), (2.2, y + 0.08, -0.85), DARK)  # ribs
        for y in (-2.05, -0.55):
            p.decal((2.15, y, -1.45), (1, 0, 0), (0, 0, 1), 0.35, 0.72, ATL3, "louvre")
        p.decal((x, -3.45, -1.45), (0, -1, 0), (0, 0, 1), 0.8, 0.53, ATL3, "bolt_plate")
        for sx in (0.62, 1.88):
            p.strip((sx, -1.65, -0.65), (0, 0, 1), (0, 1, 0), 3.2, 0.11, ATL4, "bolt_bar", repeat=1.0)
    for y in CYL_Y:
        p.cylinder((x, y, -0.15), (0, 0, 1), 0.38, 1.0, COLOR, segs)
        if detail >= 1:
            for k in range(5):
                p.cylinder((x, y, -0.5 + 0.16 * k), (0, 0, 1), 0.46, 0.04, DARK, segs)
        p.cylinder((x, y, 0.45), (0, 0, 1), 0.44, 0.2, DARK, segs)   # head
        if detail >= 1:
            p.decal((x, y, 0.55), (0, 0, 1), (0, 1, 0), 0.5, 0.5, ATL3C, "round_cap")
        if detail >= 1:
            for k in range(6):
                a = 2 * math.pi * k / 6
                p.cylinder((x + 0.36 * math.cos(a), y + 0.36 * math.sin(a), 0.57), (0, 0, 1), 0.035, 0.06, CHROME, 6)
        # discharge pipe from each head into the manifold
        p.pipe_path([(x, y, 0.55), (x, y, 1.0)], 0.1, PIPE, max(6, segs // 3))
    p.rod((x, CYL_Y[0] - 0.15, 1.0), (x, 0.85, 1.0), 0.14, PIPE, max(6, segs // 2))  # manifold into radiator


def radiator(p, segs, detail):
    lo, hi = Vector((0.3, 0.8, -0.2)), Vector((2.2, 3.0, 1.6))
    p.cbox(lo, hi, 0.15, "z", COLOR)
    if detail >= 1:
        m = 0.25
        for side in (-1, 1):  # grating panels on all four sides
            xs = hi.x if side > 0 else lo.x
            p.quad((xs + side * 0.003, (lo.y + hi.y) / 2, (lo.z + hi.z) / 2), (side, 0, 0), (0, 0, 1),
                   hi.y - lo.y - 2 * m, hi.z - lo.z - 2 * m, GRATING)
            ys = hi.y if side > 0 else lo.y
            p.quad(((lo.x + hi.x) / 2, ys + side * 0.003, (lo.z + hi.z) / 2), (0, side, 0), (0, 0, 1),
                   hi.x - lo.x - 2 * m, hi.z - lo.z - 2 * m, GRATING)
    # fan shroud and guard
    p.tube((FAN_POS.x, FAN_POS.y, 1.6), (0, 0, 1), 0.72, 0.97, 0.92, segs, DARK)
    p.cylinder((FAN_POS.x, FAN_POS.y, 1.62), (0, 0, 1), 0.92, 0.04, VDARK, segs, smooth=False)  # floor under the fan
    if detail >= 1:
        p.torus((FAN_POS.x, FAN_POS.y, 2.33), (0, 0, 1), 0.6, 0.025, DARK, segs, 6)
        for k in range(4):
            a = math.pi / 4 + k * math.pi / 2
            d = Vector((math.cos(a), math.sin(a), 0))
            p.rod(FAN_POS + Vector((0, 0, 0.38)) + d * 0.1, FAN_POS + Vector((0, 0, 0.38)) + d * 0.95, 0.025, DARK, 6)
        p.cylinder(FAN_POS + Vector((0, 0, 0.38)), (0, 0, 1), 0.12, 0.06, DARK, 12)
    # cooled gas from the radiator into the front receiver, coolant return to the compressor
    p.pipe_path([(0.3, 2.6, 0.9), (-0.2, 2.6, 0.9), (-0.2, 1.5, 0.9), (-0.4, 1.5, 0.9)], 0.13, PIPE, max(6, segs // 2))
    if detail >= 1:
        p.pipe_path([(2.0, 0.8, 0.1), (2.0, 0.5, 0.1), (2.0, 0.5, -0.4), (2.0, -0.3, -0.4), (2.0, -0.3, -0.6)],
                    0.06, CHROME, 8)
        p.pipe_path([(0.5, 0.8, 0.1), (0.5, 0.5, 0.1), (0.5, 0.5, -0.45), (0.5, -2.2, -0.45), (0.5, -2.2, -0.6)],
                    0.06, CHROME, 8)


def process_pipes(p, segs, detail):
    s = max(6, segs // 2)
    # inlet: front port housing -> along the skid -> crankcase
    p.pipe_path([(-0.4, 2.95, -1.9), (-0.25, 2.95, -1.9), (-0.25, -0.3, -1.9), (0.35, -0.3, -1.9)], 0.15, COLOR, s)
    # Caisirium / ice feed from the back port housing into the crankcase
    p.pipe_path([(-0.4, -2.95, -1.7), (-0.15, -2.95, -1.7), (-0.15, -2.2, -1.7), (0.35, -2.2, -1.7)], 0.1, COLOR, s)
    # outlet: back receiver -> back port housing
    p.pipe_path([(-1.25, -2.3, -0.1), (-1.25, -3.15, -0.1), (-1.25, -3.15, -0.3)], 0.13, PIPE, s)
    if detail >= 1:
        # flanges where pipes meet housings
        p.cylinder((-0.3, 2.95, -1.9), (1, 0, 0), 0.22, 0.05, DARK, s)
        p.cylinder((0.33, -0.3, -1.9), (1, 0, 0), 0.22, 0.05, DARK, s)
        p.cylinder((-1.25, -2.33, -0.1), (0, 1, 0), 0.19, 0.05, DARK, s)
        # relief valve on top of the front receiver
        p.rod((-1.25, 1.5, 2.36), (-1.25, 1.5, 2.45), 0.05, CHROME, 8)


def build_main(segs, detail):
    p = Parts()
    skid(p, detail)
    port_housings(p)
    vessels(p, segs, detail)
    console(p, detail)
    motor(p, segs, detail)
    compressor(p, segs, detail)
    radiator(p, segs, detail)
    process_pipes(p, segs, detail)
    return p


def build_construction(stage):
    """Build stages 1..3: skid and housings, then the main bodies, then everything without small details."""
    p = Parts()
    skid(p, 0)
    port_housings(p)
    if stage >= 2:
        for vx, vy in VESSELS:
            p.cylinder((vx, vy, -2.15), (0, 0, 1), 0.95, 0.2, DARK, 12)
            p.tube((vx, vy, VESSEL_Z0), (0, 0, 1), (VESSEL_Z1 - VESSEL_Z0) * 0.5, VESSEL_R, 0, 12, "Construction")
        p.box((0.35, -3.45, -2.25), (2.15, 0.15, -0.65), "Construction")
        p.box((0.5, 0.75, -2.25), (2.0, 3.15, -1.95), DARK)
    if stage >= 3:
        vessels(p, 12, 0)
        console(p, 0)
        motor(p, 12, 0)
        compressor(p, 12, 0)
        radiator(p, 12, 0)
    return p


def build_fan(segs, detail):
    """Fan subpart, built around its own origin (= the subpart dummy). Rotation axis is Z."""
    p = Parts()
    p.cylinder((0, 0, 0), (0, 0, 1), 0.16, 0.2, DARK, max(8, segs // 2))
    p.cylinder((0, 0, 0.12), (0, 0, 1), 0.1, 0.06, CHROME, max(8, segs // 2))
    blades = 7
    for k in range(blades):
        a = 2 * math.pi * k / blades
        d = Vector((math.cos(a), math.sin(a), 0))
        t = Vector((-math.sin(a), math.cos(a), 0))
        pitch = 0.07  # blade twist: leading edge higher than trailing edge
        pts = [d * 0.14 - t * 0.09 + Vector((0, 0, -pitch)), d * 0.14 + t * 0.09 + Vector((0, 0, pitch)),
               d * FAN_R + t * 0.16 + Vector((0, 0, pitch)), d * FAN_R - t * 0.12 + Vector((0, 0, -pitch))]
        p.extrude(pts, (0, 0, 0.025), COLOR if k else DARK)
    return p


def copy_ports(root):
    """Duplicates the vanilla port (meshes + dummy) to the front and back of PORT_CELL."""
    src = {name: bpy.data.objects[name] for name in PORT_PARTS}
    x, z = PORT_CELL
    for side, tag in ((1, "front"), (-1, "back")):
        # vanilla port sits on y = +2.5 (the engine's front face); move it to y = +-HALF_Y
        m = Matrix.Translation((x, side * HALF_Y, z)) @ Matrix.Rotation(0 if side > 0 else math.pi, 4, 'Z') \
            @ Matrix.Translation((0, -2.5, 0))
        for name, kind in PORT_PARTS.items():
            ob = src[name].copy()
            if ob.data is not None:
                ob.data = ob.data.copy()
            bpy.context.scene.collection.objects.link(ob)
            ob.parent = None
            ob.matrix_world = m @ src[name].matrix_world
            if kind == "dummy":
                ob.name = f"detector_conveyor_{tag}"
                ob["highlight"] = f"detector_conveyor_section_{tag}"
            elif kind == "mesh":
                ob.name = f"detector_conveyor_section_{tag}"
            else:
                ob.name = f"PortFrame_{tag}"
    for ob in src.values():
        bpy.data.objects.remove(ob)


def used_materials():
    used = []
    for ob in bpy.data.objects:
        if ob.type == 'MESH':
            for poly in ob.data.polygons:
                name = ob.material_slots[poly.material_index].material.name
                if name not in used:
                    used.append(name)
    return used


def write_xml(path, name, mats, lods):
    lines = ['<?xml version="1.0"?>', '<Model Name="Default">',
             '  <Parameter Name="Centered">false</Parameter>',
             '  <Parameter Name="RescaleFactor">0.01</Parameter>',
             '  <Parameter Name="RescaleToLengthInMeters">false</Parameter>']
    lines += [f'  <MaterialRef Name="{m}" />' for m in mats]
    for suffix, dist in lods:
        lines += [f'  <LOD Distance="{dist}">', f'    <Model>Models\\CH\\{name}{suffix}</Model>', '  </LOD>']
    lines.append('</Model>')
    with open(path, "w", encoding="utf-8") as f:
        f.write("\n".join(lines) + "\n")


def unparent_all():
    for ob in bpy.data.objects:
        if ob.parent is not None:
            mw = ob.matrix_world.copy()
            ob.parent = None
            ob.matrix_world = mw


os.makedirs(OUT_DIR, exist_ok=True)
for suffix, segs, detail, _ in LODS:
    lod_table = [(s, d) for s, _, _, d in LODS[1:]] if suffix == "" else []
    bev = 0.02 if detail else 0.0  # edge chamfer: 2 cm on large grid, none in the farthest LOD

    # fan subpart
    se.reset()
    build_fan(segs, detail).emit(FAN, bevel=bev / 2)
    se.export_fbx(os.path.join(OUT_DIR, f"{FAN}{suffix}.fbx"))
    write_xml(os.path.join(OUT_DIR, f"{FAN}{suffix}.xml"), FAN, used_materials(), lod_table)

    # main model
    se.reset()
    se.import_fbx(SRC)
    unparent_all()
    for ob in list(bpy.data.objects):
        if ob.name not in PORT_PARTS:
            bpy.data.objects.remove(ob)
    se.clean_materials()
    root = build_main(segs, detail).emit(NAME, bevel=bev)
    copy_ports(root)
    build_terminal_pad().emit("detector_terminal_section_1")
    add_terminal_detector()
    fan = bpy.data.objects.new("subpart_Fan", None)
    bpy.context.scene.collection.objects.link(fan)
    fan.location = FAN_POS
    fan["file"] = FAN

    fbx = os.path.join(OUT_DIR, f"{NAME}{suffix}.fbx")
    se.export_fbx(fbx)
    mats = used_materials()
    write_xml(os.path.join(OUT_DIR, f"{NAME}{suffix}.xml"), NAME, mats, lod_table)
    print("EXPORTED", fbx, "materials:", ", ".join(mats))
    if RENDER_DIR and suffix == "":
        # preview only: put a copy of the fan into the scene
        fan_bm = build_fan(segs, detail).emit("FanPreview", bevel=bev / 2)
        fan_bm.location = FAN_POS
        print("RENDERS", se.render_views(RENDER_DIR, "compressor",
                                         views=((50, 25), (130, 25), (-60, 20), (-130, 30), (60, 70)),
                                         textures={SIGN: os.path.join(RENDER_DIR, "warningsigns.png"),
                                                   SIC: os.path.join(RENDER_DIR, "sic.png")}))

# Build stages (single LOD each). Ports are not needed while the block is under construction.
for stage in (1, 2, 3):
    se.reset()
    build_construction(stage).emit(f"{NAME}_Construction{stage}", bevel=0.02)
    se.export_fbx(os.path.join(OUT_DIR, f"{NAME}_Construction{stage}.fbx"))
    write_xml(os.path.join(OUT_DIR, f"{NAME}_Construction{stage}.xml"), NAME, used_materials(), [])
    print("EXPORTED", f"{NAME}_Construction{stage}")
