"""Probe #1841: das Wandgrab der Katakomben neu, ohne Bogen, Masswerk und dunkle Oeffnung.

Aufruf (aus dem Repository-Wurzelverzeichnis):
  blender --background --python design/proben/grafik/wandgrab-1841/wandgrab_kacheln.py -- <ausgabeordner> [a,b] [waende]
a: der Gebannte (aufrechter Steinsarg), b: der Grabstein ueber dem Sarkophag, x: verworfener Hochsarg.
n: niedrige Fassung zu a (liegender Sarg, bis 2,25 m), v: verworfener Versuch dazu (halb versunkener Sarg).
waende: Wandvarianten, z. B. a oder abcd (Vorgabe abcd). Je Entwurf entstehen <ausgabeordner>/wall_tile_<name>.glb und
.png sowie _b/_c/_d.png, gebaut wie tools/models/wall_tiles.py: Ursprung am Boden der Wandmitte, x seitlich, y oben,
z aus der Wand; die Vorderflaeche traegt die Wandkachel in Weltphase.
"""
import itertools
import math
import os
import sys
from types import SimpleNamespace

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", "..", ".."))
sys.path.insert(0, os.path.join(ROOT, "tools", "models"))
sys.dont_write_bytecode = True

import bpy  # noqa: E402
from mathutils import Matrix, Vector  # noqa: E402

import wall_tiles as WT  # noqa: E402  (bringt die Bausteine und die Palette der Wandkacheln mit)

KB, PB, PF, PM, R1 = WT.KB, WT.PB, WT.PF, WT.PM, WT.R1
PX, S, quader, werkstein, linie = WT.PX, WT.S, WT.quader, WT.werkstein, WT.linie
OBEN = 3.9375                      # Oberkante des Stuecks: 252 px, so passt die Wandflaeche liegend in einen Atlas von 256


# ====================================================================================================== Bausteine
def koerper(k, ringe, tag, daten=0, m=None, rueck=("Stein", 3), seiten=None, vorn=None):
    """Geschlossener Koerper aus Vielecken gleicher Eckenzahl uebereinander in z: ringe = [(z, [(x, y), ...]), ...] von
    hinten nach vorn. Das vorderste Vieleck und jede Schraege sind bemalt, die Rueckseite nicht. seiten: feste Farbe fuer
    das hinterste Band (spart Atlas)."""
    ab = len(k.flaechen)
    b, f = k.neu(), PF.neu(tag)
    m = m or Matrix.Identity(4)
    n = len(ringe[0][1])
    P = [[m @ Vector((x, y, z)) for x, y in r] for z, r in ringe]
    s = 0.0
    for j in range(len(ringe) - 1):
        (za, ra), (zb, rb) = ringe[j], ringe[j + 1]
        for i in range(n):
            i2 = (i + 1) % n
            breit = math.hypot(ra[i2][0] - ra[i][0], ra[i2][1] - ra[i][1])
            hoch = math.hypot(zb - za, math.hypot(rb[i][0] - ra[i][0], rb[i][1] - ra[i][1]))
            feld = PB.flach(*seiten) if seiten and j == 0 else "%sb%d_%d" % (f, j, i)
            k.flaeche(b, [P[j][i], P[j][i2], P[j + 1][i2], P[j + 1][i]], tag, feld,
                      [(0, 0), (breit, 0), (breit, hoch), (0, hoch)], daten)
        s += 1
    k.flaeche(b, P[-1], tag, PB.flach(*vorn) if vorn else f + "v", ringe[-1][1], daten)
    k.flaeche(b, P[0][::-1], tag, PB.flach(*rueck), None, daten)
    PF.lokal(k, ab, m)


def vielflach(k, P, flaechen, tag, daten=0):
    """Geschlossener Koerper aus Ecken P und Flaechen [(Eckennummern, fest)]; fest: Farbe fuer verdeckte Flaechen oder
    None. Jede bemalte Flaeche liegt unverzerrt in ihrer Ebene."""
    b, f = k.neu(), PF.neu(tag)
    P = [Vector(p) for p in P]
    for nr, (ecken, fest) in enumerate(flaechen):
        pts = [P[i] for i in ecken]
        n = (pts[1] - pts[0]).cross(pts[2] - pts[1]).normalized()
        u = Vector((0, 1, 0)).cross(n)
        u = u.normalized() if u.length > 0.05 else Vector((1, 0, 0))
        v = n.cross(u)
        k.flaeche(b, pts, tag, PB.flach(*fest) if fest else "%s_%d" % (f, nr), [(p.dot(u), p.dot(v)) for p in pts], daten)


def schrumpf(poly, d):
    """Konvexes Vieleck (gegen den Uhrzeigersinn) um d nach innen versetzt."""
    n, out = len(poly), []
    for i in range(n):
        p0, p1, p2 = (np.array(poly[(i + q) % n], float) for q in (-1, 0, 1))
        a, b = (p1 - p0) / np.linalg.norm(p1 - p0), (p2 - p1) / np.linalg.norm(p2 - p1)
        na, nb = np.array((-a[1], a[0])), np.array((-b[1], b[0]))
        h = na + nb
        out.append(tuple(p1 + h * d / max(0.2, 1 + float(na @ nb))))
    return out


def korn(t, basis, seed=60, staerke=0.8):
    return np.full(t.n, float(basis)) + staerke * (t.rauschen(8.0, seed) > 0.28) - staerke * (t.rauschen(13.0, seed + 1) > 0.4)


def zeilen(t, s, reihen, tief=3.0, hoch=0.030):
    """Eingemeisselte Schriftzeilen (keine lesbare Schrift): reihen = [(y, halbe Breite, seed)]."""
    col = np.floor((t.x + 2.0) / PX).astype(int)
    for yz, halb, seed in reihen:
        zeile = (np.abs(t.y - yz) < hoch) & (np.abs(t.x) < halb)
        zeichen = ((col * seed + col // 3) % 4 != 0) & ((col + seed) % 9 != 0)
        form = ((col % 3) != 1) | (np.abs(t.y - yz) < 0.009) | (t.y - yz > hoch * 0.55)
        s[zeile & zeichen & form] = tief


def totenkopf(k, maler, cx, cy, z0, z1, gross, tag="kopf", m=None, hell=12.6):
    """Schaedelrelief: Hirnschale und Kiefer als gewoelbter Koerper, Hoehlen, Nase und Zaehne gemalt (56 Dreiecke)."""
    umriss = [(-0.105, -0.215), (0.105, -0.215), (0.150, -0.075), (0.235, 0.035), (0.225, 0.215), (0.10, 0.325),
              (-0.10, 0.325), (-0.225, 0.215), (-0.235, 0.035), (-0.150, -0.075)]

    def ring(fx, fy, dy):
        return [(cx + x * gross * fx, cy + (y * fy + dy) * gross) for x, y in umriss]
    koerper(k, [(z0, ring(1, 1, 0)), (z0 + (z1 - z0) * 0.5, ring(0.97, 0.98, 0.002)), (z1, ring(0.82, 0.88, 0.006))], tag, m=m,
            seiten=("Stein", 9))

    def malen(t):
        x, y = (t.x - cx) / gross, (t.y - cy) / gross
        ax = np.abs(x)
        s = korn(t, hell, 70, 0.5)
        s[(y > 0.10) & (ax > 0.175)] -= 1.6                                             # Schlaefen
        s[(y < 0.02) & (ax > 0.105)] -= 3.0                                             # Wangengrube
        s[(y > 0.13) & (y < 0.155) & (ax > 0.03) & (ax < 0.16)] += 1.4                  # Brauenwulst
        auge = np.hypot((ax - 0.083) / 1.05, (y - 0.062 + ax * 0.22) / 0.90)            # aussen herabgezogen, nicht rund
        s[auge < 0.090] = 5.0
        s[auge < 0.068] = 0.0
        s[(y > -0.075) & (y < 0.010) & (ax < 0.036 * np.clip((0.010 - y) / 0.075, 0.2, 1.0)) & (ax > 0.004)] = 1.0
        zahn = (y > -0.195) & (y < -0.105) & (ax < 0.095)
        s[zahn & (np.mod(x + 0.018, 0.036) < 0.9 * PX / gross)] = 6.0
        s[(np.abs(y + 0.150) < 0.8 * PX / gross) & (ax < 0.105)] = 2.0
        t.setzen(None, "Stein", s)
    maler[tag] = malen


def kerze(k, x, z, y0, hoch, r=0.045, daten=0):
    """Erloschener Kerzenstumpf, fuenfeckig, mit Dochtstelle."""
    k.drehkoerper([(0.0, 0.0), (r * 1.2, 0.0), (r * 0.92, hoch), (0.0, hoch - 0.012)], 5, WT.lage(x, y0, z),
                  "wachs", PF.neu("kerze"), daten=daten)


def wachs(t):
    s = korn(t, 3.2, 90, 0.7)
    t.setzen(None, "Wachsleinen", s)
    t.setzen((t.ny > 0.7) & (np.abs(t.z) < 9), "Altholz", 2.0)


def beigaben_maler(maler):
    maler["wachs"] = wachs
    maler["eisen"] = PM.eisen(2.8, rost=0.3)


# ====================================================================================================== A  Der Gebannte
def hof(wand, form, weite, stufen, fuss=1.0, oben=OBEN):
    """Wandflaeche mit einem dunklen Hof (Kerzenruss und Naesse) um die Form herum: innen voll, am Rand in Flecken, vor der
    Kachelgrenze zu Ende; fuss: Anteil der Weite am Boden, damit ein schmaler Fuss auch von fern schmal bleibt. Der Stein wird nur in seiner Reihe dunkler, Fugen und Raster bleiben."""
    grund = KB.maler_wand(wand)

    def front(t):
        grund(t)
        d = linie(t.x, t.y, list(form) + [form[0]])
        rand = (weite(t) if callable(weite) else weite) + 0.07 * t.rauschen(3.0, 21) + 0.05 * t.rauschen(9.0, 22) + 0.10 * np.clip(t.y - 2.6, 0, 1)
        rand = rand * (fuss + (1 - fuss) * np.clip((t.y - 0.5) / 2.0, 0, 1))
        kraft = np.where(d < rand * 0.70, 1.0, np.where(d < rand * 0.88, 0.6, np.where(d < rand, 0.3, 0.0)))
        kraft = np.where((np.abs(t.x) > 0.95) | (t.y > oben - 0.08), 0.0, kraft)
        t.stufe = np.where(kraft > 0, np.maximum(t.stufe - np.round(stufen * kraft), 0.0), t.stufe)
    return front


KREUZ = [(-0.045, 2.50), (0.045, 2.50), (0.045, 2.90), (0.19, 2.90), (0.19, 2.99), (0.045, 2.99), (0.045, 3.18),
         (-0.045, 3.18), (-0.045, 2.99), (-0.19, 2.99), (-0.19, 2.90), (-0.045, 2.90)]
RISSE = ([(-0.06, 1.70), (0.10, 1.62), (0.16, 1.48), (0.34, 1.40), (0.40, 1.27), (0.58, 1.20)],
         [(0.16, 1.48), (0.13, 1.34), (0.20, 1.22)], [(-0.06, 1.70), (-0.17, 1.86), (-0.38, 1.93), (-0.62, 2.10)])


def gebannter(wand):
    """Aufrecht eingemauerter Steinsarg, der Deckel von innen verrutscht, zwei Eisenbaender halten ihn zu."""
    oben, D = OBEN, 0.25
    y0 = 0.5
    sarg = [(-0.28, y0), (0.28, y0), (0.72, 2.66), (0.36, 3.50), (-0.36, 3.50), (-0.72, 2.66)]
    k = KB.Kachel()
    loch = schrumpf(sarg, -0.10)
    loch = [(x, max(y, y0 - 0.02)) for x, y in loch]
    k.platte("wand", (-1.0, 0.0, 1.0, oben), [KB.Tasche(loch, D)])
    for f in k.flaechen:                                            # der Grund liegt bis auf einen Spalt hinter dem Sarg
        if f["tag"] == "grund":
            f["feld"] = PB.flach("Stein", 1)
    maler = WT.basis(k, wand)
    maler.update({"laib": WT.nischenlaib(D, 5.0, 6.0), "grund": WT.nischengrund(1.0)})
    beigaben_maler(maler)
    maler["wand"] = hof(wand, loch, 0.24, 5.0, fuss=0.45)
    kasten = schrumpf(sarg, 0.03)
    koerper(k, [(-D - 0.01, kasten), (0.05, kasten)], "kasten", vorn=("Stein", 2))
    m = Matrix.Translation((0.04, 0.03, 0.0)) @ Matrix.Translation((0, 1.9, 0)) @ Matrix.Rotation(math.radians(-3.2), 4, "Z") \
        @ Matrix.Translation((0, -1.9, 0))
    deckel = schrumpf(sarg, 0.0)
    feld = schrumpf(sarg, 0.10)
    rahmen = schrumpf(sarg, 0.16)
    koerper(k, [(0.055, deckel), (0.115, deckel), (0.17, feld)], "deckel", m=m)
    maler["kasten"] = lambda t: t.setzen(None, "Stein", korn(t, 7.0, 40))

    maler["deckel"] = deckelmaler(rahmen, RISSE, (1.22, 2.36))
    koerper(k, [(0.16, KREUZ), (0.21, KREUZ)], "kreuz", m=m, seiten=("Stein", 7))
    maler["kreuz"] = lambda t: t.setzen(None, "Stein", korn(t, 13.0, 77, 0.6))
    # Pfahl, durch den Deckel getrieben: vierkantig, das Ende vom Hammer aufgefasert
    p0, p1 = Vector((-0.06, 1.70, 0.14)), Vector((-0.01, 1.79, 0.235))
    k.rohr([p0, p0.lerp(p1, 0.86), p1], [0.055, 0.064, 0.080], 6, "holz", PF.neu("pfahl"))
    maler["holz"] = PM.holz(4.6)
    for i, y in enumerate((1.22, 2.36)):
        for s in (-1, 1):
            x0, x1 = sorted((s * 0.83, s * 0.95))
            quader(k, x0, x1, y - 0.11, y + 0.11, -0.02, 0.05, "eisen", daten=i)       # Wandplatte
        # Band: flacher Buegel ueber den Deckel, als ein Koerper
        b0 = 0.50 if y < 2 else 0.72
        zug = [(-0.90, 0.03), (-b0, 0.20), (b0 + 0.02, 0.20), (0.90, 0.03)]
        buegel(k, zug, y - 0.055, y + 0.055, 0.035, "eisen", daten=i)
    # Stufe mit Grabbeigaben
    quader(k, -0.94, 0.94, 0.0, 0.30, -0.02, 0.29, "werk")
    quader(k, -0.80, 0.80, 0.30, y0, -0.02, 0.23, "werk")
    PF.kleinschaedel(k, WT.lage(-0.60, y0, 0.11, gier=22), massstab=1.0)
    kerze(k, 0.56, 0.15, y0, 0.17)
    kerze(k, 0.69, 0.10, y0, 0.10, daten=1)
    return k, maler, "tomb_banned", oben


def deckelmaler(rahmen, risse, baender, hell=12.4, kante=2.0):
    """Sargdeckel mit Rahmenlinie, Spruengen und Rostfahnen unter den Baendern. kante: darunter Lichtkante an der Linie."""
    def malen(t):
        s = korn(t, hell, 50)
        vorn = t.nz > 0.95
        s[~vorn] += 1.2
        d = linie(t.x, t.y, rahmen + rahmen[:1])
        s[vorn & (d < 1.3 * PX)] = 5.0                                    # eingehauene Rahmenlinie, unten rechts mit Lichtkante
        s[vorn & (d >= 1.3 * PX) & (d < 2.4 * PX) & (t.y < kante)] += 1.2
        for zug in risse:
            d = linie(t.x, t.y, zug)
            s[vorn & (d < 0.8 * PX)] = 2.0
            s[vorn & (d >= 0.8 * PX) & (d < 1.8 * PX)] += 1.0
        for y in baender:                                                 # Rostfahnen
            spalte = PM.zufall(np.floor((t.x + 2) / (2 * PX)) + y * 7)
            fahne = vorn & (t.y < y - 0.05) & (t.y > y - 0.05 - 0.42 * np.clip(spalte - 0.45, 0, 1))
            s[fahne] -= 2.4
        t.setzen(None, "Stein", s)
    return malen


def buegel(k, zug, y0, y1, dick, tag, daten=0):
    """Flacheisen entlang eines Zuges [(x, z)], Hoehe y0..y1, Staerke dick nach aussen."""
    b, f = k.neu(), PF.neu(tag)
    n = len(zug)
    aussen = []
    for i, (x, z) in enumerate(zug):
        p, q = np.array(zug[max(0, i - 1)]), np.array(zug[min(n - 1, i + 1)])
        d = (q - p) / np.linalg.norm(q - p)
        nn = np.array((-d[1], d[0]))
        aussen.append((x + nn[0] * dick * 1.1, z + nn[1] * dick * 1.1))
    s = 0.0
    for i in range(n - 1):
        (xa, za), (xb, zb), (ua, wa), (ub, wb) = zug[i], zug[i + 1], aussen[i], aussen[i + 1]
        L = math.hypot(xb - xa, zb - za)
        uv = [(s, y0), (s + L, y0), (s + L, y1), (s, y1)]
        k.flaeche(b, [(ua, y0, wa), (ub, y0, wb), (ub, y1, wb), (ua, y1, wa)], tag, f + "a", uv, daten)
        k.flaeche(b, [(xb, y0, zb), (xa, y0, za), (xa, y1, za), (xb, y1, zb)], tag, PB.flach("Rusteisen", 1), None, daten)
        k.flaeche(b, [(xa, y1, za), (xb, y1, zb), (ub, y1, wb), (ua, y1, wa)][::-1], tag, PB.flach("Rusteisen", 4), None, daten)
        k.flaeche(b, [(xa, y0, za), (xb, y0, zb), (ub, y0, wb), (ua, y0, wa)], tag, PB.flach("Rusteisen", 0), None, daten)
        s += L
    for i in (0, -1):
        (xa, za), (ua, wa) = zug[i], aussen[i]
        k.flaeche(b, [(xa, y0, za), (ua, y0, wa), (ua, y1, wa), (xa, y1, za)], tag, PB.flach("Rusteisen", 2), None, daten)


# ====================================================================================================== N  niedrige Fassung zu A (V: Versuch dazu)
NIEDRIG = 2.25                     # Oberkante der niedrigen Stuecke, wie tomb_low


def drehen(k, ab, m):
    """Dreht die Flaechen ab Index ab; bemalt werden sie, als stuenden sie noch gerade."""
    PF.lokal(k, ab, Matrix.Identity(4))
    for f in k.flaechen[ab:]:
        f["pts"] = [m @ p for p in f["pts"]]


def um(x, y, grad, dx=0.0, dy=0.0):
    return Matrix.Translation((x + dx, y + dy, 0)) @ Matrix.Rotation(math.radians(grad), 4, "Z") @ Matrix.Translation((-x, -y, 0))


def sarggrund(wand, loch, D, **hofwerte):
    """Wandfeld mit sargfoermiger Tasche fuer die niedrigen Stuecke: (Kachel, Maler)."""
    k = KB.Kachel()
    k.platte("wand", (-1.0, 0.0, 1.0, NIEDRIG), [KB.Tasche(loch, D)])
    for f in k.flaechen:
        if f["tag"] == "grund":
            f["feld"] = PB.flach("Stein", 1)
    maler = WT.basis(k, wand)
    maler.update({"laib": WT.nischenlaib(D, 5.0, 6.0), "grund": WT.nischengrund(1.0)})
    beigaben_maler(maler)
    maler["wand"] = hof(wand, loch, oben=NIEDRIG, **hofwerte)
    maler["kasten"] = lambda t: t.setzen(None, "Stein", korn(t, 7.0, 40))
    maler["kreuz"] = lambda t: t.setzen(None, "Stein", korn(t, 13.6, 77, 0.6))
    return k, maler


def versunkener(wand):
    """Der Sarg aus A in voller Groesse, halb durch die Stufe in den Boden gesunken; das obere Band ist gerissen."""
    D = 0.25
    sarg = [(-0.42, 0.08), (0.42, 0.08), (0.72, 1.20), (0.36, 1.99), (-0.36, 1.99), (-0.72, 1.20)]
    loch = [(x, max(y, 0.0625)) for x, y in schrumpf(sarg, -0.12)]
    k, maler = sarggrund(wand, loch, D, weite=0.22, stufen=6.0, fuss=0.8)
    kasten = schrumpf(sarg, 0.03)
    koerper(k, [(-D - 0.01, kasten), (0.05, kasten)], "kasten", vorn=("Stein", 2))
    m = um(0, 0.5, -5.5, 0.03, 0.01)
    koerper(k, [(0.055, sarg), (0.115, sarg), (0.17, schrumpf(sarg, 0.10))], "deckel", m=m)
    risse = ([(0.42, 1.86), (0.30, 1.74), (0.33, 1.58), (0.22, 1.47), (0.24, 1.33)], [(0.33, 1.58), (0.47, 1.50), (0.62, 1.52)])
    maler["deckel"] = deckelmaler(schrumpf(sarg, 0.16), risse, (0.50, 0.94), hell=13.2, kante=0.9)
    kreuz = [(x, y - 1.46) for x, y in KREUZ]
    koerper(k, [(0.16, kreuz), (0.21, kreuz)], "kreuz", m=m, seiten=("Stein", 7))
    for i, y in enumerate((0.50, 0.94)):
        for s in (-1, 1):
            x0, x1 = sorted((s * 0.83, s * 0.95))
            quader(k, x0, x1, y - 0.11, y + 0.11, -0.02, 0.05, "eisen", daten=i)
    buegel(k, [(-0.90, 0.03), (-0.58, 0.20), (0.62, 0.20), (0.90, 0.03)], 0.445, 0.555, 0.035, "eisen")
    ab = len(k.flaechen)
    buegel(k, [(-0.90, 0.03), (-0.70, 0.20), (-0.44, 0.245)], 0.885, 0.995, 0.035, "eisen", daten=1)
    drehen(k, ab, um(-0.90, 0.94, 7))
    ab = len(k.flaechen)
    buegel(k, [(0.50, 0.25), (0.72, 0.20), (0.90, 0.03)], 0.885, 0.995, 0.035, "eisen", daten=1)
    drehen(k, ab, um(0.90, 0.94, 24))
    # die Stufe aus A, in der Mitte durchgebrochen
    koerper(k, [(-0.02, STUFE_L), (0.29, STUFE_L)], "werk")
    koerper(k, [(-0.02, STUFE_R), (0.29, STUFE_R)], "werk")
    WT.brocken(k, (-0.12, 0.08, 0.20), (0.26, 0.16, 0.14), 5, "werk", drehung=(20, 0, 8))
    WT.brocken(k, (0.17, 0.06, 0.21), (0.18, 0.12, 0.12), 8, "werk", drehung=(-30, 0, 0))
    PF.kleinschaedel(k, WT.lage(-0.74, 0.285, 0.17, gier=22), massstab=1.0)
    kerze(k, 0.74, 0.17, 0.27, 0.17)
    return k, maler, "tomb_sunken", NIEDRIG


STUFE_L = [(-0.94, 0.0), (-0.24, 0.0), (-0.31, 0.10), (-0.27, 0.17), (-0.94, 0.30)]
STUFE_R = [(0.30, 0.0), (0.94, 0.0), (0.94, 0.30), (0.36, 0.20), (0.40, 0.11)]


def liegender(wand):
    """Der Sarg quer in der Wand wie in einem Schiebegrab, der Deckel zum Raum, zwei senkrechte Eisenbaender."""
    D, my = 0.25, 1.26
    sarg = [(-0.17, -0.84), (0.17, -0.84), (0.56, 0.40), (0.25, 0.84), (-0.25, 0.84), (-0.56, 0.40)]
    quer = Matrix.Translation((0, my, 0)) @ Matrix.Rotation(math.radians(90), 4, "Z")
    loch = [tuple((quer @ Vector((x, y, 0)))[:2]) for x, y in schrumpf(sarg, -0.10)]

    def weite(t):
        """Der Hof wird zum Fussende schmal und laeuft vor der Kachelgrenze aus, sonst wird der Sarg von fern ein Oval."""
        return 0.21 - 0.15 * np.clip((t.x + 0.25) / 0.6, 0, 1) - 0.13 * np.clip((np.abs(t.x) - 0.68) / 0.2, 0, 1)
    k, maler = sarggrund(wand, loch, D, weite=weite, stufen=6.0)
    kasten = schrumpf(sarg, 0.03)
    koerper(k, [(-D - 0.01, kasten), (0.05, kasten)], "kasten", vorn=("Stein", 2), m=quer)
    m = Matrix.Translation((0.0, 0.03, 0)) @ quer @ Matrix.Rotation(math.radians(-3.0), 4, "Z")
    koerper(k, [(0.055, sarg), (0.115, sarg), (0.17, schrumpf(sarg, 0.09))], "deckel", m=m)
    grund = deckelmaler(schrumpf(sarg, 0.11), ([(0.52, 0.52), (0.36, 0.44), (0.30, 0.52), (0.16, 0.46)],), (), hell=13.2, kante=-9)

    def deckel(t):
        """Deckel wie bei A, dazu die Inschrift zwischen den Baendern, waagerecht im Raum."""
        grund(t)
        s = t.stufe.copy()
        zeilen(SimpleNamespace(x=-(t.y + 0.185), y=t.x), s, [(0.11, 0.19, 3), (0.0, 0.215, 5), (-0.11, 0.18, 9)], 3.0, 0.034)
        t.stufe = np.where(t.nz > 0.95, s, t.stufe)
    maler["deckel"] = deckel
    kreuz = [(x, (y - 2.84) * 0.82 + 0.45) for x, y in KREUZ]
    koerper(k, [(0.16, kreuz), (0.21, kreuz)], "kreuz", m=m, seiten=("Stein", 7))
    for i, (y, b0) in enumerate(((-0.52, 0.28), (0.12, 0.50))):
        ab = len(k.flaechen)
        for s in (-1, 1):
            x0, x1 = sorted((s * 0.66, s * 0.78))
            quader(k, x0, x1, y - 0.11, y + 0.11, -0.02, 0.05, "eisen", daten=i)
        buegel(k, [(-0.73, 0.03), (-b0, 0.20), (b0, 0.20), (0.73, 0.03)], y - 0.055, y + 0.055, 0.035, "eisen", daten=i)
        drehen(k, ab, quer)
    quader(k, -0.94, 0.94, 0.0, 0.30, -0.02, 0.29, "werk")
    quader(k, -0.80, 0.80, 0.30, 0.42, -0.02, 0.23, "werk")
    PF.kleinschaedel(k, WT.lage(-0.62, 0.42, 0.11, gier=22), massstab=1.0)
    kerze(k, 0.56, 0.13, 0.42, 0.15)
    kerze(k, 0.69, 0.10, 0.42, 0.09, daten=1)
    return k, maler, "tomb_lying", NIEDRIG


# ====================================================================================================== X  Der Hochsarg (verworfen: las sich als Truhe auf einem Regal)
def hochsarg(wand):
    """Steinsarg mit Dachdeckel auf zwei Konsolen hoch an der Wand, darunter die Schrifttafel."""
    oben = OBEN
    k = KB.Kachel()
    k.platte("wand", (-1.0, 0.0, 1.0, oben), [])
    maler = WT.basis(k, wand)
    beigaben_maler(maler)
    for s in (-1, 1):
        PF.strang(k, [(-0.02, 1.20), (0.10, 1.20), (0.17, 1.45), (0.42, 1.98), (0.42, 2.12), (-0.02, 2.12)],
                  s * 0.60 - 0.13, s * 0.60 + 0.13, "konsole", "konsole", daten=(s + 1) // 2)
    quader(k, -0.94, 0.94, 2.12, 2.22, -0.02, 0.50, "sims")
    # Ecken 0-3 unten, 4-7 oben, jeweils links hinten, links vorn, rechts vorn, rechts hinten. Kopfende links, hoeher.
    def kiste(xa, xb, y0a, y0b, za, xc, xd, y1a, y1b, zb, tag):
        vielflach(k, [(xa, y0a, -0.02), (xa, y0a, za), (xb, y0b, za), (xb, y0b, -0.02),
                      (xc, y1a, -0.02), (xc, y1a, zb), (xd, y1b, zb), (xd, y1b, -0.02)],
                  [((1, 2, 6, 5), None), ((0, 1, 5, 4), None), ((2, 3, 7, 6), None), ((4, 5, 6, 7), None),
                   ((3, 2, 1, 0), ("Stein", 5)), ((3, 0, 4, 7), ("Stein", 3))], tag)
    kiste(-0.78, 0.74, 2.22, 2.22, 0.36, -0.88, 0.80, 3.02, 2.88, 0.44, "sarg")
    kiste(-0.95, 0.87, 3.02, 2.88, 0.50, -0.95, 0.87, 3.12, 2.98, 0.50, "dach")
    kiste(-0.95, 0.87, 3.12, 2.98, 0.50, -0.70, 0.66, 3.50, 3.34, 0.10, "dach")
    maler["konsole"] = lambda t: t.setzen(None, "Stein", korn(t, 9.4, 40) - 1.5 * (t.y < 1.5))
    maler["sims"] = werkstein(11.6, 0)

    def sarg(t):
        s = korn(t, 10.8, 52)
        t.setzen(None, "Stein", s)
    maler["sarg"] = sarg
    maler["dach"] = lambda t: t.setzen(None, "Stein", korn(t, 12.0, 54))
    totenkopf(k, maler, -0.02, 2.60, 0.36, 0.52, 1.0)
    tafel = [(-0.36, 0.62), (0.36, 0.62), (0.36, 1.70), (0.20, 1.90), (-0.20, 1.90), (-0.36, 1.70)]
    koerper(k, [(-0.02, tafel), (0.05, tafel), (0.08, schrumpf(tafel, 0.05))], "tafel", seiten=("Stein", 6))

    def tafelmaler(t):
        s = korn(t, 11.4, 58)
        zeilen(t, s, [(1.62, 0.17, 3), (1.48, 0.25, 5), (1.34, 0.22, 9), (1.20, 0.25, 7), (1.06, 0.18, 5), (0.92, 0.10, 3)])
        t.setzen(None, "Stein", s)
    maler["tafel"] = tafelmaler
    return k, maler, "tomb_hanging", oben


# ====================================================================================================== B  Der Grabstein
def steinkiste(k, maler):
    """Sarkophag am Boden: Sockel, Kasten mit Schrift, dachfoermiger Deckel, der um eine Handbreit verschoben ist."""
    quader(k, -0.94, 0.94, 0.0, 0.14, -0.02, 0.29, "werk")

    def kiste(xa, xb, y0, za, xc, xd, y1, zb, tag, vx=0.0):
        vielflach(k, [(xa, y0, -0.02), (xa + vx, y0, za), (xb + vx, y0, za), (xb, y0, -0.02),
                      (xc, y1, -0.02), (xc + vx, y1, zb), (xd + vx, y1, zb), (xd, y1, -0.02)],
                  [((1, 2, 6, 5), None), ((0, 1, 5, 4), None), ((2, 3, 7, 6), None), ((4, 5, 6, 7), None),
                   ((3, 2, 1, 0), ("Stein", 5)), ((3, 0, 4, 7), ("Stein", 3))], tag)
    kiste(-0.80, 0.80, 0.14, 0.19, -0.86, 0.86, 0.72, 0.23, "kiste")
    kiste(-0.93, 0.89, 0.72, 0.29, -0.93, 0.89, 0.82, 0.29, "dach", 0.04)
    kiste(-0.93, 0.89, 0.82, 0.29, -0.70, 0.68, 1.12, 0.12, "dach", 0.04)

    def kistenmaler(t):
        s = korn(t, 9.2, 40)
        vorn = t.nz > 0.8
        rand = vorn & ((t.y > 0.655) | (t.y < 0.20) | (np.abs(t.x) > 0.74))
        s[rand] += 1.8
        zeilen(t, s, [(0.53, 0.62, 3), (0.43, 0.66, 5), (0.33, 0.52, 9)], 3.0, 0.030)
        t.setzen(None, "Stein", s)
    maler["kiste"] = kistenmaler
    maler["dach"] = lambda t: t.setzen(None, "Stein", korn(t, 11.6, 54) - 1.0 * (np.abs(t.y - 0.835) < PX))


def grabstein(wand):
    """Grosser Grabstein mit Schulterbogen hinter dem Sarkophag."""
    k = KB.Kachel()
    k.platte("wand", (-1.0, 0.0, 1.0, OBEN), [])
    maler = WT.basis(k, wand)
    beigaben_maler(maler)
    rund = [(0.44 * math.cos(w), 2.86 + 0.60 * math.sin(w)) for w in np.linspace(0, math.pi, 7)]
    # rechte Schulter abgebrochen: die Bruchkante nimmt dem Umriss die Spiegelgleichheit eines Fensters
    stein = [(-0.58, 0.95), (0.58, 0.95), (0.60, 2.34), (0.50, 2.42), (0.47, 2.60)] + rund + [(-0.62, 2.72)]
    innen = [(x * 0.90, y - 0.06 if y > 1 else y) for x, y in stein]
    m = Matrix.Translation((0, 0.95, 0)) @ Matrix.Rotation(math.radians(2.0), 4, "Z") @ Matrix.Translation((0, -0.95, 0))
    maler["wand"] = hof(wand, stein, 0.33, 5.0)
    koerper(k, [(-0.02, stein), (0.11, stein), (0.16, innen)], "stein", m=m)

    def steinmaler(t):
        s = korn(t, 12.4, 50)
        s[t.nz < 0.95] += 1.0
        zeilen(t, s, [(2.26, 0.26, 3), (2.10, 0.40, 5), (1.94, 0.36, 9), (1.78, 0.42, 7), (1.62, 0.28, 5)], 3.0, 0.045)
        s -= 2.6 * np.clip((1.52 + 0.10 * t.rauschen(3.0, 81) - t.y) / 0.50, 0, 1)            # Naesse steigt vom Fuss auf
        s[(t.nz > 0.95) & (np.abs(t.y - 1.44) < 0.6 * PX) & (np.abs(t.x) < 0.42)] -= 1.6       # Trennlinie unter der Schrift
        for zug in ([(0.56, 2.38), (0.49, 2.24), (0.52, 2.08), (0.46, 1.96), (0.49, 1.80)], [(-0.62, 1.52), (-0.48, 1.46), (-0.40, 1.34), (-0.22, 1.30)]):
            d = linie(t.x, t.y, zug)
            s[d < 0.8 * PX] = 2.0
        t.setzen(None, "Stein", s)
    maler["stein"] = steinmaler
    totenkopf(k, maler, 0.0, 2.80, 0.15, 0.285, 1.25, m=m)
    steinkiste(k, maler)
    for i, (x, hoch) in enumerate(((-0.76, 0.12), (0.60, 0.20), (0.73, 0.13))):
        kerze(k, x, 0.238, 0.14, hoch, 0.040, daten=i)
    return k, maler, "tomb_stone", OBEN


ENTWUERFE = {"a": gebannter, "b": grabstein, "n": liegender, "v": versunkener, "x": hochsarg}


def palette():
    """Palette der Wandkacheln; die seltenen Endstufen der Akzente fallen auf ihre Nachbarn, damit ein Atlas mit Stein,
    Eisen, Holz und Wachs unter 32 Farben bleibt."""
    pal = {name: [list(c) for c in reihe] for name, reihe in WT.BEIWERK.items()}
    for name, unten, oben in (("Rusteisen", 1, 4), ("Altholz", 1, 4), ("Wachsleinen", 0, 4)):
        pal[name] = [pal[name][min(max(i, unten), oben)] for i in range(len(pal[name]))]
    return dict(pal, Stein=[list(c) for c in WT.stein_row()])


def modul(fassung, waende, ordner):
    pal = palette()
    erst = None
    for v in waende:
        bpy.ops.wm.read_factory_settings(use_empty=True)
        PF._nummer = itertools.count()
        k, maler, name, _ = ENTWUERFE[fassung](KB.wandkachel(os.path.join(WT.TEXTURES, WT.WALL_FILES[v]), pal["Stein"]))
        name = "wall_tile_" + name
        if v == "a":
            z = KB.bauen(k, name, pal, maler, ordner)
            erst = k.uv
            print("KACHEL", name, "tris", z["dreiecke"], "atlas", z["atlas"], "farben", z["farben"], "min", z["min"], "max", z["max"])
        else:
            assert KB.anstrich(k, name + "_" + v, pal, maler, ordner) == erst, "Atlas liegt je Wand anders"


def main():
    args = sys.argv[sys.argv.index("--") + 1:]
    for f in (args[1].split(",") if len(args) > 1 else ["a", "b", "n"]):
        modul(f, args[2] if len(args) > 2 else "abcd", os.path.abspath(args[0]))


if __name__ == "__main__":
    main()
