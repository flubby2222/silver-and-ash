"""Gorms Halle (#1585): die gemauerte Decke (Probe Runde 2). Baut die Modelle (.glb), ihre Atlanten.

Aufruf aus der Wurzel des Repositorys:
    "D:/Program Files/Blender Foundation/Blender 5.3/blender.exe" -b -t 2 --python-exit-code 1 \
        --python tools/models/gorms_halle/modelle_bauen.py -- [Namen ...]

Ein flaches Kreuzrippengewoelbe ueber den sechs Saeulen der Vorlage, zerlegt in Viertel je Joch (kein Stueck ueber 400 Dreiecke).
Ursprung eines Viertels: Saeulenachse in der Kaempferebene (4,25 m ueber dem Boden); es reicht bis zur Mitte des Jochs (+x, +z).
"l" ist das Spiegelbild (+x, -z); die beiden anderen Viertel sind dieselben, um 180 Grad gedreht.
Formen und Schattierung: tools/models/gewoelbe_bausteine.py und bauteil_kit.py (Paket #1401).
"""
import math
import os
import sys
import time

import bpy
import numpy as np

HIER = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HIER, "..", "..", ".."))
sys.path.insert(0, os.path.join(ROOT, "tools", "models"))
sys.dont_write_bytecode = True
import bauteil_kit as kit  # noqa: E402
import gewoelbe_bausteine as gb  # noqa: E402
import psx  # noqa: E402
from bauteil_kit import Stueck, v3  # noqa: E402

S = 1 / 16
KAEMPFER, DECKE = 4.25, 6.0
H = 1.625                                    # Scheitel der Kappen: 5,875 m
T0 = 0.5                                     # so weit neben der Achse setzen Kappen und Rippen an (Schaft: Radius 0,44)
GURT = (0.3125, 0.3125, 0.125)               # halbe Breite, Tiefe, Fase
GRAT = (0.1875, 0.25, 0.09375)
DICHTE = 48


def bogen(a):
    for r1 in (1.25, 1.1, 1.0, 0.9, 0.8):
        try:
            return gb.Bogen(a, H, t0=T0, r1=r1)
        except ValueError:
            pass
    return gb.Bogen(a, H, t0=T0)


def halbrippe(st, bg, ys, e, mass, einseitig, name):
    """Rippe vom Fuss bis zum Scheitel in Richtung e; einseitig = +1/-1: nur diese Haelfte, die andere traegt das Nachbarviertel."""
    halb, tiefe, fase = mass
    e = v3((e[0], 0, e[1])) / math.hypot(*e)
    q = v3((-e[2], 0, e[0]))
    if einseitig:
        schnitt = [(0, tiefe), ((halb - fase) * einseitig, tiefe), (halb * einseitig, tiefe - fase), (halb * einseitig, -S), (0, -S)]
        sichtbar = 3
    else:
        schnitt = [(-halb, -S), (-halb, tiefe - fase), (-halb + fase, tiefe), (halb - fase, tiefe), (halb, tiefe - fase), (halb, -S)]
        sichtbar = 5
    st.koerper()

    def ring(y, tief=0.0):
        out = []
        for b, d in schnitt:
            t, hoch = bg.punkt(y, d)
            out.append(e * t + q * b + v3((0, hoch - tief, 0)))
        return out

    ringe = [ring(ys[0], S / 2)] + [ring(y) for y in ys]
    m = [bg.punkt(y, tiefe / 2) for y in ys]
    v = [-S / 2, 0.0]
    for a, b in zip(m, m[1:]):
        v.append(v[-1] + math.dist(a, b))
    u = [0.0]
    for (b0, d0), (b1, d1) in zip(schnitt, schnitt[1:]):
        u.append(u[-1] + math.hypot(b1 - b0, d1 - d0))
    n = len(schnitt)
    for i in range(len(ringe) - 1):
        r0, r1 = ringe[i], ringe[i + 1]
        for j in range(sichtbar):
            # Laenge waagerecht in den Atlas: so passen die 9 m der Diagonale in eine Zeile
            # und die zweite Flanke der Diagonale teilt sich den Platz mit der ersten
            a, b = (u[j], u[j + 1]) if einseitig or j < 3 else (u[5 - j], u[4 - j])
            st.f([r0[j], r0[j + 1], r1[j + 1], r1[j]], "gurt", insel=name, uv=[(v[i], a), (v[i], b), (v[i + 1], b), (v[i + 1], a)])
        for j in range(sichtbar, n):
            st.f([r0[j], r0[(j + 1) % n], r1[(j + 1) % n], r1[j]], "verdeckt")
    st.f(ringe[0], "verdeckt")
    st.f(ringe[-1], "verdeckt")


def viertel(w, d, seite=1, stufen=6):
    """Ein Viertel des Jochs: zwei Kappen, halbe Diagonale, zwei halbe Gurte. w, d: Saeulenachse bis Jochmitte."""
    st = Stueck("gewoelbe_%g_%g%s" % (w * 2, d * 2, "" if seite > 0 else "_l"))
    gx, gz, dg = bogen(w), bogen(d), bogen(math.hypot(w, d))
    ys = dg.hoehen(stufen)
    L = math.hypot(w, d)
    st.koerper()
    X = [(gx.punkt(y)[0], y, 0.0) for y in ys]
    Z = [(0.0, y, seite * gz.punkt(y)[0]) for y in ys]
    D = [(dg.punkt(y)[0] * w / L, y, seite * dg.punkt(y)[0] * d / L) for y in ys]
    plan = lambda p: (p[0], abs(p[2]))                                     # noqa: E731
    for A in (X, Z):
        for i in range(stufen):
            P = [D[i], A[i], A[i + 1], D[i + 1]]
            st.f(P, "segel", uv=[plan(p) for p in P], insel="segel")
    oben = DECKE - KAEMPFER
    s = seite * d
    st.f([(0, 0, 0)] + X + [(w, oben, 0), (0, oben, 0)], "verdeckt")
    st.f([(0, 0, 0)] + Z + [(0, oben, s), (0, oben, 0)], "verdeckt")
    st.f([X[-1], D[-1], (w, oben, s), (w, oben, 0)], "verdeckt")
    st.f([Z[-1], D[-1], (w, oben, s), (0, oben, s)], "verdeckt")
    st.f([(0, oben, 0), (w, oben, 0), (w, oben, s), (0, oben, s)], "verdeckt")
    st.f([(0, 0, 0), X[0], D[0], Z[0]], "verdeckt")
    halbrippe(st, dg, ys, (w, s), GRAT, 0, "grat")
    halbrippe(st, gx, gx.hoehen(stufen), (w, 0), GURT, seite, "gurt_x")
    halbrippe(st, gz, gz.hoehen(max(4, stufen - 1)), (0, s), GURT, -seite, "gurt_z")

    def segel(U, V, P, N, dichte):
        """Schichten laufen vom Gurt zum Grat; an der Rippe liegt eine Reihe Schmutz."""
        x, z = np.abs(P[..., 0]), np.abs(P[..., 2])
        am_x = x / w > z / d
        a = kit.mauer(z + 40, x + 40, dichte, 9.5, lage=0.25, laenge=0.5, fuge=-4, samen=21)
        b = kit.mauer(x + 40, z + 40, dichte, 9.5, lage=0.25, laenge=0.5, fuge=-4, samen=22)
        return np.where(am_x, a, b)
    kit.ARTEN["segel"] = ("Stein", 2, 14, 3.5, 0, segel)
    return st


kit.ARTEN["gurt"] = ("Stein", 3, 14, 3.5, 2, lambda U, V, P, N, d: kit.mauer(V, U + 40, d, 13, lage=0.5, laenge=99, fuge=-8,
                                                                         samen=31, versatz=False))


def zwoelfeck(r, y, von=0, bis=12):
    return [(r * math.cos(k * math.pi / 6), y, r * math.sin(k * math.pi / 6)) for k in range(von, bis)]


def kaempfer_saeule():
    """Kapitellring um den Schaft, auf dem Kappen und Rippen stehen; darunter im Schaft versteckt das Bruchstueck, das nach dem
    Bruch der Saeule haengen bleibt."""
    st = Stueck("kaempfer_saeule")
    prof = [(-0.5625, 0.40), (-0.5, 0.53125), (-0.40625, 0.53125), (-0.125, 0.8125), (0.0, 0.8125)]
    st.ringe([zwoelfeck(r, y) for y, r in prof], "glatt", teile=4, umfang=4, insel="ring")
    tief = (0.35, 0.62, 0.42, 0.75, 0.55, 0.9, 0.48, 0.7)
    unten = [(0.36 * math.cos(k * math.pi / 4), -0.55 - tief[k] * 0.35, 0.36 * math.sin(k * math.pi / 4)) for k in range(8)]
    st.ringe([unten, [(0.41 * math.cos(k * math.pi / 4), -0.54, 0.41 * math.sin(k * math.pi / 4)) for k in range(8)]], "trommel",
             deckel=("stirn", "verdeckt"), teile=1, insel="bruch")
    return st


def kaempfer_wand():
    """Halbe Konsole vor der Wand (z >= 0), nach unten in eine Spitze gezogen; steht am Pfeiler oder frei in der Ecke."""
    st = Stueck("kaempfer_wand")
    prof = [(-1.0, 0.125), (-0.5, 0.46875), (-0.40625, 0.53125), (-0.125, 0.8125), (0.0, 0.8125)]
    ringe = [[(r * math.cos(k * math.pi / 6), y, r * math.sin(k * math.pi / 6)) for k in range(7)] + [(-r, y, -0.0625), (r, y, -0.0625)]
             for y, r in prof]
    st.ringe(ringe, "glatt", umfang=4, insel="ring", innen=(6, 7, 8), deckel=("glatt", "verdeckt"))
    return st


def schlussstein():
    """Schlussstein mit Stern; Ursprung in der Kaempferebene unter der Mitte des Jochs."""
    st = Stueck("schlussstein")
    gb.schlussstein(st, 0.625, H - GRAT[1] - 0.1875, H + S / 2)
    return st


def konsole():
    """Kragstein fuer eine Feuerschale: Oberkante y = 0, Wand bei z = 0, Schale steht bei z = 0,55."""
    st = Stueck("schalen_konsole")
    gb._laengs(st, [(-0.0625, -0.75), (0.125, -0.75), (0.3125, -0.4375), (0.5, -0.3125), (0.75, -0.125), (-0.0625, -0.125)],
               -0.1875, 0.1875, "glatt", "konsole")
    st.quader((-0.3125, -0.125, -0.0625), (0.3125, 0.0, 0.875), "glatt")
    return st


TEILE = {}
for _w, _d in ((8, 4), (8, 3), (3, 4), (3, 3)):
    for _s in (1, -1):
        if (_w, _d, _s) != (3, 3, -1):
            TEILE["gewoelbe_%g_%g%s" % (_w * 2, _d * 2, "" if _s > 0 else "_l")] = \
                (lambda w=_w, d=_d, s=_s: viertel(w, d, s, 6 if w > 5 else 5))
TEILE.update(kaempfer_saeule=kaempfer_saeule, kaempfer_wand=kaempfer_wand, schlussstein=schlussstein, schalen_konsole=konsole)


def umfeld(name, st):
    """Nachbarviertel und Kaempfer werfen beim Backen Schatten."""
    if not name.startswith("gewoelbe"):
        return []
    d0 = st.dreiecke()
    w, d = d0[..., 0].max(), d0[..., 2]
    s = d.max() if abs(d.max()) > abs(d.min()) else d.min()
    w, s = round(w * 2) / 2, round(s * 2) / 2
    out = []
    for f, v in (((-1, 1, 1), (0, 0, 0)), ((1, 1, -1), (0, 0, 0)), ((-1, 1, 1), (2 * w, 0, 0)), ((1, 1, -1), (0, 0, 2 * s))):
        out.append((d0 * np.array(f) + np.array(v))[:, ::-1])
    out.append(kaempfer_saeule().dreiecke())
    out.append(schlussstein().dreiecke((w, 0, s)))
    return out


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    ordner = os.path.normpath(os.path.join(HIER, "..", "..", "..", "tmp", "gorms_halle"))
    os.makedirs(ordner, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    for name in argv or TEILE:
        t = time.time()
        st = TEILE[name]()
        bild, uv, netze, b = kit.backen(st, umfeld(name, st), dichte=DICHTE if name.startswith("gewoelbe") else 64)
        im = psx.save_image(name, bild, os.path.join(ordner, name + ".png"))
        me = kit.netz(st, uv, netze, "teil")
        o = bpy.data.objects.new("teil", me)
        bpy.context.scene.collection.objects.link(o)
        me.materials.append(psx.export_material(name, im))
        psx.export_glb([o], os.path.join(ordner, name + ".glb"))
        o.name = me.name = name + "_fertig"
        print("Modell: %-22s %4d Dreiecke, Atlas %3d x %3d, %2d Farben, %.0f s"
              % (name, len(me.polygons), *b["atlas"], b["farben"], time.time() - t), flush=True)


if __name__ == "__main__":
    main()
