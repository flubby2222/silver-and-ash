"""Probestueck zu Issue #984: glatter Uebergang vom Griff zum Seil der Peitsche.

Laedt den angenommenen Erzeuger (design/proben/grafik/whip-202/runde-1/peitsche.py, Entwurf B) und ersetzt nur Hals und Seil.
Unveraendert: alle Drehpunkte, Laengen und Richtungen der 14 Glieder, der Griff unterhalb der Silberzwinge, der Dolch am Ende.

Neu:
  - Der Lederkopf ueber der Zwinge ist ein geflochtener Hals, der ohne Sprung auf die Dicke des Seils waechst.
  - Die Glieder am Ansatz haben keinen Wulst mehr; mit PEITSCHE_GLATT=4 PEITSCHE_VOLL=9 kommt er ab Glied 5 wieder (Variante).
  - In der Ruhe folgt jedes glatte Glied einer Kurve: Nachbarn teilen sich am Drehpunkt denselben Endring (Gehrung).
  - Jedes glatte Teil endet in einer Kugelkappe im Nachbarn: beim Aufladen und Schlagen geht an der Beuge kein Spalt auf.

Aufruf (Wurzelverzeichnis, TEMP/TMP auf einen Zwischenordner):
    blender --background --python-exit-code 1 --python design/proben/grafik/peitsche-uebergang-984/uebergang.py -- <Zielordner>
Schreibt whip_rest.glb, whip_strike.glb und whip.png in den Zielordner (ohne Angabe: neben dieses Skript).
"""

import math
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.dirname(HERE))))
sys.path.insert(0, os.path.join(ROOT, "tools", "models"))
import whip  # noqa: E402

GLATT = int(os.environ.get("PEITSCHE_GLATT", "99"))   # ab diesem Glied waechst der alte Wulst wieder (99 = nie, empfohlen)
VOLL = int(os.environ.get("PEITSCHE_VOLL", "99"))     # ab diesem Glied hat er das alte Mass
R_HALS = 0.0170                                      # Dicke des Halses am Drehpunkt = Dicke des Seils am Ansatz
SEITEN = 8
SCHLAG = 1.45                                        # Dicke der Schlag-Datei gegen die Ruhe (wie bisher)

# Im Spiel (Runde 9 von #1379, gemessen, siehe messwerte.md) haengt das Seil nicht unter dem Winkel der Datei (38 Grad) am
# Griff, sondern in Ruhe unter 63 Grad, voll geladen unter 95, und immer zur selben Seite. Der Seilansatz neigt sich darum in
# beiden Dateien schon in diese Richtung, und Glied 1 der Ruhe setzt genau in der Neigung des Halses an.
HALS_NEIGUNG = 26.0                                  # Grad gegen die Griffachse; ab etwa 30 wird W4 knapp (achsen.py)
HALS_MITTE = 0.5                                     # so weit ist der Ring unter dem Seilansatz schon geneigt (0 = gerade)
HALS_SEITE = -173.0                                  # Grad um die Griffachse (0 = +x, 90 = +y)
# Lage von Glied 1 im System des Griffs in der Ruhehaltung des Spiels (Zeilen = Bilder der Datei-Achsen x, y, z)
RUHE_IM_SPIEL = ((0.37693766, -0.9057249, 0.1938565), (0.8238153, 0.42349747, 0.3768001), (-0.42337495, 0.017671825, 0.90578216))

p = whip.load_probe()
V, G, Part, Fr = p["V"], p["G"], p["Part"], p["Fr"]


# --- Textur: der Hals bekommt ein eigenes Feld auf der Flaeche der ungenutzten Eisen-Kachel ------------------------------------

p["RECTS"].pop("iron")
p["RECTS"]["hals"] = (0, 0, 64, 24)
p["UV"].clear()
p["UV"].update(p["rects_from_pixels"](p["RECTS"], p["TEX"]))


def paint_hals(U, V_):
    """Dasselbe Geflecht wie das Seil (es laeuft am Drehpunkt weiter), an der Zwinge in Stufen dunkler (Verdeckung)."""
    a, b = (U * 6 + V_ * 3) % 1.0, (U * 6 - V_ * 3) % 1.0
    s = np.where((a < 0.5) ^ (b < 0.5), 3, 1)
    s = np.where((a < 0.10) | (b < 0.10), 0, s)
    s = s - np.where(V_ < 0.17, 2, np.where(V_ < 0.34, 1, 0))
    return p["LEATHER"][np.clip(s, 0, 3)]


# --- Form -------------------------------------------------------------------------------------------------------------------

def ring(c, t, ref, r, sides):
    """Ring wie psx.tube: Ecke 0 gegenueber ref, Ebene senkrecht zu t."""
    up = (ref - t * ref.dot(t)).normalized()
    side = up.cross(t)
    return [c + side * (r * math.sin(2 * math.pi * k / sides)) - up * (r * math.cos(2 * math.pi * k / sides))
            for k in range(sides)]


def schlauch(part, rings, vs, rect, anfang, ende):
    """Geschlossener Koerper aus Ringen mit eigenem v je Ring (0..1 im Rechteck); anfang/ende = Polpunkte der Kappen."""
    u0, v0, u1, v1 = part.rects[rect]
    n = len(rings[0])
    bmv = [[part.bm.verts.new(G(q - part.pivot)) for q in r] for r in rings]

    def uv(k, v):
        return (u0 + (u1 - u0) * k / n, v0 + (v1 - v0) * v)

    faces = []
    for i in range(len(rings) - 1):
        a, b = bmv[i], bmv[i + 1]
        for k in range(n):
            m = (k + 1) % n
            faces.append(part._face((a[k], a[m], b[m], b[k]), (uv(k, vs[i]), uv(k + 1, vs[i]), uv(k + 1, vs[i + 1]), uv(k, vs[i + 1]))))
    # Das Geflecht laeuft auf den Kappen gespiegelt weiter, sonst stuende dort ein Stern aus Streifen.
    for row, v, pv_, pol in ((bmv[0], vs[0], vs[0] + (vs[0] - vs[1]), anfang), (bmv[-1], vs[-1], vs[-1] + (vs[-1] - vs[-2]), ende)):
        pv_ = min(1.0, max(0.0, pv_))
        pv = part.bm.verts.new(G(pol - part.pivot))
        for k in range(n):
            faces.append(part._face((row[k], row[(k + 1) % n], pv), (uv(k, v), uv(k + 1, v), uv(k + 0.5, pv_))))
    p["bmesh"].ops.recalc_face_normals(part.bm, faces=faces)


def hermite(a, b, ta, tb, s):
    L = (b - a).length
    h = (2 * s ** 3 - 3 * s ** 2 + 1, s ** 3 - 2 * s ** 2 + s, -2 * s ** 3 + 3 * s ** 2, s ** 3 - s ** 2)
    d = (6 * s ** 2 - 6 * s, 3 * s ** 2 - 4 * s + 1, -6 * s ** 2 + 6 * s, 3 * s ** 2 - 2 * s)
    m0, m1 = ta * L, tb * L
    return a * h[0] + m0 * h[1] + b * h[2] + m1 * h[3], (a * d[0] + m0 * d[1] + b * d[2] + m1 * d[3]).normalized()


KUGEL = 0.96          # die Kappe bleibt knapp unter der Haut des Nachbarn


def dicke(i):
    """Dicke der Ruhe am Anfang von Glied i (0..): vom Hals aus gleichmaessig auf die alte Verjuengung zu."""
    alt = 0.0215 - 0.0150 * i / 14
    k = min(1.0, i / 6.0)
    return R_HALS * (1 - k) + min(alt * 1.05, R_HALS) * k


def wulst(i):
    if i < GLATT:
        return 0.0
    return min(1.0, (i - GLATT + 1) / max(1, VOLL - GLATT))


def glied(part, i, a, b, ta, tb, ref, f, kappe):
    """Glattes Glied von a nach b mit den Richtungen ta, tb an den Enden (gemeinsam mit den Nachbarn)."""
    r0, r1 = dicke(i) * f, dicke(i + 1) * f
    sides = SEITEN if i < 7 else 6
    w = wulst(i)
    rings, vs = [], []
    c45 = math.cos(math.radians(45))
    rings.append(ring(a - ta * (r0 * KUGEL * c45 * kappe), ta, ref, r0 * KUGEL * c45, sides))
    vs.append(0.2)
    stellen = [0.0, 0.33, 0.67, 1.0] if i < 2 and ta.angle(tb) > 0.01 else [0.0, 0.5, 1.0]
    if w > 0:
        stellen = [0.0, 0.25, 0.75, 1.0]
    for s in stellen:
        c, t = hermite(a, b, ta, tb, s)
        r = r0 + (r1 - r0) * s
        if w > 0:
            r *= 1 + (0.17 if s in (0.25, 0.75) else -0.06) * w
        rings.append(ring(c, t, ref, r, sides))
        vs.append(s)
    rings.append(ring(b + tb * (r1 * KUGEL * c45 * kappe), tb, ref, r1 * KUGEL * c45, sides))
    vs.append(0.8)
    schlauch(part, rings, vs, "grip", a - ta * (r0 * KUGEL * kappe), b + tb * (r1 * KUGEL * kappe))


def griff(part, ende, ref):
    """Griff wie bisher bis zur Zwinge; darueber der Hals. ende = Richtung des Halses am Drehpunkt."""
    fr = p["main_fr"]()
    rod = p["rod"]
    rod(part, fr, [-0.052, -0.040, 0.0, 0.12, 0.17], [0.011, 0.012, 0.0115, 0.0115, 0.0120], "wood", 8)
    rod(part, fr, [-0.044, -0.030, 0.0, 0.08, 0.125], [0.0160, 0.0150, 0.0140, 0.0135, 0.0140], "grip", 8)
    rod(part, fr, [-0.078, -0.070, -0.056, -0.044], [0.0030, 0.0120, 0.0240, 0.0150], "grip", 8)
    rod(part, fr, [0.126, 0.134, 0.152, 0.170], [0.0150, 0.0165, 0.0165, 0.0140], "silver", 8)
    a, b = V(0, 0, 0.166), V(0, 0, p["HANDLE_TOP"])
    rings, vs = [], []
    # Der Lederkopf sitzt gerade auf dem Griff (Art Bible W4, achsen.py); erst am Seilansatz stellen sich die Ringe schraeg.
    for s, r, schraeg in ((0.0, 0.0134, 0.0), (0.28, 0.0146, 0.0), (0.62, 0.0166, HALS_MITTE), (1.0, R_HALS, 1.0)):
        t = (V(0, 0, 1) * (1 - schraeg) + ende * schraeg).normalized()
        rings.append(ring(a.lerp(b, s), t, ref, r, SEITEN))
        vs.append(s)
    c45 = math.cos(math.radians(45))
    rings.append(ring(b + ende * (R_HALS * KUGEL * c45), ende, ref, R_HALS * KUGEL * c45, SEITEN))
    vs.append(0.8)
    schlauch(part, rings, vs, "hals", a - V(0, 0, 0.004), b + ende * (R_HALS * KUGEL))


def build_whip(d, rest):
    n = len(d.lens)
    if rest:
        dirs, ref = p["rest_dirs"](n, d.turn, d.drift)
        lens = [d.rest_len] * (n - 1) + [d.rest_len * 1.25]
    else:
        dirs, ref, lens = [V(0, 0, 1)] * n, V(0, 1, 0), d.lens
    # Richtung an jedem Drehpunkt: die Winkelhalbierende der beiden Nachbarn
    neigung, seite = math.radians(HALS_NEIGUNG), math.radians(HALS_SEITE)
    hals = V(math.sin(neigung) * math.cos(seite), math.sin(neigung) * math.sin(seite), math.cos(neigung))
    tang = [dirs[0]] + [(a + b).normalized() for a, b in zip(dirs[:-1], dirs[1:])]
    if rest:
        tang[0] = V(*(hals.dot(V(*zeile)) for zeile in RUHE_IM_SPIEL)).normalized()
        print("ANSATZ: Winkel Hals - Glied 1 in der Ruhe des Spiels %.1f Grad" % math.degrees(tang[0].angle(dirs[0])))
    h = Part("handle", (0, 0, 0), p["UV"])
    griff(h, hals, V(0, 1, 0))
    parts, prev, o = [h], "handle", V(0, 0, p["HANDLE_TOP"])
    f = 1.0 if rest else SCHLAG
    for i in range(n):
        fr = Fr(o, dirs[i], ref, 0.0)
        part = Part(f"seg{i + 1:02d}", fr.o, p["UV"], parent=prev)
        nach = o + fr.a * lens[i]
        if i == n - 1:
            d.seg(part, fr, i, n, lens[i], rest)
        else:
            glied(part, i, o, nach, tang[i], tang[i + 1], ref, f, 1.0 if rest else 1.4)
        parts.append(part)
        prev, o = part.name, nach
    return parts


def main():
    ziel = os.path.abspath(sys.argv[sys.argv.index("--") + 1]) if "--" in sys.argv else HERE
    os.makedirs(ziel, exist_ok=True)
    p["build_whip"] = build_whip
    maler = whip.design_b(p).painters
    maler.pop("iron")
    maler["hals"] = paint_hals
    for rest in (True, False):
        whip.export_game(p, rest, os.path.join(ziel, "whip.png"), os.path.join(ziel, whip.FILES[rest]))


if __name__ == "__main__":
    main()
