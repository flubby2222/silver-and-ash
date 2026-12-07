"""Der Jaeger als ganze Figur fuer die Steam-Key-Art (Issue #938, ADR 0012: Ausnahme von ADR 0010 fuer die Key-Art).

Erzeugt zwei Haltungen derselben Figur: "erhoben" (Pistole bereit, Arm angewinkelt) und "gesenkt" (Arm haengt, Pistole
nach unten). Alles per Skript, nichts heruntergeladen. Die Pistole ist unveraendert die aus assets/models/pistol.glb
(ohne Muendungsfeuer); Aermel und Ruschenmanschette werden mit dem Maler und den Massen des Spielaermels
(tools/models/arm.py) an der eigenen Unterarmachse nachgebaut, die Faust ist der Lederhandschuh des Spiels.

Spiel-Achsen: x seitlich (rechte Hand = +x), y oben, z vorn; die Figur blickt nach +z. Ursprung zwischen den Fuessen am Boden.

Aufruf (aus dem Repository-Wurzelverzeichnis):
    "D:\\Program Files\\Blender Foundation\\Blender 5.3\\blender.exe" --background --python design/proben/grafik/jaeger-key-art/jaeger.py
Schreibt jaeger_erhoben.glb, jaeger_gesenkt.glb und jaeger.png in diesen Ordner.
"""

import math
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.dirname(HERE))))
sys.path.insert(0, os.path.join(ROOT, "tools", "models"))
import bpy  # noqa: E402
from mathutils import Matrix, Vector  # noqa: E402
import arm as _arm  # noqa: E402
from psx import (V, G, Part, tube, rects_from_pixels, vnoise, mix, paint_atlas, save_image,  # noqa: E402
                 export_material, bake_scale, export_glb)

_arm.LACE_K = 0.86                       # wie die Pistole des Spiels
TEX = 256
COLORS = 56

# --- Farben (Hauptpalette der Art Bible: kuehle, dunkle Toene; Akzente klein) -----------------------------------------
COAT = np.array((40, 36, 46), float)         # Mantel: dunkles Blaugrau mit Violett
CAPE = np.array((58, 56, 74), float)         # Schultercape: heller, ascheblau
SKIN = np.array((176, 138, 120), float)
HAIR = np.array((150, 152, 164), float)      # aschgrau
LEATHER = np.array((72, 50, 38), float)
BOOT = np.array((34, 30, 34), float)
SILVER = np.array((206, 210, 222), float)
TARNISH = np.array((110, 112, 126), float)
GLOVE = np.array((44, 40, 44), float)        # wie der Handschuh im Spiel
RIBBON = np.array((104, 26, 34), float)      # dunkles Blutrot, nur die kleine Schleife
LAMP = np.array((236, 176, 92), float)
TROUSER = np.array((30, 28, 38), float)

RECTS = {
    "coat": (0, 192, 128, 256), "cape": (128, 192, 256, 256),
    "skin": (0, 160, 64, 192), "hair": (64, 160, 128, 192), "head": (128, 128, 256, 192),
    "leather": (0, 128, 64, 160), "boot": (64, 128, 128, 160), "silver": (0, 96, 64, 128),
    "glove": (64, 96, 128, 128), "glow": (128, 96, 192, 128), "ribbon": (192, 96, 256, 128),
    "sleeve": (0, 32, 128, 96), "sleeveU": (128, 32, 256, 96), "trouser": (0, 0, 64, 32),
    "tail": (64, 0, 128, 32), "lampcap": (128, 0, 192, 32),
}
UV = rects_from_pixels(RECTS, TEX)


# --- Maler --------------------------------------------------------------------------------------------------------------
def _folds(U, V_, base, seed, count=9, depth=0.45, gain=1.0):
    h, w = U.shape
    n = vnoise(h, w, 16, 8, seed)
    f = 0.5 + 0.5 * np.cos(2 * np.pi * (U * count + 0.18 * n + 0.05 * V_))
    col = np.broadcast_to(base, (h, w, 3)).copy() * (0.82 + 0.28 * n)[..., None]
    return mix(col * (1 - depth * 0.5), base * (1.45 * gain) + 6, f ** 2 * depth)


def paint_coat(U, V_):
    col = _folds(U, V_, COAT, 11, 9, 0.5)
    col = mix(col, TARNISH * 0.7, (V_ < 0.035).astype(float))                                # Saumborte
    col = mix(col, COAT * 0.55, ((V_ > 0.035) & (V_ < 0.06)).astype(float))
    col = mix(col, COAT * 0.5, (np.abs(U - 0.5) < 0.012).astype(float) * (V_ > 0.3))         # Knopfleiste vorn
    for vv in (0.42, 0.55, 0.68, 0.81):                                                      # Silberknoepfe
        d = ((U - 0.5) * 3.2) ** 2 + ((V_ - vv) * 1.0) ** 2 * 60
        col = mix(col, SILVER, (d < 0.01).astype(float))
    col = mix(col, RIBBON * 0.55, (np.abs(U - 0.0) < 0.02).astype(float) * (V_ < 0.5) * 0.9)  # rotes Futter im Rueckenschlitz
    col = mix(col, RIBBON * 0.55, (np.abs(U - 1.0) < 0.02).astype(float) * (V_ < 0.5) * 0.9)
    return col


def paint_cape(U, V_):
    col = _folds(U, V_, CAPE, 21, 12, 0.55)
    col = mix(col, TARNISH * 0.8, (V_ < 0.06).astype(float))
    col = mix(col, CAPE * 0.5, ((V_ > 0.06) & (V_ < 0.1)).astype(float))
    pat = (((U * 36) % 1.0 - 0.5) ** 2 + ((V_ * 12) % 1.0 - 0.5) ** 2) < 0.05
    col = mix(col, SILVER * 0.6, pat.astype(float) * (V_ > 0.1) * (V_ < 0.22) * 0.8)       # gestickte Borte
    return col


def paint_skin(U, V_):
    return _folds(U, V_, SKIN, 31, 2, 0.15)


def paint_hair(U, V_):
    h, w = U.shape
    n = vnoise(h, w, 12, 8, 41)
    st = 0.5 + 0.5 * np.cos(2 * np.pi * (U * 36 + 0.7 * n))
    col = mix(np.broadcast_to(HAIR * 0.62, (h, w, 3)).copy(), HAIR * 1.1, st ** 1.5 * 0.8)
    return mix(col, HAIR * 0.45, ((U * 3 + n) % 1.0 < 0.06).astype(float) * 0.6)


def paint_head(U, V_):
    """Kopf: u 0,5 = vorn. Unten Haut, oben und hinten Haar; ein einfaches Gesicht, damit es von vorn lesbar ist."""
    h, w = U.shape
    col = _folds(U, V_, SKIN, 32, 2, 0.1)
    face = (np.abs(U - 0.5) < 0.19) & (V_ < 0.82)
    hair = paint_hair(U, V_)
    col = mix(col, hair, (1 - face.astype(float)) * (V_ > 0.28) + (V_ > 0.78) * 1.0)
    col = np.where(((V_ < 0.30) & ~face)[..., None], _folds(U, V_, SKIN * 0.86, 33, 2, 0.1), col)   # Nacken
    col = mix(col, HAIR, (V_ > 0.7).astype(float) * face)
    # Augen und Brauen, Nase, Mund (grob)
    for sx in (-1, 1):
        e = ((U - (0.5 + sx * 0.085)) / 0.035) ** 2 + ((V_ - 0.60) / 0.045) ** 2
        col = mix(col, np.array((28, 24, 32.)), (e < 1).astype(float))
        b = ((U - (0.5 + sx * 0.085)) / 0.05) ** 2 + ((V_ - 0.68) / 0.015) ** 2
        col = mix(col, HAIR * 0.6, (b < 1).astype(float))
    n = ((U - 0.5) / 0.012) ** 2 + ((V_ - 0.50) / 0.07) ** 2
    col = mix(col, SKIN * 0.78, (n < 1).astype(float))
    m = ((U - 0.5) / 0.05) ** 2 + ((V_ - 0.36) / 0.012) ** 2
    col = mix(col, SKIN * 0.55, (m < 1).astype(float))
    return col


def paint_leather(U, V_):
    return _folds(U, V_, LEATHER, 51, 6, 0.35)


def paint_boot(U, V_):
    col = _folds(U, V_, BOOT, 61, 5, 0.4)
    col = mix(col, LEATHER * 0.8, (V_ > 0.9).astype(float))                                  # Stulpe oben
    col = mix(col, SILVER * 0.55, ((V_ > 0.86) & (V_ < 0.9)).astype(float))
    return col


def paint_silver(U, V_):
    h, w = U.shape
    col = _folds(U, V_, TARNISH, 71, 3, 0.3, 1.6)
    return mix(col, SILVER, (vnoise(h, w, 6, 6, 72) > 0.45).astype(float) * 0.7)


def paint_glove(U, V_):
    return _folds(U, V_, GLOVE, 81, 6, 0.3)


def paint_glow(U, V_):
    h, w = U.shape
    col = np.broadcast_to(LAMP, (h, w, 3)).copy() * (0.85 + 0.2 * vnoise(h, w, 5, 5, 91))[..., None]
    bars = (np.abs(((U * 4) % 1.0) - 0.5) > 0.44) | (V_ < 0.08) | (V_ > 0.92)
    return mix(col, TROUSER * 0.8, bars.astype(float))


def paint_ribbon(U, V_):
    return _folds(U, V_, RIBBON, 92, 3, 0.35)


def paint_sleeve(U, V_):
    _arm.CUFF_V = 0.2
    return _arm.paint_c_sleeve(U, V_)


def paint_sleeve_upper(U, V_):
    _arm.CUFF_V = -0.2
    return _arm.paint_c_sleeve(U, V_)


def paint_trouser(U, V_):
    return _folds(U, V_, TROUSER, 93, 5, 0.3)


def paint_tail(U, V_):
    col = _folds(U, V_, HAIR, 94, 8, 0.5, 1.1)
    return mix(col, RIBBON, ((V_ > 0.06) & (V_ < 0.2)).astype(float))                       # die Schleife am Ansatz


def paint_lampcap(U, V_):
    return _folds(U, V_, TARNISH * 0.75, 95, 4, 0.3)


PAINTERS = {"coat": paint_coat, "cape": paint_cape, "skin": paint_skin, "hair": paint_hair, "head": paint_head,
            "leather": paint_leather, "boot": paint_boot, "silver": paint_silver, "glove": paint_glove,
            "glow": paint_glow, "ribbon": paint_ribbon, "sleeve": paint_sleeve, "sleeveU": paint_sleeve_upper,
            "trouser": paint_trouser, "tail": paint_tail, "lampcap": paint_lampcap}


# --- Bauhilfen ------------------------------------------------------------------------------------------------------------
def lathe(part, rect, stations, sides=16, mod=None, cap_start=True, cap_end=True):
    """Ringe um die senkrechte Achse. Station: (y, rx, rz, cx, cz). Ecke 0 hinten (Naht hinten), sides/2 vorn (u = 0,5).
    mod(i, k, psi) -> (faktor_x, faktor_z, dx, dy, dz)."""
    rings = []
    for i, (y, rx, rz, cx, cz) in enumerate(stations):
        ring = []
        for k in range(sides):
            psi = 2 * math.pi * k / sides
            fx, fz, dx, dy, dz = mod(i, k, psi) if mod else (1, 1, 0, 0, 0)
            ring.append(V(cx + rx * fx * math.sin(psi) + dx, y + dy, cz - rz * fz * math.cos(psi) + dz))
        rings.append(ring)
    return part.loft(rings, rect, cap_start=cap_start, cap_end=cap_end)


def lerp(a, b, t):
    return a + (b - a) * t


def smooth(x):
    x = min(max(x, 0.0), 1.0)
    return x * x * (3 - 2 * x)


def path_pts(*pts):
    return [V(*p) for p in pts]


# --- Pistole aus dem Spiel -------------------------------------------------------------------------------------------------
WRIST_LOCAL = Vector((0.0, 0.115, -0.07))        # Handgelenk im Pistolenraum (Blender: x seitlich, -y vorn, z oben)
GRIP_LOCAL = Vector((0.0, 0.03, -0.075))         # Mitte des Griffs


def pistol_basis(aim_game, roll=0.0):
    """Drehung Pistolenraum -> Blenderwelt: Lauf (-y) zeigt nach aim, oben bleibt oben."""
    a = Vector((aim_game[0], -aim_game[2], aim_game[1])).normalized()
    right = Vector((0, 0, 1)).cross(a).normalized()
    up = a.cross(right)
    m = Matrix(((right.x, -a.x, up.x), (right.y, -a.y, up.y), (right.z, -a.z, up.z)))
    return m @ Matrix.Rotation(roll, 3, "Y")


def to_game(v):
    return V(v.x, v.z, -v.y)


def pistol_objects(wrist_game, aim_game, roll=0.0):
    """Teile der Spielpistole (barrel, cock, fittings, stock) in die Figur setzen; Handgelenk = wrist_game."""
    src = os.path.join(ROOT, "assets", "models", "pistol.glb")
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=src)
    new = [o for o in bpy.data.objects if o not in before]
    rot = pistol_basis(aim_game, roll)
    w = Vector((wrist_game[0], -wrist_game[2], wrist_game[1]))
    keep = []
    for o in new:
        if o.type != "MESH" or o.name == "flash":
            bpy.data.objects.remove(o, do_unlink=True)
            continue
        mw = o.matrix_world.copy()
        o.parent = None
        o.data.transform(mw)
        o.data.transform(Matrix.Translation(w) @ rot.to_4x4() @ Matrix.Translation(-WRIST_LOCAL))
        o.matrix_world = Matrix.Identity(4)
        o["pivot"] = [0, 0, 0]
        o["parent"] = ""
        o["smooth"] = True
        keep.append(o)
    for o in bpy.data.objects:                                            # leere Huellen der Datei
        if o.type == "EMPTY":
            bpy.data.objects.remove(o, do_unlink=True)
    return keep, rot


# --- Figur ---------------------------------------------------------------------------------------------------------------
HEIGHT_SHOULDER = 1.50


def build_body(pose):
    part = Part("jaeger", (0, 0, 0), UV)
    wind = lambda y, k0=0.95, k1=0.55: smooth((k0 - y) / k1)           # noqa: E731  Windschwung nach unten staerker

    # Beine/Stiefel: Schaft vom Knoechel zum Knie, darueber der Mantel. Kontrapost: linker Fuss vor, rechter zurueck.
    for side, fz, ang in ((1, -0.07, 0.10), (-1, 0.06, -0.12)):
        x = side * 0.115
        shaft = path_pts((x, 0.07, fz - 0.005), (x, 0.28, fz), (x, 0.52, fz + 0.015), (x, 0.60, fz + 0.015))
        part.loft(tube(shaft, [(0.060, 0.064, 0.062), (0.066, 0.070, 0.068), (0.078, 0.082, 0.082), (0.098, 0.102, 0.104)],
                       12, ref_up=V(0, 0, 1)), "boot")
        foot = path_pts((x, 0.048, fz - 0.065), (x, 0.050, fz + 0.03), (x + ang * 0.08, 0.043, fz + 0.14),
                        (x + ang * 0.14, 0.034, fz + 0.215))
        part.loft(tube(foot, [(0.044, 0.048, 0.048), (0.050, 0.050, 0.068), (0.046, 0.042, 0.046), (0.034, 0.033, 0.028)],
                       12, ref_up=V(0, 1, 0)), "boot")
        thigh = path_pts((x * 0.9, 0.55, fz * 0.5), (x * 0.85, 0.80, 0.0), (x * 0.8, 1.00, 0.0))
        part.loft(tube(thigh, [(0.085, 0.09, 0.09), (0.09, 0.09, 0.09), (0.10, 0.10, 0.10)], 12, ref_up=V(0, 0, 1)),
                  "trouser")

    # Mantel: Rumpf plus Schoesse, im Wind nach links (-x) und zurueck (-z) gestreut, hinten geschlitzt, Saum gezackt.
    coat_st = [(0.22, 0.330, 0.205, 0, 0), (0.36, 0.300, 0.188, 0, 0), (0.58, 0.262, 0.165, 0, 0),
               (0.76, 0.218, 0.138, 0, 0), (0.92, 0.186, 0.116, 0, 0), (1.05, 0.150, 0.096, 0, 0),
               (1.18, 0.160, 0.100, 0, 0), (1.32, 0.190, 0.114, 0, 0), (1.44, 0.205, 0.118, 0, 0),
               (1.52, 0.150, 0.095, 0, 0)]
    N = 20

    def coat_mod(i, k, psi):
        y = coat_st[i][0]
        s = wind(y)
        back = max(0.0, -math.cos(psi))                                # 1 hinten, 0 seitlich/vorn
        slit = math.exp(-((psi - 0) ** 2) / 0.06) + math.exp(-((psi - 2 * math.pi) ** 2) / 0.06)
        fz = 1 - 0.45 * slit * s                                       # Schlitz: die Hinterkante faellt in zwei Schoesse
        hem = 0.0
        if i == 0:
            hem = 0.05 if k % 2 else 0.0                               # gezackter Saum
            if slit > 0.5:
                hem = 0.06
        dx = -0.17 * s * s - 0.05 * s * back
        dz = -0.10 * s * s * (0.4 + back) + (0.03 if pose == "erhoben" else 0.0) * s
        if math.sin(psi) < 0:                                          # linke Seite (-x) weht weiter
            dx -= 0.07 * s * s
            dz -= 0.04 * s * s
        return (1.0, fz, dx, hem * (0.5 + s), dz)

    lathe(part, "coat", coat_st, N, coat_mod)

    # Schultercape (Pelerine) mit gezackter Hinterkante
    cape_st = [(1.13, 0.285, 0.176, 0, 0), (1.22, 0.272, 0.168, 0, 0), (1.33, 0.250, 0.156, 0, 0),
               (1.43, 0.215, 0.138, 0, 0), (1.505, 0.165, 0.115, 0, 0), (1.555, 0.125, 0.100, 0, 0)]

    def cape_mod(i, k, psi):
        s = smooth((1.35 - cape_st[i][0]) / 0.3)
        back = max(0.0, -math.cos(psi))
        dy = -0.05 * (1 if k % 2 else 0) if i == 0 else 0.0
        if i == 0 and back > 0.7:
            dy -= 0.04
        dx = -0.05 * s * s - (0.03 if math.sin(psi) < 0 else 0) * s
        dz = -0.05 * s * s * (0.5 + back)
        return (1.0, 1.0, dx, dy, dz)

    lathe(part, "cape", cape_st, N, cape_mod)

    # Stehkragen, Hals, Kopf
    lathe(part, "coat", [(1.54, 0.115, 0.098, 0, 0), (1.58, 0.100, 0.088, 0, -0.005), (1.64, 0.112, 0.098, 0, -0.01),
                         (1.665, 0.124, 0.110, 0, -0.012)], 14)
    lathe(part, "skin", [(1.55, 0.055, 0.055, 0, 0.01), (1.64, 0.050, 0.050, 0, 0.01), (1.70, 0.045, 0.048, 0, 0.012)], 12)
    head_st = [(1.60, 0.040, 0.050, 0, 0.032), (1.635, 0.072, 0.085, 0, 0.022), (1.68, 0.094, 0.110, 0, 0.015),
               (1.73, 0.100, 0.118, 0, 0.012), (1.785, 0.090, 0.104, 0, 0.008), (1.82, 0.060, 0.070, 0, 0.004),
               (1.838, 0.026, 0.030, 0, 0.002)]
    hs = lambda st: [(1.595 + (y - 1.595) * 1.12, rx * 1.12, rz * 1.12, cx, cz) for (y, rx, rz, cx, cz) in st]  # noqa: E731
    head_st = hs(head_st)
    lathe(part, "head", head_st, 16)
    # Haarkappe: nur ueber dem Haupt und hinten, vorn in den Kopf versenkt, damit das Gesicht frei bleibt
    hair_st = [(1.625, 0.074, 0.086, 0, 0.012), (1.665, 0.104, 0.122, 0, 0.0), (1.715, 0.113, 0.134, 0, -0.004),
               (1.775, 0.106, 0.120, 0, -0.004), (1.822, 0.078, 0.090, 0, -0.003), (1.846, 0.034, 0.040, 0, -0.002)]

    hair_st = hs(hair_st)

    def hair_mod(i, k, psi):
        front = max(0.0, math.cos(psi - math.pi))                      # 1 vorn
        yy = hair_st[i][0]
        if front > 0.55 and yy < 1.595 + 0.18 * 1.12:
            return (0.88, 0.80, 0, 0, 0)                               # versenkt
        return (1.0, 1.0 + (0.0 if front < 0.2 else -0.05), 0, 0, 0)

    lathe(part, "hair", hair_st, 16, hair_mod)
    # Zopf mit Schleife, vom Wind nach links zurueckgeweht
    tail = path_pts((0, 1.745, -0.125), (-0.02, 1.685, -0.205), (-0.06, 1.60, -0.25), (-0.12, 1.50, -0.27),
                    (-0.20, 1.42, -0.24), (-0.28, 1.36, -0.19))
    part.loft(tube(tail, [(0.026, 0.026, 0.026), (0.034, 0.034, 0.034), (0.038, 0.038, 0.038), (0.034, 0.034, 0.034),
                          (0.024, 0.024, 0.024), (0.006, 0.006, 0.006)], 8, ref_up=V(0, 1, 0)), "tail")

    # Gurt mit Silberschnalle, Beutel hinten rechts, Laterne links
    lathe(part, "leather", [(1.025, 0.178, 0.119, 0, 0), (1.045, 0.182, 0.123, 0, 0), (1.095, 0.180, 0.121, 0, 0),
                            (1.115, 0.176, 0.117, 0, 0)], 20)
    part.box((-0.045, 1.035, 0.108), (0.045, 1.105, 0.135), "silver")
    part.box((-0.028, 1.052, 0.130), (0.028, 1.088, 0.140), "leather")
    pouch_y = 0.86
    part.box((0.11, pouch_y, -0.21), (0.22, pouch_y + 0.15, -0.14), "leather")
    part.box((0.105, pouch_y + 0.115, -0.215), (0.225, pouch_y + 0.17, -0.135), "leather")
    part.box((0.15, pouch_y + 0.10, -0.222), (0.18, pouch_y + 0.13, -0.212), "silver")
    # Laterne: kleiner Zylinder mit Kappe und Buegel, haengt am Gurt (links, leicht vorn)
    lx, lz, ly = -0.255, 0.04, 0.80
    part.loft([[V(lx + 0.045 * math.sin(2 * math.pi * k / 8), ly + dy, lz + 0.045 * math.cos(2 * math.pi * k / 8))
                for k in range(8)] for dy in (0.0, 0.02, 0.12, 0.14)], "glow")
    part.loft([[V(lx + r * math.sin(2 * math.pi * k / 8), ly + dy, lz + r * math.cos(2 * math.pi * k / 8))
                for k in range(8)] for dy, r in ((0.13, 0.052), (0.155, 0.048), (0.175, 0.02))], "lampcap")
    part.loft(tube(path_pts((lx, ly - 0.01, lz), (lx, ly - 0.02, lz)), [(0.052, 0.052, 0.052)] * 2, 8,
                   ref_up=V(0, 0, 1)), "lampcap")
    part.loft(tube(path_pts((lx + 0.02, 1.02, lz), (lx + 0.03, 0.97, lz), (lx + 0.02, 0.945, lz), (lx, 0.975, lz)),
                   [(0.006, 0.006, 0.006)] * 4, 4, ref_up=V(0, 0, 1)), "silver")
    return part


def arm_chain(part, shoulder, elbow, wrist, side):
    """Oberarm (Aermel ohne Manschette) und Unterarm (Aermel mit Ruschenmanschette), Spielmalerei und Spielmasse."""
    sh, el, wr = V(*shoulder), V(*elbow), V(*wrist)
    up_dir = V(0, 0, 1)
    upper = [sh + (el - sh) * t for t in (0.0, 0.35, 0.7, 1.0)]
    upper[0] = sh + V(-0.012 * side, 0.01, 0)
    part.loft(tube(upper, [(0.054, 0.054, 0.054), (0.049, 0.049, 0.049), (0.044, 0.044, 0.044), (0.042, 0.042, 0.042)],
                   10, ref_up=up_dir), "sleeveU")
    d = (wr - el).normalized()
    ext = wr + d * 0.015
    fore = [el + (ext - el) * t for t in (0.0, 0.25, 0.6, 0.78, 0.9, 1.0)]
    radii = [0.043, 0.038, 0.031, 0.029, 0.041, 0.036]
    part.loft(tube(fore, [(r, r, r) for r in radii], 12, ref_up=up_dir,
                   mods=lambda i, k: (1.0 if k % 2 == 0 else 0.84) if i >= 4 else 1.0), "sleeve")


def fist(part, wrist, rot):
    """Lederhandschuh um den Griff: Handruecken vom Handgelenk, Finger um den Griff, Daumen oben."""
    def loc(x, y, z):
        return to_game(Matrix.Translation(Vector((wrist[0], -wrist[2], wrist[1]))) @ rot.to_4x4() @ (Vector((x, y, z)) - WRIST_LOCAL)) if False else \
            to_game((Vector((wrist[0], -wrist[2], wrist[1])) + rot @ (Vector((x, y, z)) - WRIST_LOCAL)))
    back = [loc(0, 0.125, -0.07), loc(0, 0.085, -0.065), loc(0, 0.04, -0.055)]
    part.loft(tube(back, [(0.028, 0.030, 0.030), (0.031, 0.033, 0.033), (0.031, 0.033, 0.033)], 10, ref_up=V(0, 1, 0)),
              "glove")
    grip = [loc(0.0, 0.04, -0.02), loc(0.0, 0.035, -0.07), loc(0.0, 0.032, -0.125)]
    part.loft(tube(grip, [(0.031, 0.033, 0.033), (0.034, 0.036, 0.035), (0.029, 0.031, 0.031)], 10,
                   ref_up=rot @ Vector((1, 0, 0)) if False else V(0, 1, 0)), "glove")
    thumb = [loc(0.02, 0.07, -0.045), loc(0.025, 0.035, -0.03), loc(0.02, 0.005, -0.03)]
    part.loft(tube(thumb, [(0.014, 0.014, 0.014), (0.015, 0.015, 0.015), (0.011, 0.011, 0.011)], 6, ref_up=V(0, 1, 0)),
              "glove")


def build(pose):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    part = build_body(pose)
    if pose == "erhoben":
        r_sh, r_el, r_wr = (0.240, 1.440, -0.01), (0.425, 1.230, -0.03), (0.335, 1.455, 0.125)
        aim = (0.10, 1.0, 0.30)
        l_sh, l_el, l_wr = (-0.240, 1.440, -0.01), (-0.345, 1.185, -0.075), (-0.285, 0.965, 0.085)
    else:
        r_sh, r_el, r_wr = (0.240, 1.440, -0.01), (0.345, 1.185, -0.075), (0.315, 0.945, 0.10)
        aim = (0.0, -0.55, 0.85)
        l_sh, l_el, l_wr = (-0.240, 1.440, -0.01), (-0.345, 1.185, -0.075), (-0.285, 0.965, 0.085)
    pistol_objs, rot = pistol_objects(r_wr, aim)
    arm_chain(part, r_sh, r_el, r_wr, 1)
    arm_chain(part, l_sh, l_el, l_wr, -1)
    fist(part, r_wr, rot)
    # linke Hand: lockere, leere Faust unter der Manschette
    ld = (V(*l_wr) - V(*l_el)).normalized()
    lw = V(*l_wr)
    hand = [lw + ld * 0.0, lw + ld * 0.05, lw + ld * 0.11]
    part.loft(tube(hand, [(0.034, 0.034, 0.034), (0.040, 0.040, 0.040), (0.030, 0.030, 0.030)], 10, ref_up=V(0, 0, 1)),
              "glove")
    img_arr = paint_atlas(RECTS, PAINTERS, TEX, paint=2, colors=COLORS, seed=3)
    png = os.path.join(HERE, "jaeger.png")
    img = save_image("jaeger", img_arr, png)
    mat = export_material("jaeger", img)
    body = part.build(bpy.context.scene.collection, mat, smooth=True)
    objs = [body] + pistol_objs
    return objs


def main():
    for pose in ("erhoben", "gesenkt"):
        objs = build(pose)
        tris = sum(len(o.data.polygons) for o in objs)
        print("DREIECKE", pose, tris, "Teile", len(objs))
        export_glb(objs, os.path.join(HERE, f"jaeger_{pose}.glb"))


main()
