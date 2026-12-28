"""Durchbruch in den Erdraum, Runde 2 (Issue #1416): aufgebrochene Mauer statt gerader Tueroeffnung mit Tuerstock.

Fuenf Modelle: die Bruchkante je Muster der Mauer (a bis d) und der Gang. Sie stehen ganz innerhalb der Tuerzelle (2 m breit,
3,5 m hoch, 2 m tief). Steht die rissige Wand noch, stecken sie in ihr und sind nicht zu sehen; faellt sie, stehen sie da:
  erde_bruchkante_a..d
                    Rest der Mauer, 0,45 m dick: Vorderflaeche ist die Wandkachel in Weltphase, der Rand folgt den Lager- und
                    Stossfugen (an den Bruchstellen quer durch den Stein), oben kragen die Steine vor; vier Steine sitzen
                    locker, neun liegen am Boden (hoechstens 0,3 m hoch, die Mitte bleibt frei)
  erde_stollen      dahinter der gegrabene Gang: Erde an Seiten, Decke und Boden, zwei Schuettkegel am Fuss

Aufruf (aus dem Repository-Wurzelverzeichnis):
  python tools/blender-start.py --temp tmp/t --threads 2 tools/models/erdraum_durchbruch.py [-- <Ausgabeordner>
          [--erde <Ordner mit earth_*.png>] [--ohne-schatten]]
danach python tools/models/checksums.py. Ohne Ordner nach assets/models. Liest die Mauer- und Erdkacheln aus assets/textures:
Aendert sich eine davon, muessen die Modelle neu gebaut werden. Welche Bruchkante steht, sagt MasonryLook (Core) nach der Mauer
davor.

Koordinaten: x seitlich, y oben, Aussenseite der Mauer bei z = 0, in die Wand hinein negativ. In der Datei liegt der Ursprung aber 2,16 m
dahinter im Raum (VERSATZ), wo auch der alte Tuerstock seinen hatte: Ein Modell, dessen Ursprung naeher als 5 cm am Tuerfeld
liegt, laesst RoomFittingsPlacement als Teil der weggebrochenen Wand weg. In nook.fittings steht also
"masonry erde_bruchkante 7 0 2.16 180" und "model erde_stollen 7 0 2.16 180". Die Vorderflaeche liegt damit 2 mm hinter der
Wandflucht, damit die noch stehende Wand nicht flimmert; bei 6 mm zeigte sich die Laibung als heller Strich;
nur ihre Oberkante reicht bis in die Flucht (siehe bruchkante).
"""
import itertools
import math
import os
import shutil
import sys
import tempfile

import numpy as np

HIER = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HIER, os.path.join(HIER, "..", "textures")]
sys.dont_write_bytecode = True

import bpy  # noqa: E402
from mathutils import Vector  # noqa: E402
from mathutils.geometry import tessellate_polygon  # noqa: E402

import bruch_bausteine as BB  # noqa: E402
import kachel_bausteine as KB  # noqa: E402
import prop_bausteine as PB  # noqa: E402
import prop_formen as PF  # noqa: E402
import textur_bausteine as TB  # noqa: E402
import wall_tile_shapes as R1  # noqa: E402
from pillar_kit import WALL_FILES, write_sources  # noqa: E402

ROOT = os.path.dirname(os.path.dirname(HIER))
SOURCES = os.path.join(HIER, "erdraum_durchbruch_sources.sha256")
HOCH, HALB, DICK = 3.5, 1.0, 0.45
VERSATZ = (0.0, 0.0, 2.158)
RICHTWERT = 400                                                 # Dreiecke je Requisite (Art Bible)

# Halbe lichte Weite je Mauerschicht von unten nach oben; b = quer durch den Stein gebrochen (schraeg), sonst Stossfuge.
# Zwischen 2,5 und 3 m bleibt die Oeffnung mindestens 0,71 m weit: ein Spieler steht hoechstens 0,65 m neben der Mitte, und
# im Sprung ist sein Auge 2,9 m hoch.
LAGER = [m + c for m in range(3) for c in (0.0, 0.203, 0.484, 0.688)] + [3.0]
LINKS = [(.78, 0), (.875, 0), (.93, 1), (.97, 0), (.98, 1), (.94, 1), (.89, 0), (.97, 0), (.91, 1), (.80, 1), (.86, 1), (.73, 1)]
RECHTS = [(.84, 1), (.735, 0), (.90, 0), (.95, 1), (.975, 1), (.906, 0), (.97, 1), (.828, 0), (.93, 1), (.86, 1), (.75, 1), (.72, 1)]
KRONE = [(.50, 3.0), (.47, 3.21), (.06, 3.203), (.04, 3.30), (-.30, 3.27), (-.33, 3.06), (-.56, 3.03)]      # von rechts nach links


def rand_(rng):
    """Innerer Umriss (x, y) vom rechten Fuss oben herum zum linken."""
    def seite(liste, s):
        pts = []
        for (w, bruch), y0, y1 in zip(liste, LAGER, LAGER[1:]):
            d = rng.uniform(0.015, 0.045) * rng.choice((-1, 1)) if bruch else 0.0
            a, b = np.clip((w + d, w - d), 0.71, 0.985)
            pts += [(s * a, y0), (s * b, y1)]
        return pts
    return seite(RECHTS, 1) + KRONE + seite(LINKS, -1)[::-1]


def einpassen(n):
    """Haelt alles in der Tuerzelle: was seitlich in die Mauer oder unter den Boden reichte, war nie zu sehen."""
    for f in n.flaechen:
        f["pts"] = [Vector((min(HALB, max(-HALB, p.x)), max(0.0, p.y), p.z)) for p in f["pts"]]

    def leer(pts):                                                   # ganz in Mauer oder Boden: zu einem Strich gedrueckt
        return all((b - pts[0]).cross(c - pts[0]).length < 1e-6 for b, c in zip(pts[1:], pts[2:]))
    n.flaechen[:] = [f for f in n.flaechen if not leer(f["pts"])]


def deckel(n, k, punkte, lage3, tag, feld):
    for t in tessellate_polygon([[Vector((x, y, 0.0)) for x, y in punkte]]):
        ecken = [punkte[i] for i in t]
        n.flaeche(k, [lage3[i] for i in t], tag, feld, ecken)


def bruchkante(kachel, rng):
    n = KB.Kachel()
    n.aussen = (-HALB, 0.0, HALB, HOCH)
    k = n.neu()
    innen = rand_(rng)
    vorn2 = [(HALB, 0.0), (HALB, 3.0), (HALB, HOCH), (-HALB, HOCH), (-HALB, 3.0), (-HALB, 0.0)]
    umriss = innen[::-1] + vorn2                                  # links unten hoch, Krone, rechts runter, aussen herum
    m = len(innen)
    # Die Oberkante liegt fast in der Mauerflaeche und knapp 1 mm ueber dem Sturz: 2 mm dahinter, wie der Rest, blitzte vorn
    # die dunkle Unterseite des Sturzes durch, als Reihe schwarzer Bildpunkte
    vorn = [Vector((x, y + 0.0009, 0.00195)) if y == HOCH else Vector((x, y, 0.0)) for x, y in umriss]
    hinten = []
    for i, (x, y) in enumerate(umriss):
        if i >= m:
            hinten.append(Vector((x, y, -DICK)))
            continue
        fuss = y < 0.01
        hinten.append(Vector((np.sign(x) * np.clip(abs(x) + rng.uniform(-0.05, 0.05), 0.0 if y > 2.95 else 0.71, 0.985),
                              0.0 if fuss else y + rng.uniform(-0.03, 0.03), -DICK + rng.uniform(-0.05, 0.06))))
    # Vorn und hinten je drei Vielecke (links, rechts, Krone), damit das Loch keinen Platz im Atlas kostet
    q = len(LAGER) * 2 - 2
    teile = [("l", list(range(0, q)) + [m + 4, m + 5]), ("r", list(range(m - q, m)) + [m, m + 1]),
             ("k", list(range(q - 1, m - q + 1)) + [m + 1, m + 2, m + 3, m + 4])]
    for name, ids in teile:
        deckel(n, k, [umriss[i] for i in ids], [vorn[i] for i in ids], "wand", "front_" + name)
        deckel(n, k, [umriss[i] for i in ids], [hinten[i] for i in ids], "rueck", PB.flach("Stein", 3))
    for i in range(len(umriss)):
        j = (i + 1) % len(umriss)
        L = (vorn[j] - vorn[i]).length
        tiefe = (vorn[i] - hinten[i]).length
        laib = i < m - 1
        n.flaeche(k, [vorn[i], vorn[j], hinten[j], hinten[i]], "laib", "laib%d" % i if laib else PB.flach("Stein", 2),
                  [(0, 0), (L, 0), (L, tiefe), (0, tiefe)], daten=i)

    # Lockere Steine: sitzen noch in der Mauer, stehen aber schief heraus
    for i, (x, y, z, g, d) in enumerate((
            (-0.86, 0.80, -0.16, (0.30, 0.17, 0.26), (8, 14, -6)), (0.90, 1.34, -0.24, (0.26, 0.25, 0.28), (-6, -16, 5)),
            (0.33, 3.20, -0.20, (0.27, 0.19, 0.27), (10, 12, 14)), (-0.86, 2.08, -0.22, (0.24, 0.18, 0.24), (4, -18, 9)))):
        R1.brocken(n, (x, y, z), g, 40 + i, "stein", daten=i, drehung=(d[1], d[0], d[2]))
    # Herausgefallene Steine: an den Seiten, die Mitte (0,45 m links und rechts) hoechstens 0,1 m hoch
    for i, (x, z, g, gier, roll) in enumerate((
            (-0.74, -0.34, (0.40, 0.21, 0.27), 24, 4), (0.76, -0.30, (0.36, 0.24, 0.28), -31, -5),
            (-0.58, -0.70, (0.27, 0.16, 0.22), 62, 12), (0.60, -0.74, (0.30, 0.18, 0.21), 15, 0),
            (0.72, -1.12, (0.24, 0.15, 0.19), -50, 8), (-0.70, -0.98, (0.20, 0.14, 0.16), 5, 10),
            (0.36, -0.52, (0.17, 0.09, 0.13), 40, 0), (-0.27, -0.40, (0.15, 0.08, 0.12), -20, 0),
            (-0.76, -0.52, (0.24, 0.17, 0.20), -12, -14))):
        ab = len(n.flaechen)
        R1.brocken(n, (0, 0, 0), g, 70 + i, "stein", daten=10 + i, drehung=(gier, 0, roll))
        lo = min(p.y for f in n.flaechen[ab:] for p in f["pts"])
        oben = 0.19 if i == 8 else 0.0                               # der letzte liegt auf den beiden anderen
        for f in n.flaechen[ab:]:
            f["pts"] = [p + Vector((x, oben - lo - 0.012, z)) for p in f["pts"]]

    seg = np.array(innen)

    def wand(t):
        KB.maler_wand(kachel)(t)
        d = np.full(t.n, 9.0)                                        # frisch abgeplatzt: helle Flecken am Bruchrand
        for (ax, ay), (bx, by) in zip(seg, seg[1:]):
            ex, ey = bx - ax, by - ay
            q = np.clip(((t.x - ax) * ex + (t.y - ay) * ey) / max(ex * ex + ey * ey, 1e-9), 0, 1)
            d = np.minimum(d, np.hypot(t.x - ax - q * ex, t.y - ay - q * ey))
        r = t.rauschen(9.0, 3)
        t.dazu(d < (0.012 + 0.03 * r), 1.0)

    def laib(t):
        s = 8.6 + 0.9 * (t.rauschen(9.0, 5) > 0.2) - 1.0 * (t.rauschen(13.0, 6) > 0.3) + 0.8 * (t.rauschen(5.0, 8) > 0.3)
        stoss = 0.17 + 0.12 * ((t.daten * 7 % 5) / 4.0)              # Stossfuge in der Mauerdicke, je Stein woanders
        s -= 2.6 * (np.abs(t.v - stoss) < 0.012)
        s -= 1.6 * ((t.u < 0.018) | (t.u1 - t.u < 0.018))            # Lagerfugen an den Kanten des Steins
        t.setzen(None, "Stein", s)

    def stein(t):
        s = 8.4 + 0.5 * (t.daten % 3 - 1) + 1.0 * (t.rauschen(8.0, 11) > 0.25) - 1.0 * (t.rauschen(12.0, 12) > 0.3)
        t.setzen(None, "Stein", s)
    return n, {"wand": wand, "laib": laib, "stein": stein, "rueck": stein}


# Halber Querschnitt des Gangs je Seite, vom Boden zur Mitte der Decke: (x, y)
PROFIL = [(0.90, 0.0), (0.93, 0.75), (0.89, 1.6), (0.83, 2.45), (0.71, 2.98), (0.30, 3.22)]
SCHNITTE = [-0.40, -0.92, -1.45, -1.996]
RAMPE = 0.10                                                     # so weit reicht der Gangboden unter den Raumboden


def stollen(erde, rng):
    n = KB.Kachel()
    n.aussen = (-HALB, 0.0, HALB, HOCH)
    k = n.neu()
    rund = [(x, y) for x, y in PROFIL] + [(-x, y) for x, y in PROFIL[::-1]]
    A, H = HALB, HOCH
    reihen = []
    for z in SCHNITTE:
        reihe = []
        for i, (x, y) in enumerate(rund):
            w = np.clip(abs(x) + rng.uniform(-0.05, 0.05), 0.22 if y > 3 else 0.71, 0.97)
            if z == SCHNITTE[0]:                                      # vorn weiter als die Mauer: ihre Stirn bleibt verdeckt
                w, y = min(0.975, w + 0.12), y + (0.17 if y > 2.9 else 0.0)
            h = 0.0 if y == 0 else y + rng.uniform(-0.04, 0.06)
            reihe.append(Vector((np.sign(x) * w, max(h, 2.97) if y > 2.9 else h, z + (rng.uniform(-0.05, 0.05) if -1.9 < z < -0.5 else 0))))
        reihen.append(reihe)
    m = len(rund)
    for j in range(len(reihen) - 1):
        for i in range(m - 1):
            a, b, c, d = reihen[j][i], reihen[j][i + 1], reihen[j + 1][i + 1], reihen[j + 1][i]
            seitlich = max(p.y for p in (a, b, c, d)) < 3.03 or i in (0, 1, 2, m - 4, m - 3, m - 2)
            uv = [(-p.z, p.y) if seitlich else (-p.z, p.x) for p in (a, b, c, d)]
            n.flaeche(k, [a, b, c, d], "erdwand" if seitlich else "erddecke", ("s%d" % (i > m // 2)) if seitlich else "d", uv)
    aussen = [(A, 0.0), (A, H), (-A, H), (-A, 0.0)]
    for z, reihe in ((SCHNITTE[0], reihen[0]), (SCHNITTE[-1], reihen[-1])):
        ring = [(p.x, p.y) for p in reihe] + aussen[::-1]
        orte = list(reihe) + [Vector((x, y, z)) for x, y in aussen[::-1]]
        deckel(n, k, ring, orte, "stirn", "stirn" if z < -1 else PB.flach("Erde", 3))
    v, h = [[reihen[q][-1]] + [Vector((x, y, z)) for x, y in aussen[::-1]] + [reihen[q][0]] for q, z in ((0, SCHNITTE[0]), (-1, SCHNITTE[-1]))]
    for i in (1, 2, 3):
        n.flaeche(k, [v[i], v[i + 1], h[i + 1], h[i]], "erdwand", PB.flach("Erde", 2))
    n.flaeche(k, [v[1], h[1]] + [r[-1] for r in reihen[::-1]], "erdwand", PB.flach("Erde", 2))      # Fussflaechen unter dem Boden
    n.flaeche(k, [v[4]] + [r[0] for r in reihen] + [h[4]], "erdwand", PB.flach("Erde", 2))
    # Erdboden: laeuft unregelmaessig unter der Mauer hervor
    vorn = [(x, z) for x, z in ((-0.985, -0.22), (-0.70, -0.10), (-0.46, -0.31), (-0.12, -0.39), (0.10, -0.24), (0.52, -0.30), (0.74, -0.08), (0.985, -0.19))]
    flaeche = vorn + [(0.985, SCHNITTE[-1]), (-0.985, SCHNITTE[-1])]
    k = n.neu()
    oben = [Vector((x, 0.014, z)) for x, z in flaeche]
    # Zum Raum hin laeuft der Boden flach unter dessen Boden aus: eine senkrechte Kante stand dort als dunkler Strich
    unten = [Vector((x, -0.02, z - (RAMPE if i >= len(vorn) else 0.0))) for i, (x, z) in enumerate(flaeche)]
    deckel(n, k, flaeche, oben, "erdboden", "boden")
    deckel(n, k, flaeche, unten, "erdboden", PB.flach("Erde", 2))
    for i in range(len(flaeche)):
        j = (i + 1) % len(flaeche)
        if i == len(vorn):
            n.flaeche(k, [oben[i], oben[j], unten[j], unten[i]], "erdboden", "rampe", [(p.x, p.z) for p in (oben[i], oben[j], unten[j], unten[i])])
        else:
            n.flaeche(k, [oben[i], oben[j], unten[j], unten[i]], "erdboden", PB.flach("Erde", 5))
    # Schuettkegel am Fuss: herabgerieselte Erde lehnt an der Wand. Bis 0,70 m neben der Mitte bleibt sie unter 0,15 m (Regel in
    # Issue #1416, EarthRoomTests): Der Fuss beginnt fruehestens bei 0,56 m, der steile Teil bei 0,80 m.
    def ab_mitte(cx, x, grenze):
        return math.copysign(min(0.985, max(abs(x) if x * cx > 0 else 0.0, grenze)), cx)
    for cx, cz, rx, rz, hh, q in ((0.86, -0.62, 0.40, 0.44, 0.34, 7), (-0.88, -1.42, 0.34, 0.46, 0.30, 7), (-0.80, -0.62, 0.26, 0.30, 0.17, 6)):
        k = n.neu()
        w = [2 * math.pi * (i + rng.uniform(-0.2, 0.2)) / q for i in range(q)]
        r0 = [rng.uniform(0.82, 1.12) for _ in w]
        unt = [Vector((ab_mitte(cx, cx + math.cos(a) * rx * r, 0.56), 0.0, cz + math.sin(a) * rz * r)) for a, r in zip(w, r0)]
        mit = [Vector((ab_mitte(cx, cx + math.cos(a) * rx * r * 0.55, 0.80), hh * rng.uniform(0.5, 0.68), cz + math.sin(a) * rz * r * 0.55))
               for a, r in zip(w, r0)]
        spitze = Vector((cx, hh, cz))
        name = "kegel%d" % k
        for i in range(q):
            j = (i + 1) % q
            e = lambda p: (p.x, p.z)
            n.flaeche(k, [unt[i], unt[j], mit[j], mit[i]], "haufen", name, [e(unt[i]), e(unt[j]), e(mit[j]), e(mit[i])])
            n.flaeche(k, [mit[i], mit[j], spitze], "haufen", name, [e(mit[i]), e(mit[j]), e(spitze)])
        n.flaeche(k, unt, "haufen", PB.flach("Erde", 2))

    def aus(bild, u, v, reihe_dazu=0.0):
        """Stufen der Raumtextur (Zeile 0 oben), 64 Texel je Meter."""
        return bild[(512 - 1 - np.floor(v * 64 + 1e-6).astype(int)) % 512, np.floor(u * 64 + 1e-6).astype(int) % 512].astype(float) + reihe_dazu

    def erdwand(t):
        s = aus(erde["wall"], -t.z + np.where(t.x > 0, 3.6, 0.2), t.y)
        t.setzen(None, "Erde", s - 2.0 - 1.0 * (t.y > 2.7))           # zwei Stufen dunkler, damit auch kuehler: sonst gelber als der Raum
    # Stirn und Boden laufen in derselben Phase weiter wie Tuerwand und Boden des Raums nook (EarthTexturing: gemessen ab
    # der Innenecke; die Tuermitte liegt dort bei x = 5 m, die Wandflucht bei z = 0), sonst zieht sich dort eine Naht
    maler = {
        "erdwand": erdwand,
        "stirn": lambda t: t.setzen(None, "Erde", aus(erde["wall"], 5.0 - t.x, t.y)),
        "erddecke": lambda t: t.setzen(None, "Erde", aus(erde["ceiling"], t.x + 3.0, t.z)),
        "erdboden": lambda t: t.setzen(None, "Erde", erde["floor"][np.floor((t.z + 2.0) * 64 + 1e-6).astype(int) % 512,
                                                                         np.floor((5.0 - t.x) * 64 + 1e-6).astype(int) % 512].astype(float)),
        "haufen": lambda t: t.setzen(None, "Erde", aus(erde["floor"], t.x + 1.0, t.z) + 1.2 * (t.rauschen(9.0, 4) > 0.3)),
    }
    return n, maler


def erdstufen(datei, reihe):
    im = bpy.data.images.load(datei)
    w, h = im.size
    a = np.round(np.array(im.pixels[:], float).reshape(h, w, 4)[..., :3] * 255.0).astype(int)[::-1]
    bpy.data.images.remove(im)
    d = ((a[:, :, None, :] - np.array(reihe, int)[None, None]) ** 2).sum(-1)
    assert d.min(-1).max() <= 3, "%s: Farbe ausserhalb der Reihe Erde" % datei
    return d.argmin(-1)


def main():
    from erdraum_r2 import ERDE_R2
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    texturen = os.path.join(ROOT, "assets", "textures")
    erd = os.path.abspath(args.pop(args.index("--erde") + 1)) if "--erde" in args else texturen
    ordner = [a for a in args if not a.startswith("--")]
    ziel = os.path.abspath(ordner[0]) if ordner else os.path.join(ROOT, "assets", "models")
    im_spiel = not ordner and erd == texturen                    # nur dann gilt die Liste der gelesenen Bilder
    pal = TB.palette_laden(os.path.join(ROOT, "assets", "palette", "hauptpalette.json"))
    pal["Erde"] = [list(c) for c in ERDE_R2]
    pal.setdefault("Tiefe", [[16, 11, 20]])
    os.makedirs(ziel, exist_ok=True)
    with tempfile.TemporaryDirectory(prefix="durchbruch_") as bau:      # das Bild steckt in der .glb
        for name in ["erde_bruchkante_" + m for m in "abcd"] + ["erde_stollen"]:
            bpy.ops.wm.read_factory_settings(use_empty=True)
            PF._nummer = itertools.count()
            rng = np.random.default_rng(1416)                           # je Stueck neu: alle vier Kanten haben denselben Umriss
            if name == "erde_stollen":
                n, maler = stollen({f: erdstufen(os.path.join(erd, "earth_%s.png" % f), ERDE_R2) for f in ("wall", "floor", "ceiling")}, rng)
            else:
                wand = "catacomb_wall%s.png" % ("" if name[-1] == "a" else name[-2:])
                n, maler = bruchkante(KB.wandkachel(os.path.join(texturen, wand), pal["Stein"]), rng)
            einpassen(n)
            z = KB.bauen(n, name, pal, maler, bau, schatten="--ohne-schatten" not in args, versatz=VERSATZ)
            assert z["dreiecke"] <= RICHTWERT, "%s: %d Dreiecke, Richtwert %d" % (name, z["dreiecke"], RICHTWERT)
            shutil.copyfile(os.path.join(bau, name + ".glb"), os.path.join(ziel, name + ".glb"))
            print("DURCHBRUCH", name, "Dreiecke", z["dreiecke"], "Atlas", z["atlas"], "Farben", z["farben"], z["min"], z["max"])
    if im_spiel:
        write_sources(SOURCES, "tools/models/erdraum_durchbruch.py", "broken edge and the passage of the earth room",
                      list(WALL_FILES.values()) + ["earth_%s.png" % f for f in ("wall", "floor", "ceiling")])


if __name__ == "__main__":
    main()
