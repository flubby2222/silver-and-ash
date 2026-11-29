"""Runde 2 der Probe Gewehr und Donnerbuechse (Issue #839): neue Griffe.

Urteil des Auftraggebers zu Runde 1: "Rifle B, Griff ueberarbeiten. nicht schaft." und "A, griff ebenfalls
ueberarbeiten. Sind bei beiden waffen zu gross." Es geht nur mit Gewehr b "Dornbuechse" und Donnerbuechse a
"Glockenmaul" weiter. Lauf, Schloss, Schaft und Gesamtlaenge kommen unveraendert aus ../entwuerfe.py; ersetzt werden
nur der Griff und - wo er sonst in der Luft endet - das hintere Ende des Abzugsbuegels.

Je Waffe drei Fassungen:
    g1 Kurzgriff     kleiner, schlanker Pistolengriff, flacher gestellt
    g2 Schaftgriff   Stufe hinter dem Buegel, die nach hinten flach in den Kolben auslaeuft (Kolbenende unveraendert)
    g3 Kolbenhals    kein abgesetzter Griff; der Buegel laeuft als Eisenzunge mit Fingersporn am Kolbenhals aus

Schreibt neben das Skript sechs glb, die Textur (dieselbe wie in Runde 1) und masse.json (Masse des Griffs vorher und
jetzt, Skriptmass in Metern; Dateimass = 1,8-fach).

Aufruf: blender --background --python griffe.py
"""

import importlib.util
import json
import math
import os
import sys

import numpy as np

sys.dont_write_bytecode = True
HERE = os.path.dirname(os.path.abspath(__file__))
_spec = importlib.util.spec_from_file_location("entwuerfe", os.path.join(os.path.dirname(HERE), "entwuerfe.py"))
E = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(E)
E.HERE = HERE                                  # Ausgaben dieser Runde bleiben in diesem Ordner
from psx import V, Part  # noqa: E402

R1_GRIP, R1_GUARD = E.grip, E.guard

# Griff der Runde 1 (aus entwuerfe.grip): Mittellinie (y, z) und halbe Masse (Breite, Tiefe), dazu die Kappe
R1_AXIS = [(0.012, 0.022), (-0.012, 0.008), (-0.032, -0.006), (-0.052, -0.016), (-0.064, -0.020)]
R1_SIZE = [(0.0105, 0.012), (0.010, 0.012), (0.011, 0.0135), (0.0125, 0.0155), (0.013, 0.0165)]
R1_TIP = (-0.071, -0.022)

# g1 Kurzgriff
G1_AXIS = [(0.012, 0.022), (-0.004, 0.010), (-0.020, -0.003), (-0.034, -0.014)]
G1_SIZE = [(0.0092, 0.0100), (0.0090, 0.0095), (0.0095, 0.0100), (0.0102, 0.0108)]
G1_CAP = [(-0.0328, -0.0131), (-0.0387, -0.0177)]
G1_CAP_SIZE = [(0.0112, 0.0122), (0.0095, 0.0100)]

# g2 Schaftgriff: Stufe unter dem Kolbenhals, G2_DROP unter dessen Unterkante an der Stelle G2_Z
G2_DROP, G2_Z = 0.019, -0.011

GUARD_R1 = [(0.011, 0.052), (-0.006, 0.046), (-0.016, 0.034), (-0.018, 0.022), (-0.012, 0.013)]
GUARD_G2 = GUARD_R1[:4] + [(-0.012, 0.012), (0.008, 0.004)]


def under(st, z):
    """Unterkante des Schafts an der Stelle z."""
    return float(np.interp(z, [s[0] for s in st], [s[2] for s in st]))


def guard_path(part, rect, pts, trigger="iron"):
    E.sweep(part, [(0, y, z) for y, z in pts], [(0.0028, 0.0022)] * len(pts), rect, up=V(1, 0, 0))
    part.prism([V(-0.002, 0.011, 0.032), V(-0.002, -0.006, 0.028), V(-0.002, -0.003, 0.024), V(-0.002, 0.011, 0.026)], (0.004, 0, 0), trigger)


def grip1(part, rect, cap):
    E.sweep(part, [(0, y, z) for y, z in G1_AXIS], G1_SIZE, rect, E.CHAMFER, up=V(0, 0, 1))
    E.sweep(part, [(0, y, z) for y, z in G1_CAP], G1_CAP_SIZE, cap, E.CHAMFER, up=V(0, 0, 1))


def g2_body(st):
    """(z, Oberkante, Unterkante, halbe Breite); die Oberkante liegt im Schaft, das hintere Ende laeuft im Kolben aus."""
    zb = -0.042
    yk = under(st, G2_Z) - G2_DROP
    return [(zb, 0.012, under(st, zb) + 0.001, 0.0088), (-0.014, 0.017, yk, 0.0102), (-0.004, 0.017, yk + 0.001, 0.0100),
            (0.004, 0.017, yk + 0.0085, 0.0094), (0.010, 0.016, 0.0115, 0.0086)]


def grip2(st):
    def build(part, rect, cap):
        b = g2_body(st)
        yk = b[1][2]
        E.body(part, b, rect)
        E.body(part, [(-0.014, yk + 0.002, yk - 0.0012, 0.0110), (-0.004, yk + 0.003, yk - 0.0002, 0.0108)], cap)
    return build


def spur(st):
    """g3: Fingersporn an der Eisenzunge."""
    def build(part, rect, _cap):
        a, b = under(st, -0.020), under(st, -0.027)
        E.sweep(part, [(0, a + 0.001, -0.020), (0, a - 0.008, -0.0240), (0, b - 0.0135, -0.032)],
                [(0.0030, 0.0030), (0.0028, 0.0026), (0.0022, 0.0016)], rect, up=V(1, 0, 0))
    return build


def tang(st):
    """g3: Der Buegel schwingt hinten an den Kolbenhals und laeuft als Zunge an dessen Unterkante aus."""
    tail = [(under(st, z) - 0.0008, z) for z in (-0.006, -0.016, -0.028, -0.038)]
    return GUARD_R1[:4] + [(-0.013, 0.011), (0.000, 0.002)] + tail


def variants(kind, base, st):
    return [
        (f"{kind}-g1", "g1 Kurzgriff", f"{kind}-g1-kurzgriff.glb", base, grip1, lambda p, r, t="iron": guard_path(p, r, GUARD_R1, t)),
        (f"{kind}-g2", "g2 Schaftgriff", f"{kind}-g2-schaftgriff.glb", base, grip2(st), lambda p, r, t="iron": guard_path(p, r, GUARD_G2, t)),
        (f"{kind}-g3", "g3 Kolbenhals", f"{kind}-g3-kolbenhals.glb", base, lambda p, r, c: None, g3_guard(st)),
    ]


def g3_guard(st):
    def build(part, rect, trigger="iron"):
        guard_path(part, rect, tang(st), trigger)
        spur(st)(part, rect, None)
    return build


RIFLE_ST, BLUNDER_ST = E.rifle_stock(0.112), E.blunder_stock(0.098)
DESIGNS = variants("gewehr-b", E.gewehr_b, RIFLE_ST) + variants("donner-a", E.donner_a, BLUNDER_ST)


# --- Masse -------------------------------------------------------------------------------------------------------------

def leave(axis, st):
    """Punkt, an dem die Mittellinie des Griffs die Unterkante des Schafts verlaesst."""
    for (y0, z0), (y1, z1) in zip(axis, axis[1:]):
        for t in np.linspace(0, 1, 201):
            y, z = y0 + (y1 - y0) * t, z0 + (z1 - z0) * t
            if y < under(st, z):
                return y, z
    raise ValueError("Griff verlaesst den Schaft nicht")


def swept(axis, size, tip, cap_size, st):
    y, z = leave(axis, st)
    pts = [(y, z)] + [p for p in axis if p[0] < y] + [tip]
    length = sum(math.hypot(b[0] - a[0], b[1] - a[1]) for a, b in zip(pts, pts[1:]))
    drop = max(under(st, pz) - py for py, pz in pts)
    angle = math.degrees(math.atan2(y - tip[0], z - tip[1]))
    free = [s for s, p in zip(size, axis) if p[0] < y]
    return {"laenge": length, "tiefe": drop, "winkel": angle,
            "breite": (2 * min(s[0] for s in free), 2 * max(s[0] for s in free)), "dicke": (2 * min(s[1] for s in free), 2 * max(s[1] for s in free)),
            "kappe": (2 * cap_size[0], 2 * cap_size[1])}


def nose(st):
    """g2: Vorderkante der Stufe vom Ansatz am Schaft bis zur Kappe; Dicke = Hoehe des Schafts an der Stufe."""
    b = g2_body(st)
    root, low = (b[-1][2], b[-1][0]), (b[2][2] - 0.0012, b[2][0])
    top = float(np.interp(G2_Z, [s[0] for s in st], [s[1] for s in st]))
    ws = [2 * s[3] for s in b[1:4]]
    return {"laenge": math.hypot(root[0] - low[0], root[1] - low[1]), "tiefe": under(st, G2_Z) - low[0],
            "winkel": math.degrees(math.atan2(root[0] - low[0], root[1] - low[1])), "breite": (min(ws), max(ws)),
            "dicke": (top - low[0],) * 2, "kappe": (0.022, 0.010)}


def wrist(st):
    """g3: kein Griff unter dem Schaft; die Hand fasst den Kolbenhals. Masse des Halses an seiner duennsten Stelle."""
    z = -0.011
    s = next(s for s in st if s[0] == z)
    back = st[0]
    angle = math.degrees(math.atan2(((s[1] + s[2]) - (back[1] + back[2])) / 2, z - back[0]))
    return {"laenge": 0.0, "tiefe": 0.0, "winkel": angle, "breite": (2 * s[3],) * 2, "dicke": (s[1] - s[2],) * 2, "kappe": (0.0, 0.0)}


def measures():
    out = {}
    for kind, st in (("gewehr-b", RIFLE_ST), ("donner-a", BLUNDER_ST)):
        out[f"{kind}-r1"] = swept(R1_AXIS, R1_SIZE, R1_TIP, (0.0142, 0.018), st)
        out[f"{kind}-g1"] = swept(G1_AXIS, G1_SIZE, G1_CAP[1], G1_CAP_SIZE[0], st)
        out[f"{kind}-g2"] = nose(st)
        out[f"{kind}-g3"] = wrist(st)
    return out


def extent(builder):
    """Hoehe und Laenge der ganzen Waffe (Skriptmass) aus den Ecken."""
    import bpy
    bpy.ops.wm.read_factory_settings(use_empty=True)
    gun, cock, _pivot, _muzzle = builder()
    co = np.array([v.co[:] for p in (gun, cock) for v in p.bm.verts])       # Blender-Achsen: x seitlich, y = -vorn, z oben
    return {"hoehe": float(co[:, 2].max() - co[:, 2].min()), "gesamtlaenge": float(co[:, 1].max() - co[:, 1].min()),
            "unterkante": float(co[:, 2].min())}


def with_parts(base, grip, guard):
    def build():
        E.grip, E.guard = grip, guard
        try:
            return base()
        finally:
            E.grip, E.guard = R1_GRIP, R1_GUARD
    return build


def main():
    atlas = E.make_atlas()
    m = measures()
    for key, label, fname, base, grip, guard in DESIGNS:
        build = with_parts(base, grip, guard)
        E.export(key, f"{key} {label}", fname, build, atlas)
        m[key].update(extent(build))
    m["gewehr-b-r1"].update(extent(E.gewehr_b))
    m["donner-a-r1"].update(extent(E.donner_a))
    with open(os.path.join(HERE, "masse.json"), "w", encoding="utf-8", newline="\n") as f:
        json.dump(m, f, indent=1, sort_keys=True)
    for k in sorted(m):
        v = m[k]
        print(f"MASS {k}: Laenge {v['laenge'] * 1000:.1f} mm, Tiefe unter dem Schaft {v['tiefe'] * 1000:.1f} mm, Winkel {v['winkel']:.0f} Grad, "
              f"Breite {v['breite'][0] * 1000:.1f}-{v['breite'][1] * 1000:.1f} mm, Dicke {v['dicke'][0] * 1000:.1f}-{v['dicke'][1] * 1000:.1f} mm, "
              f"Waffe {v['gesamtlaenge'] * 1000:.0f} x {v['hoehe'] * 1000:.0f} mm")


if __name__ == "__main__":
    main()
