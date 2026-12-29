"""Probe #1802: Schwachpunkt am Ruecken des Gruftwaechters - drei Fassungen eines Zeichens als eigenes kleines Modell.

Die abgenommene Figur (assets/models/warden_r6.glb/.png) bleibt unberuehrt. Jede Fassung wird eine eigene Datei
mit zwei Knoten am Drehpunkt des Rumpfes (0, 1.0, 0), damit sie mit den Matrizen des Rumpfes gezeichnet wird:
    mark  - was das Laternenlicht wie den Rest trifft (Platte, Ketten, Rippen, Pfahl)
    core  - was von selbst leuchtet (das Spiel zeichnet es mit LevelShader.SetGlow)
Textur: der Atlas des Waechters unveraendert, dazu drei 2 Texel hohe Farbstreifen in der freien Zeile 94..96
(Glut, Eisen, Knochen); zusammen 32 Farben der Hauptpalette.

    python tools/blender-start.py --temp tmp/t design/proben/grafik/waechter-schwachpunkt-1802/schwachpunkt.py -- <ausgabeordner>

Schreibt je Fassung v in a, b, c: mark_<v>.glb, mark_<v>.png, ganz_<v>.glb (Figur mit Zeichen, fuer Blaetter).
"""
import json
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

HIER = os.path.dirname(os.path.abspath(__file__))
WURZEL = os.path.abspath(os.path.join(HIER, "..", "..", "..", ".."))
MODELLE = os.path.join(WURZEL, "tools", "models")
sys.path.insert(0, MODELLE)
import psx  # noqa: E402
import textur_bausteine as tb  # noqa: E402
import warden_r6 as w  # noqa: E402  (main() ist geschuetzt)

TORSO_PIVOT = (0.0, 1.0, 0.0)

# Farbstreifen: Stufen von dunkel nach hell. Nur zwei Farben sind neu fuer den Waechter: (126,145,178) und (198,205,210).
GLUT = [(60, 75, 116), (92, 112, 140), (126, 145, 178), (198, 205, 210)]        # Stoff 4, Eisen 5, Stoff 6, Eisen 7
EISEN = [(20, 18, 28), (38, 36, 56), (55, 57, 84), (73, 83, 112), (92, 112, 140), (126, 144, 165), (80, 41, 37), (110, 76, 46)]
KNOCHEN = [(16, 25, 20), (40, 58, 43), (72, 89, 67), (109, 118, 96), (140, 148, 115), (170, 172, 139), (195, 192, 164), (30, 19, 26)]
STREIFEN = {"glut": (0, 94, 32, 2, GLUT), "eisen": (32, 94, 16, 2, EISEN), "knochen": (48, 94, 16, 2, KNOCHEN)}
for _n, (_x, _y, _b, _h, _f) in STREIFEN.items():
    w.INSEL[_n] = (_x, _y, _b, _h)


def stufe(insel, k):
    """u (0..1) der Mitte von Stufe k im Streifen; v ist egal (2 Texel hoch)."""
    n = len(STREIFEN[insel][4])
    k = min(max(k, 0), n - 1)
    return ((k + .5) / n, .5)


def atlas_mit_streifen(ziel):
    im = bpy.data.images.load(os.path.join(WURZEL, "assets", "models", "warden_r6.png"))
    px = np.array(im.pixels, np.float32).reshape(w.RES, w.RES, 4)                  # Zeile 0 unten
    for x, y, b, h, farben in STREIFEN.values():
        schritt = b // len(farben)
        for k, f in enumerate(farben):
            px[y:y + h, x + k * schritt:x + (k + 1) * schritt, :3] = np.array(f, np.float32) / 255.0
    bpy.data.images.remove(im)
    return tb.bild_speichern(px[..., :3] * 255.0, ziel, os.path.basename(ziel))


class Ruecken:
    """Die Rueckenflaeche des Rumpfes: hinten(x, y) = Punkt auf der Huelle, von hinten gesehen."""

    def __init__(self, rumpf):
        self.baum = BVHTree.FromPolygons([tuple(p) for p in rumpf.P], [f[0] for f in rumpf.F])

    def z(self, x, y):
        o, *_ = self.baum.ray_cast(Vector((x, y, -3)), Vector((0, 0, 1)))
        if o is None:
            raise SystemExit("kein Ruecken bei %.2f %.2f" % (x, y))
        return o.z

    def oben(self, x, z, ab=0.02):
        """Punkt ab Meter ueber der Oberflaeche (Kragen, Schulter)."""
        o, *_ = self.baum.ray_cast(Vector((x, 3, z)), Vector((0, -1, 0)))
        if o is None:
            raise SystemExit("keine Schulter bei %.2f %.2f" % (x, z))
        return np.array((x, o.y + ab, z))

    def pt(self, x, y, ab=0.0):
        """Punkt ab Meter vor der Oberflaeche (nach hinten = -z)."""
        return np.array((x, y, self.z(x, y) - ab))


def band(t, punkte, breite, hoehe, insel, uv_k, aussen=(0, 0, -1)):
    """Dreikantiger Stab entlang punkte: Basis auf der Flaeche, First um hoehe nach aussen. breite je Punkt oder fest."""
    P = [np.array(p, float) for p in punkte]
    n = len(P)
    br = breite if isinstance(breite, (list, tuple)) else [breite] * n
    uk = uv_k if isinstance(uv_k, (list, tuple)) else [uv_k] * n
    out = np.array(aussen, float)
    ringe = []
    for i, p in enumerate(P):
        d = P[min(i + 1, n - 1)] - P[max(i - 1, 0)]
        d /= np.linalg.norm(d)
        o = out - d * np.dot(out, d)
        o /= np.linalg.norm(o)
        q = np.cross(o, d)
        q /= np.linalg.norm(q)
        ringe.append(t.ecken([p + q * br[i], p + o * hoehe, p - q * br[i]]))
    for i in range(n - 1):
        for k in range(3):
            k2 = (k + 1) % 3
            a, b = stufe(insel, uk[i] - (1 if k == 2 else 0)), stufe(insel, uk[i + 1] - (1 if k == 2 else 0))
            t.flaeche((ringe[i][k], ringe[i][k2], ringe[i + 1][k2], ringe[i + 1][k]), (a, a, b, b), insel)
    for r, i in ((ringe[0], 0), (ringe[-1], n - 1)):
        t.flaeche(tuple(r), [stufe(insel, uk[i])] * 3, insel)


def kuppel(t, mitte_flaeche, ringe, spitze, insel, stufen, facetten=False):
    """facetten: jede zweite Spalte eine Stufe dunkler (Kristall statt Scheibe).
    Geschlossene Kuppel: ringe = Liste von Punktlisten (gleiche Zahl) von aussen nach innen, dann die Spitze; hinten
    ein Deckel (mitte_flaeche). stufen: eine Stufe je Ring, dann fuer die Spitze."""
    idx = [t.ecken(r) for r in ringe]
    top = t.ecken([spitze])[0]
    hinten = t.ecken([mitte_flaeche])[0]
    n = len(ringe[0])
    for i in range(len(ringe) - 1):
        for k in range(n):
            q = (k + 1) % n
            d = 1 if facetten and k % 2 else 0
            a, b = stufe(insel, stufen[i] - d), stufe(insel, stufen[i + 1] - d)
            t.flaeche((idx[i][k], idx[i][q], idx[i + 1][q], idx[i + 1][k]), (a, a, b, b), insel)
    for k in range(n):
        q = (k + 1) % n
        d = 1 if facetten and k % 2 else 0
        a, s = stufe(insel, stufen[len(ringe) - 1] - d), stufe(insel, stufen[-1] - d)
        t.flaeche((idx[-1][k], idx[-1][q], top), (a, a, s), insel)
        t.flaeche((idx[0][q], idx[0][k], hinten), (stufe(insel, stufen[0]),) * 3, insel)


def kranz(n, radius_x, radius_y, mx, my, versatz=0.0, zacken=None):
    """Punkte (x, y) eines Kranzes; zacken: Faktor je Ecke."""
    out = []
    for k in range(n):
        a = 2 * math.pi * (k + versatz) / n
        f = zacken[k] if zacken else 1.0
        out.append((mx + radius_x * f * math.sin(a), my + radius_y * f * math.cos(a)))
    return out


# --- Fassung A: gesprengte Rueckenplatte, darin der Grabfunke ----------------------------------------------------------------

def fassung_a(R):
    mark, core = w.Teil("mark", TORSO_PIVOT), w.Teil("core", TORSO_PIVOT)
    mx, my = .015, 1.47
    # Eisenplatte als Ring mit gezacktem Loch; die Zacken innen biegen sich nach hinten heraus
    n = 12
    aussen = kranz(n, .235, .258, mx, my, 0.0, [1, .95, 1.06, .93, 1.02, .9, 1.0, 1.08, .94, 1.04, .92, 1.0])
    innen = kranz(n, .155, .170, mx, my, 0.0, [1.12, .80, 1.20, .84, 1.08, .78, 1.16, .86, 1.22, .82, 1.06, .80])
    biegen = [.085, .040, .095, .045, .070, .038, .080, .045, .100, .040, .065, .040]
    spalten, uvs = [], []
    for k in range(n):
        (ax, ay), (ix, iy) = aussen[k], innen[k]
        spalten.append([R.pt(ax, ay, -.01), R.pt(ax, ay, .030), R.pt(ix, iy, biegen[k]), R.pt(ix, iy, -.005)])
    idx = [mark.ecken(s) for s in spalten]
    for k in range(n):
        q = (k + 1) % n
        oben = 1 if aussen[k][1] > my + .05 else 0
        rost = k in (4, 5, 10)
        a0 = 6 if rost else 2 + oben                 # aeussere Kante
        a1 = 7 if rost else 4 + oben                 # Bruchkante, hell
        for j, (s0, s1) in enumerate(((1, 2 + oben), (a0, a1), (a1, 1), (1, 1))):
            j2 = (j + 1) % 4
            mark.flaeche((idx[k][j], idx[q][j], idx[q][j2], idx[k][j2]),
                         (stufe("eisen", s0), stufe("eisen", s0), stufe("eisen", s1), stufe("eisen", s1)), "eisen")
    # dunkle Hoehle hinter dem Loch
    boden = kranz(n, .170, .186, mx, my)
    kuppel(mark, R.pt(mx, my, -.02), [[R.pt(x, y, .004) for x, y in boden]], R.pt(mx, my, .008), "eisen", [0, 0])
    # Grabfunke: facettierte Kuppel
    r0 = [R.pt(x, y, .012) for x, y in kranz(8, .122, .138, mx, my, .5)]
    r1 = [R.pt(x, y, .066) for x, y in kranz(8, .082, .094, mx, my, .5)]
    kuppel(core, R.pt(mx, my, -.01), [r0, r1], R.pt(mx, my, .120), "glut", [2, 3, 3], facetten=True)
    # Risse: leuchtende Keile vom Funken ueber die Platte in die Binden
    for weg, br in (([(.07, 1.58, .05), (.15, 1.66, .056), (.19, 1.69, .040), (.28, 1.72, .012)], .030),
                    ([(-.09, 1.38, .05), (-.15, 1.33, .056), (-.23, 1.31, .040), (-.30, 1.24, .012)], .028),
                    ([(.09, 1.38, .05), (.17, 1.31, .056), (.17, 1.23, .014), (.21, 1.18, .010)], .024),
                    ([(-.10, 1.55, .05), (-.19, 1.59, .054), (-.29, 1.66, .012)], .022)):
        pts = [R.pt(x, y, ab) for x, y, ab in weg]
        band(core, pts, [br] + [br * .7] * (len(pts) - 2) + [br * .2], .014, "glut", [3] + [2] * (len(pts) - 2) + [1])
    # Splitter: herausgerissene Lamellen ragen ueber die Schultern bis ueber Kopfhoehe - von vorn und von der Seite zu sehen
    for weg, br in (([(-.14, 1.63, -.34), (-.31, 1.96, -.46), (-.42, 2.28, -.38)], (.095, .074, .006)),
                    ([(.15, 1.63, -.34), (.29, 1.89, -.45), (.38, 2.08, -.42)], (.070, .052, .006))):
        band(mark, weg, br, .056, "eisen", [2, 4, 5])
    return mark, core


# --- Fassung B: Grabsiegel an Ketten ----------------------------------------------------------------------------------------

def fassung_b(R):
    mark, core = w.Teil("mark", TORSO_PIVOT), w.Teil("core", TORSO_PIVOT)
    mx, my = 0.0, 1.45
    zc = R.z(mx, my) - .070                             # Vorderseite der Scheibe, 7 cm vor dem Ruecken

    def scheibe(r, z, n=12):
        return [np.array((x, y, z)) for x, y in kranz(n, r, r, mx, my, .5)]

    # Eisenfassung: Ring mit Dicke (Rueckseite steckt im Ruecken)
    sp = []
    n = 12
    a_h, a_v = scheibe(.200, zc + .100), scheibe(.200, zc + .010)
    f_v, i_v = scheibe(.168, zc - .016), scheibe(.140, zc + .004)
    for k in range(n):
        sp.append([a_h[k], a_v[k], f_v[k], i_v[k]])
    idx = [mark.ecken(s) for s in sp]
    for k in range(n):
        q = (k + 1) % n
        oben = 1 if a_v[k][1] > my + .02 else 0
        for j, (s0, s1) in enumerate(((1, 2), (2 + oben, 4 + oben), (4 + oben, 2), (1, 1))):
            j2 = (j + 1) % 4
            mark.flaeche((idx[k][j], idx[q][j], idx[q][j2], idx[k][j2]),
                         (stufe("eisen", s0), stufe("eisen", s0), stufe("eisen", s1), stufe("eisen", s1)), "eisen")
    # dunkler Siegelgrund
    kuppel(mark, np.array((mx, my, zc + .09)), [scheibe(.142, zc + .008)], np.array((mx, my, zc + .002)), "eisen", [0, 0])

    # Zeichen: ein Bannsiegel - grosse Raute, umstellt von sechs Runenkeilen; alles leuchtet
    zv = zc - .016

    def pol(winkel, r, z):
        a = math.radians(winkel)
        return np.array((mx + r * math.sin(a), my + r * math.cos(a), z))

    raute = [np.array((mx + x, my + y, zc + .004)) for x, y in ((0, .122), (.076, 0), (0, -.122), (-.076, 0))]
    kuppel(core, np.array((mx, my, zc + .03)), [raute], np.array((mx, my, zc - .046)), "glut", [2, 3], facetten=True)
    for winkel in (40, 90, 140, 220, 270, 320):
        band(core, [pol(winkel, .082, zv + .010), pol(winkel, .134, zv + .010)], [.016, .034], .016, "glut", [2, 3])
    # leuchtender Falz am Rand der Scheibe: von der Seite zu sehen
    aa, ab = scheibe(.204, zc + .040), scheibe(.204, zc + .020)
    ic, id_ = scheibe(.190, zc + .020), scheibe(.190, zc + .040)
    ix = [core.ecken([aa[k], ab[k], ic[k], id_[k]]) for k in range(12)]
    for k in range(12):
        q = (k + 1) % 12
        for j in range(4):
            j2 = (j + 1) % 4
            core.flaeche((ix[k][j], ix[q][j], ix[q][j2], ix[k][j2]), (stufe("glut", 1),) * 4, "glut")

    # Ketten: zwei zu den Schultern (ueber den Kragen nach vorn, wie die gekreuzten Ketten der Brust), zwei zum Guertel
    def kette(weg, br=.028):
        pts = [np.array(p, float) for p in weg]
        m = [pts[0]]
        for a, b in zip(pts, pts[1:]):
            m += [(a + b) / 2, b]
        for i in range(len(m) - 1):                     # je Glied ein Keil, abwechselnd flach und hochkant
            a, b = m[i], m[i + 1]
            d = b - a
            a, b = a - d * .06, b + d * .06
            flach = i % 2 == 0
            band(mark, [a, b], br if flach else br * .45, br * .55 if flach else br * 1.05, "eisen", [4 if flach else 3] * 2,
                 aussen=(0, .5, -1) if a[1] > 1.6 else (0, 0, -1))

    for s in (-1, 1):
        kette([(mx + s * .13, my + .13, zc + .03), R.pt(s * .24, 1.66, .030), R.pt(s * .30, 1.76, .026),
               R.oben(s * .33, -.17), R.oben(s * .33, -.02), R.oben(s * .31, .12)], .030)
        kette([(mx + s * .14, my - .12, zc + .03), R.pt(s * .23, 1.24, .022), R.pt(s * .29, 1.16, .030)], .026)
        # Bannnaegel: halten die Ketten auf den Schultern und stehen neben dem Kopf in die Hoehe
        fuss = R.oben(s * .32, -.12, -.02)
        kopf = fuss + np.array((s * .10, .30, -.07))
        band(mark, [fuss, (fuss + kopf) / 2, kopf], [.030, .024, .030], .040, "eisen", [2, 4, 5])
        quer = np.array((s * .052, -.018, 0))
        band(mark, [kopf - quer, kopf + quer], .022, .034, "eisen", [4, 5], aussen=(0, 0, -1))
    return mark, core


# --- Fassung C: aufgerissene Binden, Herzglut hinter Rippen, der alte Pfahl -------------------------------------------------

def fassung_c(R):
    mark, core = w.Teil("mark", TORSO_PIVOT), w.Teil("core", TORSO_PIVOT)
    mx, my = -.02, 1.45
    # Loch: ein schiefer Riss durch die Binden, innen schwarz, mit heller Risskante nur an den unteren Fetzen
    n = 14
    riss = [(.01, .235), (.09, .215), (.14, .155), (.19, .085), (.16, -.02), (.185, -.11), (.11, -.15), (.085, -.235),
            (-.02, -.205), (-.09, -.215), (-.135, -.12), (-.19, -.045), (-.155, .07), (-.12, .185)]
    idx = []
    for k in range(n):
        x, y = riss[k]
        breit = (1.08, 1.22, 1.07, 1.10, 1.06, 1.20, 1.08)[k % 7]          # ungleich breite Fetzen
        aussen = (mx + x * breit, my + y * breit)
        innen = (mx + x * .91, my + y * .93)
        heraus = (.040, .066, .032, .044, .028)[k % 5]
        idx.append(mark.ecken([R.pt(aussen[0], aussen[1], -.008), R.pt(aussen[0], aussen[1], .012),
                               R.pt(innen[0], innen[1], heraus), R.pt(innen[0], innen[1], -.004)]))
    for k in range(n):
        q = (k + 1) % n
        unten = riss[k][1] < .02
        for j, (s0, s1) in enumerate(((1, 2), ((4 if unten else 2), (5 if unten else 3)), (1, 7), (7, 7))):
            j2 = (j + 1) % 4
            mark.flaeche((idx[k][j], idx[q][j], idx[q][j2], idx[k][j2]),
                         (stufe("knochen", s0), stufe("knochen", s0), stufe("knochen", s1), stufe("knochen", s1)), "knochen")
    boden = [(mx + x * 1.0, my + y * 1.0) for x, y in riss]
    kuppel(mark, R.pt(mx, my, -.02), [[R.pt(x, y, .002) for x, y in boden]], R.pt(mx, my, .004), "knochen", [7, 7])
    # zwei lose Bindenenden haengen aus dem Riss: man liest zerrissenen Stoff, kein Abzeichen
    for weg, br in (([(.095, -.20, .040), (.140, -.27, .044), (.130, -.335, .030)], (.036, .030, .008)),
                    ([(-.155, -.09, .040), (-.215, -.16, .038), (-.205, -.215, .026)], (.030, .024, .008))):
        band(mark, [R.pt(mx + x, my + y, ab) for x, y, ab in weg], br, .012, "knochen", [4, 3, 2])
    # Herzglut: gross, unregelmaessig
    herz = [(.01, .170), (.11, .11), (.135, -.01), (.075, -.12), (-.02, -.175), (-.11, -.08), (-.13, .03), (-.075, .12)]
    r0 = [R.pt(mx + x * 1.08, my + y * 1.06, .012) for x, y in herz]
    r1 = [R.pt(mx + x * .70, my + y * .70, .052) for x, y in herz]
    kuppel(core, R.pt(mx, my, -.02), [r0, r1], R.pt(mx + .012, my + .012, .080), "glut", [2, 3, 3], facetten=True)
    # Rueckgrat und zwei Rippenpaare davor: duenn und dunkel, als Gitter vor dem Licht
    wirbel = ([(mx - .002, my + .235), (mx + .002, my + .135)], [(mx - .002, my - .140), (mx, my - .240)])
    for k, y in enumerate((my + .075, my - .075)):
        for s in (-1, 1):
            weg = [R.pt(mx + s * .006, y + .004, .082), R.pt(mx + s * .080, y - .010, .090), R.pt(mx + s * .200, y - .060, .030)]
            if k == 1 and s == 1:                      # eine Rippe gebrochen
                band(mark, [weg[0], R.pt(mx + .070, y - .014, .088)], [.016, .008], .018, "knochen", [3, 4])
                continue
            band(mark, weg, [.012, .010, .005], .016, "knochen", [3, 3, 2])
    for stumpf in wirbel:
        band(mark, [R.pt(x, y, .060) for x, y in stumpf], [.018, .010], .030, "knochen", [3, 2])
    # der alte Pfahl: ein abgebrochener Holzpflock mit Eisenring, schraeg aus der Schulter
    fuss = np.array((-.12, 1.66, -.24))
    kopf = np.array((-.43, 2.30, -.50))
    achse = (kopf - fuss) / np.linalg.norm(kopf - fuss)
    quer = np.cross(achse, (0, 0, 1))
    quer /= np.linalg.norm(quer)
    hoch = np.cross(quer, achse)

    def ring6(p, r):
        return [p + quer * r * math.cos(a) + hoch * r * math.sin(a) for a in np.arange(6) * math.pi / 3]

    L = float(np.linalg.norm(kopf - fuss))
    stationen = ((0.0, .034, 6), (.62, .040, 6), (.64, .052, 3), (.72, .052, 4), (.74, .041, 7), (1.0, .046, 7))
    ri = [mark.ecken(ring6(fuss + achse * L * s, r)) for s, r, _ in stationen]
    for i in range(len(stationen) - 1):
        for k in range(6):
            q = (k + 1) % 6
            st = stationen[i][2]
            if st == 7 and k not in (0, 1, 2):
                st = 6
            a = stufe("eisen", st)
            mark.flaeche((ri[i][k], ri[i][q], ri[i + 1][q], ri[i + 1][k]), (a,) * 4, "eisen")
    mark.flaeche(tuple(ri[0]), [stufe("eisen", 6)] * 6, "eisen")
    # gesplittertes Ende: je Ecke ein Span verschiedener Laenge um eine helle Bruchflaeche
    mitte = mark.ecken([kopf + achse * .030])[0]
    spaene = mark.ecken([kopf + achse * l + (quer * math.cos(a) + hoch * math.sin(a)) * .022
                         for a, l in zip((np.arange(6) + .5) * math.pi / 3, (.11, .03, .075, .02, .14, .045))])
    for k in range(6):
        q = (k + 1) % 6
        mark.flaeche((ri[-1][k], ri[-1][q], spaene[k]), [stufe("eisen", 6)] * 3, "eisen")      # dunkles Holz:
        mark.flaeche((spaene[k], ri[-1][q], spaene[q]), [stufe("eisen", 6)] * 3, "eisen")      # eine helle Spitze
        mark.flaeche((spaene[k], spaene[q], mitte), [stufe("eisen", 7 if k % 3 == 0 else 6)] * 3, "eisen")  # saehe nach Flamme aus
    return mark, core


FASSUNGEN = {"a": fassung_a, "b": fassung_b, "c": fassung_c}


def bauen(teil, mat, sammlung, name):
    """Wie Teil.bauen, der Elternname spielt hier keine Rolle."""
    ob = teil.bauen(sammlung)
    ob.name = name
    ob.data.materials.append(mat)
    return ob


def _dreiecke(t):
    """Dreiecke eines Teils in Modellkoordinaten (x, oben, vorn), Vielecke als Faecher."""
    out = []
    for f in t.F:
        e = f[0]
        out += [[[float(c) for c in t.P[i]] for i in (e[0], e[k], e[k + 1])] for k in range(1, len(e) - 1)]
    return out


def main():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    aus = os.path.abspath(args[0]) if args else os.path.join(HIER, "modelle")
    os.makedirs(aus, exist_ok=True)
    for v, baue in FASSUNGEN.items():
        bpy.ops.wm.read_factory_settings(use_empty=True)
        sammlung = bpy.data.collections.new("Waechter")
        bpy.context.scene.collection.children.link(sammlung)
        rumpf = w.torso()
        mark, core = baue(Ruecken(rumpf))
        bild = atlas_mit_streifen(os.path.join(aus, "mark_%s.png" % v))
        bild.save()
        bild.pack()
        mat = psx.export_material("warden_mark_%s" % v, bild)
        neu = [bauen(mark, mat, sammlung, "mark"), bauen(core, mat, sammlung, "core")]
        bpy.context.view_layer.update()
        psx.export_glb(neu, os.path.join(aus, "mark_%s.glb" % v))
        # ganze Figur mit Zeichen: nur fuer Blaetter und Messung
        teile = [t.bauen(sammlung) for t in w.alle_teile()]
        ruhe = bpy.data.images.load(os.path.join(WURZEL, "assets", "models", "warden_r6.png"))
        ruhe.pack()
        m0 = psx.export_material("warden_r6", ruhe)
        for o in teile:
            o.data.materials.append(m0)
        w.schoss_innen_weiten(next(o for o in teile if o.name == "tabard"))
        bpy.context.view_layer.update()
        psx.export_glb(teile + neu, os.path.join(aus, "ganz_%s.glb" % v))
        dump = {t.name: {"pivot": list(t.pivot), "tris": _dreiecke(t)} for t in w.alle_teile() + [mark, core]}
        with open(os.path.join(aus, "teile_%s.json" % v), "w", encoding="utf-8") as f:
            json.dump(dump, f)
        tri = {o.name: len(o.data.polygons) for o in neu}
        print("MODELL %s: Zeichen %s = %d, Figur %d, zusammen %d Dreiecke"
              % (v, tri, sum(tri.values()), sum(len(o.data.polygons) for o in teile), sum(len(o.data.polygons) for o in teile + neu)))


if __name__ == "__main__":
    main()
