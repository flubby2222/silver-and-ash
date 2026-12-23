"""Bausatz fuer grosse Raumteile (Gewoelbe, Emporen, Treppen, Gelaender; Issue #1401): Koerper aus Vielecken, ein Atlas
mit fester Texeldichte und gebackene Schattierung, alles nur in Stufen der Palette.

Anders als psx.Part malt der Bausatz die Textur nicht als Bild vorab, sondern je Texel aus der Lage auf dem Bauteil:
Jeder Texel kennt Ort und Normale, liest dort das Muster seiner Art (Quader, Kappe, Rippe, Trommel, Brett, Eisen ...) als
Palettenstufe und geht dann um ganze Stufen hinunter (Verdeckung, Schlagschatten, Schmutz am Boden) oder hinauf
(Lichtkante). So laufen Fugen ueber Flaechen weiter und Schatten sitzen da, wo die Teile sich beruehren (Art Bible, Regel 33).

Achsen wie im Spiel: x seitlich, y oben, z vorn, Meter. Ein `Stueck` besteht aus geschlossenen Koerpern (Regel 21).
Flaechen mit demselben `insel`-Schluessel teilen sich ihren Platz im Atlas (Spiegelungen, Wiederholungen); gebacken wird
fuer die erste. Wird importiert (Blender-Python), selbst kein Probestueck.
"""

import json
import math
import os
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, *[".."] * 5))
sys.path.insert(0, HERE)

import psx  # noqa: E402

DICHTE = 64                       # Pixel je Meter, wie die Wandkacheln (Regel 36)
RAND = 1                          # Pixel Rand je Insel (ungefiltert reicht einer)
MAX_PIXEL, MAX_SEITE = 131072, 512
AO_WEITE, AO_STRAHLEN = 0.75, 28


# --- Palette ---------------------------------------------------------------------------------------------------------

def reihen():
    with open(os.path.join(ROOT, "assets", "palette", "hauptpalette.json"), encoding="utf-8") as f:
        data = json.load(f)
    return {r["name"]: [tuple(c) for c in r["farben"]] for r in data["grund"] + data["akzent"]}


REIHEN = reihen()
# Zwei Reihen, die im Spiel schon angenommen sind, aber nicht in der Hauptpalette stehen (EnvironmentPaletteTests):
# Holz der Tuerfluegel (Farbregel 7, hier ohne die Zwischentoene) und das neutrale Eisen K2 des Fallgitters. Im Raum verglichen
# (#1401, Runde 2): Reihe Holz wird im Laternenlicht rot, Altholz oliv, Reihe Eisen neben dem rosigen Stein blau.
REIHEN["Tür Holz"] = [(16, 12, 16), (36, 30, 32), (65, 54, 45), (84, 70, 58), (101, 84, 69)]
REIHEN["Gitter Eisen"] = [(32, 32, 33), (62, 62, 63), (104, 104, 106), (148, 148, 151)]


def boden_stufen(datei="catacomb_floor.png"):
    """Bodenkachel des Spiels als Stein-Stufen (64 x 64, Zeile 0 = unten)."""
    im = bpy.data.images.load(os.path.join(ROOT, "assets", "textures", datei), check_existing=False)
    w, h = im.size
    a = np.round(np.array(im.pixels[:]).reshape(h, w, 4)[..., :3] * 255).astype(int)
    bpy.data.images.remove(im)
    stein = np.array(REIHEN["Stein"])
    return ((a[:, :, None, :] - stein) ** 2).sum(-1).argmin(-1)


# --- Zufall je Zelle (fest, ohne Zustand) ------------------------------------------------------------------------------

def zufall(*zellen, samen=0):
    h = np.full(np.broadcast(*zellen).shape, 2166136261 ^ (samen * 7919), dtype=np.uint64)
    for z in zellen:
        h = ((h ^ (np.asarray(z).astype(np.int64) & 0xFFFFFFFF).astype(np.uint64)) * np.uint64(16777619)) & np.uint64(0xFFFFFFFF)
        h ^= h >> np.uint64(13)
        h = (h * np.uint64(1274126177)) & np.uint64(0xFFFFFFFF)
        h ^= h >> np.uint64(16)
    return h.astype(float) / 4294967296.0


def flecken(U, V, dichte, samen):
    """Koernung in Feldern von 2 x 2 Texeln: -1, 0, +1; dazu groessere Wolken von 8 Texeln (Regel 33: nie feiner)."""
    a = zufall(np.floor(U * dichte / 2), np.floor(V * dichte / 2), samen=samen)
    b = zufall(np.floor(U * dichte / 8), np.floor(V * dichte / 6), samen=samen + 1)
    return np.where(a + 0.35 * (b - 0.5) < 0.13, -1, np.where(a + 0.35 * (b - 0.5) > 0.90, 1, 0))


# --- Muster: (U, V in Metern, Ort, Normale, Dichte) -> Stufe ------------------------------------------------------------

def mauer(U, V, dichte, basis, lage=0.25, laenge=0.75, fuge=-5, samen=1, versatz=True, ton=1):
    """Mauerwerk: Lagerfugen alle `lage`, Stossfugen versetzt; Stein oben heller, unten dunkler; Ton je Stein."""
    reihe = np.floor(V / lage + 1e-6)
    ver = (reihe % 2) * 0.5 * laenge + np.round(zufall(reihe, samen=samen) * 3 - 1.5) / 16 if versatz else 0 * reihe
    x = (U + ver) / laenge
    stein = np.floor(x + 1e-6)
    fu, fv = (x - stein) * laenge * dichte, (V / lage - reihe) * lage * dichte
    z = zufall(reihe, stein, samen=samen + 5)
    s = basis + np.where(z < 0.25, -ton, np.where(z > 0.75, ton, 0)) + flecken(U, V, dichte, samen + 9)
    hoehe = lage * dichte
    s = np.where(fv > hoehe - 1.01, s + 2, s)
    s = np.where((fv >= 1) & (fv < 2), s - 1, s)
    s = np.where((fu >= 1) & (fu < 2), s + 1, s)
    offen = zufall(np.floor(U * dichte / 6), reihe, samen=samen + 3)
    return np.where((fv < 1) | (fu < 1), np.where(offen > 0.12, basis + fuge, basis - 2), s)


def bretter(U, V, dichte, basis, breite=0.25, laenge=2.0, samen=3, naegel=0.0, unruhe=0.05, hell=0.12, fuge=1):
    """Holz: U laeuft mit der Faser. Einzelne Bretter eine Stufe heller, wenige lange Straehnen eine Stufe dunkler; keine
    hellen Striche (sie machen das Holz unruhig, Urteil zu #1401). Fugen und Nagelkoepfe dunkler, Stoesse versetzt."""
    brett = np.floor(V / breite + 1e-6)
    x = (U + zufall(brett, samen=samen) * laenge) / laenge if laenge else 0 * U
    stoss = np.floor(x)
    ton = zufall(brett, stoss, samen=samen + 1)
    pv = np.floor(V * dichte / 2)                                            # Straehnen zwei Texel breit (Regel 33)
    a = zufall(pv, np.floor((U + zufall(pv, samen=samen + 2)) * dichte / 40), stoss, samen=samen + 3)
    grund = basis + np.where(ton < hell, 1, 0)
    s = grund + np.where(a < unruhe, -1, 0)
    fv = (V / breite - brett) * breite * dichte
    s = np.where(fv < 1, basis - fuge, s)
    if laenge:
        s = np.where((x - stoss) * laenge * dichte < 1, basis - fuge, s)
    if naegel:
        fu = np.abs((U / naegel + 0.5) % 1 - 0.5) * naegel * dichte
        s = np.where((fu < 1.01) & (np.abs(fv - breite * dichte / 2) > breite * dichte * 0.2)
                     & (np.abs(fv - breite * dichte / 2) < breite * dichte * 0.2 + 2), grund - 1, s)
    return s


BODEN = {}


def m_boden(U, V, P, N, d):
    if "a" not in BODEN:
        BODEN["a"] = boden_stufen()
    t = BODEN["a"]
    return t[np.floor(V * 64).astype(int) % 64, np.floor(U * 64).astype(int) % 64]


def stern(P, dichte):
    """Schlussstein von unten: achtstrahliger Stern, erhaben (hell) auf vertieftem Grund, mit Rand (Regel: Stern der Welt)."""
    x, z = P[..., 0], P[..., 2]
    r, a = np.hypot(x, z), np.arctan2(z, x)
    gross = np.abs((a / (math.pi / 2) + 0.5) % 1 - 0.5) * math.pi / 2          # Winkel zum naechsten Hauptstrahl
    klein = np.abs((a / (math.pi / 2)) % 1 - 0.5) * math.pi / 2                # zum naechsten Nebenstrahl
    rand = np.max(r) * 0.80
    strahl = (r * np.sin(gross) < 0.075 * (1 - r / (rand * 0.98))) | (r * np.sin(klein) < 0.055 * (1 - r / (rand * 0.66)))
    s = np.where(strahl | (r < 0.06), 13, 7)
    return np.where(r > rand, 11, s)


def tritt(U, V, P, d):
    """Stufenplatte, in der Laufspur (Mitte, |x| < 0,45) blank getreten, am Rand stumpf."""
    s = mauer(U, V, d, 10, lage=9, laenge=1.0, fuge=-6, samen=61, versatz=False)
    x = np.abs(P[..., 0]) + 0.12 * (zufall(np.floor(P[..., 0] * d / 6), np.floor(P[..., 2] * d / 5), samen=63) - 0.5)
    return s + np.where(x < 0.3, 2, np.where(x < 0.48, 1, -1))


ARTEN = {
    # Art: (Reihe, kleinste Stufe, groesste Stufe, Staerke der Verdeckung in Stufen, Lichtkante in Stufen, Muster)
    "quader": ("Stein", 1, 14, 5.0, 3, lambda U, V, P, N, d: mauer(U, V, d, 8)),
    "stirn": ("Stein", 1, 13, 4.0, 2, lambda U, V, P, N, d: mauer(U, V, d, 7)),
    "kappe": ("Stein", 1, 12, 5.0, 0, lambda U, V, P, N, d: mauer(U, V, d, 7, laenge=0.5, fuge=-3, samen=21)),
    "rippe": ("Stein", 2, 14, 4.0, 3, lambda U, V, P, N, d: mauer(U + 40, V, d, 11, lage=0.5, laenge=99, fuge=-7,
                                                                  samen=31, versatz=False)),
    "trommel": ("Stein", 2, 14, 5.0, 3, lambda U, V, P, N, d: mauer(U + 40, V, d, 10, lage=0.5, laenge=99, fuge=-8,
                                                                    samen=41, versatz=False)),
    "glatt": ("Stein", 2, 14, 5.0, 3, lambda U, V, P, N, d: 11 + flecken(U, V, d, 51)),
    "platte": ("Stein", 2, 14, 5.0, 3, lambda U, V, P, N, d: mauer(U, V, d, 10, lage=9, laenge=1.0, fuge=-6, samen=61,
                                                                   versatz=False)),
    "tritt": ("Stein", 2, 14, 4.0, 2, lambda U, V, P, N, d: tritt(U, V, P, d)),
    "boden": ("Stein", 1, 14, 4.0, 2, m_boden),
    "holz": ("Tür Holz", 0, 4, 1.3, 1, lambda U, V, P, N, d: bretter(U, V, d, 2, breite=9.0, laenge=0, samen=71, hell=0)),
    # ohne Lichtkante: sie wuerde an jeder Modulfuge eine helle Linie quer durch den Belag ziehen
    "diele": ("Tür Holz", 0, 4, 1.3, 0, lambda U, V, P, N, d: bretter(U, V, d, 2, breite=0.25, laenge=2.0, samen=81, unruhe=0.04, naegel=1.0)),
    "hirn": ("Tür Holz", 0, 4, 1.3, 1, lambda U, V, P, N, d: 0 * U + 1),
    # Vorderseite dunkel, Ober- und Schmalseiten eine Stufe heller: so steht der Stab vor dunklem und vor hellem Grund.
    # Helle Kanten je Texel loesen duenne Staebe vor hellem Stein auf (verglichen in #1401, Runde 2).
    "eisen": ("Gitter Eisen", 0, 3, 1.0, 0, lambda U, V, P, N, d: 1 + ((N[..., 1] > 0.6) | (np.abs(N[..., 0]) > 0.7))),
    "stern": ("Stein", 2, 14, 3.0, 2, lambda U, V, P, N, d: stern(P, d)),
    "verdeckt": ("Stein", 2, 2, 0.0, 0, lambda U, V, P, N, d: 0 * U + 2),
}


# --- Stueck --------------------------------------------------------------------------------------------------------------

def v3(p):
    return np.array(p, float)


class Stueck:
    def __init__(self, name):
        self.name = name
        self.flaechen = []           # dict: p, uv, insel, art, k (Koerper), dichte
        self.k = -1
        self.naht = []               # (Achse, Wert): hier stoesst das naechste gleiche Teil an, also keine Lichtkante

    def koerper(self):
        """Ab hier gehoeren die Flaechen zu einem neuen, fuer sich geschlossenen Koerper."""
        self.k += 1
        return self.k

    def f(self, p, art, uv=None, insel=None, dichte=1.0):
        """Flaeche (Reihenfolge der Ecken egal, Normalen richtet `fertig`). Ohne uv: eben abgewickelt, u waagerecht."""
        p = [v3(q) for q in p]
        off = (0.0, 0.0)
        if uv is None:
            n = np.zeros(3)
            for i in range(len(p)):
                a, b = p[i], p[(i + 1) % len(p)]
                n += np.cross(a, b)
            n /= max(np.linalg.norm(n), 1e-12)
            if abs(n[1]) > 0.95:
                tu, tv = v3((1, 0, 0)), v3((0, 0, 1))
            else:
                tu = np.cross((0, 1, 0), n)
                tu /= max(np.linalg.norm(tu), 1e-12)
                if tu[np.argmax(np.abs(tu))] < 0:
                    tu = -tu
                tv = np.cross(n, tu)
                tv = tv if tv[1] > 0 else -tv
            uv = [(float(q @ tu), float(q @ tv)) for q in p]
            if insel is not None:
                off = (min(u for u, _ in uv), min(v for _, v in uv))
                uv = [(u - off[0], v - off[1]) for u, v in uv]
        if art == "verdeckt":
            insel, uv, off = "verdeckt", [(0.02, 0.02)] * len(p), (0, 0)
        self.flaechen.append(dict(p=p, uv=[tuple(map(float, q)) for q in uv], insel=insel if insel is not None else len(self.flaechen),
                                  art=art, k=self.k, off=off, dichte=dichte))

    # -- Grundkoerper --
    def prisma(self, vieleck, weg, art, deckel=None, insel=None, dichte=1.0, seiten=None, faser=None):
        """Vieleck entlang `weg` ausgezogen, ein eigener Koerper. deckel: Art der beiden Enden; seiten: Art je Seite;
        faser: Richtung der Holzfaser (dann laeuft u dort entlang)."""
        self.koerper()
        a = [v3(p) for p in vieleck]
        b = [p + v3(weg) for p in a]
        n = len(a)
        for i in range(n):
            j = (i + 1) % n
            self._holz([a[i], a[j], b[j], b[i]], seiten[i] if seiten else art, None if insel is None else (insel, "s", i), dichte, faser)
        for m, e in ((0, a), (1, b)):
            self._holz(e, deckel or art, None if insel is None else (insel, "d"), dichte, faser if (deckel or art) == art else None)

    def _holz(self, p, art, insel, dichte, faser):
        if faser is None or art == "verdeckt":
            return self.f(p, art, insel=insel, dichte=dichte)
        t = v3(faser) / np.linalg.norm(faser)
        n = np.cross(p[1] - p[0], p[2] - p[0])
        q = np.cross(n, t)
        if np.linalg.norm(q) < 1e-6 * max(1, np.linalg.norm(n)):
            return self.f(p, art, insel=insel, dichte=dichte)
        q /= np.linalg.norm(q)
        uv = [(float(x @ t), float(x @ q)) for x in p]
        mu, mv = min(u for u, _ in uv), min(v for _, v in uv)
        self.f(p, art, uv=[(u - mu, v - mv) for u, v in uv], insel=insel, dichte=dichte)
        self.flaechen[-1]["off"] = (mu, mv + 0.07 * len(self.flaechen))

    def quader(self, lo, hi, art, deckel=None, insel=None, dichte=1.0, faser=None, oben=None, unten=None):
        x0, y0, z0 = lo
        x1, y1, z1 = hi
        if faser is not None:
            ax = int(np.argmax(np.abs(v3(faser))))
            lo, hi = v3(lo), v3(hi)
            e = [i for i in range(3) if i != ax]
            ecke = []
            for s, t in ((0, 0), (1, 0), (1, 1), (0, 1)):
                q = lo.copy()
                q[e[0]] = (lo, hi)[s][e[0]]
                q[e[1]] = (lo, hi)[t][e[1]]
                ecke.append(q)
            w = np.zeros(3)
            w[ax] = hi[ax] - lo[ax]
            return self.prisma(ecke, w, art, deckel or "hirn", insel, dichte, faser=faser)
        self.koerper()
        e = lambda *i: None if insel is None else (insel,) + i                                       # noqa: E731
        for n, z in enumerate((z0, z1)):
            self.f([(x0, y0, z), (x1, y0, z), (x1, y1, z), (x0, y1, z)], art, insel=e("z"), dichte=dichte)
        for n, x in enumerate((x0, x1)):
            self.f([(x, y0, z0), (x, y0, z1), (x, y1, z1), (x, y1, z0)], art, insel=e("x"), dichte=dichte)
        self.f([(x0, y1, z0), (x1, y1, z0), (x1, y1, z1), (x0, y1, z1)], oben or deckel or art, insel=e("o"), dichte=dichte)
        self.f([(x0, y0, z0), (x1, y0, z0), (x1, y0, z1), (x0, y0, z1)], unten or deckel or art, insel=e("u"), dichte=dichte)

    def ringe(self, ringe, art, deckel=("verdeckt", "verdeckt"), umfang=None, teile=1, v=None, insel="mantel", innen=()):
        """Ringe gleicher Eckenzahl als Mantel. art: je Abschnitt oder eine. u laeuft den Umfang des groessten Rings
        entlang (in Metern), `teile` Wiederholungen teilen die Insel, v = Hoehe oder Weglaenge. Kappen als Vieleck; Seiten in `innen` stecken im
        Mauerwerk und bekommen keinen Platz im Atlas."""
        self.koerper()
        ringe = [[v3(p) for p in r] for r in ringe]
        n = len(ringe[0])
        gross = ringe[umfang] if umfang is not None else ringe[0]
        weg = [0.0]
        for i in range(n):
            weg.append(weg[-1] + float(np.linalg.norm(gross[(i + 1) % n] - gross[i])))
        je = n // teile
        if v is None:
            v = [0.0]
            for a, b in zip(ringe, ringe[1:]):
                v.append(v[-1] + float(np.mean([np.linalg.norm(q - p) for p, q in zip(a, b)])))
        for i in range(len(ringe) - 1):
            a, b = ringe[i], ringe[i + 1]
            for j in range(n):
                k = (j + 1) % n
                if j in innen:
                    self.f([a[j], a[k], b[k], b[j]], "verdeckt")
                    continue
                u0 = weg[j % je]
                u1 = u0 + weg[j + 1] - weg[j]
                self.f([a[j], a[k], b[k], b[j]], art if isinstance(art, str) else art[i],
                       uv=[(u0, v[i]), (u1, v[i]), (u1, v[i + 1]), (u0, v[i + 1])], insel=insel)
        for e, r in ((deckel[0], ringe[0]), (deckel[1], ringe[-1])):
            self.f(r, e)

    def dazu(self, anderes, versatz=(0, 0, 0)):
        """Koerper eines anderen Stuecks uebernehmen (Inseln bleiben getrennt)."""
        k0 = self.k + 1
        for f in anderes.flaechen:
            g = dict(f)
            g["p"] = [q + v3(versatz) for q in f["p"]]
            g["k"] = f["k"] + k0
            g["insel"] = "verdeckt" if f["insel"] == "verdeckt" else (anderes.name, f["insel"])
            self.flaechen.append(g)
        self.k = k0 + anderes.k
        return self

    # -- Netz --
    def netze(self):
        """Je Koerper ein bmesh mit nach aussen gerichteten Flaechen; Liste (bm, [Flaechennummer je Face])."""
        out = []
        for k in range(self.k + 1):
            bm = bmesh.new()
            ecken, nummer = {}, []
            for i, f in enumerate(self.flaechen):
                if f["k"] != k:
                    continue
                vs = []
                for q in f["p"]:
                    s = tuple(np.round(q, 5))
                    if s not in ecken:
                        ecken[s] = bm.verts.new(s)
                    vs.append(ecken[s])
                nummer.append((bm.faces.new(vs), i))
            if not nummer:
                continue
            bm.faces.index_update()
            bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
            if bm.calc_volume(signed=True) < 0:
                bmesh.ops.reverse_faces(bm, faces=bm.faces)
            bm.normal_update()
            out.append((bm, nummer))
        return out

    def dreiecke(self, versatz=(0, 0, 0)):
        """Alle Dreiecke (n x 3 x 3), fuer Strahlen und Pruefungen."""
        out = []
        for bm, _ in self.netze():
            for t in bm.calc_loop_triangles():
                out.append([np.array(l.vert.co) + v3(versatz) for l in t])
            bm.free()
        return np.array(out)


def _ecken_uv(face, punkte, uv):
    """Ecke des bmesh -> UV des naechsten Punkts der Flaeche (bmesh rechnet einfach genau, Vergleich auf Gleichheit scheitert)."""
    P = np.array(punkte)
    return {v: uv[int(((P - np.array(v.co)) ** 2).sum(1).argmin())] for v in face.verts}


def baum(dreiecke):
    d = np.concatenate([x for x in dreiecke if len(x)])
    return BVHTree.FromPolygons([Vector(p) for p in d.reshape(-1, 3)], [(3 * i, 3 * i + 1, 3 * i + 2) for i in range(len(d))])


# --- Atlas und Backen ------------------------------------------------------------------------------------------------------

def _packen(inseln):
    """Kleinster Atlas ueber mehrere Breiten: jede Insel (hoch vor breit) an die tiefste Stelle der bisherigen Silhouette."""
    best = None
    ordnung = sorted(inseln, key=lambda k: (-inseln[k][1], -inseln[k][0], str(k)))
    for w in range(16, MAX_SEITE + 1, 8):
        if max(b for b, _ in inseln.values()) > w:
            continue
        hoch, platz = np.zeros(w, int), {}
        for k in ordnung:
            b, t = inseln[k]
            x = min(range(w - b + 1), key=lambda i: (hoch[i:i + b].max(), i))
            y = int(hoch[x:x + b].max())
            platz[k] = (x, y)
            hoch[x:x + b] = y + t
        h = (int(hoch.max()) + 7) // 8 * 8
        if h <= MAX_SEITE and (best is None or w * h < best[0] * best[1]):
            best = (w, h, platz)
    if best is None:
        raise SystemExit("Atlas passt nicht in %d x %d: %s" % (MAX_SEITE, MAX_SEITE, inseln))
    return best


def _kugel(n):
    """Kosinusverteilte feste Richtungen um +z."""
    out = []
    for i in range(n):
        r, a = math.sqrt((i + 0.5) / n), i * 2.399963
        out.append((r * math.cos(a), r * math.sin(a), math.sqrt(1 - r * r)))
    return np.array(out)


def _texel(f, tri, uvt, PU, PV, best, P, N, normal):
    """Traegt ein Dreieck in die Insel ein: jeder Texel bekommt das Dreieck, das ihn am besten deckt (Rand: naechstes)."""
    (ax, ay), (bx, by), (cx, cy) = uvt
    det = (bx - ax) * (cy - ay) - (cx - ax) * (by - ay)
    if abs(det) < 1e-12:
        return
    l1 = ((PU - ax) * (cy - ay) - (cx - ax) * (PV - ay)) / det
    l2 = ((bx - ax) * (PV - ay) - (PU - ax) * (by - ay)) / det
    l0 = 1 - l1 - l2
    m = np.minimum(np.minimum(l0, l1), l2) * math.sqrt(abs(det))
    m = np.minimum(m, 0)
    besser = m > best
    c = np.clip(np.stack([l0, l1, l2]), 0, None)
    c = c / c.sum(0)
    q = c[0][..., None] * tri[0] + c[1][..., None] * tri[1] + c[2][..., None] * tri[2]
    P[besser] = q[besser]
    N[besser] = normal
    best[besser] = m[besser]


def backen(st, umfeld=(), boden=False, schattierung=True, dichte=DICHTE, schmutz=None):
    """Atlas des Stuecks. umfeld: Dreiecksfelder der Nachbarn (Saeule unter dem Gewoelbe ...). boden: das Stueck steht auf
    dem Boden (Verdeckung und Schmutz dort). Liefert (Bild h x w x 3, Zeile 0 unten; uv je Flaeche; Netze; Bericht)."""
    netze = st.netze()
    masse = {}
    for f in st.flaechen:
        u = np.array(f["uv"])
        lo, hi, d = masse.get(f["insel"], (u.min(0), u.max(0), f["dichte"]))
        masse[f["insel"]] = (np.minimum(lo, u.min(0)), np.maximum(hi, u.max(0)), d)
    groesse, ecke, dd = {}, {}, {}
    for k, (lo, hi, dk) in masse.items():
        d = dichte * dk
        dd[k] = d
        a = np.floor(lo * d + 1e-4)
        b = np.maximum(np.ceil(hi * d - 1e-4), a + 1)
        ecke[k] = a
        groesse[k] = (int(b[0] - a[0]) + 2 * RAND, int(b[1] - a[1]) + 2 * RAND)
    w, h, platz = _packen(groesse)
    if w * h > MAX_PIXEL:
        raise SystemExit("%s: Atlas %d x %d ueber %d Pixel" % (st.name, w, h, MAX_PIXEL))
    felder = {}
    for bm, nummer in netze:
        for face, i in nummer:
            f = st.flaechen[i]
            k = f["insel"]
            if k not in felder:
                b, t = groesse[k]
                PU, PV = np.meshgrid(np.arange(b) + 0.5 - RAND, np.arange(t) + 0.5 - RAND)
                felder[k] = dict(PU=PU, PV=PV, best=np.full((t, b), -1e9), P=np.zeros((t, b, 3)), N=np.zeros((t, b, 3)),
                                 art=np.zeros((t, b), object), off=f["off"], belegt=[], kanten=[])
                felder[k]["art"][:] = f["art"]
            F = felder[k]
            schluessel = tuple(sorted(tuple(np.round(q, 3)) for q in f["uv"]))
            if schluessel in F["belegt"]:
                continue
            F["belegt"].append(schluessel)
            zu_uv = {v: np.array(u) * dd[k] - ecke[k] for v, u in _ecken_uv(face, f["p"], f["uv"]).items()}
            vorher = F["best"].copy()
            if len(face.verts) == 3:
                tris = [[l.vert for l in face.loops]]
            else:
                tmp = bmesh.new()
                vs = [tmp.verts.new(v.co) for v in face.verts]
                tf = tmp.faces.new(vs)
                tmp.normal_update()
                tris = []
                tmp.verts.index_update()
                res = bmesh.ops.triangulate(tmp, faces=[tf], ngon_method="EAR_CLIP")
                orig = list(face.verts)
                tris = [[orig[v.index] for v in t.verts] for t in res["faces"]] or [orig]
                tmp.free()
            for t in tris:
                pts = [np.array(v.co) for v in t]
                _texel(f, pts, [zu_uv[v] for v in t], F["PU"], F["PV"], F["best"], F["P"], F["N"], np.array(face.normal))
            F["art"][F["best"] > vorher] = f["art"]
            for e in face.edges:
                if len(e.link_faces) == 2 and e.is_convex and e.calc_face_angle(0) > math.radians(40) and not any(
                        abs(w.co[i] - x) < 1e-3 and abs(q.co[i] - x) < 1e-3 for i, x in st.naht for w, q in [e.verts]):
                    andere = [g for g in e.link_faces if g is not face][0]
                    ne = np.array(face.normal) + np.array(andere.normal)
                    F["kanten"].append((np.array(e.verts[0].co), np.array(e.verts[1].co), ne[1] / max(np.linalg.norm(ne), 1e-6)))
    szene = [st.dreiecke()] + list(umfeld)
    if boden:
        g = 6.0
        szene.append(np.array([[(-g, 0, -g), (g, 0, -g), (g, 0, g)], [(-g, 0, -g), (g, 0, g), (-g, 0, g)]], float))
    bvh = baum(szene)
    kugel = _kugel(AO_STRAHLEN)
    farben = {n: np.array(c, float) for n, c in REIHEN.items()}
    bild = np.zeros((h, w, 3)) + farben["Stein"][0]                          # auch ungenutzte Texel aus der Palette
    for k in sorted(felder, key=str):
        F, d = felder[k], dd[k]
        U = (F["PU"] + ecke[k][0]) / d + F["off"][0]
        V = (F["PV"] + ecke[k][1]) / d + F["off"][1]
        t, b = U.shape
        ao = np.zeros((t, b))
        if schattierung and k != "verdeckt":
            ao = _verdeckung(F["P"], F["N"], bvh, kugel)
        for art in sorted(set(F["art"].ravel())):
            reihe, lo, hi, amp, kante, muster = ARTEN[art]
            hier = F["art"] == art
            s = np.asarray(muster(U, V, F["P"], F["N"], d), float)
            if schattierung and amp:
                wolke = zufall(np.floor(U * d / 2), np.floor(V * d / 2), samen=7) - 0.5
                s = s - np.round(ao * amp + 0.35 * wolke * (ao > 0.12))
                if boden:
                    y = F["P"][..., 1]
                    dreck = np.clip(1 - y / 0.4, 0, 1) * np.where(np.abs(F["N"][..., 1]) < 0.7, 1, 0)
                    s = s - np.round(dreck * (1.0 + 1.6 * zufall(np.floor(U * d / 4), np.floor(V * d / 3), samen=13)))
                if kante:
                    for p, q, oben in F["kanten"]:
                        pq = q - p
                        r = np.clip(((F["P"] - p) @ pq) / max(pq @ pq, 1e-9), 0, 1)
                        ab = np.linalg.norm(F["P"] - (p + r[..., None] * pq), axis=-1)
                        nah = ab < 1.3 / d
                        plus = kante if oben > -0.3 else kante - 1
                        luecke = zufall(np.floor(U * d / 5), np.floor(V * d / 5), samen=17) > 0.10
                        s = np.where(nah & (ao < 0.55) & luecke, np.maximum(s, np.round(np.median(s[hier]) + plus - 2 * ao)), s)
            s = np.clip(np.round(s), lo, hi).astype(int)
            x, y = platz[k]
            bild[y:y + t, x:x + b][hier] = farben[reihe][s][hier]
    uv = []
    for f in st.flaechen:
        k = f["insel"]
        x, y = platz[k]
        uv.append([((u * dd[k] - ecke[k][0] + RAND + x) / w, (v * dd[k] - ecke[k][1] + RAND + y) / h) for u, v in f["uv"]])
    bericht = dict(atlas=(w, h), farben=len({tuple(c) for c in bild.reshape(-1, 3).astype(int)}))
    return bild, uv, netze, bericht


def _verdeckung(P, N, bvh, kugel):
    """Verdeckung 0..1 je Texel, gerechnet je 2 x 2 Texel; dazu Schlagschatten von Ueberhaengen auf stehende Flaechen."""
    t, b = P.shape[:2]
    aus = np.zeros(((t + 1) // 2, (b + 1) // 2))
    for j in range(aus.shape[0]):
        for i in range(aus.shape[1]):
            y, x = min(2 * j + 1, t - 1), min(2 * i + 1, b - 1)
            n = N[y, x]
            if not n.any():
                continue
            o = Vector(P[y, x] + n * 0.012)
            a = np.array((0, 1, 0)) if abs(n[1]) < 0.9 else np.array((1, 0, 0))
            s = np.cross(a, n)
            s /= np.linalg.norm(s)
            q = np.cross(n, s)
            summe = 0.0
            for c in kugel:
                hit = bvh.ray_cast(o, Vector(c[0] * s + c[1] * q + c[2] * n), AO_WEITE)
                if hit[0] is not None:
                    summe += 1 - (hit[3] / AO_WEITE) ** 0.7
            wert = summe / len(kugel)
            if abs(n[1]) < 0.6:
                hit = bvh.ray_cast(o, Vector(n * 0.55 + np.array((0, 1, 0))), 0.5)
                if hit[0] is not None:
                    wert += 0.22 * (1 - hit[3] / 0.5)
            aus[j, i] = min(wert, 1)
    return np.repeat(np.repeat(aus, 2, 0), 2, 1)[:t, :b]


# --- Ausgabe --------------------------------------------------------------------------------------------------------------

def netz(st, uv, netze, name=None):
    """Blender-Netz in Weltachsen (ein Netz, flach schattiert), ohne Material."""
    bm = bmesh.new()
    lage = bm.loops.layers.uv.verify()
    for quelle, nummer in netze:
        ecken = {}
        for face, i in nummer:
            zu = _ecken_uv(face, st.flaechen[i]["p"], uv[i])
            vs = []
            for v in face.verts:
                if v not in ecken:
                    ecken[v] = bm.verts.new(psx.G(v.co))
                vs.append(ecken[v])
            g = bm.faces.new(vs)
            for l, v in zip(g.loops, face.verts):
                l[lage].uv = zu[v]
    bm.normal_update()
    bmesh.ops.triangulate(bm, faces=list(bm.faces), ngon_method="EAR_CLIP")
    me = bpy.data.meshes.new(name or st.name)
    bm.to_mesh(me)
    bm.free()
    me.shade_flat()
    return me


def farbzahl_je_reihe(bild):
    return len({tuple(c) for c in bild.reshape(-1, 3).astype(int)})
