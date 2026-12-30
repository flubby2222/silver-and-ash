"""Probe #1810: die Wandkachel "Wasserspeier" neu, drei Fassungen an derselben Stelle (Wandfeld 2 m, y 3,0 bis 5,5 m).

  a  Quellspeier: ein hockender Wasserspeier im Profil auf einem Sims, speit Quellwasser in ein Ueberlaufbecken
  b  Betende:     eine Grabfigur mit tiefer Kapuze, gefalteten Haenden und Kreuzschnur auf einem Kragstein
  c  Grabplatte:  Totenschaedel zwischen zwei Schwingen ueber einer Schrifttafel

Aufruf (aus dem Repository-Wurzelverzeichnis):
  blender --background --python design/proben/grafik/wasserspeier-1810/speier_kacheln.py -- <ausgabeordner> [--nur a,b,c]

Je Fassung nach <ausgabeordner>/<a|b|c>/: wall_tile_gargoyle.glb, wall_tile_gargoyle.png und _b/_c/_d.png, dieselben
Namen wie im Spiel, damit sich der Stand zum Ansehen einfach tauschen laesst. Geaendert wird im Repository nichts.
"""
import itertools
import json
import math
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.dirname(HERE))))
sys.path.insert(0, os.path.join(ROOT, "tools", "models"))
sys.dont_write_bytecode = True

import bpy  # noqa: E402
from mathutils import Matrix, Vector  # noqa: E402

import kachel_bausteine as KB  # noqa: E402
import prop_bausteine as PB  # noqa: E402
import prop_formen as PF  # noqa: E402
import prop_maler as PM  # noqa: E402
import wall_tiles as WT  # noqa: E402
import wall_tile_shapes as R1  # noqa: E402

PX = 1 / 64.0
S = 1 / 16.0
nischenlaib, nischengrund, bogen, linie = R1.nischenlaib, R1.nischengrund, R1.bogen, R1.linienabstand


def palette():
    with open(os.path.join(ROOT, "assets", "palette", "hauptpalette.json"), encoding="utf-8") as f:
        d = json.load(f)
    pal = dict(WT.BEIWERK)
    for gruppe in ("grund", "akzent"):
        for reihe in d[gruppe]:
            if reihe["name"] in ("Stoff",):
                pal[reihe["name"]] = reihe["farben"]
    pal["Stein"] = [list(c) for c in WT.stein_row()]
    return pal


# ====================================================================================================== Formteile
def achsring(c, achse, rx, ry, seg, start=90.0):
    """Ring um eine beliebige Achse: rx seitlich (x), ry quer dazu (nach oben)."""
    c, t = Vector(c), Vector(achse).normalized()
    seite = Vector((1, 0, 0))
    seite = (seite - t * seite.dot(t)).normalized()
    hoch = t.cross(seite)
    if hoch.y < 0:
        hoch = -hoch
    return [tuple(c + seite * (rx * math.cos(a)) + hoch * (ry * math.sin(a)))
            for a in (math.radians(start + 360.0 * i / seg) for i in range(seg))]


def bogenband(k, pfad_innen, pfad_aussen, z0, z1, tag):
    """Geschlossener Bogenlauf zwischen zwei Linienzuegen gleicher Laenge (8 Dreiecke je Abschnitt)."""
    koerper = k.neu()
    n = len(pfad_innen)
    s = 0.0
    for i in range(n - 1):
        i0, i1, a0, a1 = pfad_innen[i], pfad_innen[i + 1], pfad_aussen[i], pfad_aussen[i + 1]
        ds = math.dist(i0, i1)
        br = math.dist(i0, a0)

        def p(q, z):
            return (q[0], q[1], z)

        k.flaeche(koerper, [p(i0, z1), p(a0, z1), p(a1, z1), p(i1, z1)], tag, "bbv%d" % i,
                  [(s, 0), (s, br), (s + ds, br), (s + ds, 0)], i)
        k.flaeche(koerper, [p(i0, z0), p(i1, z0), p(i1, z1), p(i0, z1)], tag, "bbi%d" % i,
                  [(s, 0), (s + ds, 0), (s + ds, z1 - z0), (s, z1 - z0)], i)
        k.flaeche(koerper, [p(a0, z1), p(a0, z0), p(a1, z0), p(a1, z1)], tag, "bba%d" % i,
                  [(s, 0), (s, z1 - z0), (s + ds, z1 - z0), (s + ds, 0)], i)
        k.flaeche(koerper, [p(i1, z0), p(i0, z0), p(a0, z0), p(a1, z0)], tag, PB.flach("Stein", 3))
        s += ds
    for i, rund in ((0, False), (n - 1, True)):
        q = [(*pfad_innen[i], z0), (*pfad_innen[i], z1), (*pfad_aussen[i], z1), (*pfad_aussen[i], z0)]
        k.flaeche(koerper, q[::-1] if rund else q, tag, PB.flach("Stein", 5))


def bewegen(k, ab, m):
    """Alle Flaechen ab `ab` mit m an ihren Platz; gemalt wird in den alten Koordinaten."""
    for f in k.flaechen[ab:]:
        f["mal"] = [p.copy() for p in f.get("mal", f["pts"])]
        f["pts"] = [m @ p for p in f["pts"]]


def nische(k, maler, a, sohle, ys, c, n, D, dunkel=0.8):
    k.platte("wand", (-1.0, 3.0, 1.0, 5.5), [KB.Tasche(WT.spitznische(0.0, a, sohle, ys, c, n), D)])
    maler.update({"laib": nischenlaib(D, 6.6, 8.4), "grund": nischengrund(dunkel)})


def stein_figur(basis, korn=0.8, seed=30):
    """Gehauener heller Stein: zwei Fleckengroessen, Oberseiten hell, Unterseiten dunkel."""
    def maler(t):
        s = np.full(t.n, float(basis))
        s += korn * (t.rauschen(9.0, seed) > 0.25) - 1.1 * (t.rauschen(14.0, seed + 1) > 0.4)
        s += 0.8 * (t.ny > 0.55) - 1.6 * (t.ny < -0.45)
        t.setzen(None, "Stein", s)
    return maler


# ====================================================================================================== a Quellspeier
def keilbogen_front(wand, a, sohle, ys, c, n, br=0.135, nass=None):
    """Wandmaler: eingemeisselter Bogen aus hellen Keilsteinen um die Nische (flach, kostet keine Dreiecke).
    nass: (x, y_oben) = feuchte Fahne mit Kalkraendern unter einem Ueberlauf."""
    grund = KB.maler_wand(wand)
    rand = [(a, sohle)] + bogen(a, ys, c, n) + [(-a, sohle)]
    aussen = [(a + br, sohle)] + bogen(a + br, ys, c, n) + [(-a - br, sohle)]

    def front(t):
        grund(t)
        d = linie(t.x, t.y, rand)
        ring = (d < br - 0.005) & (t.y > sohle - 0.001)
        stufe = np.full(t.n, 11.4) + 0.8 * (t.rauschen(8.0, 61) > 0.25) - 0.9 * (t.rauschen(13.0, 62) > 0.4)
        stufe[d < 2.0 * PX] += 1.6
        fugen = d > br - 0.022
        for p, q in zip(rand, aussen):
            fugen |= linie(t.x, t.y, [p, q]) < 0.9 * PX
        for yq in np.arange(sohle + 0.45, ys, 0.45):
            fugen |= np.abs(t.y - yq) < 0.9 * PX
        stufe[fugen] = 5.0
        t.setzen(ring, "Stein", stufe)
        if nass is not None:
            x0, y1 = nass
            breite = 0.11 + 0.04 * t.rauschen(10.0, 63, streck=(1.0, 5.0, 1.0))
            dx = np.abs(t.x - x0)
            unten = t.y < y1
            t.setzen(unten & (dx < breite), "Stein", 4.6)
            t.setzen(unten & (dx >= breite) & (dx < breite + 0.028), "Stein", 13.0)

    return front


def quellspeier(wand):
    """Wasserspeier im Profil auf einem Sims: Kopf ragt ueber das Simsende hinaus und speit in ein Becken darunter.
    Im Profil steht der ganze Umriss (Schnauze, Horn, Brust, Vorderbein, Schenkel, Schwinge, Schwanz) vor dem Dunkel."""
    D, a, sohle, ys, c = 0.375, 0.75, 3.125, 4.5, 0.25
    k = KB.Kachel()
    maler = WT.basis(k, wand)
    nische(k, maler, a, sohle, ys, c, 2, D, dunkel=0.6)
    bx = -0.50                                                        # Mitte von Becken und Strahl
    maler["wand"] = keilbogen_front(wand, a, sohle, ys, c, 2, nass=(bx, sohle + 0.02))
    quer = Matrix(((0, 0, 1, 0), (0, 1, 0, 0), (1, 0, 0, 0), (0, 0, 0, 1)))          # Profil (z, y), Dicke in x

    # Sims rechts vom Becken: Platte auf einem Kragstein
    top = 3.76
    WT.quader(k, -0.30, a, top - 0.065, top, -D, 0.005, "sims")
    # breiter, nach unten verjuengter Kragstein (ein duenner Keil las sich als Tischbein)
    k.prisma([(0.06, top - 0.30), (0.38, top - 0.30), (0.64, top - 0.065), (-0.20, top - 0.065)], 0.18,
             Matrix.Translation((0, 0, -D + 0.09)), "sims", PF.neu("krag"), seiten=("Stein", 6), rueck=("Stein", 6))
    maler["sims"] = R1.werkstein(10.0, 0)

    # ---------------- das Tier, in eigenen Koordinaten: Blick nach +z, +x zum Betrachter; danach um 90 Grad gedreht
    ab = len(k.flaechen)
    k.rohr([(0, 0.19, -0.27), (0, 0.38, -0.12), (0, 0.48, 0.09), (0, 0.67, 0.25)], [0.150, 0.170, 0.225, 0.110], 5,
           "leib", PF.neu("leib"))
    kopf_ab = len(k.flaechen)
    PF.loft(k, [achsring((0, 0.70, 0.22), (0, 0, 1), 0.095, 0.095, 5),
                achsring((0, 0.71, 0.33), (0, -0.15, 1), 0.135, 0.125, 5),
                achsring((0, 0.665, 0.45), (0, -0.2, 1), 0.085, 0.072, 5),
                achsring((0, 0.645, 0.62), (0, -0.1, 1), 0.058, 0.046, 5)], "kopf", "kopf")
    PF.loft(k, [achsring((0, 0.610, 0.28), (0, -0.25, 1), 0.085, 0.040, 4, 45),
                achsring((0, 0.552, 0.42), (0, -0.2, 1), 0.072, 0.034, 4, 45),
                achsring((0, 0.545, 0.55), (0, 0, 1), 0.048, 0.024, 4, 45)], "kiefer", "kiefer")
    gross = Matrix.Translation((0, 0.70, 0.24)) @ Matrix.Scale(1.22, 4) @ Matrix.Translation((0, -0.70, -0.24))
    bewegen(k, kopf_ab, gross)
    for s in (-1, 1):
        nah = "nah" if s > 0 else "fern"
        # Horn nach hinten oben geschwungen, die beiden leicht versetzt
        k.rohr([(s * 0.085, 0.78, 0.31), (s * 0.135, 0.93, 0.25 - 0.03 * (s < 0)), (s * 0.150, 0.98, 0.07 - 0.04 * (s < 0))],
               [0.048, 0.030, 0.004], 3, "horn", PF.neu("horn"))
        # Hinterbein: dicker Schenkel, Knie vorn oben, Fuss auf dem Sims
        k.rohr([(s * 0.10, 0.25, -0.25), (s * 0.185, 0.36, -0.01), (s * 0.165, 0.05, -0.12)], [0.185, 0.105, 0.058], 4,
               "bein_" + nah, PF.neu("bein"))
        if s > 0:                                                    # den fernen Hinterfuss verdeckt der nahe
            k.prisma([(-0.20, 0.0), (0.04, 0.0), (-0.14, 0.10)], 0.12, Matrix.Translation((s * 0.165, 0, 0)) @ quer,
                     "klaue", PF.neu("fuss"), seiten=("Stein", 12), rueck=("Stein", 8))
        # Vorderbein: gerade Stuetze von der Brust zur Simskante, dahinter das Dunkel
        v = 0.0 if s > 0 else 0.07
        k.rohr([(s * 0.165, 0.50, 0.11), (s * 0.125, 0.06, 0.20 + v)], [0.115, 0.064], 4, "bein_" + nah, PF.neu("arm"))
        k.prisma([(0.15 + v, 0.0), (0.35 + v, 0.0), (0.17 + v, 0.11)], 0.12,
                 Matrix.Translation((s * 0.115, 0, 0)) @ quer, "klaue", PF.neu("pranke"), seiten=("Stein", 12),
                 rueck=("Stein", 8))
    # Schwingen: (z, y) hochgestellt ueber dem Ruecken, die ferne weiter vorn und kleiner
    nah = [(0.06, 0.64), (-0.02, 1.26), (-0.60, 1.08), (-0.40, 0.91), (-0.54, 0.66), (-0.17, 0.60)]
    for s, dz, mass in ((1, -0.04, 1.0), (-1, 0.22, 0.70)):
        pts = [(z * mass + dz, 0.64 + (y - 0.64) * mass) for z, y in nah]
        k.prisma(pts, 0.035, Matrix.Translation((s * 0.135, 0, 0)) @ quer, "schwinge", PF.neu("schw"),
                 daten=(s + 1) // 2, seiten=("Stein", 9), rueck=None)
    # Schwanz: ueber das Simsende hinten herab, Spitze eingerollt
    k.rohr([(0.03, 0.16, -0.32), (0.09, -0.06, -0.48), (0.12, -0.32, -0.33)], [0.058, 0.040, 0.006], 3, "leib", PF.neu("schwanz"))

    mass = 1.04
    m = Matrix.Translation((0.11, top, -0.13)) @ Matrix.Rotation(math.radians(-84), 4, "Y") @ Matrix.Scale(mass, 4)
    bewegen(k, ab, m)

    def leib(t):
        stein_figur(12.9)(t)
        bauch = (t.y > 0.22) & (t.y < 0.62) & (t.ny < -0.15)
        t.stufe[bauch & (np.mod(t.z, 0.075) < 1.4 * PX)] -= 3.2               # Bauchschienen
        t.stufe[(np.abs(t.x) < 1.3 * PX) & (t.ny > 0.45)] += 1.6             # Rueckengrat

    def kopf(t):
        stein_figur(13.7, 0.4)(t)
        seite = np.abs(t.x) > 0.04
        brauen = seite & (t.z > 0.29) & (t.z < 0.46) & (t.y > 0.745) & (t.y < 0.79)
        t.stufe[brauen] += 1.0
        auge = seite & (np.abs(t.z - 0.365) < 0.038) & (np.abs(t.y - 0.720 + 0.30 * (t.z - 0.365)) < 0.026)
        t.setzen(seite & (np.abs(t.z - 0.365) < 0.056) & (np.abs(t.y - 0.722 + 0.30 * (t.z - 0.365)) < 0.044), "Stein", 8.0)
        t.setzen(auge, "Stein", 0.0)
        t.setzen((np.abs(t.z - 0.60) < 0.016) & (t.y > 0.655) & (t.y < 0.69), "Stein", 2.0)
        t.setzen((t.ny < -0.45) & (t.z > 0.24), "Stein", 1.0)

    def kiefer(t):
        stein_figur(12.4, 0.4)(t)
        t.setzen((t.ny > 0.45), "Stein", 1.0)
        hoehe = np.interp(t.z, [0.28, 0.43, 0.58], [0.660, 0.612, 0.600])      # Oberkante des Kiefers
        zahn = (t.ny <= 0.45) & (t.z > 0.36) & (t.y > hoehe - 0.030) & (np.mod(t.z, 0.055) < 2.4 * PX)
        t.setzen(zahn, "Stein", 14.0)

    def schwinge(t):
        fern = t.daten == 0
        z = np.where(fern, (t.z - 0.22) / 0.70, t.z + 0.04)
        y = np.where(fern, 0.64 + (t.y - 0.64) / 0.70, t.y)
        s = np.full(t.n, 7.6) + 0.6 * (t.rauschen(10.0, 35) > 0.25) - 0.8 * (t.rauschen(15.0, 36) > 0.4)
        for ziel in ((-0.60, 1.08), (-0.54, 0.66), (-0.17, 0.60)):           # Fingerknochen vom Daumengelenk
            s += _rippe(z, y, (-0.02, 1.22), ziel)
        arm = linie(z, y, [(0.05, 0.65), (-0.02, 1.26), (-0.60, 1.08)])
        s[arm < 0.046] = 12.8
        s[(arm >= 0.046) & (arm < 0.064)] = 6.0
        s[fern] -= 2.0
        t.setzen(None, "Stein", s)

    def fern(t):
        stein_figur(8.4, 0.5)(t)

    maler.update({"leib": leib, "kopf": kopf, "kiefer": kiefer, "schwinge": schwinge, "bein_nah": bein_maler,
                  "bein_fern": fern, "klaue": stein_figur(13.0, 0.4), "horn": hornmaler})

    # ---------------- Becken, Strahl, Ueberlauf
    maul = m @ Vector((0.0, 0.590, 0.650))
    bz = -0.13

    def halb(rx, rz, y, teile=4):
        return [(bx + rx * math.cos(w), y, bz + rz * math.sin(w)) for w in np.linspace(0, math.pi, teile + 1)]

    yb = 3.42
    b = k.neu()
    fuss, bauch, oben, lippe = halb(0.09, 0.08, 3.13), halb(0.20, 0.22, 3.26), halb(0.27, 0.30, yb), halb(0.21, 0.23, yb)
    for i in range(4):
        for unten_, oben_, tag, feld in ((fuss, bauch, "becken", "bu"), (bauch, oben, "becken", "bk")):
            q = [unten_[i], oben_[i], oben_[i + 1], unten_[i + 1]]
            k.flaeche(b, q, tag, "%s%d" % (feld, i), [(i * 0.13, q[0][1]), (i * 0.13, q[1][1]), (i * 0.13 + 0.13, q[2][1]),
                                                       (i * 0.13 + 0.13, q[3][1])], i)
        k.flaeche(b, [oben[i], lippe[i], lippe[i + 1], oben[i + 1]], "lippe", "bl%d" % i,
                  [(q[0], q[2]) for q in (oben[i], lippe[i], lippe[i + 1], oben[i + 1])])
    k.flaeche(b, lippe[::-1], "spiegel", "wsp", [(q[0], q[2]) for q in lippe[::-1]])
    k.flaeche(b, fuss, "becken", PB.flach("Stein", 4))
    hinten = [lippe[0], oben[0], bauch[0], fuss[0], fuss[-1], bauch[-1], oben[-1], lippe[-1]]
    k.flaeche(b, hinten, "becken", PB.flach("Stein", 4))                # Rueckseite zur Wand (Regel 21)

    def becken(t):
        s = np.full(t.n, 10.4) + 0.8 * (t.rauschen(8.0, 66) > 0.25) - 0.9 * (t.rauschen(13.0, 67) > 0.4)
        s[t.y > 3.375] = 13.0                                            # Wulst
        s[(t.y <= 3.375) & (t.y > 3.345)] = 5.0
        s[np.abs(t.y - 3.26) < 1.6 * PX] = 5.6
        ang = np.mod(np.arctan2(t.z - bz, t.x - bx) / math.pi * 10.0, 1.0)
        s[(t.y < 3.34) & (ang < 0.20)] -= 3.0                            # Muschelrippen
        t.setzen(None, "Stein", s)

    maler["becken"] = becken
    maler["lippe"] = R1.werkstein(12.6, 0)
    ziel = Vector((bx, yb, maul.z + 0.01))

    def spiegel(t):
        r = np.hypot(t.x - ziel.x, (t.z - ziel.z) * 1.1)
        s = np.full(t.n, 3.6) + 1.0 * (t.rauschen(11.0, 44) > 0.3)
        s[(np.abs(r - 0.10) < 1.2 * PX) | (np.abs(r - 0.16) < 0.9 * PX)] = 6.0
        s[r < 0.062] = 7.0
        t.setzen(None, "Stoff", s)

    maler["spiegel"] = spiegel
    # Strahl: Wurfbahn vom Maul ins Becken, rundum geschlossen (Regel 38)
    bahn = []
    for q in (0.0, 0.45, 1.0):
        x = maul.x + (ziel.x - maul.x) * math.sin(q * math.pi / 2)
        y = maul.y + (ziel.y - maul.y) * q ** 1.6
        bahn.append((x, y, maul.z + (ziel.z - maul.z) * q))
    k.rohr(bahn, [0.034, 0.032, 0.052], 4, "strahl", PF.neu("strahl"))
    # Ueberlauf: ein duenner Faden ueber die Lippe bis zur Unterkante der Kachel
    w = math.radians(108)
    ux, vorn = bx + 0.27 * math.cos(w), bz + 0.30 * math.sin(w)
    k.rohr([(ux, yb + 0.004, vorn - 0.02), (ux, yb - 0.04, vorn + 0.028), (ux, 3.02, bz + 0.16)],
           [0.026, 0.024, 0.010], 3, "strahl", PF.neu("ueber"))

    def wasser(t):
        s = np.full(t.n, 5.6)
        welle = np.mod(t.y * 1.0 + 0.04 * np.sin(t.x * 40.0 + t.z * 31.0), 0.115)
        s[welle < 0.035] = 6.0
        s[(welle >= 0.035) & (welle < 0.05)] = 4.0
        s[np.mod(t.x * 1.0 + t.z, 0.055) < 1.2 * PX] = 7.0
        t.setzen(None, "Stoff", s)

    maler["strahl"] = wasser
    return k, maler


def bein_maler(t):
    """Beine hell, der Rand zum Leib dunkel abgesetzt, damit Schenkel und Vorderbein einzeln lesbar bleiben."""
    stein_figur(13.5, 0.5)(t)
    t.stufe[(t.v - t.v0 < 2.0 * PX)] -= 3.0


def _rippe(px, py, p0, p1):
    """Heller Grat mit Schattenseite entlang einer Strecke (Fingerknochen einer Schwinge), als Stufen-Zuschlag."""
    d = linie(px, py, [p0, p1])
    return np.where(d < 1.6 * PX, 3.0, np.where(d < 3.4 * PX, -1.8, 0.0))


def hornmaler(t):
    s = np.full(t.n, 13.2) + 0.5 * (t.rauschen(10.0, 33) > 0.25)
    s[np.mod(t.u, 0.055) < 1.2 * PX] = 8.0
    t.setzen(None, "Stein", s)


# ====================================================================================================== b Trauernde
def trauernde(wand):
    D, a, sohle, ys, c = 0.375, 0.625, 3.25, 4.55, 0.20
    k = KB.Kachel()
    maler = WT.basis(k, wand)
    nische(k, maler, a, sohle, ys, c, 4, D, dunkel=0.5)
    maler["wand"] = keilbogen_front(wand, a, sohle, ys, c, 4, br=0.145)
    # Sohlbank und verjuengter Kragstein
    WT.quader(k, -0.80, 0.80, sohle - 0.085, sohle, -0.04, 0.17, "werk")
    PF.loft(k, [[(-0.16, sohle - 0.245, -0.03), (0.16, sohle - 0.245, -0.03), (0.16, sohle - 0.245, 0.03),
                 (-0.16, sohle - 0.245, 0.03)],
                [(-0.40, sohle - 0.085, -0.03), (0.40, sohle - 0.085, -0.03), (0.40, sohle - 0.085, 0.14),
                 (-0.40, sohle - 0.085, 0.14)]], "werk", "krag")
    maler["werk"] = R1.werkstein(11.0, 0)

    ab = len(k.flaechen)
    seg = 10
    falten = [1.0, 0.82, 1.06, 0.80, 1.0, 1.0, 1.0, 0.80, 1.06, 0.82]
    glatt = [1.0, 0.92, 1.02, 0.94, 1.0, 1.0, 1.0, 0.94, 1.02, 0.92]

    def ring(y, rx, rz, cz, f):
        return PF.oval(y, rx, rz, rz * 0.72, seg, cz=cz, start=90.0, faktoren=f)

    # Gewand: weit am Saum, Guertel schmal, Schultern breit, Nacken gebeugt
    PF.loft(k, [ring(0.00, 0.370, 0.250, 0.00, falten), ring(0.10, 0.320, 0.225, 0.00, falten),
                ring(0.72, 0.232, 0.160, 0.00, falten), ring(0.98, 0.285, 0.180, 0.02, glatt),
                ring(1.12, 0.305, 0.185, 0.04, glatt), ring(1.27, 0.155, 0.125, 0.10, glatt)],
            "gewand", "gewand", unten_flach=("Stein", 3))
    # Kapuze: nach vorn gebeugt, spitz, mit tiefem Gesichtsschatten
    hseg = 8

    def kr(c_, achse, rx, ry):
        ring = achsring(c_, achse, rx, ry, 36, start=0.0)                  # 36 Stellen, davon acht Ecken
        return [ring[w // 10] for w in (90, 140, 190, 230, 310, 350, 40, 70)][:hseg]

    PF.loft(k, [kr((0, 1.20, 0.07), (0, 1, 0.25), 0.215, 0.140), kr((0, 1.38, 0.125), (0, 1, 0.45), 0.215, 0.180),
                kr((0, 1.54, 0.14), (0, 1, 0.60), 0.150, 0.150)],
            "kapuze", "kapuze", spitze=(0, 1.70, 0.09),
            vertieft={(0, 3): (0.93, 0.085, "schatten"), (1, 3): (0.90, 0.095, "schatten")})
    # Untergesicht im Schatten der Kapuze: Wangen, Nase, Kinn
    k.prisma([(-0.026, 1.222), (0.026, 1.222), (0.070, 1.30), (0.062, 1.385), (-0.062, 1.385), (-0.070, 1.30)], 0.06,
             Matrix.Translation((0, 0, 0.230)), "gesicht", PF.neu("ges"), seiten=("Stein", 7), rueck=("Stein", 3))
    # Aermel: von den Schultern zu den gefalteten Haenden
    for s in (-1, 1):
        k.rohr([(s * 0.265, 1.08, 0.04), (s * 0.285, 0.80, 0.14), (s * 0.085, 0.90, 0.235)], [0.075, 0.080, 0.052], 4,
               "aermel", PF.neu("arm"))
    # gefaltete Haende (ein spitzes Dach) und eine lange Gebetsschnur
    k.prisma([(-0.060, 0.865), (0.060, 0.865), (0.052, 0.95), (0.0, 1.06), (-0.052, 0.95)], 0.075,
             Matrix.Translation((0, 0, 0.255)), "hand", PF.neu("hand"), seiten=("Stein", 11), rueck=("Stein", 6))
    k.rohr([(0.0, 0.89, 0.27), (0.045, 0.62, 0.235), (0.02, 0.36, 0.225)], [0.014, 0.014, 0.012], 3, "schnur",
           PF.neu("schnur"))
    PF.block(k, -0.012, 0.052, 0.20, 0.37, 0.215, 0.240, "schnur", "kreuz")
    PF.block(k, -0.040, 0.080, 0.28, 0.315, 0.217, 0.242, "schnur", "kreuz2")
    m = Matrix.Translation((0.0, sohle, -0.135)) @ Matrix.Rotation(math.radians(-9), 4, "Y") @ Matrix.Scale(1.07, 4)
    bewegen(k, ab, m)

    def gewand(t):
        stein_figur(11.2, 0.6, 50)(t)
        falte = np.abs(np.mod(t.x + 0.03 * np.sin(t.y * 5.0), 0.155) - 0.0775)
        unten = t.y < 0.70
        t.stufe[unten & (falte < 1.3 * PX)] -= 3.0
        t.stufe[unten & (falte >= 1.3 * PX) & (falte < 2.8 * PX)] += 1.2
        t.stufe[np.abs(t.y - 0.735) < 2.0 * PX] -= 3.6                  # Guertelschnur
        t.stufe[(t.y < 0.06)] -= 2.0

    def kapuze(t):
        stein_figur(12.0, 0.6, 52)(t)
        t.stufe[(t.ny < -0.1) & (t.z > 0.12)] -= 2.0

    def schatten(t):
        t.setzen(None, "Stein", 1.0)

    def gesicht(t):
        s = np.full(t.n, 12.4)
        s[t.y > 1.355] = 4.0                                           # Augen im Kapuzenschatten
        s[(np.abs(t.x) < 1.0 * PX) & (t.y < 1.36) & (t.y > 1.30)] = 14.0
        s[(np.abs(t.y - 1.278) < 0.9 * PX) & (np.abs(t.x) < 0.024)] = 6.0
        t.setzen(None, "Stein", s)

    def hand(t):
        s = np.full(t.n, 13.2)
        s[np.abs(t.x) < 0.9 * PX] = 7.0
        s[(np.mod(t.y, 0.035) < 0.9 * PX) & (np.abs(t.x) > 0.012)] -= 2.0
        t.setzen(None, "Stein", s)

    maler.update({"gewand": gewand, "kapuze": kapuze, "schatten": schatten, "gesicht": gesicht,
                  "aermel": stein_figur(10.6, 0.6, 54), "hand": hand, "schnur": stein_figur(13.0, 0.3, 55)})
    return k, maler


# ====================================================================================================== c Grabzeichen
def grabzeichen(wand):
    D = 0.125
    k = KB.Kachel()
    maler = WT.basis(k, wand)
    halb, y0, ys, spitze = 0.90, 3.22, 4.82, 5.42
    tafel = [(halb, y0), (halb, ys), (0.50, ys + 0.34), (0.0, spitze), (-0.50, ys + 0.34), (-halb, ys), (-halb, y0)]
    k.platte("wand", (-1.0, 3.0, 1.0, 5.5), [KB.Tasche(tafel, D)])
    maler.update({"laib": nischenlaib(D, 7.0, 10.0), "grund": nischengrund(3.0)})
    rahmen_a = [(halb, y0), (halb, ys), (0.50, ys + 0.34), (0.0, spitze), (-0.50, ys + 0.34), (-halb, ys), (-halb, y0)]
    rahmen_i = [(x * 0.90, y0 + 0.0 if y == y0 else y - 0.09) for x, y in rahmen_a]
    bogenband(k, rahmen_i, rahmen_a, -0.03, 0.055, "rahmen")
    maler["rahmen"] = R1.werkstein(10.6, 0)
    WT.quader(k, -0.96, 0.96, y0 - 0.12, y0, -0.02, 0.10, "werk")
    maler["werk"] = R1.werkstein(11.0, 0)

    Y = 4.24                                                            # Mitte des Schaedels
    # Schaedel: Hirnschale und Kiefer als Relief, Hoehlen und Zaehne gemalt
    umriss = [(-0.12, -0.18), (0.12, -0.18), (0.17, -0.09), (0.265, -0.01), (0.285, 0.15), (0.21, 0.29),
              (0.07, 0.35), (-0.07, 0.35), (-0.21, 0.29), (-0.285, 0.15), (-0.265, -0.01), (-0.17, -0.09)]
    vorn = [(x * 0.80, y * 0.82 + 0.015) for x, y in umriss]
    b = k.neu()
    z0, z1 = -D, 0.085
    lo = [(x, Y + y, z0) for x, y in umriss]
    mi = [(x, Y + y, z1 - 0.07) for x, y in umriss]
    hi = [(x, Y + y, z1) for x, y in vorn]
    n = len(umriss)
    for i in range(n):
        j = (i + 1) % n
        k.flaeche(b, [lo[i], lo[j], mi[j], mi[i]], "schaedel", PB.flach("Stein", 6))
        k.flaeche(b, [mi[i], mi[j], hi[j], hi[i]], "schaedel", "sr%d" % i,
                  [(q[0], q[1]) for q in (mi[i], mi[j], hi[j], hi[i])])
    k.flaeche(b, hi, "schaedel", "sv", [(x, y) for x, y in vorn])
    k.flaeche(b, lo[::-1], "schaedel", PB.flach("Stein", 4))

    # zwei Schwingen: ein Stueck je Seite, oben ein Bogen, unten die Spitzen der Schwungfedern
    wurzel = (0.20, Y - 0.02)
    umriss = [(0.00, -0.14), (0.02, 0.17), (0.20, 0.42), (0.46, 0.55), (0.71, 0.52), (0.58, 0.38), (0.72, 0.26),
              (0.55, 0.20), (0.66, 0.02), (0.47, 0.01), (0.52, -0.20), (0.33, -0.14), (0.32, -0.34), (0.16, -0.22)]
    for s in (-1, 1):
        pts = [(s * (wurzel[0] + u), wurzel[1] + v) for u, v in umriss]
        if s < 0:
            pts = [pts[0]] + pts[1:][::-1]                  # Ecke 0 bleibt Fixpunkt: von dort ist der Umriss sternfoermig
        k.prisma(pts, 0.085, Matrix.Translation((0, 0, -0.075)), "schwinge", "schwinge%d" % s, daten=(s + 1) // 2,
                 seiten=("Stein", 8), rueck=("Stein", 4))

    # Schrifttafel darunter: eine eingelassene Platte mit gekappten Ecken
    tw, t0, t1, e = 0.56, 3.33, 3.86, 0.09
    platte = [(-tw + e, t0), (tw - e, t0), (tw, t0 + e), (tw, t1 - e), (tw - e, t1), (-tw + e, t1), (-tw, t1 - e),
              (-tw, t0 + e)]
    k.prisma(platte, 0.09, Matrix.Translation((0, 0, -0.06)), "schrift", PF.neu("schrift"), seiten=("Stein", 8),
             rueck=("Stein", 4))

    def schrift(t):
        """Eingemeisselte Zeilen aus kurzen Zeichen (keine lesbare Schrift), oben ein Kreuz."""
        s = np.full(t.n, 11.4) + 0.6 * (t.rauschen(9.0, 76) > 0.25) - 0.9 * (t.rauschen(14.0, 77) > 0.4)
        rand = (np.abs(t.x) > tw - 0.055) | (t.y > t1 - 0.055) | (t.y < t0 + 0.055)
        s[rand] = 13.0
        col = np.floor((t.x + 2.0) / PX).astype(int)
        for yz, halbz, seed in ((3.665, 0.34, 3), (3.555, 0.42, 5), (3.445, 0.26, 9)):
            zeile = (np.abs(t.y - yz) < 0.032) & (np.abs(t.x) < halbz) & ~rand
            zeichen = ((col * seed + col // 3) % 4 != 0) & ((col + seed) % 9 != 0)
            form = ((col % 3) != 1) | (np.abs(t.y - yz) < 0.008) | (t.y - yz > 0.018)
            s[zeile & zeichen & form] = 3.0
        kreuz = ((np.abs(t.x) < 1.6 * PX) & (np.abs(t.y - 3.77) < 0.050)) | \
                ((np.abs(t.x) < 0.040) & (np.abs(t.y - 3.785) < 1.4 * PX))
        s[kreuz] = 3.0
        t.setzen(None, "Stein", s)

    maler["schrift"] = schrift

    def schaedel(t):
        x, y = t.x, t.y - Y
        s = np.full(t.n, 12.8) + 0.6 * (t.rauschen(9.0, 70) > 0.25) - 1.0 * (t.rauschen(14.0, 71) > 0.4)
        s += 0.8 * (t.ny > 0.45) - 1.6 * (t.ny < -0.45)
        for seite in (-1, 1):
            auge = np.hypot((x - seite * 0.095) / 1.1, (y - 0.075 - seite * x * 0.12) / 0.95)
            s[auge < 0.085] = 0.0
            s[(auge >= 0.085) & (auge < 0.105)] = 8.0
        nase = (y > -0.085) & (y < -0.005) & (np.abs(x) < 0.040 * np.clip((-0.005 - y) / 0.08, 0.15, 1.0))
        s[nase] = 0.0
        s[(np.abs(y + 0.135) < 1.0 * PX) & (np.abs(x) < 0.125)] = 2.0
        s[(y > -0.175) & (y < -0.10) & (np.abs(x) < 0.12) & (np.mod(x + 0.02, 0.040) < 1.0 * PX)] = 3.0
        t.setzen(None, "Stein", s)

    def schwinge(t):
        u = np.abs(t.x) - wurzel[0]
        v = t.y - wurzel[1]
        s = np.full(t.n, 11.6) + 0.6 * (t.rauschen(9.0, 72) > 0.25) - 0.9 * (t.rauschen(14.0, 74) > 0.4)
        # Schwungfedern: von der Wurzel zu den Kerben, mit heller und dunkler Flanke
        for ziel in ((0.58, 0.38), (0.55, 0.20), (0.47, 0.01), (0.33, -0.14), (0.16, -0.22)):
            d = linie(u, v, [(0.06, 0.06), ziel])
            s[d < 1.3 * PX] = 6.0
            s[(d >= 1.3 * PX) & (d < 2.8 * PX)] = 13.2
        # Deckfedern: zwei Schuppenbogen um die Schulter
        r = np.hypot(u, (v - 0.04) * 1.1)
        winkel = np.arctan2(v - 0.04, u)
        for radius, ton in ((0.31, 12.2), (0.20, 13.0)):
            rand = radius + 0.028 * np.abs(np.sin(winkel * 7.0))
            s[r < rand] = ton
            s[(r >= rand) & (r < rand + 0.028)] = 6.0
        # Vorderkante: dicker heller Grat
        kante = linie(u, v, [(0.00, 0.14), (0.20, 0.42), (0.46, 0.55), (0.71, 0.52)])
        s[kante < 0.052] = 13.4
        s[(kante >= 0.052) & (kante < 0.072)] = 6.0
        t.setzen(None, "Stein", s)

    maler.update({"schaedel": schaedel, "schwinge": schwinge})
    return k, maler


# ====================================================================================================== Lauf
FASSUNGEN = {"a": quellspeier, "b": trauernde, "c": grabzeichen}
NAME = "wall_tile_gargoyle"


def waende():
    return {v: KB.wandkachel(os.path.join(WT.TEXTURES, datei), WT.stein_row()) for v, datei in WT.WALL_FILES.items()}


def bauen(fassung, ordner):
    pal = palette()
    ziel = os.path.join(ordner, fassung)
    os.makedirs(ziel, exist_ok=True)
    erst = None
    for variante in sorted(WT.WALL_FILES):
        bpy.ops.wm.read_factory_settings(use_empty=True)
        PF._nummer = itertools.count()
        wand = KB.wandkachel(os.path.join(WT.TEXTURES, WT.WALL_FILES[variante]), pal["Stein"])
        k, maler = FASSUNGEN[fassung](wand)
        if variante == "a":
            z = KB.bauen(k, NAME, pal, maler, ziel)
            erst = k.uv
            print("KACHEL", fassung, "tris", z["dreiecke"], "atlas", z["atlas"], "farben", z["farben"], "min", z["min"],
                  "max", z["max"])
        else:
            uv = KB.anstrich(k, NAME + "_" + variante, pal, maler, ziel)
            assert uv == erst


def main():
    args = sys.argv[sys.argv.index("--") + 1:]
    ordner = os.path.abspath(args[0])
    opt = dict(zip(args[1::2], args[2::2]))
    for fassung in opt.get("--nur", ",".join(FASSUNGEN)).split(","):
        bauen(fassung, ordner)


if __name__ == "__main__":
    main()
