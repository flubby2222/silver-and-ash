"""Haltungsrechnung der Standardklinge in der Ich-Sicht, gleiche Formel wie WeaponPose.Blade (Zeilenvektoren).

M = FileToCamera * Rz(-roll) * Rx(kipp) * Ry(gier) * T(grip + shift)
 roll  : Neigung, Grad; positiv = Oberseite zur Bildmitte (rechts)
 kipp  : Drehung um x; positiv = Spitze nach unten (Rx(+) senkt die Spitze)
 gier  : Drehung um y; positiv = Spitze nach rechts
 shift : Verschiebung der Hand (Kameraraum, m; x rechts, y oben, z vorn) gegen BladeGrip
Wird von allen Skripten gemeinsam benutzt (Entwurf, Messung, Tabellen fuer das Spiel).
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb  # noqa: E402

GRIP = (-0.11, -0.095, 0.19)
SHOULDER = (-0.40, -0.65, -0.20)
SCHRUMPF = 0.5          # ShrinkTowardsEye
REACH = 0.30            # nach dem Schrumpfen
NAHEBENE = 0.005
FOV_V = 70.0
W, H = 854, 480
SWING_TICKS = 16.8      # 0,28 s * 60
RUHE = dict(roll=20.0, kipp=0.0, gier=0.0, sx=0.0, sy=0.0, sz=0.0)

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", "..", "..", ".."))


def _mm(a, b):
    return [[sum(a[i][k] * b[k][j] for k in range(4)) for j in range(4)] for i in range(4)]


def rx(g):
    c, s = math.cos(math.radians(g)), math.sin(math.radians(g))
    return [[1, 0, 0, 0], [0, c, s, 0], [0, -s, c, 0], [0, 0, 0, 1]]


def ry(g):
    c, s = math.cos(math.radians(g)), math.sin(math.radians(g))
    return [[c, 0, -s, 0], [0, 1, 0, 0], [s, 0, c, 0], [0, 0, 0, 1]]


def rz(g):
    c, s = math.cos(math.radians(g)), math.sin(math.radians(g))
    return [[c, s, 0, 0], [-s, c, 0, 0], [0, 0, 1, 0], [0, 0, 0, 1]]


def tr(x, y, z):
    return [[1, 0, 0, 0], [0, 1, 0, 0], [0, 0, 1, 0], [x, y, z, 1]]


def haltung(p):
    m = [[-1, 0, 0, 0], [0, 1, 0, 0], [0, 0, 1, 0], [0, 0, 0, 1]]
    m = _mm(m, rz(-p["roll"]))
    m = _mm(m, rx(p["kipp"]))
    m = _mm(m, ry(p["gier"]))
    return _mm(m, tr(GRIP[0] + p["sx"], GRIP[1] + p["sy"], GRIP[2] + p["sz"]))


def punkt(m, v):
    x, y, z = v
    return tuple(x * m[0][c] + y * m[1][c] + z * m[2][c] + m[3][c] for c in range(3))


def proj(v):
    f = (H / 2) / math.tan(math.radians(FOV_V / 2))
    x, y, z = v
    if z <= 0:
        return None
    return (W / 2 + f * x / z, H / 2 - f * y / z)


_cache = {}


def modell():
    if not _cache:
        g, b = glb.lade(os.path.join(ROOT, "assets", "models", "blade.glb"))
        _cache["klinge"] = glb.knoten_ecken(g, b)["sword"]
        g, b = glb.lade(os.path.join(ROOT, "assets", "models", "blade_hand.glb"))
        e = glb.knoten_ecken(g, b)
        _cache["manschette"] = e["arm_cuff"]
    return _cache


def messen(p):
    """Spitze (Pixel), Abstand der Spitze, groesster Abstand von Klinge+Manschette im Bild (nach Schrumpfen), Bildkasten."""
    m = haltung(p)
    mod = modell()
    tip_file = max(mod["klinge"], key=lambda q: q[2])
    tip = punkt(m, tip_file)
    tipx = proj(tip)
    teile = mod["klinge"] + mod["manschette"]
    xs, ys, far = [], [], 0.0
    for v in teile:
        w = punkt(m, v)
        pr = proj(w)
        if pr is None or w[2] * SCHRUMPF < NAHEBENE:
            continue
        xs.append(pr[0]); ys.append(pr[1])
        if 0 <= pr[0] <= W and 0 <= pr[1] <= H:
            far = max(far, math.sqrt(sum(c * c for c in w)) * SCHRUMPF)
    kl = [punkt(m, v) for v in mod["klinge"]]
    klp = [proj(w) for w in kl if w[2] > 0.01]
    return dict(spitze_px=tipx, spitze_abstand=math.sqrt(sum(c * c for c in tip)) * SCHRUMPF,
                reach=far, klinge_px=(min(q[0] for q in klp), max(q[0] for q in klp), min(q[1] for q in klp), max(q[1] for q in klp)),
                alle_px=(min(xs), max(xs), min(ys), max(ys)))
