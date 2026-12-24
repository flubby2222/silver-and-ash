"""Props Paket 4 (#1516): Kamin, Karren, Kronleuchter, alter Teppich, Regal, Betbank, Buecherstapel, Grabkreuz.

Aufruf: blender --background --python-exit-code 1 --python props.py [-- --ordner ZIEL --flach --nur a,b]
Schreibt je Stueck <name>.glb + <name>.png und kennzahlen.json nach modell/.

Achsen wie im Spiel (y oben, z vorn). Ursprung: am Boden in der Mitte der Grundflaeche; Kamin: auf der Wandflucht
(z = 0, er steht 0,78 m davor); Kronleuchter: am Deckenpunkt (er haengt nach unten ins Minus).
Ansatzpunkte fuer Flammen: leere Knoten "anchor_fire" (Kamin) und "anchor_flame_0..7" (Kronleuchter).
Formen: tools/models/prop_formen.py, Maler: prop_maler.py, Atlas und Schattierung: prop_bausteine.py.
"""
import json
import math
import os
import random
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector

HIER = os.path.dirname(os.path.abspath(__file__))
WURZEL = os.path.abspath(os.path.join(HIER, "..", "..", "..", ".."))
sys.path.insert(0, os.path.join(WURZEL, "tools", "models"))
sys.dont_write_bytecode = True
import psx  # noqa: E402
import prop_bausteine as PB  # noqa: E402
import prop_formen as F  # noqa: E402
import prop_maler as M  # noqa: E402
from prop_bausteine import Netz, lage, flach  # noqa: E402

PALETTE = PB.palette_laden(os.path.join(HIER, "palette.json"))
PX = M.PX
MOTIV = [True]                  # Art Bible, Regel 37: erste Runde auch ein Entwurf ohne das tragende Motiv


# ================================================================================================================ Formen
def platte(n, umriss, z0, z1, tag, feld, m=None, daten=0, hinten=None, still=(), seite=("Stein", 3), teilen=False,
           uvf=1.0):
    """Konvexer Umriss [(x, y)] von z0 nach z1 gezogen. hinten: (Reihe, Stufe), wenn die Rueckseite nie zu sehen ist;
    still: Indizes der verdeckten Seiten (Kante i -> i+1), sie bekommen die Farbe `seite`. teilen: gleiche Teile
    benutzen dasselbe Feld. uvf < 1: weniger Texel (russschwarze Flaechen)."""
    k = n.neu()
    m = m or Matrix.Identity(4)
    f = feld if teilen else F.neu(feld)
    vorn = [m @ Vector((x, y, z1)) for x, y in umriss]
    rueck = [m @ Vector((x, y, z0)) for x, y in umriss]
    uv = [(x * uvf, y * uvf) for x, y in umriss]
    n.flaeche(k, vorn, tag, f + "v", uv, daten)
    n.flaeche(k, rueck[::-1], tag, flach(*hinten) if hinten else f + "h", uv[::-1], daten)
    s = 0.0
    N = len(umriss)
    for i in range(N):
        j = (i + 1) % N
        ds = math.hypot(umriss[j][0] - umriss[i][0], umriss[j][1] - umriss[i][1])
        n.flaeche(k, [vorn[j], vorn[i], rueck[i], rueck[j]], tag, flach(*seite) if i in still else "%ss%d" % (f, i),
                  [(s + ds, z1), (s, z1), (s, z0), (s + ds, z0)], daten)
        s += ds


def zug(n, profil, x0, x1, tag, feld, still=(), seite=("Stein", 3), teilen=False, enden=None, daten=0):
    """Wie prop_formen.strang (Profil [(z, y)] entlang x), aber mit verdeckten Seiten und teilbaren Feldern.
    enden: (Reihe, Stufe) statt Textur an beiden Stirnflaechen."""
    k = n.neu()
    f = feld if teilen else F.neu(feld)
    N = len(profil)
    A = [Vector((x0, y, z)) for z, y in profil]
    B = [Vector((x1, y, z)) for z, y in profil]
    s = 0.0
    for i in range(N):
        j = (i + 1) % N
        ds = math.hypot(profil[j][0] - profil[i][0], profil[j][1] - profil[i][1])
        uv = [(x0, s), (x0, s + ds), (x1, s + ds), (x1, s)]
        n.flaeche(k, [A[i], A[j], B[j], B[i]], tag, flach(*seite) if i in still else "%ss%d" % (f, i), uv, daten)
        s += ds
    n.flaeche(k, A, tag, flach(*enden) if enden else f + "a", [(z, y) for z, y in profil], daten)
    n.flaeche(k, B[::-1], tag, flach(*enden) if enden else f + ("a" if teilen else "b"),
              [(z, y) for z, y in profil][::-1], daten)


def teil(n, ab, m):
    """Alles ab Flaeche `ab` in der Lage m bemalen (Raum des Teils)."""
    F.lokal(n, ab, m)


def gedreht(n, ab, m):
    """Alles ab Flaeche `ab` um die Lage m verschieben/drehen (Teile, die erst am Ursprung gebaut wurden)."""
    for f in n.flaechen[ab:]:
        f["mal"] = [p.copy() for p in f["pts"]]
        f["pts"] = [m @ p for p in f["pts"]]


def kloetze(n, x0, x1, y0, y1, z0, z1, tag, feld, **kw):
    F.block(n, x0, x1, y0, y1, z0, z1, tag, feld, **kw)


def spindel(n, profil, seg, x, y, z, tag, feld, start=0.0, daten=0):
    n.drehkoerper(profil, seg, lage(x, y, z), tag, F.neu(feld), start=start, daten=daten)


def stab(n, punkte, radien, seg, tag, feld, daten=0):
    n.rohr(punkte, radien, seg, tag, F.neu(feld), daten=daten)


# ================================================================================================================ Maler
def holz(basis=4.6, achse="u", bretter=0.0, kante="uv", brett=1.3):
    return M.holz(basis, brett=brett, strich=1.0, achse=achse, kante=kante, bretter=bretter)


def eisen(stufe=2.4, rost=0.44, licht=4.6):
    """Dunkles, mattes Eisen (#1401) mit wenig Rost; Oberkanten hell, damit die Form bei 9 m liest."""
    def maler(t):
        s = np.full(t.n, float(stufe))
        a = t.rauschen(19.0, 2)
        s += 0.8 * (a > 0.3) - 0.8 * (a < -0.3)
        t.setzen(None, "Eisen", s)
        t.setzen((t.rauschen(10.0, 9) > rost) & (t.ny < 0.5), "Rost", 1.0 + (t.rauschen(23.0, 4) > 0.1))
        if licht:
            t.setzen((t.v1 - t.v < 1.2 * PX) & (np.abs(t.ny) < 0.6), "Eisen", licht)
    return maler


def wachs(stufe=4.0):
    def maler(t):
        s = np.full(t.n, float(stufe))
        s += 0.7 * (t.rauschen(14.0, 61) > 0.25)
        s -= 1.5 * (t.rauschen(17.0, 62, streck=(1.0, 3.0, 1.0)) > 0.45)       # Tropfnasen
        t.setzen(None, "Wachsleinen", s)
        t.setzen(t.ny > 0.7, "Wachsleinen", 4.8)
        t.setzen((t.ny > 0.7) & (t.rauschen(30.0, 63) > 0.3), "Tiefe", 0)
    return maler


def ton(stufe=4.0, band=None):
    def maler(t):
        s = np.full(t.n, float(stufe))
        a = t.rauschen(8.0, 71)
        s += 0.9 * (a > 0.25) - 0.9 * (a < -0.25)
        s -= 1.6 * (t.rauschen(19.0, 72) > 0.6)
        t.setzen(None, "Ton", s)
        if band:
            m = (t.my > band) & (t.my < band + 0.045)
            t.setzen(m, "Ton", 1.0)
            t.setzen(m & (np.mod(t.u, 0.07) < 0.035), "Wachsleinen", 2.0)
    return maler


def tuch(basis=2.6, falten=0.1):
    """Sackleinen: Querfalten (heller Grat, dunkles Tal) und Naht."""
    def maler(t):
        s = np.full(t.n, float(basis))
        q = t.y + 0.035 * t.rauschen(6.0, 81)
        p = np.mod(q / falten, 1.0)
        s += 1.0 * (p < 0.22) - 1.0 * (p > 0.8)
        s += 0.6 * (t.rauschen(17.0, 82) > 0.3) - 0.6 * (t.rauschen(17.0, 82) < -0.3)
        s -= 1.6 * (t.rauschen(7.0, 83) > 0.55)
        t.setzen(None, "Wachsleinen", s)
    return maler


def sackleinen(t):
    """Grobes, graubraunes Sackleinen: Gewebe in Querbaendern, dunkle Falten, Flickstellen."""
    s = np.full(t.n, 1.5)
    q = t.my * 1.0 + t.mz * 0.6 + 0.03 * t.rauschen(7.0, 84)
    s += 1.0 * (np.mod(q / 0.085, 1.0) < 0.25) - 0.9 * (np.mod(q / 0.085, 1.0) > 0.78)
    s -= 1.0 * (t.rauschen(6.0, 85) > 0.4)
    t.setzen(None, "Wachsleinen", s)
    t.setzen(t.rauschen(5.0, 86) > 0.62, "Altholz", 4.0)
    steht = t.daten == 3
    hals = (steht & (np.abs(t.y - 0.33) < 2.2 * PX)) | (~steht & (np.abs(t.z + 0.19) < 2.2 * PX))
    t.setzen(hals, "Altholz", 1.5)                                                  # Schnur am abgebundenen Hals
    naht = ~steht & (t.ny > 0.5) & (np.abs(t.x) < 0.7 * PX) & (np.mod(t.z, 3 * PX) < 2 * PX) & (t.z > -0.17)
    t.setzen(naht, "Altholz", 2.0)


def fest(reihe, stufe):
    def maler(t):
        t.setzen(None, reihe, stufe)
    return maler


# ================================================================================================================ Kamin
HW, YS, C = 0.6875, 1.00, 0.375                    # halbe Oeffnung, Kaempfer, Mittelpunktversatz (gedrueckt spitz)
RAD = HW + C
APEX = YS + math.sqrt(RAD * RAD - C * C)
SIMS = 2.16


def bogenpunkt(seite, k, n, r=RAD):
    """Punkt k von n auf der linken (seite -1) oder rechten Bogenhaelfte, vom Kaempfer zum Scheitel."""
    t1 = math.acos(C / r)
    a = t1 * k / n
    return (seite * (r * math.cos(a) - C), YS + r * math.sin(a))


def oeffnung(t, rand=0.0):
    """Maske: innerhalb der Feueroeffnung (in x/y)."""
    x, y = np.abs(t.x), t.y
    unten = (y <= YS) & (x <= HW + rand)
    oben = (y > YS) & (np.hypot(x + C, y - YS) <= RAD + rand)
    return unten | oben


def kamin_stein(basis=10.4, lage_h=0.25, lage_b=0.5):
    def maler(t):
        M.stein(basis, lage_h=lage_h, lage_b=lage_b)(t)
        innen = oeffnung(t, 0.02) & (t.z < 0.495)                        # Feuerraum: Russ
        russ = 5.4 + 1.6 * np.clip((0.4 - t.y) / 0.3, 0, 1) - 2.6 * np.clip((t.y - 0.8) / 0.9, 0, 1)
        russ += 0.8 * (t.rauschen(9.0, 51) > 0.2) - 0.8 * (t.rauschen(9.0, 51) < -0.2)
        russ -= 2.0 * ((np.mod(t.y, 0.25) < PX) | (np.mod(t.u + np.floor(t.y / 0.25) * 0.19, 0.38) < PX))
        t.setzen(innen, "Stein", np.clip(russ, 0, 14))
        fahne = (t.z > 0.45) & (np.abs(t.x) < 0.34 + 0.12 * t.rauschen(7.0, 52) - 0.16 * np.clip((t.y - APEX) / 0.3, 0, 1)) \
            & (t.y > APEX - 0.12) & (t.y < SIMS) & ~oeffnung(t, 0.1)      # Rauchfahne ueber dem Scheitel
        t.dazu(fahne, -3.8)
    return maler


def kamin_rueck(t):
    """Rueckwand des Feuerraums: russige Ziegel, unten Glut-Schein-frei grau."""
    s = 5.0 + 1.8 * np.clip((0.5 - t.y) / 0.35, 0, 1) - 2.4 * np.clip((t.y - 0.9) / 0.8, 0, 1)
    z = np.floor(t.y / 0.14)
    s += (M.zufall(np.floor((t.x + z * 0.13) / 0.27) + z * 7) - 0.5) * 2.0
    s -= 2.4 * ((np.mod(t.y, 0.14) < 2 * PX) | (np.mod(t.x + z * 0.13, 0.27) < 2 * PX))
    t.setzen(None, "Stein", np.clip(s, 0, 14))


def kamin_sims(t):
    """Gesims: helle Deckflaeche und Stirnkante, darunter eine dunkle Schattenfuge (traegt die Silhouette aus 9 m)."""
    M.stein(13.6)(t)
    t.setzen(t.ny < -0.3, "Stein", 3.5)
    unten = (np.abs(t.nz) > 0.6) & (t.v1 - t.v < 2.0 * PX)
    t.setzen(unten, "Stein", 6.0)


def kamin_haube(t):
    """Rauchfang: Quader, darauf eine blinde Spitzbogen-Blende mit Dreipass (Masswerk nur als Textur)."""
    M.stein(12.4, lage_h=0.25, lage_b=0.42)(t)
    vorn = t.nz > 0.6
    kante = 0.96 - (t.y - (SIMS + 0.10)) / (3.30 - SIMS - 0.10) * 0.40
    t.setzen(vorn & (np.abs(t.x) > kante - 0.045), "Stein", 6.0)                 # dunkle Kontur des Rauchfangs
    innen = M.spitzbogen(t.x, t.y, 0.0, 2.44, 0.46, 2.72)
    aussen = M.spitzbogen(t.x, t.y, 0.0, 2.44, 0.46, 2.72, 0.055)
    t.setzen(vorn & aussen, "Stein", 13.0)
    t.setzen(vorn & innen, "Stein", 6.0)
    pass_ = np.zeros(t.n, bool)
    for dx, dy in ((0.0, 0.085), (-0.07, -0.03), (0.07, -0.03)):
        pass_ |= np.hypot(t.x - dx, t.y - 2.72 - dy) < 0.072
    t.setzen(vorn & pass_ & innen, "Stein", 10.5)
    t.setzen(vorn & (np.hypot(t.x, t.y - 2.745) < 0.038), "Tiefe", 0)
    russ = vorn & (np.abs(t.x) < 0.5) & (t.y < 2.55) & (t.rauschen(8.0, 53, streck=(1.0, 3.0, 1.0)) > 0.0)
    t.dazu(russ, -1.6)


def scheit(t):
    """Verkohltes Holz: dunkle Rinde mit grauer Asche, helle Stirnflaechen mit Jahresring."""
    s = np.full(t.n, 3.6)
    s += 1.8 * (t.rauschen(15.0, 91) > 0.28) - 1.6 * (t.rauschen(15.0, 91) < -0.3)
    s -= 1.6 * (np.mod(t.u + t.daten * 0.05, 0.11) < 1.2 * PX)
    t.setzen(None, "Altholz", s)                                                   # Rinde, warm: liest als Holz
    t.setzen((t.rauschen(9.0, 92) > 0.38), "Stein", 11.0)                          # Aschehaut
    t.setzen(t.ny > 0.75, "Stein", 8.6)
    stirn = np.abs(t.nx) > 0.85
    t.setzen(stirn, "Altholz", 7.0)
    t.setzen(stirn & (np.mod(t.rauschen(25.0, 93) * 3.0, 1.0) < 0.35), "Altholz", 5.0)


def asche(t):
    s = np.full(t.n, 12.2)
    a = t.rauschen(16.0, 94)
    s += 2.4 * (a > 0.25) - 2.6 * (a < -0.2)
    s -= 4.0 * (t.rauschen(22.0, 95) > 0.55)
    t.setzen(None, "Stein", s)


def kessel(t):
    eisen(2.0, 0.5, licht=0)(t)
    rand = (t.y > 0.86) | ((t.y > 0.715) & (t.y < 0.745))
    t.setzen(rand, "Eisen", 4.2)
    glanz = (t.nx < -0.2) & (t.nz > 0.3) & (t.y > 0.66) & (t.y < 0.84) & (t.rauschen(12.0, 96) > 0.1)
    t.setzen(glanz, "Eisen", 5.0)


def kamin():
    n = Netz()
    n.gruppe("body")
    zug(n, [(0.0, 0.0), (0.78, 0.0), (0.78, 0.07), (0.74, 0.11), (0.0, 0.11)], -1.14, 1.14, "herd", "herd",
        still=(0, 4))
    for s, nm in ((-1, "l"), (1, "r")):
        a, b = sorted((s * 0.64, s * 1.08))
        kloetze(n, a, b, 0.11, 0.30, 0.0, 0.58, "stein", "sockel" + nm, verdeckt=("-z", "-y"))
        a, b = sorted((s * HW, s * 1.01))
        kloetze(n, a, b, 0.30, YS, 0.0, 0.50, "stein", "wange" + nm, verdeckt=("-z", "-y", "+y"))
        # Dienst (schlanke Saeule) vor der Wange, mit Kapitell
        spindel(n, [(0.0, 0.30), (0.075, 0.30), (0.055, 0.36), (0.055, YS - 0.10), (0.0, YS - 0.10)], 6,
                s * 0.85, 0.0, 0.52, "dienst", "dienst" + nm, start=30)
        a, b = sorted((s * 0.66, s * 1.07))
        zug(n, [(0.0, YS - 0.11), (0.54, YS - 0.11), (0.60, YS - 0.04), (0.60, YS + 0.02), (0.0, YS + 0.02)],
            a, b, "kapitell", "kap", still=(0, 4), teilen=True)
        a, b = sorted((s * HW, s * 1.01))
        platte(n, [(a, YS + 0.02), (b, YS + 0.02), (b, SIMS - 0.08), (a, SIMS - 0.08)], 0.0, 0.50, "stein",
               "zwickel" + nm, hinten=("Stein", 3), still=(0, 2, 3 if s > 0 else 1))
    for s, nm in ((-1, "l"), (1, "r")):
        for k in range(4):
            p0, p1 = bogenpunkt(s, k, 4), bogenpunkt(s, k + 1, 4)
            um = [p0, p1, (p1[0], SIMS - 0.08), (p0[0], SIMS - 0.08)]
            if s < 0:
                um = um[::-1]
            if abs(p1[0] - p0[0]) > 0.005:
                platte(n, um, 0.0, 0.50, "stein", "bogen%s%d" % (nm, k), hinten=("Stein", 3),
                       still=(1, 2, 3) if s > 0 else (0, 1, 3))
            q0, q1 = bogenpunkt(s, k, 4, RAD + 0.11), bogenpunkt(s, k + 1, 4, RAD + 0.11)
            band = [p0, p1, q1, q0]
            if k == 3:                                               # am Scheitel senkrecht schliessen
                band = [p0, (0.0, APEX), (0.0, APEX + 0.16), q0]
            if s < 0:
                band = band[::-1]
            platte(n, band, 0.50, 0.55, "archivolte", "arch%s%d" % (nm, k), hinten=("Stein", 8), daten=k,
                   still=(1, 3) if s > 0 else (0, 2), seite=("Stein", 8))
    # Schlussstein, Sims, Rauchfang, Abschluss
    platte(n, [(-0.08, APEX - 0.02), (0.08, APEX - 0.02), (0.11, SIMS - 0.08), (-0.11, SIMS - 0.08)], 0.50, 0.60,
           "kapitell", "schluss", hinten=("Stein", 8))
    zug(n, [(0.0, SIMS - 0.08), (0.56, SIMS - 0.08), (0.64, SIMS), (0.64, SIMS + 0.10), (0.0, SIMS + 0.10)],
        -1.14, 1.14, "sims", "sims", still=(3, 4), seite=("Stein", 9))
    k = n.neu()
    u0, u1, o0, o1 = (-0.96, 0.96, -0.56, 0.56)
    y0, y1, z0, z1 = (SIMS + 0.10, 3.30, 0.50, 0.28)
    p = [Vector((u0, y0, z0)), Vector((u1, y0, z0)), Vector((o1, y1, z1)), Vector((o0, y1, z1))]
    h = [Vector((u0, y0, 0.0)), Vector((u1, y0, 0.0)), Vector((o1, y1, 0.0)), Vector((o0, y1, 0.0))]
    n.flaeche(k, p, "haube", F.neu("haube"), [(u0, y0), (u1, y0), (o1, y1), (o0, y1)])
    n.flaeche(k, [h[0], p[0], p[3], h[3]], "stein", F.neu("haube_l"), [(0.0, y0), (z0, y0), (z1, y1), (0.0, y1)])
    n.flaeche(k, [p[1], h[1], h[2], p[2]], "stein", F.neu("haube_r"), [(z0, y0), (0.0, y0), (0.0, y1), (z1, y1)])
    n.flaeche(k, [h[1], h[0], h[3], h[2]], "stein", flach("Stein", 3))
    n.flaeche(k, [h[0], h[1], p[1], p[0]], "stein", flach("Stein", 4))
    n.flaeche(k, [p[3], p[2], h[2], h[3]], "stein", flach("Stein", 8))
    zug(n, [(0.0, 3.28), (0.33, 3.28), (0.38, 3.34), (0.38, 3.46), (0.0, 3.46)], -0.66, 0.66, "sims", "kopf",
        still=(3, 4), seite=("Stein", 9))
    # Rueckwand des Feuerraums
    um = [(-HW - 0.01, 0.11), (HW + 0.01, 0.11)] + [bogenpunkt(1, k, 4) for k in range(0, 5)] \
        + [bogenpunkt(-1, k, 4) for k in range(3, -1, -1)]
    platte(n, um, 0.0, 0.055, "rueck", "rueck", hinten=("Stein", 3), still=tuple(range(len(um))), uvf=0.5)
    # Feuerboecke
    for s, nm in ((-1, "l"), (1, "r")):
        x = s * 0.42
        kloetze(n, x - 0.035, x + 0.035, 0.11, 0.56, 0.52, 0.59, "eisen", "bock" + nm)
        kloetze(n, x - 0.09, x + 0.09, 0.11, 0.16, 0.50, 0.62, "eisen", "fuss" + nm, verdeckt=("-y",))
        kloetze(n, x - 0.03, x + 0.03, 0.19, 0.25, 0.08, 0.53, "eisen", "stange" + nm)
        spindel(n, [(0.0, 0.54), (0.065, 0.61), (0.035, 0.66), (0.0, 0.70)], 5, x, 0.0, 0.555, "knauf", "knauf" + nm)
    # Scheite und Asche
    for i, (x0, x1, y, z, r) in enumerate(((-0.56, 0.52, 0.325, 0.19, 0.085), (-0.50, 0.58, 0.32, 0.37, 0.075),
                                           (-0.46, 0.40, 0.45, 0.28, 0.07))):
        stab(n, [(x0, y + 0.015 * i, z - 0.02), (x1, y - 0.02, z + 0.03)], r, 6, "scheit", "scheit%d" % i, daten=i)
    F.loft(n, [F.oval(0.108, 0.52, 0.30, 0.20, 8, 0.02, 0.30), F.oval(0.15, 0.38, 0.22, 0.14, 8, 0.0, 0.29)], "asche",
           "asche", spitze=(-0.03, 0.19, 0.28), unten_flach=("Stein", 5))
    # Kesselschwenker: Arm aus der rechten Wange, Strebe, Haken, Kessel
    stab(n, [(HW + 0.02, 1.34, 0.30), (0.06, 1.34, 0.34)], 0.030, 4, "eisen", "arm")
    stab(n, [(HW + 0.02, 0.96, 0.30), (0.28, 1.33, 0.33)], 0.022, 4, "eisen", "strebe")
    stab(n, [(0.10, 1.37, 0.34), (0.10, 1.18, 0.34)], 0.022, 4, "eisen", "haken")
    stab(n, [(-0.08, 0.92, 0.34), (-0.05, 1.07, 0.34), (0.10, 1.19, 0.34), (0.25, 1.07, 0.34), (0.28, 0.92, 0.34)],
         0.022, 4, "eisen", "buegel")
    spindel(n, [(0.0, 0.60), (0.14, 0.62), (0.22, 0.73), (0.215, 0.85), (0.175, 0.90), (0.205, 0.95), (0.0, 0.93)], 8,
            0.10, 0.0, 0.34, "kessel", "kessel", start=22.5)

    def knauf(t):
        eisen(3.4, 0.6, licht=0)(t)
        t.setzen(t.y > 0.63, "Eisen", 5.0)

    maler = {"herd": M.stein(8.8, lage_h=0.0, lage_b=0.0), "stein": kamin_stein(10.4), "dienst": M.stein(12.0),
             "kapitell": M.stein(12.0), "sims": kamin_sims, "archivolte": M.stein(11.8, kante=True),
             "haube": kamin_haube, "rueck": kamin_rueck, "eisen": eisen(2.6, 0.46, licht=4.8),
             "knauf": knauf, "scheit": scheit, "asche": asche, "kessel": kessel}
    return n, maler, {"fire": (0.0, 0.46, 0.28)}


# ================================================================================================================ Karren
RAD_R, RAD_X, RAD_Z = 0.50, 0.56, -0.28


def rad_maler(t):
    """Im Raum des Rades: y ist die Achse. Eisenreifen aussen, Holz innen, Fugen zwischen den Felgen."""
    r = np.hypot(t.x, t.z)
    s = np.full(t.n, 4.6)
    a = t.rauschen(14.0, 23)
    s += 0.9 * (a > 0.28) - 0.9 * (a < -0.28)
    s[(r > RAD_R - 0.092) & (r < RAD_R - 0.078)] -= 1.6
    wink = np.mod(np.arctan2(t.z, t.x) + 0.02, math.pi / 3)
    s[(wink < 0.04) & (r > 0.39)] -= 2.0
    t.setzen(None, "Altholz", s)
    reifen = r > RAD_R - 0.035
    e = np.full(t.n, 2.2) + 0.9 * (t.rauschen(11.0, 24) > 0.2) + 1.8 * (r > RAD_R - 0.012)
    t.setzen(reifen, "Eisen", e)
    t.setzen(reifen & (t.rauschen(10.0, 25) > 0.45), "Rost", 1.0)
    niet = reifen & (np.abs(np.mod(np.arctan2(t.z, t.x), math.pi / 4) - math.pi / 8) < 0.035)
    t.setzen(niet & (np.abs(t.ny) > 0.6), "Eisen", 4.8)


def nabe(t):
    s = np.full(t.n, 3.6)
    s += 0.9 * (t.rauschen(14.0, 26) > 0.2)
    t.setzen(None, "Altholz", s)
    r = np.hypot(t.x, t.z)
    t.setzen((np.abs(t.y) > 0.075) | (np.abs(np.abs(t.y) - 0.035) < PX), "Eisen", 3.0)
    t.setzen((np.abs(t.y) > 0.1) & (r < 0.035), "Eisen", 4.8)


def karren():
    n = Netz()
    n.gruppe("body")
    for s, nm in ((-1, "l"), (1, "r")):
        m = lage(s * RAD_X, RAD_R, RAD_Z, roll=90)
        ab = len(n.flaechen)
        n.ring([(RAD_R - 0.10, -0.045), (RAD_R, -0.045), (RAD_R, 0.045), (RAD_R - 0.10, 0.045)], 12, m, "rad",
               "felge", spiegeln=False)
        for i in range(8):
            a = i * 45 + 12
            n.quader((RAD_R - 0.15, 0.056, 0.068), m @ lage(gier=a) @ lage((RAD_R - 0.03) / 2), "rad", "speiche",
                     maser="x", verdeckt={"+x", "-x"}, ersatz=("Altholz", 2))
        n.drehkoerper([(0.0, -0.12), (0.05, -0.12), (0.095, -0.07), (0.095, 0.07), (0.05, 0.12), (0.0, 0.12)], 5, m,
                      "nabe", "nabe")
        teil(n, ab, m)
    kloetze(n, -0.55, 0.55, 0.46, 0.55, RAD_Z - 0.045, RAD_Z + 0.045, "balken", "achse", verdeckt=("-x", "+x"))
    for s in (-1, 1):
        a, b = sorted((s * 0.30, s * 0.40))
        kloetze(n, a, b, 0.55, 0.62, -0.92, 0.58, "balken", "lager")
    for i in range(4):
        x = -0.44 + i * 0.22
        kloetze(n, x + 0.004, x + 0.216, 0.62, 0.66, -0.94, 0.60, "boden", "diele%d" % i, daten=i, verdeckt=("-y",),
                ersatz=("Altholz", 1))
    for s, nm in ((-1, "l"), (1, "r")):
        a, b = sorted((s * 0.40, s * 0.45))
        kloetze(n, a, b, 0.66, 0.90, -0.94, 0.60, "wand", "bord" + nm, daten=3 if s > 0 else 5)
        a, b = sorted((s * 0.45, s * 0.50))
        for j, z in enumerate((-0.86, -0.14, 0.50)):
            kloetze(n, a, b, 0.57, 1.02, z - 0.035, z + 0.035, "runge", "runge%s%d" % (nm, j), daten=j)
    kloetze(n, -0.40, 0.40, 0.66, 0.86, -0.94, -0.89, "wand", "heck", daten=7)
    kloetze(n, -0.40, 0.40, 0.66, 0.82, 0.55, 0.60, "wand", "front", daten=9)
    for s in (-1, 1):
        stab(n, [(s * 0.34, 0.585, 0.45), (s * 0.33, 0.57, 0.72), (s * 0.27, 0.045, 1.66)], [0.045, 0.044, 0.037], 4,
             "balken", "deichsel")
    stab(n, [(-0.34, 0.215, 1.355), (0.34, 0.215, 1.355)], 0.032, 4, "balken", "holm")
    # Saecke: zwei liegen prall und kantig, einer steht mit abgebundenem Zipfel (nicht bauchig: sonst liest es als Krug)
    for i, (x, z, gier, liegt, y0) in enumerate(((-0.17, -0.55, 14, True, 0.0), (0.17, -0.45, -10, True, 0.0),
                                                 (0.0, -0.52, 62, True, 0.22), (-0.14, 0.22, 40, False, 0.0))):
        ab = len(n.flaechen)
        if liegt:                                    # Profil entlang z: Zipfel, praller Leib, flacher Boden
            stufen = ((0.0, 0.05, 0.03), (0.07, 0.035, 0.05), (0.12, 0.17, 0.12), (0.36, 0.19, 0.14), (0.56, 0.14, 0.05))
            ringe = [[(rx * c, ry * sn, zz - 0.28) for c, sn in ((1.0, 0.1), (0.7, 1.0), (-0.7, 0.95), (-1.0, 0.1),
                                                                  (-0.75, -0.75), (0.75, -0.75))]
                     for zz, rx, ry in stufen]
            m = lage(x, 0.66 + 0.105 + y0, z, gier=gier)
        else:
            stufen = ((0.0, 0.17, 0.13), (0.14, 0.19, 0.15), (0.28, 0.15, 0.11), (0.34, 0.05, 0.035), (0.44, 0.11, 0.05))
            ringe = [[(rx * c, y, rz * sn) for c, sn in ((1.0, 0.1), (0.7, 1.0), (-0.7, 0.95), (-1.0, 0.1),
                                                          (-0.75, -0.9), (0.75, -0.9))]
                     for y, rx, rz in stufen]
            m = lage(x, 0.66, z, gier=gier)
        F.loft(n, ringe, "sack", "sack%d" % i, unten=True, oben=True, daten=i)
        for f in n.flaechen[ab:]:
            f["mal"] = [p.copy() for p in f["pts"]]
            f["pts"] = [m @ p for p in f["pts"]]
    # Totengraeber-Spaten, Blatt oben
    a, b = Vector((0.20, 0.67, 0.42)), Vector((0.34, 1.33, -0.02))
    stab(n, [a, b], 0.028, 5, "balken", "stiel")
    d = (b - a).normalized()
    m = F.basis(b, Vector((1, 0, 0)) - d * d.x, d)
    ab = len(n.flaechen)
    platte(n, [(-0.105, 0.0), (0.105, 0.0), (0.095, 0.20), (0.0, 0.29), (-0.095, 0.20)], -0.014, 0.014, "blatt",
           "spaten", m=m)
    teil(n, ab, m)

    def blatt(t):
        eisen(3.6, 0.3, licht=0)(t)
        du = np.abs(t.x)
        t.setzen(du < PX, "Eisen", 2.0)
        t.setzen((t.y < 0.03), "Eisen", 1.6)
        t.setzen((t.y > 0.18) & (du > 0.05), "Eisen", 5.0)

    return n, {"rad": rad_maler, "nabe": nabe, "balken": holz(4.0, "u", kante="v"),
               "boden": holz(3.6, "v", kante="u"), "wand": holz(5.0, "v", bretter=0.12, kante="uv"),
               "runge": holz(3.6, "v", kante="v"), "sack": sackleinen, "blatt": blatt}, {}


# ========================================================================================================= Kronleuchter
LEUCHTER_Y = -1.38
KERZEN = [(22.5 + 45 * i, 0.15 + 0.06 * ((i * 5) % 3) / 2) for i in range(8)]


def reif(t):
    """Breiter Eisenreif: Spitzbogen-Durchbrueche (Textur), helle Ober- und Unterkante."""
    eisen(2.6, 0.5, licht=0)(t)
    r = np.hypot(t.x, t.z)
    aussen = (r > 0.70) & (np.abs(t.ny) < 0.5)
    w = np.mod(np.arctan2(t.z, t.x), math.pi / 12) - math.pi / 24
    q, h = w * 0.76, t.y - LEUCHTER_Y
    loch = aussen & (np.abs(q) < 0.035) & (h > -0.035) & (h < 0.035 - np.abs(q) * 1.1)
    t.setzen(loch, "Tiefe", 0)
    t.setzen(aussen & (h > 0.040), "Eisen", 5.0)
    t.setzen(aussen & (h < -0.045), "Eisen", 4.0)
    t.setzen((t.ny > 0.7) & (np.abs(r - 0.755) < 0.012), "Eisen", 5.0)


def kronleuchter():
    n = Netz()
    n.gruppe("chain")
    spindel(n, [(0.0, -0.07), (0.15, -0.065), (0.20, -0.02), (0.20, 0.0), (0.0, 0.0)], 8, 0.0, 0.0, 0.0, "platte",
            "deckel", start=22.5)
    F.eisenring(n, Matrix.Translation((0, -0.12, 0)), 0.060, 0.042, "eisen", "oese", seg=4)
    ende = F.kette_hang(n, 0.0, -0.15, 0.0, 3, 0.29, 0.17, 0.052, "eisen", "kette", zuerst=1)
    spindel(n, [(0.0, -0.14), (0.05, -0.11), (0.095, -0.04), (0.05, 0.02), (0.0, 0.03)], 6, 0.0, ende, 0.0, "knoten",
            "knoten")
    y = LEUCHTER_Y
    n.gruppe("crown", (0.0, ende - 0.08, 0.0))
    for i in range(3):
        a = math.radians(90 + 120 * i)
        c, s = math.cos(a), math.sin(a)
        stab(n, [(0.04 * c, ende - 0.07, 0.04 * s), (0.30 * c, ende - 0.22, 0.30 * s), (0.70 * c, y + 0.02, 0.70 * s)],
             0.030, 4, "eisen", "gest%d" % i)
        F.block(n, 0.06, 0.68, -0.022, 0.022, -0.026, 0.026, "eisen", "speiche%d" % i, m=lage(0, y - 0.01, 0, gier=30 + 120 * i))
    n.ring([(0.66, y - 0.06), (0.76, y - 0.06), (0.76, y + 0.06), (0.66, y + 0.06)], 12, Matrix.Identity(4), "reif",
           F.neu("reif"), start=15, spiegeln=True)
    spindel(n, [(0.0, -0.24), (0.035, -0.17), (0.025, -0.12), (0.09, -0.03), (0.06, 0.04), (0.0, 0.07)], 6, 0.0, y, 0.0,
            "knoten", "mitte")
    anker = {}
    for i, (grad, h) in enumerate(KERZEN):
        a = math.radians(grad)
        x, z = 0.72 * math.cos(a), 0.72 * math.sin(a)
        spindel(n, [(0.0, 0.050), (0.05, 0.055), (0.085, 0.095), (0.085, 0.11), (0.0, 0.11)], 5, x, y, z, "tuelle",
                "tuelle%d" % i)
        spindel(n, [(0.0, 0.10), (0.042, 0.105), (0.038, 0.11 + h), (0.0, 0.115 + h)], 5, x, y, z, "wachs",
                "kerze%d" % i)
        anker["flame_%d" % i] = (x, y + 0.14 + h, z)
    for i in range(4):
        a = math.radians(90 * i)
        spindel(n, [(0.0, -0.22), (0.052, -0.13), (0.018, -0.08), (0.028, -0.05), (0.0, -0.05)], 4,
                0.71 * math.cos(a), y, 0.71 * math.sin(a), "zapfen", "zapfen%d" % i, start=45)

    def platte_(t):
        eisen(2.8, 0.5, licht=0)(t)
        r = np.hypot(t.x, t.z)
        t.setzen((t.ny < -0.5) & (r > 0.15), "Eisen", 4.8)
        t.setzen((t.ny < -0.5) & (np.abs(r - 0.11) < 0.02) & (np.mod(np.arctan2(t.z, t.x), math.pi / 3) < 0.35),
                 "Eisen", 5.0)

    def knoten(t):
        eisen(3.0, 0.45, licht=0)(t)
        t.setzen((t.nx < -0.3) & (t.nz > 0.2), "Eisen", 4.8)

    return n, {"platte": platte_, "eisen": eisen(2.8, 0.45, licht=4.6), "reif": reif, "knoten": knoten,
               "tuelle": eisen(3.4, 0.5, licht=5.0), "wachs": wachs(4.0), "zapfen": knoten}, anker


# ================================================================================================================ Teppich
TW, TD = 1.25, 0.82


def teppich_oben(t):
    """Abgetretener Teppich: dunkle Kante, helle Borte mit Spitzen, braunes Feld, grosser Vierpass, Flecken."""
    x, z = t.mx, t.mz
    rand = np.minimum(TW - np.abs(x), TD - np.abs(z))          # Abstand zur naechsten Kante
    s = np.full(t.n, 1.0)
    t.setzen(None, "Rost", 1.0)
    weben = np.mod(np.floor(x / (3 * PX)) + np.floor(z / (3 * PX)), 2) < 1
    t.setzen(weben & (t.rauschen(21.0, 101) > -0.1), "Altholz", 3.0)
    t.setzen(rand < 0.085, "Altholz", 1.0)
    borte = (rand >= 0.085) & (rand < 0.25)
    t.setzen(borte, "Wachsleinen", 2.0)
    lang = np.where(TW - np.abs(x) < TD - np.abs(z), z, x)    # Lauf der Borte
    zacke = borte & (np.abs(np.mod(lang, 0.22) - 0.11) * 1.15 + np.abs(rand - 0.168) < 0.085)
    t.setzen(zacke, "Altholz", 1.0)
    t.setzen(borte & (np.hypot(np.mod(lang, 0.22) - 0.11, rand - 0.168) < 0.026), "Wachsleinen", 4.0)
    t.setzen((rand >= 0.25) & (rand < 0.285), "Altholz", 0.0)
    t.setzen((rand >= 0.285) & (rand < 0.315), "Wachsleinen", 2.0)
    feld = rand >= 0.315
    # Vierpass im Spitzrauten-Feld
    raute = np.abs(x) / 0.80 + np.abs(z) / 0.46
    t.setzen(feld & (np.abs(raute - 1.0) < 0.06), "Wachsleinen", 3.0)
    t.setzen(feld & (raute < 0.94), "Altholz", 1.0)
    vier = np.zeros(t.n, bool)
    innen = np.zeros(t.n, bool)
    for dx, dz in ((0.17, 0.0), (-0.17, 0.0), (0.0, 0.14), (0.0, -0.14)):
        d = np.hypot(x - dx, z - dz)
        vier |= d < 0.145
        innen |= d < 0.095
    t.setzen(vier, "Wachsleinen", 3.0)
    t.setzen(innen, "Rost", 2.0)
    t.setzen(np.abs(x) + np.abs(z) < 0.11, "Wachsleinen", 4.0)
    t.setzen(np.abs(x) + np.abs(z) < 0.055, "Altholz", 0.0)
    for cx in (-0.66, 0.66):                                   # kleine Lilienraute an den Enden
        d = np.abs(x - cx) / 0.6 + np.abs(z) / 1.0
        t.setzen(feld & (d < 0.17), "Wachsleinen", 2.0)
        t.setzen(feld & (d < 0.075), "Altholz", 1.0)
    for cx, cz in ((-0.72, -0.36), (0.72, -0.36), (-0.72, 0.36), (0.72, 0.36)):
        t.setzen(feld & (np.abs(x - cx) + np.abs(z - cz) < 0.085), "Wachsleinen", 2.0)
    # Abgetreten: kahle, graue Kette in grossen Flecken; ein dunkler Fleck
    kahl = (t.rauschen(2.6, 102) + 0.45 * t.rauschen(9.0, 103) > 0.52)
    faden = np.mod(np.floor(z / (2 * PX)), 2) < 1
    t.setzen(kahl & faden, "Wachsleinen", 1.0)
    t.setzen(kahl & ~faden, "Altholz", 3.0)
    fleck = np.hypot((x + 0.45) / 1.4, z - 0.28) + 0.11 * t.rauschen(9.0, 104) < 0.15          # alter Wasserfleck
    t.dazu(fleck, -1.4)


def teppich_unten(t):
    """Umgeschlagene Ecke: Rueckseite, heller und gleichfoermig, mit Gewebe."""
    s = np.full(t.n, 1.6)
    s += 0.9 * (np.mod(np.floor(t.x / (3 * PX)) + np.floor(t.z / (3 * PX)), 2) < 1)
    s -= 1.0 * (t.rauschen(8.0, 105) > 0.4)
    t.setzen(None, "Wachsleinen", s)
    kante = (np.abs((t.x - 0.9) - (0.8 - t.z)) < 0.03) | (t.x < 0.93) | (t.z < 0.50)
    t.setzen(kante, "Altholz", 2.0)


def decke(n, unten, oben, y0, y1, tag, feld, rand):
    """Flacher Koerper: nur die Oberseite mit Textur, Rand und Unterseite einfarbig."""
    k = n.neu()
    U = [Vector((x, y0, z)) for x, z in unten]
    O = [Vector((x, y1, z)) for x, z in oben]
    n.flaeche(k, O, tag, F.neu(feld), [(x, z) for x, z in oben])
    n.flaeche(k, U[::-1], tag, flach("Altholz", 0))
    for i in range(len(U)):
        j = (i + 1) % len(U)
        n.flaeche(k, [U[i], U[j], O[j], O[i]], tag, flach(*rand))


def teppich():
    n = Netz()
    n.gruppe("body")
    aussen = [(-TW, -TD), (TW, -TD), (TW, 0.44), (0.88, TD), (-TW, TD)]
    b = 0.016
    innen = [(-TW + b, -TD + b), (TW - b, -TD + b), (TW - b, 0.44 - b * 0.4), (0.88 - b * 0.4, TD - b), (-TW + b, TD - b)]
    decke(n, aussen, innen, 0.002, 0.018, "teppich", "decke", ("Altholz", 1))
    # umgeschlagene Ecke (Dreieck, flach auf dem Teppich)
    drei = [(TW, 0.44), (0.88, TD), (0.90, 0.46)]
    decke(n, drei, drei, 0.019, 0.030, "umschlag", "ecke", ("Altholz", 2))
    for s in (-1, 1):
        for i in range(8):
            z = -0.71 + i * 0.205
            if s > 0 and z > 0.40:
                continue
            a, c = sorted((s * (TW - 0.008), s * (TW + 0.10 + 0.012 * ((i * 3) % 4))))
            F.block(n, a, c, 0.002, 0.010, z - 0.052, z + 0.052, "franse", "franse%d" % i, verdeckt=("-y",),
                    ersatz=("Altholz", 1), daten=i)

    def franse(t):
        s = np.full(t.n, 2.6)
        s += (M.zufall(t.daten * 3.1) - 0.5) * 1.2
        s[np.mod(t.z, 3 * PX) < 1.2 * PX] -= 2.4
        t.setzen(None, "Wachsleinen", s)

    return n, {"teppich": teppich_oben, "umschlag": teppich_unten, "franse": franse}, {}


# ================================================================================================================ Regal
def buch(n, x0, x1, y0, y1, z0, z1, farbe, m=None, daten=0, feld="buch"):
    """Stehendes Buch im Regal: Ruecken (+z) und Deckel in der Einbandfarbe, oben Schnitt."""
    F.block(n, x0, x1, y0, y1, z0, z1, farbe, feld, m=m, daten=daten, verdeckt=("-y", "-z"), ersatz=("Altholz", 1))


def einband(reihe, stufe):
    def maler(t):
        s = np.full(t.n, float(stufe))
        s += 0.7 * (t.rauschen(19.0, 111) > 0.25)
        t.setzen(None, reihe, s)
        ruecken = t.nz > 0.7
        h = t.v1 - t.v0
        for q in (0.14, 0.26, 0.82):
            t.setzen(ruecken & (np.abs(t.v - t.v0 - q * h) < PX), "Wachsleinen", 2.0)
        t.setzen(ruecken & (t.u - t.u0 < PX), reihe, max(stufe - 2.0, 0))
        oben = t.ny > 0.7
        t.setzen(oben, "Wachsleinen", 2.0 + 1.0 * (t.rauschen(40.0, 112) > 0))
        t.setzen(oben & ((t.u - t.u0 < PX) | (t.u1 - t.u < PX)), reihe, stufe)
    return maler


def rolle(t):
    s = np.full(t.n, 3.0)
    s += 0.8 * (t.rauschen(16.0, 113) > 0.2)
    t.setzen(None, "Wachsleinen", s)
    stirn = np.abs(t.nz) > 0.8
    t.setzen(stirn, "Wachsleinen", 4.0)
    t.setzen(stirn & (np.mod(t.rauschen(30.0, 114) * 3, 1.0) < 0.4), "Altholz", 3.0)
    t.setzen((np.abs(t.nz) < 0.3) & (np.abs(t.z - 0.03) < 0.02), "Rost", 1.0)


def regal_rueck(t):
    holz(2.0, "v", bretter=0.17, kante="")(t)


def regal_wange(t):
    holz(4.8, "v", kante="uv")(t)
    seite = np.abs(t.nx) > 0.7
    innen = M.spitzbogen(t.z, t.y, 0.0, 0.30, 0.20, 1.72)
    aussen = M.spitzbogen(t.z, t.y, 0.0, 0.30, 0.20, 1.72, 0.035)
    t.setzen(seite & aussen, "Altholz", 6.0)
    t.setzen(seite & innen, "Altholz", 2.6)


def regal_giebel(t):
    holz(5.0, "u", kante="")(t)
    loch = np.zeros(t.n, bool)
    for dx, dy in ((0.0, 0.035), (-0.033, -0.022), (0.033, -0.022)):
        loch |= np.hypot(t.x - dx, t.y - 2.155 - dy) < 0.035
    t.setzen(loch & (t.nz > 0.7), "Tiefe", 0)


def regal():
    n = Netz()
    n.gruppe("body")
    for s, nm in ((-1, "l"), (1, "r")):
        a, b = sorted((s * 0.69, s * 0.77))
        zug(n, [(-0.23, 0.0), (0.23, 0.0), (0.23, 2.06), (0.0, 2.32), (-0.23, 2.06)], a, b, "wange", "wange",
            still=(0, 4), seite=("Altholz", 2), teilen=True)
        spindel(n, [(0.0, 2.30), (0.030, 2.33), (0.050, 2.38), (0.0, 2.45)], 4, s * 0.73, 0.0, 0.0, "knauf",
                "knauf" + nm, start=45)
    for i, y in enumerate((0.10, 0.63, 1.16, 1.66)):
        kloetze(n, -0.69, 0.69, y, y + 0.05, -0.21, 0.23, "brett", "brett",
                verdeckt=("-x", "+x", "-z", "-y" if i < 3 else "+y"), ersatz=("Altholz", 3), daten=i)
    kloetze(n, -0.69, 0.69, 2.02, 2.09, -0.23, 0.24, "brett", "deckel", verdeckt=("-x", "+x", "-z", "+y"), daten=5,
            ersatz=("Altholz", 3))
    kloetze(n, -0.69, 0.69, 0.0, 0.10, 0.14, 0.19, "brett", "fussblende", verdeckt=("-x", "+x", "-y", "-z"), daten=6)
    platte(n, [(-0.69, 0.02), (0.69, 0.02), (0.69, 2.04), (-0.69, 2.04)], -0.23, -0.20, "rueck", "rueck",
           hinten=("Altholz", 1))
    platte(n, [(-0.40, 2.09), (0.40, 2.09), (0.0, 2.36)], 0.14, 0.19, "giebel", "giebel")
    # Fach 0 (unten): zwei Kruege und eine Kiste
    spindel(n, [(0.0, 0.0), (0.12, 0.0), (0.19, 0.10), (0.17, 0.24), (0.08, 0.31), (0.09, 0.37), (0.0, 0.37)], 7,
            -0.42, 0.15, 0.0, "krug", "krug0")
    spindel(n, [(0.0, 0.0), (0.09, 0.0), (0.14, 0.08), (0.12, 0.19), (0.06, 0.24), (0.075, 0.28), (0.0, 0.28)], 7,
            -0.02, 0.15, 0.04, "krug2", "krug1")
    kloetze(n, 0.22, 0.62, 0.15, 0.36, -0.16, 0.15, "kiste", "kiste", verdeckt=("-y",))
    kloetze(n, 0.21, 0.63, 0.36, 0.40, -0.17, 0.16, "kistendeckel", "kdeckel")
    # Fach 1: Buecherreihe, eins schraeg, zwei liegend
    x = -0.66
    farben = ("einb_a", "einb_b", "einb_c", "einb_a", "einb_c", "einb_b", "einb_a")
    for i, (b_, h) in enumerate(((0.085, 0.40), (0.060, 0.34), (0.095, 0.42), (0.055, 0.31), (0.075, 0.38),
                                 (0.065, 0.36), (0.085, 0.33))):
        buch(n, x, x + b_ - 0.004, 0.68, 0.68 + h, -0.14, 0.13 - 0.02 * (i % 2), farben[i], daten=i)
        x += b_
    ab = len(n.flaechen)
    buch(n, 0.0, 0.07, 0.0, 0.36, -0.14, 0.11, "einb_b", daten=9)
    gedreht(n, ab, lage(x + 0.015, 0.685, 0.0) @ Matrix.Rotation(math.radians(17), 4, "Z"))
    buch(n, 0.22, 0.62, 0.68, 0.76, -0.14, 0.12, "einb_c", daten=10)
    buch(n, 0.26, 0.59, 0.76, 0.83, -0.12, 0.12, "einb_a", daten=11)
    # Fach 2: Schaedel und Schriftrollen
    F.kleinschaedel(n, lage(-0.40, 1.21, 0.03, gier=16), massstab=1.15)
    for i, (x_, y_) in enumerate(((0.13, 1.262), (0.25, 1.262), (0.37, 1.262), (0.19, 1.362), (0.31, 1.362))):
        stab(n, [(x_, y_, -0.14), (x_, y_, 0.19 - 0.02 * (i % 3))], 0.055, 6, "rolle", "rolle%d" % i)
    buch(n, -0.13, -0.05, 1.21, 1.50, -0.14, 0.10, "einb_c", daten=12)
    # Fach 3 (oben): Deckelkrug, Flaschen, liegende Folianten
    spindel(n, [(0.0, 0.0), (0.09, 0.0), (0.135, 0.09), (0.11, 0.18), (0.12, 0.20), (0.04, 0.25), (0.0, 0.27)], 7,
            0.42, 1.71, 0.0, "krug", "krug3")
    for i, (x_, h) in enumerate(((-0.50, 0.29), (-0.36, 0.24))):
        spindel(n, [(0.0, 0.0), (0.060, 0.0), (0.060, h * 0.58), (0.022, h * 0.75), (0.028, h), (0.0, h)], 6,
                x_, 1.71, 0.05, "flasche", "flasche%d" % i)
    buch(n, -0.20, 0.20, 1.71, 1.80, -0.14, 0.13, "einb_b", daten=13)
    buch(n, -0.16, 0.18, 1.80, 1.87, -0.12, 0.12, "einb_c", daten=14)

    def kiste(t):
        holz(4.2, "u", bretter=0.07, kante="uv")(t)
        vorn = t.nz > 0.7
        band = vorn & ((np.abs(t.x - 0.30) < 0.018) | (np.abs(t.x - 0.54) < 0.018))
        t.setzen(band, "Eisen", 3.0)
        t.setzen(vorn & (np.hypot(t.x - 0.42, t.y - 0.34) < 0.028), "Eisen", 5.0)

    def flasche(t):
        s = np.full(t.n, 1.6)
        s[(t.nx < -0.3) & (t.nz > 0.1)] += 2.4
        t.setzen(None, "Ranke", s)
        t.setzen(t.ny > 0.7, "Altholz", 5.0)

    return n, {"wange": regal_wange, "brett": holz(5.0, "u", kante="v"), "rueck": regal_rueck,
               "giebel": regal_giebel, "knauf": holz(5.6, "u", kante=""), "krug": ton(4.6, band=None),
               "krug2": ton(3.0), "kiste": kiste, "kistendeckel": holz(5.2, "u", kante="uv"),
               "einb_a": einband("Altholz", 2.6), "einb_b": einband("Rost", 1.4), "einb_c": einband("Ranke", 2.0),
               "rolle": rolle, "flasche": flasche, "kleinkopf": M.kleinschaedel()}, {}


# ================================================================================================================ Betbank
def wange_maler(t):
    holz(3.6, "v", kante="uv")(t)
    seite = np.abs(t.nx) > 0.7
    innen = M.spitzbogen(t.z, t.y, 0.02, 0.10, 0.22, 0.34)
    aussen = M.spitzbogen(t.z, t.y, 0.02, 0.10, 0.22, 0.34, 0.035)
    t.setzen(seite & aussen, "Altholz", 6.4)
    t.setzen(seite & innen, "Altholz", 2.0)
    mitte = seite & innen & (np.abs(t.z - 0.02) < PX * 1.2) & (t.y < 0.40)
    t.setzen(mitte, "Altholz", 4.6)
    for dz, dy in ((0.0, 0.035), (-0.035, -0.022), (0.035, -0.022)):
        t.setzen(seite & (np.hypot(t.z + 0.15 - dz, t.y - 0.90 - dy) < 0.032), "Altholz", 2.0)


def betbank():
    n = Netz()
    n.gruppe("body")
    for s, nm in ((-1, "l"), (1, "r")):
        a, b = sorted((s * 0.86, s * 0.94))
        F.strang(n, [(-0.25, 0.0), (0.26, 0.0), (0.26, 0.55), (0.14, 0.68), (-0.25, 0.68)], a, b, "wange", "unter" + nm)
        F.strang(n, [(-0.25, 0.68), (-0.05, 0.68), (-0.05, 0.99), (-0.15, 1.15), (-0.25, 0.99)], a, b, "wange",
                 "ober" + nm)
        spindel(n, [(0.0, 1.13), (0.030, 1.17), (0.058, 1.22), (0.030, 1.26), (0.0, 1.30)], 4, s * 0.90, 0.0, -0.15,
                "knauf", "knauf" + nm, start=45)
        # Traeger der Kniebank
        F.strang(n, [(-0.56, 0.0), (-0.25, 0.0), (-0.25, 0.22), (-0.50, 0.17), (-0.56, 0.14)], a, b, "wange", "tr" + nm)
    kloetze(n, -0.86, 0.86, 0.42, 0.48, -0.17, 0.25, "sitz", "sitz", verdeckt=("-x", "+x"))
    kloetze(n, -0.86, 0.86, 0.31, 0.42, 0.17, 0.21, "brett", "zarge", verdeckt=("-x", "+x"), daten=2)
    kloetze(n, -0.86, 0.86, 0.10, 0.18, -0.19, -0.14, "brett", "riegel", verdeckt=("-x", "+x"), daten=3)
    # Rueckenlehne: sieben spitze Bretter mit Luecken, oben das Pult fuer die Reihe dahinter
    for i in range(7):
        x = -0.72 + i * 0.24
        platte(n, [(x - 0.085, 0.48), (x + 0.085, 0.48), (x + 0.085, 0.82), (x, 0.93), (x - 0.085, 0.82)], -0.19, -0.14,
               "lehne", "lehne%d" % i, daten=i)
    kloetze(n, -0.86, 0.86, 0.91, 0.98, -0.20, -0.12, "brett", "holm", verdeckt=("-x", "+x"), daten=4)
    F.strang(n, [(-0.38, 0.955), (-0.17, 0.985), (-0.17, 1.025), (-0.38, 0.995)], -0.86, 0.86, "pult", "pult")
    kloetze(n, -0.86, 0.86, 0.985, 1.02, -0.40, -0.37, "brett", "leiste", verdeckt=("-x", "+x"), daten=6)
    kloetze(n, -0.86, 0.86, 0.16, 0.22, -0.56, -0.33, "brett", "knie", verdeckt=("-x", "+x"), daten=7)
    F.loft(n, [[(x, 0.22, z) for x, z in ((-0.62, -0.54), (0.62, -0.54), (0.62, -0.35), (-0.62, -0.35))],
               [(x, 0.262, z) for x, z in ((-0.58, -0.52), (0.58, -0.52), (0.58, -0.37), (-0.58, -0.37))]],
           "polster", "polster", unten_flach=("Altholz", 1))
    # Gesangbuch auf dem Sitz
    F.block(n, 0.34, 0.60, 0.48, 0.545, -0.04, 0.16, "gesang", "gb", m=None)

    def polster(t):
        tuch(2.0, 0.19)(t)
        t.setzen((np.abs(np.abs(t.x) - 0.30) < 0.012), "Altholz", 2.0)

    def gesang(t):
        t.setzen(None, "Ranke", 2.0)
        seite = (np.abs(t.ny) < 0.5) & (t.y > 0.492) & (t.y < 0.533)
        t.setzen(seite, "Wachsleinen", 3.0 + (np.mod(t.y, 2 * PX) < PX))
        oben = t.ny > 0.7
        t.setzen(oben & ((np.abs(t.x - 0.47) < PX * 1.2) & (np.abs(t.z - 0.06) < 0.055) |
                         (np.abs(t.z - 0.035) < PX * 1.2) & (np.abs(t.x - 0.47) < 0.035)), "Wachsleinen", 3.0)

    return n, {"wange": wange_maler, "knauf": holz(5.8, "u", kante=""), "sitz": holz(4.2, "u", bretter=0.21, kante="v"),
               "brett": holz(3.6, "u", kante="v"), "lehne": holz(4.0, "v", kante="uv"),
               "pult": holz(4.6, "u", kante="v"), "polster": polster, "gesang": gesang}, {}


# ========================================================================================================= Buecherstapel
def foliant(n, m, w, d, h, farbe, feld, daten=0, unterseite=False):
    """Liegendes Buch um den Ursprung (Unterseite y = 0): zwei Deckel mit Ueberstand, dazwischen der Block mit
    Schnitt (vorn und seitlich hell), Ruecken hinten."""
    ab = len(n.flaechen)
    dk = min(0.018, h * 0.22)
    F.block(n, -w / 2, w / 2, 0.0, dk, -d / 2, d / 2, farbe, feld + "u", verdeckt=() if unterseite else ("-y",),
            ersatz=("Altholz", 1), daten=daten)
    F.block(n, -w / 2 + 0.018, w / 2 - 0.018, dk, h - dk, -d / 2, d / 2 - 0.018, "schnitt_" + farbe, feld + "s",
            verdeckt=("-y", "+y"), ersatz=("Altholz", 1), daten=daten)
    F.block(n, -w / 2, w / 2, h - dk, h, -d / 2, d / 2, farbe, feld + "o", daten=daten)
    gedreht(n, ab, m)


def deckel_maler(reihe, stufe):
    def maler(t):
        s = np.full(t.n, float(stufe))
        a = t.rauschen(15.0, 121)
        s += 0.8 * (a > 0.25) - 0.8 * (a < -0.3)
        t.setzen(None, reihe, s)
        oben = np.abs(t.ny) > 0.7
        rand = np.minimum(np.minimum(t.u - t.u0, t.u1 - t.u), np.minimum(t.v - t.v0, t.v1 - t.v))
        t.setzen(oben & (rand < 1.2 * PX), reihe, stufe + 1.6)                      # helle Deckelkante
        t.setzen(oben & (np.abs(rand - 0.035) < 0.6 * PX), reihe, max(stufe - 1.4, 0))
        mitte = oben & (np.abs(t.mx) + np.abs(t.mz) < 0.035)
        t.setzen(mitte, "Eisen", 5.0)
        t.setzen(oben & (rand < 0.045) & (np.abs(t.mx) > 0.06) & (np.abs(t.mz) > 0.06), "Eisen", 4.0)   # Eckbeschlag
    return maler


def schnitt_maler(reihe, stufe):
    def maler(t):
        s = np.full(t.n, 5.0)
        s -= 2.2 * (np.mod(t.my, 2 * PX) < PX)
        s += 0.8 * (t.rauschen(12.0, 122) > 0.3)
        t.setzen(None, "Wachsleinen", s)
        t.setzen(t.nz < -0.7, reihe, stufe)                                         # Ruecken (hinten)
    return maler


def seiten(t):
    """Aufgeschlagene Seite: Pergament mit Zeilen und einer Initiale."""
    s = np.full(t.n, 3.8)
    s -= 0.8 * (t.rauschen(8.0, 123) > 0.3)
    t.setzen(None, "Wachsleinen", s)
    oben = t.ny > 0.5
    zeile = oben & (np.mod(t.mz + 0.01, 0.042) < PX * 1.3) & (np.abs(t.mx) > 0.025) & (np.abs(t.mx) < 0.14) & \
        (np.abs(t.mz) < 0.10)
    t.setzen(zeile & (t.rauschen(30.0, 124) > -0.35), "Altholz", 4.0)
    t.setzen(oben & (np.abs(t.mx + 0.12) < 0.022) & (np.abs(t.mz + 0.07) < 0.025), "Rost", 2.0)
    t.setzen(oben & (np.abs(t.mx) < 0.012), "Wachsleinen", 1.0)


def buecherstapel():
    n = Netz()
    n.gruppe("body")
    farben = ("einb_a", "einb_b", "einb_c")
    y = 0.0
    for i, (w, d, h, gier, dx, dz, f) in enumerate(((0.44, 0.33, 0.115, 8, 0.0, 0.0, 0), (0.40, 0.30, 0.095, -14, 0.015, 0.0, 1),
                                                    (0.42, 0.31, 0.120, 3, -0.02, 0.01, 2),
                                                    (0.34, 0.27, 0.085, 21, 0.01, -0.01, 0),
                                                    (0.37, 0.28, 0.100, -7, -0.01, 0.0, 1),
                                                    (0.32, 0.25, 0.095, 12, 0.02, 0.0, 2),
                                                    (0.35, 0.27, 0.090, -18, -0.015, 0.01, 0),
                                                    (0.30, 0.24, 0.105, 6, 0.01, -0.005, 1),
                                                    (0.27, 0.21, 0.080, 27, -0.01, 0.0, 2))):
        foliant(n, lage(-0.18 + dx, y, -0.04 + dz, gier=gier), w, d, h, farben[f], "a%d" % i, daten=i)
        y += h
    y2 = 0.0
    for i, (w, d, h, gier, f) in enumerate(((0.38, 0.29, 0.10, -20, 2), (0.34, 0.26, 0.085, -8, 0))):
        foliant(n, lage(0.27, y2, 0.03, gier=gier), w, d, h, farben[f], "b%d" % i, daten=7 + i)
        y2 += h
    # aufgeschlagenes Buch auf dem kleinen Stapel
    ab = len(n.flaechen)
    F.block(n, -0.20, 0.20, 0.0, 0.014, -0.135, 0.135, "einb_b", "offen_d", verdeckt=("-y",), ersatz=("Altholz", 1))
    for s in (-1, 1):
        um = [(0.004, 0.014), (0.182, 0.014), (0.175, 0.040), (0.10, 0.062), (0.035, 0.064), (0.004, 0.034)]
        um = [(s * x, y_) for x, y_ in um]
        if s < 0:
            um = um[::-1]
        platte(n, um[:3] + um[3:], -0.122, 0.122, "seiten", "seite%d" % (s + 1))
    teil(n, ab, Matrix.Identity(4))
    gedreht(n, ab, lage(0.27, y2, 0.03, gier=14, nick=0))
    # angelehntes Buch vorn
    foliant(n, lage(-0.14, 0.027, 0.215, gier=-6) @ Matrix.Rotation(math.radians(-74), 4, "X")
            @ Matrix.Translation((0.0, -0.03, 0.15)), 0.27, 0.34, 0.075, "einb_a", "lehn", daten=12, unterseite=True)
    maler = {"einb_a": deckel_maler("Altholz", 3.0), "einb_b": deckel_maler("Rost", 1.2),
             "einb_c": deckel_maler("Ranke", 2.0), "schnitt_einb_a": schnitt_maler("Altholz", 3.0),
             "schnitt_einb_b": schnitt_maler("Rost", 1.2), "schnitt_einb_c": schnitt_maler("Ranke", 2.0),
             "seiten": seiten}
    return n, maler, {}


# ============================================================================================================== Grabkreuz
KREUZ = 5.5                      # Grundstufe (Reihe Stein) des Grabkreuzes: deutlich dunkler als die Wand


def grabstein(basis=11.6, moos=True):
    def maler(t):
        M.stein(basis, kante=True, bruch=0.6)(t)
        if moos:
            unten = t.y < 0.34 + 0.16 * t.rauschen(9.0, 131)
            t.setzen(unten & (t.rauschen(11.0, 132) > 0.05), "Ranke", 2.0)
            t.setzen(unten & (t.rauschen(17.0, 133) > 0.45), "Ranke", 3.0)
            oben = (t.ny > 0.6) & (t.rauschen(10.0, 134) > 0.2)
            t.setzen(oben, "Ranke", 3.0)
    return maler


def erde(t):
    s = np.full(t.n, 2.0)
    a = t.rauschen(9.0, 135)
    s += 1.0 * (a > 0.2) - 1.0 * (a < -0.2)
    t.setzen(None, "Altholz", s)
    t.setzen((t.rauschen(14.0, 136) > 0.55), "Stein", 8.0)
    t.setzen((t.rauschen(7.0, 137) > 0.45) & (t.y < 0.09), "Ranke", 2.0)


def sockel_maler(t):
    grabstein(10.4)(t)
    vorn = t.nz > 0.7
    for y, breit in ((0.165, 0.15), (0.12, 0.19)):
        zeile = vorn & (np.abs(t.y - y) < PX * 1.2) & (np.abs(t.x) < breit)
        t.setzen(zeile & (np.mod(t.x * 23.0, 1.0) < 0.72), "Stein", 5.0)


def grabkreuz_netz(form="kreuz"):
    n = Netz()
    n.gruppe("body")
    F.loft(n, [F.oval(0.0, 0.46, 0.60, 0.22, 8, 0.0, 0.02), F.oval(0.09, 0.36, 0.47, 0.14, 8, 0.0, 0.02),
               F.oval(0.15, 0.20, 0.28, 0.07, 8, 0.0, 0.04)], "erde", "huegel", spitze=(0.02, 0.17, 0.08),
           unten_flach=("Altholz", 0))
    for i, (x, z, r) in enumerate(((-0.34, 0.30, 0.075), (0.36, 0.14, 0.06), (0.18, 0.55, 0.05))):
        F.loft(n, [F.oval(0.0, r, r, r * 0.8, 5, x, z, faktoren=(1.0, 0.8)), F.oval(r * 0.9, r * 0.6, r * 0.7, r * 0.5, 5, x, z)],
               "stein", "brocken%d" % i, spitze=(x, r * 1.25, z), unten_flach=("Stein", 4))
    F.strang(n, [(-0.36, 0.0), (0.02, 0.0), (0.02, 0.21), (-0.04, 0.27), (-0.30, 0.27), (-0.36, 0.21)], -0.27, 0.27,
             "sockel", "sockel")
    ab = len(n.flaechen)
    z0, z1 = -0.245, -0.095
    if form == "kreuz":
        platte(n, [(-0.11, 0.24), (0.11, 0.24), (0.095, 1.19), (-0.095, 1.19)], z0, z1, "stein", "schaft")
        platte(n, [(-0.40, 1.11), (0.40, 1.11), (0.40, 1.29), (-0.40, 1.29)], z0 + 0.008, z1 + 0.008, "stein", "balken")
        platte(n, [(-0.095, 1.29), (0.095, 1.29), (0.095, 1.53), (-0.095, 1.53)], z0, z1, "stein", "kopf")
        for i, (cx, cy, rot) in enumerate(((0.0, 1.585, 0), (0.44, 1.20, -90), (-0.44, 1.20, 90))):
            m = Matrix.Translation((cx, cy, 0)) @ Matrix.Rotation(math.radians(rot), 4, "Z")
            um = [(-0.14, -0.045), (0.0, -0.10), (0.14, -0.045), (0.14, 0.05), (0.0, 0.15), (-0.14, 0.05)]
            platte(n, um, z0 - 0.012, z1 + 0.014, "kleeblatt", "ende%d" % i, m=m)
        R0, R1 = 0.235, 0.320
        for i in range(12):
            a0, a1 = math.radians(30 * i), math.radians(30 * (i + 1))
            um = [(R0 * math.cos(a0), 1.20 + R0 * math.sin(a0)), (R1 * math.cos(a0), 1.20 + R1 * math.sin(a0)),
                  (R1 * math.cos(a1), 1.20 + R1 * math.sin(a1)), (R0 * math.cos(a1), 1.20 + R0 * math.sin(a1))]
            platte(n, um, z0 + 0.028, z1 - 0.028, "stein", "ring%d" % (i % 3))
    else:                                                             # Variante ohne Kreuz (Regel 37): Stele
        platte(n, [(-0.33, 0.24), (0.33, 0.24), (0.33, 1.02), (0.20, 1.27), (0.0, 1.45), (-0.20, 1.27), (-0.33, 1.02)],
               z0, z1, "stele", "stele")
    mm = Matrix.Translation((0, 0.25, -0.17)) @ Matrix.Rotation(math.radians(5.5), 4, "Z") @ \
        Matrix.Rotation(math.radians(-4), 4, "X") @ Matrix.Translation((0, -0.25, 0.17))
    gedreht(n, ab, mm)

    def stein_kreuz(t):
        grabstein(KREUZ)(t)
        vorn = t.nz > 0.7
        saum = vorn & ((t.u - t.u0 < 2.6 * PX) | (t.u1 - t.u < 2.6 * PX) | (t.v - t.v0 < 1.2 * PX))
        t.setzen(saum, "Stein", KREUZ + 6.5)                                        # helle Fase: Umriss aus 9 m
        t.setzen(vorn & (np.abs(t.x) < PX * 1.2) & (t.y > 0.34) & (t.y < 1.02), "Stein", KREUZ - 2.5)
        t.setzen(np.abs(t.nx) > 0.7, "Stein", KREUZ - 2.0)                          # Seiten dunkel: klare Kontur

    def kleeblatt(t):
        grabstein(KREUZ + 0.8, moos=False)(t)
        vorn = np.abs(t.nz) > 0.7
        rand = vorn & ((t.u - t.u0 < 2.6 * PX) | (t.u1 - t.u < 2.6 * PX) | (t.v - t.v0 < 2.6 * PX))
        t.setzen(rand, "Stein", KREUZ + 7.0)
        for c0, c1 in ((0.0, 1.60), (0.455, 1.20), (-0.455, 1.20)):
            t.setzen(vorn & (np.hypot(t.x - c0, t.y - c1) < 0.050), "Stein", KREUZ + 4.0)
            t.setzen(vorn & (np.hypot(t.x - c0, t.y - c1) < 0.024), "Tiefe", 0)
        t.setzen(np.abs(t.nx) > 0.7, "Stein", KREUZ - 1.5)

    def stele(t):
        grabstein(11.4)(t)
        vorn = t.nz > 0.7
        innen = M.spitzbogen(t.x, t.y, 0.0, 0.42, 0.40, 0.86)
        aussen = M.spitzbogen(t.x, t.y, 0.0, 0.42, 0.40, 0.86, 0.045)
        t.setzen(vorn & aussen, "Stein", 13.0)
        t.setzen(vorn & innen, "Stein", 7.6)
        for y in (0.84, 0.74, 0.64, 0.54):
            zeile = vorn & (np.abs(t.y - y) < PX * 1.2) & (np.abs(t.x) < 0.14)
            t.setzen(zeile & (np.mod(t.x * 19.0 + y * 7, 1.0) < 0.7), "Stein", 4.0)

    return n, {"erde": erde, "stein": stein_kreuz, "sockel": sockel_maler, "kleeblatt": kleeblatt, "stele": stele}, {}


def grabkreuz():
    return grabkreuz_netz("kreuz" if MOTIV[0] else "stele")


STUECKE = {"kamin": kamin, "karren": karren, "kronleuchter": kronleuchter, "teppich": teppich, "regal": regal,
           "betbank": betbank, "buecherstapel": buecherstapel, "grabkreuz": grabkreuz}
OHNE_BODEN = ("kronleuchter",)


def bauen(name, ordner, schattiert=True):
    netz, maler, anker = STUECKE[name]()
    os.makedirs(ordner, exist_ok=True)
    z = PB.bauen(netz, name, PALETTE, maler, ordner, schattiert=schattiert, boden=name not in OHNE_BODEN,
                 max_farben=32, exportieren=False)
    leer_ = []
    for nm, p in anker.items():                                     # Ansatzpunkte als leere Knoten
        e = bpy.data.objects.new("anchor_" + nm, None)
        bpy.context.scene.collection.objects.link(e)
        eltern = next((o for o in z["objekte"] if o.name.split(".")[0] == ("crown" if nm.startswith("flame") else "body")),
                      None)
        dp = netz.drehpunkte.get("crown" if nm.startswith("flame") else "body", Vector((0, 0, 0)))
        e.parent = eltern
        e.location = psx.G(Vector(p) - dp)
        leer_.append(e)
    psx.export_glb(z["objekte"] + leer_, os.path.join(ordner, name + ".glb"))
    if anker:
        z["anker"] = {"anchor_" + k: [round(float(c), 3) for c in v] for k, v in anker.items()}
    z["leer"] = leer_
    return z


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    ordner = argv[argv.index("--ordner") + 1] if "--ordner" in argv else os.path.join(HIER, "modell")
    nur = argv[argv.index("--nur") + 1].split(",") if "--nur" in argv else list(STUECKE)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    liste = []
    for name in nur:
        z = bauen(name, ordner, schattiert="--flach" not in argv)
        print("MODELL %s masse=%s unten=%s dreiecke=%d atlas=%s ppm=%.1f farben=%d knoten=%s" % (
            name, z["masse"], z["unten"], z["dreiecke"], z["atlas"], z["ppm"], z["farben"], z["knoten"]))
        for o in z["leer"] + z["objekte"]:
            bpy.data.objects.remove(o)
        del z["leer"]
        liste.append(z)
    pfad = os.path.join(ordner, "kennzahlen.json")
    if "--nur" in argv and os.path.exists(pfad):
        alt = {e["name"]: e for e in json.load(open(pfad, encoding="utf-8"))}
        for z in liste:
            alt[z["name"]] = {k: v for k, v in z.items() if k != "objekte"}
        liste = [alt[n] for n in STUECKE if n in alt]
    PB.kennzahlen_schreiben(liste, pfad)


if __name__ == "__main__":
    main()
