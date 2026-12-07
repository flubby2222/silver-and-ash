"""Der Jaeger als ganze Figur fuer die Steam-Key-Art (Issue #938, ADR 0012: Ausnahme von ADR 0010 fuer die Key-Art).

Erzeugt zwei Haltungen derselben Figur: "erhoben" (Pistole bereit, Arm angewinkelt) und "gesenkt" (Arm haengt, Pistole
nach unten). Alles per Skript, nichts heruntergeladen. Die Pistole ist unveraendert die aus assets/models/pistol.glb
(ohne Muendungsfeuer); Aermel und Ruschenmanschette werden mit dem Maler und den Massen des Spielaermels
(tools/models/arm.py) an der eigenen Unterarmachse nachgebaut, die Faust ist der Lederhandschuh des Spiels.

Spiel-Achsen: x seitlich (rechte Hand = +x), y oben, z vorn; die Figur blickt nach +z. Ursprung zwischen den Fuessen am Boden.

Aufruf (aus dem Repository-Wurzelverzeichnis):
    "D:\\Program Files\\Blender Foundation\\Blender 5.3\\blender.exe" --background --python design/proben/grafik/jaeger-key-art/jaeger8.py
Schreibt jaeger8_erhoben.glb und jaeger8.png in diesen Ordner (Runde 3).
"""

import math
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.dirname(os.path.dirname(HERE)))))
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
COAT = np.array((54, 50, 66), float)         # Mantel: dunkles Blaugrau mit Violett
CAPE = np.array((58, 56, 74), float)         # Schultercape: heller, ascheblau
SKIN = np.array((176, 138, 120), float)
HAIR = np.array((150, 152, 164), float)      # aschgrau
LEATHER = np.array((72, 50, 38), float)
BOOT = np.array((34, 30, 34), float)
SILVER = np.array((206, 210, 222), float)
TARNISH = np.array((110, 112, 126), float)
GLOVE = np.array((44, 40, 44), float)        # wie der Handschuh im Spiel
RIBBON = np.array((64, 22, 30), float)     # dunkles Blutrot, nur die kleine Schleife
LAMP = np.array((236, 176, 92), float)
TROUSER = np.array((30, 28, 38), float)

RECTS = {
    "coat": (0, 192, 128, 256), "cape": (128, 192, 256, 256),
    "skin": (0, 160, 64, 192), "hair": (64, 160, 128, 192), "head": (128, 128, 256, 192),
    "leather": (0, 128, 64, 160), "boot": (64, 128, 128, 160), "silver": (0, 96, 64, 128),
    "glove": (64, 96, 128, 128), "glow": (128, 96, 192, 128), "ribbon": (192, 96, 256, 128),
    "sleeve": (0, 32, 128, 96), "sleeveU": (128, 32, 256, 96), "trouser": (0, 0, 64, 32),
    "tail": (64, 0, 128, 32), "lampcap": (128, 0, 192, 32), "felt": (192, 0, 256, 32),
}
UV = rects_from_pixels(RECTS, TEX)


# --- Maler --------------------------------------------------------------------------------------------------------------
def _folds(U, V_, base, seed, count=9, depth=0.45, gain=1.0, warp=0.18):
    h, w = U.shape
    n = vnoise(h, w, 16, 8, seed)
    f = 0.5 + 0.5 * np.cos(2 * np.pi * (U * count + warp * n + 0.05 * V_ * (warp > 0)))
    col = np.broadcast_to(base, (h, w, 3)).copy() * (0.82 + 0.28 * n)[..., None]
    return mix(col * (1 - depth * 0.5), base * (1.45 * gain) + 6, f ** 2 * depth)


def paint_coat(U, V_):
    col = _folds(U, V_, COAT, 11, 8, 0.50, 1.0, 0.0)                                         # 8 Falten wie im Modell
    col = mix(col, TARNISH * 0.7, (V_ < 0.035).astype(float))                                # Saumborte
    col = mix(col, COAT * 0.55, ((V_ > 0.035) & (V_ < 0.06)).astype(float))
    col = mix(col, COAT * 0.5, (np.abs(U - 0.5) < 0.012).astype(float) * (V_ > 0.3))         # Knopfleiste vorn
    for vv in (0.42, 0.55, 0.68, 0.81):                                                      # Silberknoepfe
        d = ((U - 0.5) * 3.2) ** 2 + ((V_ - vv) * 1.0) ** 2 * 60
        col = mix(col, SILVER, (d < 0.01).astype(float))
    # Runde 8: nur noch eine schmale, dunkle Naht im Rueckenschlitz statt des harten roten Streifens
    col = mix(col, RIBBON * 0.6, (np.abs(U - 0.0) < 0.008).astype(float) * (V_ < 0.5) * 0.8)
    col = mix(col, RIBBON * 0.6, (np.abs(U - 1.0) < 0.008).astype(float) * (V_ < 0.5) * 0.8)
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
    col = mix(np.broadcast_to(HAIR * 0.40, (h, w, 3)).copy(), HAIR * 0.75, st ** 1.5 * 0.55)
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


SLEEVE = np.array((44, 43, 58), float)       # Runde 8: Aermel matt und nah am Mantel (Runde 7: glaenzendes Blau)


def _paint_sleeve(U, V_, cuff_v):
    """Wie arm.paint_c_sleeve (Ruschenmanschette bleibt), aber Stoff matt: kaum Falten-Helligkeit, keine blaue Saettigung."""
    V_ = 1 - V_
    h, w = U.shape
    col = np.broadcast_to(SLEEVE, (h, w, 3)).copy()
    col *= (0.90 + 0.16 * vnoise(h, w, 24, 8, 531))[..., None]
    fold = 0.5 + 0.5 * np.cos(2 * np.pi * (U * 3 + 0.1 * vnoise(h, w, 6, 3, 532) + 0.1 * V_))
    col = mix(col * 0.82, SLEEVE * 1.30 + 4, fold ** 1.6 * 0.45)
    col = mix(col, SLEEVE * 0.55, ((V_ > cuff_v) & (V_ < cuff_v + 0.035)).astype(float))
    lace = np.broadcast_to(_arm.LACE * _arm.LACE_K, (h, w, 3)).copy() * (0.9 + 0.15 * vnoise(h, w, 8, 16, 533))[..., None]
    holes = ((((U * 24) % 1.0) - 0.5) ** 2 + (((V_ * 40 * 0.17 / cuff_v) % 1.0) - 0.5) ** 2) < 0.06
    lace = mix(lace, SLEEVE * 1.4, holes.astype(float) * 0.8)
    lace = mix(lace, _arm.LACE * 0.6, (np.abs(U * 12 - np.floor(U * 12) - 0.5) > 0.42).astype(float) * 0.4)
    lace = mix(lace, _arm.LACE * 0.55, (np.abs(V_ - cuff_v * 0.94) < 0.012).astype(float))
    col = mix(col, lace, (V_ < cuff_v).astype(float))
    return mix(col, np.array((26.0, 26, 38)), ((1 - V_) > 0.985).astype(float))


def paint_sleeve(U, V_):
    return _paint_sleeve(U, V_, 0.2)


def paint_sleeve_upper(U, V_):
    return _paint_sleeve(U, V_, -0.2)


def paint_felt(U, V_):
    """Hut und Kragen: glatter, dunkler Stoff ohne Knoepfe und Naehte (Runde 8)."""
    return _folds(U, V_, COAT * 0.9, 17, 6, 0.30, 1.0, 0.0)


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
            "trouser": paint_trouser, "tail": paint_tail, "lampcap": paint_lampcap, "felt": paint_felt}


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


def bez(a, b, c, n):
    """Punkte einer quadratischen Kurve durch a, b (bei t = 0,5) und c; die Beine biegen so in den Knien."""
    a, b, c = V(*a), V(*b), V(*c)
    ctrl = b * 2 - (a + c) * 0.5
    return [a * (1 - t) ** 2 + ctrl * 2 * (1 - t) * t + c * t * t for t in (i / (n - 1) for i in range(n))]


def build_legs(part):
    """Kontrapost: rechtes Bein (+x) traegt das Gewicht und steht gerade; das linke ist entlastet - Knie nach vorn,
    Fuss zurueck, die Ferse angehoben. Knie, Wade, Knoechel sind eigene Stationen."""
    legs = (
        # Huefte, Knie, Knoechel, Zehenspitze (Boden), Fersen-Anhebung
        ((0.108, 0.96, 0.0), (0.116, 0.53, 0.020), (0.120, 0.092, -0.015), (0.142, 0.030, 0.265), 0.0),
        ((-0.108, 0.96, 0.0), (-0.124, 0.53, 0.125), (-0.165, 0.165, -0.115), (-0.215, 0.030, 0.090), 1.0),
    )
    for hip, knee, ankle, toe, lift in legs:
        n = 11
        path = bez(hip, knee, ankle, n)
        #     Oberschenkel .. Knie .. Wade .. Knoechel
        rad = [0.088, 0.086, 0.080, 0.072, 0.066, 0.067, 0.070, 0.064, 0.054, 0.047, 0.045]
        knee_i = 5
        # Hose: vom Becken bis knapp ueber das Knie, Stiefel: vom Knie (Stulpe) bis zum Knoechel
        part.loft(tube(path[:knee_i + 2], [(r, r * 1.02, r) for r in rad[:knee_i + 2]], 12, ref_up=V(0, 0, 1)), "trouser")
        shaft = path[knee_i - 1:]
        sr = [0.074, 0.068, 0.071, 0.073, 0.069, 0.060, 0.050, 0.046]
        sr = sr[:len(shaft)] + [sr[-1]] * (len(shaft) - len(sr))
        part.loft(tube(shaft, [(r, r * 1.04, r * 0.98) for r in sr], 12, ref_up=V(0, 0, 1)), "boot")
        # Stulpe (umgeschlagen) am Knie
        k0 = path[knee_i - 1]
        k1 = path[knee_i]
        part.loft(tube([k0, k0 + (k1 - k0) * 0.55, k1 + (k1 - k0) * 0.1],
                       [(0.083, 0.086, 0.083), (0.088, 0.091, 0.088), (0.080, 0.083, 0.080)], 12, ref_up=V(0, 0, 1)),
                  "leather")
        # Fuss: Ferse - Ballen - Zehe, schmaler Spann, Sohle am Boden; bei lift die Ferse hoch
        a = V(*ankle)
        t = V(*toe)
        heel_y = 0.045 + lift * (a.y - 0.045) * 0.85
        heel = V(a.x, heel_y, a.z - 0.045)
        ball = V(a.x + (t.x - a.x) * 0.6, 0.040 + 0.012 * lift, a.z + (t.z - a.z) * 0.62)
        mid = (heel + ball) * 0.5 + V(0, 0.012, 0)
        foot = [heel, mid, ball, t]
        part.loft(tube(foot, [(0.050, 0.048, 0.060), (0.052, 0.040, 0.052), (0.058, 0.036, 0.036), (0.040, 0.030, 0.026)],
                       12, ref_up=V(0, 1, 0)), "boot")
        # Zehenkappe: dunklerer Lederring ueber der Spitze
        tcap = [ball + (t - ball) * 0.35 + V(0, 0.004, 0), ball + (t - ball) * 0.72 + V(0, 0.002, 0), t + (t - ball) * 0.05]
        part.loft(tube(tcap, [(0.058, 0.040, 0.040), (0.054, 0.034, 0.034), (0.026, 0.020, 0.020)], 12, ref_up=V(0, 1, 0)),
                  "leather")
        # Absatz
        part.box((a.x - 0.036, max(0.0, heel_y - 0.060), a.z - 0.080), (a.x + 0.036, heel_y + 0.012, a.z - 0.022),
                 "leather")
    return legs


RNG = np.random.RandomState(7)
HEM_COAT = RNG.uniform(0.0, 1.0, 32)
HEM_CAPE = RNG.uniform(0.0, 1.0, 32)


LOCKS = (  # Winkel (0 = Nacken), Endhoehe, Wind (0), Dicke: kurze, dichte Straehnen um den Wirbel, keine Laenge
    (-2.6, 1.76, 0.0, 0.7), (-2.0, 1.70, 0.0, 0.8), (-1.4, 1.67, 0.0, 0.85), (-0.8, 1.65, 0.0, 0.9), (-0.25, 1.655, 0.0, 0.9),
    (0.3, 1.64, 0.0, 0.9), (0.85, 1.67, 0.0, 0.85), (1.4, 1.69, 0.0, 0.8), (2.0, 1.72, 0.0, 0.75), (2.6, 1.77, 0.0, 0.65),
)


def hair_buendel(part, hair_st, hx):
    """Haar als Buendel: dicke, spitz auslaufende Straehnenbuendel liegen vom Wirbel zum Nacken auf der Kappe, der Wind
    zieht ihre Enden nach links. Sie brechen die Kontur der Kappe (Befund: Haar wirkte wie ein gestreifter Helm)."""
    ys = [h[0] for h in hair_st]
    rxs = [h[1] for h in hair_st]
    rzs = [h[2] for h in hair_st]
    czs = [h[4] for h in hair_st]
    for j, (psi, yend, wind, thick) in enumerate(LOCKS):
        if abs(psi) > 1.3:
            yend = max(yend, 1.776)              # Runde 8: Seitenstraehnen enden unter der Krempe, ohne Spitzen
        n = 7
        pts, rad = [], []
        for m in range(n):
            t = m / (n - 1)
            y = 1.815 - t * (1.815 - yend)
            rx = float(np.interp(y, ys, rxs)) + 0.012 + 0.002 * t ** 1.5      # Runde 8: liegt glatt an, keine Stacheln
            rz = float(np.interp(y, ys, rzs)) + 0.012 + 0.003 * t ** 1.5
            pp = psi + 0.15 * t * (1 if psi > 0 else -1)
            x = hx + rx * math.sin(pp) - wind * t ** 2.2
            z = float(np.interp(y, ys, czs)) - rz * math.cos(pp) - 0.02 * t * t
            pts.append(V(x, y, z))
            rad.append(thick * (0.014, 0.024, 0.027, 0.024, 0.016, 0.008, 0.002)[m])
        part.loft(tube(pts, [(r, r * 0.9, r) for r in rad], 6, ref_up=V(0, 0, 1)), "hair")


def with_lip(stations, mod, shrink=0.93, lift=0.07):
    """Saumkante mit Dicke: eine zusaetzliche Innenstation knapp ueber dem Saum (kleiner, angehoben) ersetzt die flache
    Bodenscheibe, die von unten wie eine helle Platte aussah. Gibt (Stationen, Modifikator) fuer lathe zurueck."""
    st = [stations[0]] + list(stations)

    def m(i, k, psi):
        if i == 0:
            fx, fz, dx, dy, dz = mod(0, k, psi)
            return (fx * shrink, fz * shrink, dx, dy + lift, dz)
        return mod(i - 1, k, psi)
    return st, m


def TEAR(k, k0, depth):
    """Einriss im Saum: eine schmale, weiche Kerbe um Ecke k0 (Ecke k0 am tiefsten, die Nachbarn halb)."""
    d = min((k - k0) % 32, (k0 - k) % 32)
    return depth * (1.0 if d == 0 else 0.6 if d == 1 else 0.2 if d == 2 else 0.0)     # Runde 8: breiter und weicher


FALTEN = ((-1.0, -0.5), (-0.35, -0.15), (0.3, 0.15), (0.95, 0.4))     # (Mitte am Guertel, Auffaecherung) der Faltenzuege


def _pl(y, pts):
    """Stueckweise lineare Kurve durch (y, wert)-Paare."""
    ys = [p[0] for p in pts]
    return float(np.interp(y, ys, [p[1] for p in pts]))


# Runde 6: Zwischending aus Runde 4 (Faktor 1,0) und Runde 5 (gross und schlaksig). Die Figur ist in alten Massen gebaut und
# wird dann gestreckt und verschmaelert; alle Faktoren stehen hier, damit sich nachjustieren laesst.
LEG_K = 1.10                       # Streckung der Beine (Runde 5: 1,19)
TORSO_K = 0.94                     # Rumpflaenge (Runde 5: 0,95)
HEAD_K = 1.00                      # Kopfhoehe (Runde 5: 0,95)
HIP_OLD, HIP_NEW = 0.96, 0.10 + (0.96 - 0.10) * LEG_K
SHOULDER_OLD, SHOULDER_NEW = 1.50, HIP_NEW + (1.50 - 0.96) * TORSO_K
# Breite (x) und Tiefe (z) je alter Hoehe: Beine/Skirt, Guertel, Brust, Hals, Kopf (Runde 5: 0,66 bis 0,88)
SX = ((0.1, 0.80), (0.9, 0.80), (1.06, 0.85), (1.30, 0.82), (1.45, 0.84), (1.55, 0.92), (1.70, 1.0), (1.85, 1.0))
SZ = ((0.1, 0.88), (0.9, 0.86), (1.06, 0.90), (1.30, 0.88), (1.45, 0.90), (1.55, 0.95), (1.70, 1.0), (1.85, 1.0))
ARM_R = 0.90                       # Armradien gegenueber Runde 4 (Runde 5: 0,8)
LEAN = 0.075                       # Vorbeuge in Metern am Kopf


def warp_y(y):
    if y < 0.10:
        return y
    if y < HIP_OLD:
        return 0.10 + (y - 0.10) * LEG_K
    if y < SHOULDER_OLD:
        return HIP_NEW + (y - HIP_OLD) * TORSO_K
    return SHOULDER_NEW + (y - SHOULDER_OLD) * HEAD_K


def warp_sx(y):
    return _pl(y, SX)


def warp_sz(y):
    return _pl(y, SZ)


def lean(yf):
    return LEAN * smooth((yf - 0.95) / 1.0)


def warp_body(part):
    for v in part.bm.verts:
        x, y, z = v.co.x, v.co.z, -v.co.y                      # zurueck in Spiel-Achsen
        yf = warp_y(y)
        x2, z2 = x * warp_sx(y), z * warp_sz(y) + lean(yf)
        v.co = Vector((x2, -z2, yf))


def build_body(pose):
    part = Part("jaeger", (0, 0, 0), UV)
    wind = lambda y, k0=0.95, k1=0.62: smooth((k0 - y) / k1)           # noqa: E731  Windschwung nach unten staerker
    build_legs(part)
    sway = lambda y: 0.022 * smooth((y - 0.5) / 0.5) - 0.012 * smooth((y - 1.0) / 0.5)   # noqa: E731  S-Kurve des Kontraposts

    # Mantel: Rumpf plus Schoesse, im Wind nach links (-x) und zurueck (-z) gestreut, hinten geschlitzt, Saum mit
    # ungleich langen Zacken; die Windseite (links) flattert hoch und weit.
    ys = [(0.20, 0.250, 0.165), (0.32, 0.262, 0.172), (0.50, 0.255, 0.165), (0.68, 0.225, 0.146), (0.84, 0.196, 0.127),
          (0.98, 0.170, 0.108), (1.06, 0.160, 0.102), (1.16, 0.168, 0.106), (1.28, 0.195, 0.118), (1.39, 0.222, 0.126),
          (1.47, 0.205, 0.116), (1.53, 0.150, 0.095)]
    coat_st = [(y, rx, rz, sway(y), 0) for (y, rx, rz) in ys]
    N = 32
    FOLDS = 8                                                          # senkrechte Falten, im Painter gleich gezaehlt

    def coat_mod(i, k, psi):
        y = coat_st[i][0]
        s = wind(y)
        sn, cs = math.sin(psi), math.cos(psi)
        back = max(0.0, -cs)                                           # 1 hinten, 0 seitlich/vorn
        left = max(0.0, -sn)                                           # 1 links (Windseite)
        slit = math.exp(-((psi - 0) ** 2) / 0.12) + math.exp(-((psi - 2 * math.pi) ** 2) / 0.12)
        fz = 1 - 0.35 * slit * s                                      # Schlitz: die Hinterkante faellt in zwei Schoesse
        fx = 1 + 0.26 * s * left * left
        hem = 0.0
        if i == 0:
            # wenige grosse Wellen (3 pro Umfang) statt Zacken; die Windseite (links) schwingt hoch, rechts hoeher (Bein
            # zeigt sich); ein Einriss im Ruecken-Schlitz und einer links an der Windseite
            hem = 0.050 * math.cos(3 * psi + 0.6) * (0.6 + 0.8 * back) - 0.02
            hem += 0.10 * left ** 1.5
            hem += 0.07 * max(0.0, sn) * (1 - 0.6 * back)
            hem -= TEAR(k, 0, 0.06) + TEAR(k, 22, 0.07)
        elif i == 1:
            hem = 0.05 * left * math.sin(3 * psi + 1.0)
        dx = -0.20 * s * s - 0.05 * s * back - 0.11 * s * left - 0.085 * s * math.sin(7.5 * y + 0.6)
        dz = -0.14 * s * s * (0.4 + back) + (0.03 if pose == "erhoben" else 0.0) * s - 0.07 * s * left - 0.085 * s * back * math.sin(6.5 * y + 1.6)
        # Falten: senkrechte Rinnen, die am Guertel (y 1,06) beginnen und zum Saum hin tiefer und breiter werden
        g = smooth((1.07 - y) / 0.30)
        fold = 1 + (0.012 + 0.07 * g) * (0.75 * math.cos(FOLDS * psi + 0.35 * y) + 0.40 * math.cos(5 * psi + 1.0 - 0.8 * y))
        # Runde 8: vier lange Faltenzuege vom Guertel zum Saum; sie fächern zum Saum hin auf (Mitte wandert nach aussen, Zug
        # wird breiter), dazwischen sinkt der Stoff ein.
        fold -= 0.09 * g
        for c0, fan in FALTEN:
            dpsi = (psi - (c0 + fan * g) + math.pi) % (2 * math.pi) - math.pi
            wd = 0.20 + 0.12 * g
            fold += 0.33 * g ** 1.1 * math.exp(-dpsi * dpsi / (2 * wd * wd))
        return (fx * fold, fz * fold, dx, hem * (0.5 + s), dz)

    cst, cmod = with_lip(coat_st, coat_mod, 0.975, 0.03)
    lathe(part, "coat", cst, N, cmod)

    # Schulterkragen aus zwei Lagen: eine laengere, untere Lage (7 Falten) und eine kuerzere, weitere obere Lage (5 Falten,
    # anderer Rhythmus). Die Kante faellt zu den Armen hin ab, die rechte Seite (Waffenarm) steht hoeher. Weiche Wellen.
    def layer(stations, folds, phase, hem_amp, hem_phase, lift_sides):
        st = [(y, rx, rz, sway(y) - 0.004, 0) for (y, rx, rz) in stations]

        def mod(i, k, psi):
            y = st[i][0]
            s = smooth((1.40 - y) / 0.30)
            sn, cs = math.sin(psi), math.cos(psi)
            back = max(0.0, -cs)
            left = max(0.0, -sn)
            dy = 0.0
            if i == 0:
                dy = hem_amp * math.cos(3 * psi + hem_phase) + 0.045 * left + 0.045 * sn
                dy += lift_sides * (1 - back) ** 1.5 - 0.04 * back
            elif i >= 3:
                slope = (i - 2) / 4.0
                dy = -0.10 * slope * abs(sn) ** 1.2 + 0.035 * slope * sn
            dx = -0.04 * s * s - 0.045 * left * s
            dz = -0.04 * s * s * (0.5 + back)
            fold = 1 + 0.055 * s * math.cos(folds * psi + phase + 0.5 * sn) + 0.015 * math.cos(2 * folds * psi) * s
            return (fold, fold, dx, dy, dz)
        return with_lip(st, mod, 0.96, 0.03)

    lower = [(1.10, 0.312, 0.194), (1.18, 0.322, 0.196), (1.27, 0.326, 0.192), (1.36, 0.322, 0.180), (1.44, 0.296, 0.158),
             (1.505, 0.232, 0.128), (1.555, 0.150, 0.104)]
    upper = [(1.26, 0.342, 0.208), (1.32, 0.346, 0.206), (1.385, 0.340, 0.192), (1.445, 0.316, 0.168),
             (1.50, 0.262, 0.140), (1.545, 0.185, 0.116), (1.570, 0.130, 0.104)]
    lower = [(y, rx * 0.82, rz * 0.80) for (y, rx, rz) in lower]
    upper = [(y, rx * 0.80, rz * 0.78) for (y, rx, rz) in upper]
    kst, kmod = layer(lower, 7, 0.4, 0.04, 1.4, 0.10)
    lathe(part, "cape", kst, N, kmod)
    kst, kmod = layer(upper, 5, 2.0, 0.025, 0.2, 0.05)
    lathe(part, "cape", kst, N, kmod)

    # Hoher, steifer Stehkragen: hinten und seitlich bis zum Ohr hochgezogen, vorn offen und tief (unter dem Kinn); er
    # rahmt den Hinterkopf halb. Kein Hut, keine Kapuze.
    col_st = [(1.50, 0.118, 0.104, -0.004, -0.012), (1.545, 0.128, 0.110, -0.004, -0.014), (1.585, 0.138, 0.118, -0.004, -0.016)]

    def col_mod(i, k, psi):
        # Runde 8: niedriger Kragen, vorn unter dem Kinn, hinten und seitlich nur knapp hoeher; glatter Rand
        cs = math.cos(psi)
        back = max(0.0, -cs) ** 0.75                                    # 1 hinten, 0 vorn
        side = abs(math.sin(psi))
        up = (0.030 * back + 0.006 * side) if i == 2 else (0.010 * back if i == 1 else 0.0)
        down = (-0.060 * (1 - back)) if i == 2 else (-0.025 * (1 - back) if i == 1 else 0.0)
        flare = 1.0 + (0.04 * back if i == 2 else 0.0)
        return (flare, flare, 0, up + down, 0)

    cst2, cmod2 = with_lip(col_st, col_mod, 0.9, 0.02)
    lathe(part, "felt", cst2, 24, cmod2)
    lathe(part, "skin", [(1.55, 0.052, 0.052, -0.004, 0.01), (1.63, 0.047, 0.047, -0.004, 0.01),
                         (1.69, 0.043, 0.046, -0.004, 0.012)], 12)
    HX = -0.012                                                             # leicht zur Windseite geneigt
    head_st = [(1.610, 0.036, 0.046, HX, 0.030), (1.640, 0.066, 0.078, HX, 0.020), (1.678, 0.086, 0.100, HX, 0.014),
               (1.722, 0.092, 0.108, HX, 0.011), (1.772, 0.083, 0.096, HX, 0.008), (1.806, 0.056, 0.064, HX, 0.004),
               (1.822, 0.024, 0.028, HX, 0.002)]
    lathe(part, "head", head_st, 16)
    part.box((HX - 0.010, 1.690, 0.108), (HX + 0.010, 1.730, 0.136), "skin")      # Nase
    part.box((HX - 0.045, 1.738, 0.100), (HX + 0.045, 1.752, 0.114), "skin")      # Brauenbogen
    for sx in (-1, 1):                                                            # Ohren
        part.box((HX + sx * 0.088, 1.690, -0.012), (HX + sx * 0.100, 1.735, 0.030), "skin")
    # Haar: kurz und dicht, an Nacken und Seiten eng anliegend (endet knapp unter dem Ohr, ueber dem Kragen); oben ein paar
    # kurze, stachlige Straehnen fuer Struktur. Nichts weht.
    hair_st = [(1.640, 0.084, 0.100, HX, -0.004), (1.668, 0.097, 0.114, HX, -0.004), (1.700, 0.101, 0.117, HX, -0.002),
               (1.740, 0.101, 0.115, HX, 0.000), (1.782, 0.090, 0.103, HX, 0.001), (1.815, 0.062, 0.072, HX, 0.001),
               (1.835, 0.026, 0.030, HX, 0.001)]
    NH = 28

    def hair_mod(i, k, psi):
        front = max(0.0, math.cos(psi - math.pi))
        yy = hair_st[i][0]
        back = max(0.0, -math.cos(psi))
        if i >= 3:                                                     # Scheitel: kantige, ungleiche Zacken
            r = 1.0 + 0.045 * math.cos(7 * psi + 1.3 * i) * (0.4 + 0.2 * i) + 0.03 * math.cos(3 * psi)
            return (r, r, 0, 0.012 * math.cos(5 * psi + i), 0)
        if front > 0.5 and yy < 1.76:
            return (0.88, 0.82, 0, 0.0, 0)                              # Stirn und Schlaefen frei
        return (1.0, 1.0, 0, 0.0, 0)

    lathe(part, "hair", hair_st, NH, hair_mod)
    hair_buendel(part, hair_st, HX)

    # Gurt mit Silberschnalle (folgt dem Kontrapost), Beutel am Gurt hinten rechts
    bx = sway(1.07)
    lathe(part, "leather", [(1.025, 0.176, 0.117, bx, 0), (1.045, 0.181, 0.121, bx, 0), (1.095, 0.179, 0.119, bx, 0),
                            (1.115, 0.175, 0.115, bx, 0)], 24)
    part.box((bx - 0.045, 1.035, 0.108), (bx + 0.045, 1.105, 0.135), "silver")
    part.box((bx - 0.028, 1.052, 0.130), (bx + 0.028, 1.088, 0.140), "leather")
    # Beutel: gerundeter Sack, haengt mit einer Klappe am Gurt und liegt am Mantel an (Befund 1)
    px, pz = 0.130, -0.118
    sack = path_pts((px, 1.075, pz), (px + 0.006, 1.00, pz - 0.034), (px + 0.012, 0.93, pz - 0.050), (px + 0.014, 0.875, pz - 0.040))
    part.loft(tube(sack, [(0.050, 0.030, 0.040), (0.066, 0.050, 0.050), (0.070, 0.058, 0.054), (0.040, 0.030, 0.030)], 10,
                   ref_up=V(0, 0, 1)), "leather")
    part.box((px - 0.060, 1.040, pz - 0.034), (px + 0.060, 1.100, pz + 0.020), "leather")           # Klappe/Schlaufe am Gurt
    part.box((px - 0.012, 0.995, pz - 0.100), (px + 0.012, 1.030, pz - 0.075), "silver")            # Schnalle
    return part


def arm_chain(part, shoulder, elbow, wrist, side, bend=None):
    """Oberarm (Aermel ohne Manschette) und Unterarm (Aermel mit Ruschenmanschette), Spielmalerei. Beide Teile laufen auf
    einer Kurve (der Oberarm haengt leicht nach hinten durch, der Unterarm bauchig nach aussen), am Ellbogen staut sich
    der Stoff zu einem Wulst; das Handgelenk sitzt locker vor der Manschette."""
    sh, el, wr = V(*shoulder), V(*elbow), V(*wrist)
    up_dir = V(0, 0, 1)
    bend = bend or (V(0, 0, 0), V(0, 0, 0))
    d0 = (el - sh).normalized()
    mid_u = (sh + el) * 0.5 + bend[0]
    pu = bez_pts(sh + (el - sh) * 0.04, mid_u, el, 7)
    pu = [sh - d0 * 0.03] + pu
    part.loft(tube(pu, [(0.033, 0.033, 0.033), (0.052, 0.052, 0.052), (0.051, 0.051, 0.051), (0.045, 0.045, 0.045),
                        (0.042, 0.042, 0.042), (0.043, 0.043, 0.043), (0.045, 0.045, 0.045), (0.038, 0.038, 0.038)],
                   12, ref_up=up_dir,
                   mods=lambda i, k: 1 + (0.020 if i < 2 else 0.075) * math.cos(4 * math.pi * k / 12 + 1.2 * i)
                   - (0.05 if i in (5, 6) else 0.0)), "sleeveU")           # Stofffalten: Spiralfalten, gestaut am Ellbogen
    d = (wr - el).normalized()
    ext = wr + d * 0.015
    mid_f = (el + ext) * 0.5 + bend[1]
    fore = bez_pts(el - d * 0.01, mid_f, ext, 7)
    radii = [0.041, 0.038, 0.032, 0.027, 0.025, 0.037, 0.032]
    part.loft(tube(fore, [(r, r, r) for r in radii], 12, ref_up=up_dir,
                   mods=lambda i, k: (1.0 if k % 2 == 0 else 0.84) if i >= 5 else 1 + (0.07 if i < 4 else 0.02) * math.cos(4 * math.pi * k / 12 - 1.3 * i)), "sleeve")


def bez_pts(a, b, c, n):
    """Quadratische Kurve durch a, b (bei t = 0,5), c (Vektoren)."""
    ctrl = b * 2 - (a + c) * 0.5
    return [a * (1 - t) ** 2 + ctrl * 2 * (1 - t) * t + c * t * t for t in (i / (n - 1) for i in range(n))]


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


def _matt(mat, rough, metal):
    b = mat.node_tree.nodes["Principled BSDF"]
    b.inputs["Roughness"].default_value = rough
    b.inputs["Metallic"].default_value = metal
    for name in ("Specular IOR Level", "Specular"):
        if name in b.inputs:
            b.inputs[name].default_value = 0.0


def _metal_faces(body, mat, img):
    """Nur Metall (Schnallen, Knoepfe, Beschlaege: Atlasflaeche "silver") darf spiegeln: diese Flaechen bekommen ein zweites
    Material mit derselben Textur, niedriger Rauheit und Metallic."""
    me = body.data
    metal = mat.copy()
    metal.name = "jaeger8_metall"
    _matt(metal, 0.38, 0.85)
    me.materials.append(metal)
    u0, v0, u1, v1 = UV["silver"]
    uv = me.uv_layers.active.data
    n = 0
    for poly in me.polygons:
        us = [uv[li].uv[0] for li in poly.loop_indices]
        vs = [uv[li].uv[1] for li in poly.loop_indices]
        if u0 <= sum(us) / len(us) <= u1 and v0 <= sum(vs) / len(vs) <= v1:
            poly.material_index = 1
            n += 1
    print("METALLFLAECHEN", n)


HAT_Y = 1.778                       # Unterkante der Krone (ueber den Brauen)
HAT_TILT = math.radians(7)         # zur Waffenseite (+x) gekippt
HAT_PITCH = math.radians(4)         # leicht nach vorn


def build_hat(part):
    """Hoher Hut mit flachem Deckel, steifer mittelbreiter Krempe (hinten/seitlich aufgebogen, vorn nach unten), schmalem
    Band mit Silberspange. In Endkoordinaten nach dem Warp gebaut und als Ganzes gekippt."""
    before = set(part.bm.verts)
    hx = -0.012
    cz = 0.068
    y0 = HAT_Y
    crown = [(y0 - 0.004, 0.152, 0.168), (y0 + 0.040, 0.147, 0.162), (y0 + 0.095, 0.128, 0.143), (y0 + 0.132, 0.108, 0.122),
             (y0 + 0.145, 0.098, 0.112)]

    def cmod(i, k, psi):
        top = max(0, i - 2) / 2.0
        dent = 1 - 0.07 * top * math.cos(2 * psi)                # Deckel leicht eingedellt (laenglich)
        return (dent, 1.0, 0, 0.0, 0)
    lathe(part, "felt", [(y, rx, rz, hx, cz) for (y, rx, rz) in crown], 24, cmod)
    # Krempe: Profil von innen unten ueber die Kante zurueck nach innen oben (Dicke), Rand hinten/seitlich hoch, vorn runter
    rin = (0.152, 0.168)
    rout = (0.322, 0.343)                                      # Runde 8: Krempe etwa 0,17 m breit (Runde 6: 0,10 m)
    prof = [(0.0, 0.0), (0.6, 0.0), (1.0, 0.0), (1.0, 1.0), (0.6, 1.0), (0.0, 1.0)]       # (Radiusanteil, oben?)
    st = []
    for rf, top in prof:
        rx = rin[0] + (rout[0] - rin[0]) * rf
        rz = rin[1] + (rout[1] - rin[1]) * rf
        st.append((y0 - 0.002 + 0.010 * top, rx, rz, hx, cz))
    wts = [0.0, 0.3, 1.0, 1.0, 0.3, 0.0]

    def bmod(i, k, psi):
        w = wts[i] ** 2.0                                      # eben bis nahe an den Rand, dort steif aufgebogen
        cs, sn = math.cos(psi), math.sin(psi)
        back = max(0.0, -cs)
        front = max(0.0, cs)
        dy = w * (0.040 * back + 0.026 * abs(sn) ** 1.5 * (1 - front) - 0.034 * front ** 1.6)
        return (1.0, 1.0, 0, dy, 0)
    lathe(part, "felt", st, 28, bmod)
    # Band: schmal, um den Kronenfuss
    band = [(y0 + 0.012, 0.153, 0.169), (y0 + 0.020, 0.1525, 0.1685), (y0 + 0.046, 0.150, 0.1665), (y0 + 0.054, 0.148, 0.165)]
    lathe(part, "ribbon", [(y, rx, rz, hx, cz) for (y, rx, rz) in band], 24)
    # Eine kleine runde Silberniete seitlich am Band, auf der Waffenseite (+x); keine eckige Schnalle
    part.loft(tube([V(hx + 0.146, y0 + 0.033, cz), V(hx + 0.156, y0 + 0.033, cz), V(hx + 0.163, y0 + 0.033, cz)],
                   [(0.011, 0.011, 0.011), (0.012, 0.012, 0.012), (0.006, 0.006, 0.006)], 8, ref_up=V(0, 0, 1)), "silver")
    # Kippen um den Kopfmittelpunkt (Pivot an der Hutunterkante)
    pv = Vector((hx, y0, cz))
    ct, st_ = math.cos(-HAT_TILT), math.sin(-HAT_TILT)
    cp, sp = math.cos(HAT_PITCH), math.sin(HAT_PITCH)
    for v in part.bm.verts:
        if v in before:
            continue
        x, y, z = v.co.x - pv.x, v.co.z - pv.y, -v.co.y - pv.z     # Spiel-Achsen relativ zum Pivot
        x, y = x * ct - y * st_, x * st_ + y * ct                  # Roll um z
        y, z = y * cp - z * sp, y * sp + z * cp                    # Pitch um x
        v.co = Vector((x + pv.x, -(z + pv.z), y + pv.y))


def build(pose):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    part = build_body(pose)
    warp_body(part)
    build_hat(part)
    if pose == "erhoben":
        r_sh, r_el, r_wr = (0.225, 1.465, 0.03), (0.480, 1.060, -0.02), (0.405, 1.370, 0.09)
        aim = (0.16, 1.0, 0.30)
        l_sh, l_el, l_wr = (-0.225, 1.465, 0.03), (-0.375, 1.140, -0.08), (-0.240, 0.800, 0.140)
    else:
        r_sh, r_el, r_wr = (0.240, 1.440, -0.01), (0.345, 1.185, -0.075), (0.315, 0.945, 0.10)
        aim = (0.0, -0.55, 0.85)
        l_sh, l_el, l_wr = (-0.272, 1.420, -0.01), (-0.372, 1.190, -0.07), (-0.300, 0.965, 0.085)
    pistol_objs, rot = pistol_objects(r_wr, aim)
    arm_chain(part, r_sh, r_el, r_wr, 1, (V(0.012, -0.012, -0.020), V(0.030, 0.0, -0.012)))
    arm_chain(part, l_sh, l_el, l_wr, -1, (V(-0.010, 0.0, -0.022), V(-0.018, 0.0, 0.030)))
    fist(part, r_wr, rot)
    # linke Hand: lockere, leere Faust unter der Manschette
    ld = (V(*l_wr) - V(*l_el)).normalized()
    lw = V(*l_wr)
    # Handteller und vier leicht gekruemmte Finger, Daumen am Oberschenkel; die Hand haelt nichts
    palm = [lw, lw + ld * 0.04, lw + ld * 0.085]
    part.loft(tube(palm, [(0.030, 0.020, 0.020), (0.036, 0.022, 0.022), (0.034, 0.020, 0.020)], 8, ref_up=V(0, 0, 1)),
              "glove")
    pe = lw + ld * 0.085
    inward = V(0.80, 0.0, 0.30).normalized()                      # Finger rollen leicht zum Koerper (+x) und nach vorn
    for j, off in enumerate((-0.022, -0.007, 0.008, 0.023)):
        ln = (0.050, 0.058, 0.054, 0.040)[j]
        base = pe + V(0, 0, 1) * off
        fp = bez_pts(base, base + ld * ln * 0.55 + inward * ln * 0.18, base + ld * ln * 0.80 + inward * ln * 0.55, 4)
        part.loft(tube(fp, [(0.0125, 0.0125, 0.0125), (0.0115, 0.0115, 0.0115), (0.0105, 0.0105, 0.0105),
                            (0.006, 0.006, 0.006)], 5, ref_up=V(0, 0, 1)), "glove")
    tb = lw + ld * 0.02 + V(0.0, 0.0, 0.03)
    tp = bez_pts(tb, tb + ld * 0.025 + inward * 0.012, tb + ld * 0.045 + inward * 0.03, 3)
    part.loft(tube(tp, [(0.014, 0.014, 0.014), (0.012, 0.012, 0.012), (0.006, 0.006, 0.006)], 5, ref_up=V(0, 0, 1)),
              "glove")
    img_arr = paint_atlas(RECTS, PAINTERS, TEX, paint=2, colors=COLORS, seed=3)
    png = os.path.join(HERE, "jaeger8.png")
    img = save_image("jaeger8", img_arr, png)
    mat = export_material("jaeger8", img)
    _matt(mat, 1.0, 0.0)                                                  # Stoff und Leder: matt, kein Glanzlicht
    body = part.build(bpy.context.scene.collection, mat, smooth=True)
    _metal_faces(body, mat, img)
    objs = [body] + pistol_objs
    return objs


def main():
    for pose in ("erhoben",):
        objs = build(pose)
        tris = sum(len(o.data.polygons) for o in objs)
        print("DREIECKE", pose, tris, "Teile", len(objs))
        export_glb(objs, os.path.join(HERE, f"jaeger8_{pose}.glb"))


main()
