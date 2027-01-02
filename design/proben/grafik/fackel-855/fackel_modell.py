"""Wandfackel mit Halter (Issue #855, erster Teil): zwei Fassungen als Probestueck.

Aufruf: blender --background --python-exit-code 1 --python fackel_modell.py [-- --ordner ZIEL --flach]
Schreibt fackel_a.glb/.png, fackel_b.glb/.png und kennzahlen.json nach modell/. --flach: ohne gebackene Schattierung
(Vergleichsbild nach Art Bible, Regel 33).

Achsen wie im Spiel (x seitlich, y oben, z aus der Wand heraus). Ursprung: auf der Wandflucht (z = 0, flache Rueckseite),
y = 0 ist der Boden. Leere Knoten "flame" (Fuss der Flamme) und "light" (Lichtquelle, 10 cm darueber).

A "Pflock": Wandfackel auf einem Jaegerpflock (unten angespitzt) in zwei Eisenringen vor einem Spitzbogen-Blech.
B "Pechkorb": geschmiedeter Feuerkorb aus sechs Staeben mit Dornen auf einem Wandarm, darin Pechscheite und Glut.
"""
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

HIER = os.path.dirname(os.path.abspath(__file__))
WURZEL = os.path.abspath(os.path.join(HIER, "..", "..", "..", ".."))
sys.path.insert(0, os.path.join(WURZEL, "tools", "models"))
sys.dont_write_bytecode = True
import prop_bausteine as PB  # noqa: E402
import prop_formen as F  # noqa: E402
import prop_maler as M  # noqa: E402
import psx  # noqa: E402
from prop_bausteine import Netz, lage, flach  # noqa: E402

PALETTE = PB.palette_laden(os.path.join(HIER, "palette.json"))
PX = M.PX
PB.ATLAS_GROESSEN = ((64, 64),)          # Richtwert Requisiten: Textur 64 x 64, nie groesser


def baum_mit_wand(netz, boden):
    """Wie PB._baum, dazu die Wand hinter dem Stueck fuer die Verdeckung (kein Boden: das Stueck haengt)."""
    verts, tris = [], []
    for f in netz.flaechen:
        o = len(verts)
        verts.extend(tuple(p) for p in f["pts"])
        tris.extend((o, o + i, o + i + 1) for i in range(1, len(f["pts"]) - 1))
    ohne = BVHTree.FromPolygons(verts, tris)
    o = len(verts)
    verts.extend([(-2, 0, -0.002), (2, 0, -0.002), (2, 4, -0.002), (-2, 4, -0.002)])
    tris.extend([(o, o + 1, o + 2), (o, o + 2, o + 3)])
    return ohne, BVHTree.FromPolygons(verts, tris)


PB._baum = baum_mit_wand


# ================================================================================================================ Maler
def randabstand(x, y, umriss):
    """Abstand je Texel zum naechsten Kantenstueck des Umrisses [(x, y)]."""
    d = np.full(len(x), 9.0)
    for (x0, y0), (x1, y1) in zip(umriss, umriss[1:] + umriss[:1]):
        dx, dy = x1 - x0, y1 - y0
        k = np.clip(((x - x0) * dx + (y - y0) * dy) / (dx * dx + dy * dy), 0, 1)
        d = np.minimum(d, np.hypot(x - x0 - k * dx, y - y0 - k * dy))
    return d


def platte(umriss, niete, mitte_y):
    """Wandblech: dunkles Eisen, Fase ringsum (oben hell, unten dunkel), Niete mit Rostfahne darunter."""
    def maler(t):
        M.eisen(1.9, rost=0.46)(t)
        vorn = t.nz > 0.7
        d = randabstand(t.x, t.y, umriss)
        rand = vorn & (d < 1.4 * PX)
        t.setzen(rand & (t.y >= mitte_y), "Rusteisen", 4.4)
        t.setzen(rand & (t.y < mitte_y), "Rusteisen", 3.0)
        t.setzen(vorn & (d >= 1.4 * PX) & (d < 2.6 * PX), "Rusteisen", 0.9)
        for nx, ny in niete:
            fahne = vorn & (np.abs(t.x - nx) < 0.9 * PX) & (t.y < ny) & (t.y > ny - 5 * PX)
            t.setzen(fahne, "Rost", 1.0)
            kopf = vorn & (np.abs(t.x - nx) < 1.1 * PX) & (np.abs(t.y - ny) < 1.1 * PX)
            t.setzen(kopf, "Rusteisen", 4.8)
            t.setzen(vorn & (np.abs(t.x - nx) < 1.1 * PX) & (np.abs(t.y - ny + 1.6 * PX) < 0.6 * PX), "Rusteisen", 0.3)
    return maler


def eisen_kante(stufe=2.6, rost=0.38):
    """Schmiedeeisen mit heller Oberkante: der Stab hebt sich von der dunklen Wand ab."""
    def maler(t):
        M.eisen(stufe, rost=rost)(t)
        t.setzen((np.abs(t.ny) < 0.5) & (t.u - t.u0 < 1.2 * PX), "Rusteisen", 4.2)
        t.setzen(t.ny > 0.7, "Rusteisen", 4.4)
    return maler


def entlang(t, b, winkel):
    """Koordinate entlang der geneigten Fackelachse (0 am Fusspunkt b, Neigung winkel in Grad)."""
    c, s = math.cos(math.radians(winkel)), math.sin(math.radians(winkel))
    return (t.y - b[1]) * c + (t.z - b[2]) * s


def pflock(b, winkel, spitze_h, griff):
    """Schaft aus Altholz; unten frisch angespitzt (hell, in Facetten), in der Mitte eine Lederwicklung."""
    def maler(t):
        h = entlang(t, b, winkel)
        M.holz(3.6, brett=0.6, strich=1.2, achse="v")(t)
        sektor = np.floor((np.arctan2(t.nz, t.nx) + math.pi) / (2 * math.pi / 6)).astype(int) % 2
        spitze = h < spitze_h
        t.setzen(spitze, "Altholz", np.where(sektor == 0, 6.6, 5.2))
        t.setzen(spitze & (h < spitze_h - 0.095), "Altholz", np.where(sektor == 0, 3.6, 2.8))    # angekohlte Spitze
        t.setzen((h >= spitze_h) & (h < spitze_h + 1.2 * PX), "Altholz", 1.4)                    # Schnittkante
        wickel = (h > griff[0]) & (h < griff[1])
        t.setzen(wickel, "Altholz", 1.3)
        t.setzen(wickel & (np.mod(h, 3.0 * PX) < 1.0 * PX), "Altholz", 3.2)                     # Kanten der Windungen
        t.setzen(((h > griff[0] - 1.1 * PX) & (h <= griff[0])) | ((h >= griff[1]) & (h < griff[1] + 1.1 * PX)),
                 "Altholz", 0.6)
    return maler


def pechkopf(b, winkel, h0, h1):
    """Mit Pech getraenkte Wickel: dunkel, wenige helle Leinenkanten als Spirale, unten Fransen, oben verkohlt."""
    def maler(t):
        h = entlang(t, b, winkel)
        k = (h - h0) / (h1 - h0)
        t.setzen(None, "Altholz", 2.2)
        bahn = np.mod((h + t.u * 0.40) / 0.062, 1.0)
        t.setzen(bahn < 0.26, "Wachsleinen", 0.9)                                  # Leinenkante
        t.setzen((bahn >= 0.26) & (bahn < 0.52), "Altholz", 0.9)                   # Schatten darunter
        t.setzen(t.rauschen(13.0, 51) < -0.34, "Altholz", 0.8)                     # Pech laeuft darueber
        t.setzen((k < 0.22 + 0.16 * t.rauschen(24.0, 53)) & (t.rauschen(19.0, 54) > -0.05), "Wachsleinen", 1.4)
        kohle = k > 0.66 + 0.20 * t.rauschen(13.0, 55)
        t.setzen(kohle, "Rusteisen", 0.7)
        t.setzen(kohle & (t.rauschen(21.0, 56) > 0.28), "Rusteisen", 2.0)          # Aschekrusten
        glut = kohle & (t.rauschen(22.0, 57) > 0.42)
        t.setzen(glut, "Glut", 2.4)
        t.setzen(glut & (t.rauschen(31.0, 58) > 0.35), "Glut", 4.2)
    return maler


def schnur(t):
    """Drahtbund unter dem Pechkopf."""
    t.setzen(None, "Rusteisen", 2.4)
    t.setzen(t.rauschen(21.0, 59) > 0.2, "Rost", 2.0)


def scheit(t):
    """Pechscheit im Korb: verkohlt, Risse mit Glut."""
    t.setzen(None, "Altholz", 2.4)
    t.setzen(t.rauschen(18.0, 61) > 0.25, "Altholz", 1.0)
    t.setzen((t.rauschen(16.0, 62, streck=(1.0, 3.0, 1.0)) > 0.40), "Altholz", 4.2)
    t.setzen((t.y < 2.17) & (t.rauschen(20.0, 63) > 0.34), "Glut", 2.4)


def glutbett(t):
    """Glut: dunkle Kruste, dazwischen glimmende Risse, wenige helle Kerne (Stufen wie das Kohlebecken)."""
    t.setzen(None, "Glut", 2.0)
    a = t.rauschen(19.0, 71)
    t.setzen(a > 0.08, "Glut", 3.4)
    t.setzen(a > 0.34, "Glut", 4.6)
    t.setzen(a > 0.52, "Glut", 5.8)
    t.setzen(a < -0.20, "Rusteisen", 0.6)
    t.setzen(a < -0.42, "Rusteisen", 2.0)


# ================================================================================================================ Fassung A
B_A = (0.0, 1.74, 0.085)            # Fusspunkt der Achse (Uebergang Spitze/Schaft)
NEIGUNG = 18.0
SPITZE_A = 0.0
KOPF_A = (0.350, 0.552)
UMRISS_A = [(-0.105, 1.690), (0.0, 1.640), (0.105, 1.690), (0.105, 1.945), (0.084, 2.030), (0.046, 2.098),
            (0.0, 2.145), (-0.046, 2.098), (-0.084, 2.030), (-0.105, 1.945)]
NIETE_A = [(0.0, 2.095), (-0.070, 1.720), (0.070, 1.720), (-0.070, 1.925), (0.070, 1.925)]


def achse_a(h):
    c, s = math.cos(math.radians(NEIGUNG)), math.sin(math.radians(NEIGUNG))
    return Vector((B_A[0], B_A[1] + h * c, B_A[2] + h * s))


def ring_um_achse(n, h, r, hoehe, seg, tag, feld):
    """Eisenring um die geneigte Achse als Blechband."""
    m = lage(*achse_a(h), nick=NEIGUNG)
    reihen = [[m @ Vector((r * math.cos(2 * math.pi * i / seg + math.pi / 2), y,
                           r * math.sin(2 * math.pi * i / seg + math.pi / 2))) for i in range(seg)]
              for y in (-hoehe / 2, hoehe / 2)]
    umf = math.pi * r
    n.band(reihen[0], reihen[1], tag, feld, flach("Rusteisen", 1),
           lambda i, q: ((math.pi - abs(i * 2 * math.pi / seg - math.pi)) * r, q * hoehe), rundum=True)
    return umf


def fassung_a():
    n = Netz()
    n.gruppe("body")
    # Blech an der Wand: Spitzbogen, Rueckseite flach auf z = 0
    n.prisma(UMRISS_A, 0.022, lage(0, 0, 0.011), "blech", "blech", seiten=("Rusteisen", 3), rueck=("Rusteisen", 1))
    # Pflock mit Schaft
    mA = lage(*B_A, nick=NEIGUNG)
    n.drehkoerper([(0.0, -0.150), (0.035, 0.0), (0.038, 0.18), (0.042, 0.385), (0.0, 0.385)], 6, mA, "schaft",
                  "schaft", r_ref=0.039, start=-60.0)
    # Pechkopf: unregelmaessig gewickelt (je Ecke und Hoehe eigener Halbmesser), oben offen verkohlt
    ringe = []
    for j, (h, r) in enumerate(((KOPF_A[0], 0.044), (0.376, 0.074), (0.414, 0.086), (0.455, 0.078), (0.495, 0.088),
                                (0.528, 0.068), (KOPF_A[1], 0.040))):
        ring = []
        for i in range(8):
            w = math.radians(45 * i + 13 * j)
            f = 1.0 + 0.11 * math.sin(i * 2.3 + j * 1.7) + 0.05 * math.sin(i * 5.1 + j * 3.9)
            dh = 0.010 * math.sin(i * 3.7 + j * 2.9) if 0 < j < 6 else 0.0
            ring.append((r * f * math.cos(w), h + dh, r * f * math.sin(w)))
        ringe.append(ring)
    F.loft(n, ringe, "kopf", "kopf", m=mA)
    ring_um_achse(n, 0.390, 0.083, 0.022, 8, "schnur", "schnur")
    # zwei Ringe mit Armen, dazu eine schraege Strebe
    for h, r in ((0.035, 0.053), (0.270, 0.058)):
        c = achse_a(h)
        ring_um_achse(n, h, r, 0.032, 8, "ring", "ring")
        z0, z1 = 0.016, c.z - r + 0.010
        n.quader((0.030, 0.022, z1 - z0), lage(0, c.y, (z0 + z1) / 2), "arm", "arm%d" % int(h * 1000), maser="z",
                 verdeckt=("+z", "-z"), ersatz=("Rusteisen", 1))
    oben = achse_a(0.270)
    n.rohr([(0, oben.y - 0.150, 0.016), (0, oben.y - 0.012, oben.z - 0.075)], [0.014, 0.011], 4, "arm", "strebe")
    flamme = achse_a(KOPF_A[1] - 0.012)
    maler = {"blech": platte(UMRISS_A, NIETE_A, 1.90), "schaft": pflock(B_A, NEIGUNG, SPITZE_A, (0.095, 0.215)), "schnur": schnur,
             "kopf": pechkopf(B_A, NEIGUNG, *KOPF_A), "ring": eisen_kante(3.0), "arm": eisen_kante(2.4)}
    return n, maler, flamme, ()


# ================================================================================================================ Fassung B
Z_B = 0.198                          # Mitte des Korbs vor der Wand
UMRISS_B = [(0.0, 1.690), (0.085, 1.765), (0.085, 2.030), (0.0, 2.105), (-0.085, 2.030), (-0.085, 1.765)]
NIETE_B = [(0.0, 2.060), (0.0, 1.740), (-0.050, 1.900), (0.050, 1.900)]


def reif_b(n, y, r, feld):
    """Reif des Korbs: dreikantig, Grat nach aussen, sechs Ecken auf den Staeben."""
    n.ring([(r - 0.013, y - 0.017), (r + 0.010, y), (r - 0.013, y + 0.017)], 6, lage(0, 0, Z_B), "reif", feld,
           start=0.0)


def fassung_b():
    n = Netz()
    n.gruppe("body")
    n.prisma(UMRISS_B, 0.022, lage(0, 0, 0.011), "blech", "blech", seiten=("Rusteisen", 3), rueck=("Rusteisen", 1))
    # Wandarm: waagrecht aus dem Blech, unter den Korb; Strebe von unten, Ende als Haken eingerollt
    n.rohr([(0, 1.965, 0.016), (0, 1.965, 0.110), (0, 1.990, Z_B)], [0.027, 0.025, 0.027], 4, "arm", "arm")
    n.rohr([(0, 1.815, 0.016), (0, 1.900, 0.075), (0, 1.955, 0.140), (0, 1.928, 0.165), (0, 1.906, 0.142)],
           [0.019, 0.018, 0.016, 0.013, 0.008], 4, "arm", "strebe")
    # Boden des Korbs: Teller mit Dorn nach unten
    n.drehkoerper([(0.0, 1.845), (0.018, 1.945), (0.038, 1.972), (0.082, 2.010), (0.078, 2.036), (0.0, 2.030)], 6,
                  lage(0, 0, Z_B), "teller", "teller", start=0.0, r_ref=0.082)
    # sechs Staebe: vom Teller nach aussen und oben, laufen in Dornen aus
    for i in range(6):
        a = math.radians(60 * i)
        ca, sa = math.cos(a), math.sin(a)
        weg = [(0.064, 2.016), (0.110, 2.092), (0.122, 2.205), (0.150, 2.340 if i % 2 == 0 else 2.282)]
        pts = [Vector((r * ca, y, Z_B + r * sa)) for r, y in weg]
        F.dreikantzug(n, pts, 0.040, 0.020, Vector((ca, 0, sa)), "stab", "stab", spitz=True, daten=i)
    reif_b(n, 2.095, 0.111, "reif0")
    reif_b(n, 2.200, 0.122, "reif1")
    # Glutbett (eigener Knoten "glow": im Spiel selbstleuchtend wie die Flammen) und drei Scheite
    n.gruppe("glow")
    n.drehkoerper([(0.0, 2.032), (0.070, 2.056), (0.098, 2.110), (0.062, 2.142), (0.0, 2.158)], 6, lage(0, 0, Z_B),
                  "glut", "glut", start=30.0, r_ref=0.08, rmod=lambda i, s: (1.0, 0.9, 1.05, 0.92, 1.04, 0.95)[i % 6])
    n.gruppe("body")
    for x0, z0, x1, y1, z1, r in ((-0.045, 0.01, 0.052, 2.205, -0.035, 0.023), (0.040, 0.035, -0.038, 2.235, -0.005, 0.020),
                                  (0.008, -0.048, -0.004, 2.190, 0.056, 0.019)):
        n.rohr([(x0, 2.105, Z_B + z0), (x1, y1, Z_B + z1)], [r, r * 0.72], 4, "scheit", "scheit")
    flamme = Vector((0.0, 2.140, Z_B))
    maler = {"blech": platte(UMRISS_B, NIETE_B, 1.93), "arm": eisen_kante(2.4), "teller": eisen_kante(2.8),
             "stab": eisen_kante(3.0, rost=0.34), "reif": eisen_kante(2.6), "glut": glutbett, "scheit": scheit}
    return n, maler, flamme, ("glut",)


# ================================================================================================================ Bau
def anker(name, punkt):
    e = bpy.data.objects.new(name, None)
    e.location = psx.G(Vector(punkt))
    bpy.context.scene.collection.objects.link(e)
    return e


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    ordner = os.path.join(HIER, "modell")
    if "--ordner" in argv:
        ordner = os.path.abspath(argv[argv.index("--ordner") + 1])
    schattiert = "--flach" not in argv
    zahlen = []
    for name, bau in (("fackel_a", fassung_a), ("fackel_b", fassung_b)):
        bpy.ops.wm.read_factory_settings(use_empty=True)
        netz, maler, flamme, ohne = bau()
        z = PB.bauen(netz, name, PALETTE, maler, ordner, schattiert=schattiert, boden=False, exportieren=False,
                     ohne=ohne)
        licht = flamme + Vector((0.0, 0.10, 0.0))
        objs = z.pop("objekte") + [anker("flame", flamme), anker("light", licht)]
        psx.export_glb(objs, os.path.join(ordner, name + ".glb"))
        tiefe = max(p.z for f in netz.flaechen for p in f["pts"])
        z.update({"flamme": [round(float(v), 3) for v in flamme], "licht": [round(float(v), 3) for v in licht],
                  "auskragung": round(float(tiefe), 3)})
        zahlen.append(z)
        print("KENNZAHL", {k: z[k] for k in ("name", "dreiecke", "atlas", "ppm", "masse", "unten", "auskragung",
                                             "flamme", "farben")})
    PB.kennzahlen_schreiben(zahlen, os.path.join(ordner, "kennzahlen.json"))


main()
