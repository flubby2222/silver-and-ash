"""Holzverbau-Bausteine (Issue #1402): Balken, Bretter, Steine, Wurzeln und die fertigen Teile eines gestuetzten Erdlochs -
Joch (zwei Staender, Kappe, Kopfbaender), Tuerstock mit Schwelle, Decken- und Wandverzug, Erdhaufen, Wurzelstraenge,
Bruchkante des Mauerdurchbruchs.

Jedes Teil bekommt einen eigenen Atlas mit fester Texeldichte (Standard 64 px/m): jede Netzflaeche wird als Rechteck
ausgebreitet, die Maserung laeuft entlang der Balkenachse, Verdeckung und Schlagschatten werden je Texel per Strahl
gebacken und alles hart auf Palettenstufen gerundet (Art Bible Regel 33, 36). Kein Zufall ohne Seed: zwei Laeufe liefern
gleiche Dateien.

Koordinaten in Spiel-Achsen (x seitlich, y oben, z vorn, Meter). Wird aus Blender-Skripten importiert; kein eigener Aufruf.
"""
import math
import os
import sys

import numpy as np

import textur_bausteine as TB

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
PALETTE = os.path.join(ROOT, "assets", "palette", "hauptpalette.json")
WAND_A = os.path.join(ROOT, "assets", "textures", "catacomb_wall.png")

sys.path.insert(0, os.path.join(ROOT, "tools", "textures"))
from erdraum import ERDE                                    # noqa: E402  Erd-Reihe der Fassung r1, Stufe 0 dunkel .. 11 fahl
from erdraum_r2 import ERDE_R2                              # noqa: E402  Erd-Reihe im Spiel, 15 feinere Stufen

ERDFASSUNG = "r2"                                           # "r1": Haufen, Wurzeln und Staub in den alten Farben (#1402)


def v3(x, y, z):
    return np.array((x, y, z), float)


def norm(a):
    return a / max(np.linalg.norm(a), 1e-12)


# =================================================================================================================================
# Geometrie
# =================================================================================================================================
class Bau:
    """Sammelt geschlossene Teile: Ecken und Flaechen mit Material ('art'), Achse (Maserung) und Aussen-Normale."""

    def __init__(self, seed=0):
        self.rng = np.random.default_rng(seed)
        self.teile = []                                  # dict(name, ecken, flaechen)

    def _teil(self, name):
        t = {"name": name, "ecken": [], "flaechen": []}
        self.teile.append(t)
        return t

    def prisma(self, name, zentren, ringe, art, saat=None):
        """Ringe (Liste von n Punkten) um eine Achse (zentren) zu einem geschlossenen Koerper verbinden."""
        t = self._teil(name)
        n = len(ringe[0])
        m = len(ringe)
        for ring in ringe:
            t["ecken"].extend(ring)
        nummer = lambda i, k: i * n + k % n
        saat = int(self.rng.integers(1e6)) if saat is None else saat
        laenge = [0.0]
        for i in range(1, m):
            laenge.append(laenge[-1] + np.linalg.norm(zentren[i] - zentren[i - 1]))
        umfang = [0.0]
        for k in range(n):
            umfang.append(umfang[-1] + np.linalg.norm(ringe[0][(k + 1) % n] - ringe[0][k]))
        for i in range(m - 1):
            achse = norm(zentren[i + 1] - zentren[i])
            for k in range(n):
                idx = [nummer(i, k), nummer(i, k + 1), nummer(i + 1, k + 1), nummer(i + 1, k)]
                p = [t["ecken"][j] for j in idx]
                mitte = sum(p) / 4
                auf_achse = zentren[i] + achse * np.dot(mitte - zentren[i], achse)
                nn = norm(np.cross(p[2] - p[0], p[3] - p[1]))
                if np.dot(nn, mitte - auf_achse) < 0:
                    nn = -nn
                t["flaechen"].append(dict(idx=idx, art=art, achse=achse, n=nn, a0=laenge[i], p0=zentren[i],
                                          s0=umfang[k], s1=umfang[k + 1], kappe=False, saat=saat, n_ecken=n, k=k))
        for i, richtung in ((0, -norm(zentren[1] - zentren[0])), (m - 1, norm(zentren[-1] - zentren[-2]))):
            idx = [nummer(i, k) for k in range(n)]
            t["flaechen"].append(dict(idx=idx, art=art, achse=None, n=richtung, mitte=zentren[i], kappe=True, saat=saat,
                                      a0=laenge[i], p0=zentren[i], s0=0.0, s1=0.0, n_ecken=n, k=0))
        return t

    @staticmethod
    def rahmen(p0, p1, oben=(0, 1, 0)):
        achse = norm(p1 - p0)
        o = np.array(oben, float)
        if abs(np.dot(achse, o)) > 0.95:
            o = v3(0, 0, 1)
        seite = norm(np.cross(achse, o))
        hoch = norm(np.cross(seite, achse))
        return achse, seite, hoch

    def balken(self, name, p0, p1, breite, hoehe, art="holz", fase=0.04, ringe=3, stoer=0.008, oben=(0, 1, 0), saat=None):
        """Kantholz mit gefasten Kanten (acht Ecken), entlang p0 -> p1, mit leichten Unregelmaessigkeiten."""
        p0, p1 = v3(*p0), v3(*p1)
        achse, seite, hoch = self.rahmen(p0, p1, oben)
        w, h, f = breite / 2, hoehe / 2, min(fase, breite / 2.2, hoehe / 2.2)
        quer = [(w, -h + f), (w, h - f), (w - f, h), (-w + f, h), (-w, h - f), (-w, -h + f), (-w + f, -h), (w - f, -h)]
        zentren, reihen = [], []
        for i in range(ringe):
            q = i / (ringe - 1)
            c = p0 + (p1 - p0) * q
            zentren.append(c)
            ring = []
            for a, b in quer:
                s = 0.0 if i in (0, ringe - 1) else 1.0
                ja, jb = (self.rng.random(2) - 0.5) * 2 * stoer * (0.35 + 0.65 * s)
                ring.append(c + seite * (a + ja) + hoch * (b + jb))
            reihen.append(ring)
        return self.prisma(name, zentren, reihen, art, saat)

    def brett(self, name, p0, p1, breite, dicke, art="holz", stoer=0.006, oben=(0, 1, 0)):
        """Flaches Brett (vier Ecken), Enden leicht schief."""
        p0, p1 = v3(*p0), v3(*p1)
        achse, seite, hoch = self.rahmen(p0, p1, oben)
        w, h = breite / 2, dicke / 2
        reihen = []
        for c in (p0, p1):
            ring = []
            for a, b in ((w, -h), (w, h), (-w, h), (-w, -h)):
                j = (self.rng.random(3) - 0.5) * 2 * stoer
                ring.append(c + seite * a + hoch * b + j[0] * achse + j[1] * seite)
            reihen.append(ring)
        return self.prisma(name, [p0, p1], reihen, art)

    def rohr(self, name, punkte, radien, art="wurzel", ecken=4):
        """Verjuengter, geknickter Strang (Wurzel) entlang der Punkte."""
        punkte = [v3(*p) for p in punkte]
        reihen = []
        for i, c in enumerate(punkte):
            a = punkte[min(i + 1, len(punkte) - 1)] - punkte[max(i - 1, 0)]
            _, seite, hoch = self.rahmen(v3(0, 0, 0), a)
            reihen.append([c + radien[i] * (math.cos(2 * math.pi * k / ecken + 0.6) * seite
                                             + math.sin(2 * math.pi * k / ecken + 0.6) * hoch) for k in range(ecken)])
        return self.prisma(name, punkte, reihen, art)

    def platte(self, name, mitte, rx, rz, hoehe=0.04, ecken=5, art="mauer"):
        """Flaches, unregelmaessiges Bruchstueck am Boden (Unterkante knapp im Boden)."""
        cx, cy, cz = mitte
        winkel = [2 * math.pi * (k + 0.6 * (self.rng.random() - 0.5)) / ecken for k in range(ecken)]
        j = [1 + 0.6 * (self.rng.random() - 0.5) for _ in range(ecken)]
        reihen, zentren = [], []
        for y, faktor in ((-0.01, 1.0), (hoehe, 0.86)):
            reihen.append([v3(cx + math.cos(w) * rx * f * faktor, cy + y, cz + math.sin(w) * rz * f * faktor)
                           for w, f in zip(winkel, j)])
            zentren.append(v3(cx, cy + y, cz))
        return self.prisma(name, zentren, reihen, art)

    def haufen(self, name, mitte, rx, rz, hoehe, ecken=10, art="erde"):
        """Kleiner Schuettkegel: drei Ringe, Grundflaeche geschlossen; Unterkante leicht im Boden."""
        cx, cy, cz = mitte
        reihen, zentren = [], []
        for faktor, y in ((1.0, -0.01), (0.72, hoehe * 0.45), (0.38, hoehe * 0.85), (0.08, hoehe)):
            ring = []
            for k in range(ecken):
                w = 2 * math.pi * k / ecken
                j = 1 + (self.rng.random() - 0.5) * 0.5 * (1 if faktor > 0.1 else 0)
                jy = (self.rng.random() - 0.5) * hoehe * 0.18 if y > 0 else 0.0
                ring.append(v3(cx + math.cos(w) * rx * faktor * j, cy + y + jy, cz + math.sin(w) * rz * faktor * j))
            reihen.append(ring)
            zentren.append(v3(cx, cy + y, cz))
        return self.prisma(name, zentren, reihen, art)

    def dreiecke(self):
        return sum(len(f["idx"]) - 2 for t in self.teile for f in t["flaechen"])


def schlank(bau, kantig=("nagel", "lasche"), ringe_weg=None):
    """Dasselbe Stueck mit weniger Dreiecken (Issue #1416, Richtwert 400), alle Koerper bleiben geschlossen: Teile, deren Name
    mit 'kantig' beginnt, verlieren ihre Fase von wenigen Millimetern (28 -> 12 Dreiecke); ringe_weg nimmt aus einem langen
    Balken die genannten Zwischenringe ({Name: (Nummern)}). Lage, Masse, Maserung und alle Zufallswerte bleiben."""
    def ringe_von(t):
        n = t["flaechen"][0]["n_ecken"]
        return [t["ecken"][i:i + n] for i in range(0, len(t["ecken"]), n)]

    alt, bau.teile = bau.teile, []
    for t in alt:
        weg = (ringe_weg or {}).get(t["name"], ())
        ringe, erste = ringe_von(t), t["flaechen"][0]
        if t["name"].startswith(kantig) and erste["n_ecken"] == 8:
            neu = []
            for r in ringe:                                 # Reihenfolge der Ecken wie in balken()
                seite, hoch = norm(r[0] - r[5]), norm(r[2] - r[7])
                w, h, c = np.dot(r[0] - r[5], seite) / 2, np.dot(r[2] - r[7], hoch) / 2, sum(r) / 8
                neu.append([c + seite * a * w + hoch * b * h for a, b in ((1, -1), (1, 1), (-1, 1), (-1, -1))])
            ringe = neu
        elif not weg:
            bau.teile.append(t)
            continue
        ringe = [r for i, r in enumerate(ringe) if i not in weg]
        bau.prisma(t["name"], [sum(r) / len(r) for r in ringe], ringe, erste["art"], saat=erste["saat"])
    return bau


# =================================================================================================================================
# Atlas
# =================================================================================================================================
def _basis(t, f):
    p = [t["ecken"][i] for i in f["idx"]]
    n = f["n"]
    u = f["achse"] if f["achse"] is not None else norm(p[1] - p[0])
    u = norm(u - n * np.dot(u, n))
    w = norm(np.cross(n, u))
    o = sum(p) / len(p)
    coords = np.array([(np.dot(q - o, u), np.dot(q - o, w)) for q in p])
    return o, u, w, coords


def _packen(groessen, breite):
    """Regal-Packer: groessen [(w, h)], 1 px Rand je Seite. Liefert Positionen und Gesamthoehe."""
    ordnung = sorted(range(len(groessen)), key=lambda i: -groessen[i][1])
    x = y = zeile = 0
    pos = [None] * len(groessen)
    for i in ordnung:
        w, h = groessen[i][0] + 2, groessen[i][1] + 2
        if x + w > breite:
            x, y, zeile = 0, y + zeile, 0
        pos[i] = (x + 1, y + 1)
        x += w
        zeile = max(zeile, h)
    return pos, y + zeile


def atlas(bau, dichte=64.0, max_breite=512):
    """Rechtecke je Flaeche packen. Liefert (breite, hoehe, liste je Flaeche)."""
    infos, groessen = [], []
    for t in bau.teile:
        for f in t["flaechen"]:
            o, u, w, co = _basis(t, f)
            lo, hi = co.min(0), co.max(0)
            spann = np.maximum(hi - lo, 1e-4)
            groesse = (min(max_breite - 2, max(2, int(math.ceil(spann[0] * dichte - 0.25)))),
                       max(2, int(math.ceil(spann[1] * dichte - 0.25))))
            infos.append(dict(t=t, f=f, o=o, u=u, w=w, co=co, lo=lo, spann=spann, groesse=groesse))
            groessen.append(groesse)
    for breite in (64, 128, 256, 512):
        if breite > max_breite or max(g[0] for g in groessen) + 2 > breite:
            continue
        pos, hoehe = _packen(groessen, breite)
        ziel = 2 ** int(math.ceil(math.log2(max(hoehe, 16))))
        if ziel <= max(breite, 64) * 2 and ziel <= 512:
            break
    else:
        breite = max_breite
        pos, hoehe = _packen(groessen, breite)
        ziel = 2 ** int(math.ceil(math.log2(max(hoehe, 16))))
    assert ziel <= 512, f"Atlas zu gross: {breite} x {ziel}"
    for inf, p in zip(infos, pos):
        inf["pos"] = p
    return breite, ziel, infos


# =================================================================================================================================
# Malen
# =================================================================================================================================
def _bvh(bau, extra):
    from mathutils.bvhtree import BVHTree
    verts, tris = [], []
    for t in bau.teile:
        o = len(verts)
        verts.extend(tuple(p) for p in t["ecken"])
        for f in t["flaechen"]:
            idx = [o + i for i in f["idx"]]
            tris.extend((idx[0], idx[k], idx[k + 1]) for k in range(1, len(idx) - 1))
    for quad in extra:
        o = len(verts)
        verts.extend(tuple(p) for p in quad)
        tris.extend([(o, o + 1, o + 2), (o, o + 2, o + 3)])
    return BVHTree.FromPolygons(verts, tris)


def _verdeckung(baum, P, N, strahlen=20, weite=0.3, versatz=0.004):
    from mathutils import Vector
    H = TB._halbkugel(strahlen)
    occ = np.zeros(len(P))
    for i, (p, n) in enumerate(zip(P, N)):
        t = norm(np.cross(n, (1.0, 0.0, 0.0) if abs(n[0]) < 0.9 else (0.0, 1.0, 0.0)))
        b = np.cross(n, t)
        D = H[:, :1] * t + H[:, 1:2] * b + H[:, 2:] * n
        o = Vector(p + n * versatz)
        s = 0.0
        for d in D:
            hit = baum.ray_cast(o, Vector(d), weite)
            if hit[0] is not None:
                s += 1.0 - 0.5 * hit[3] / weite
        occ[i] = s / strahlen
    return occ


def _schatten(baum, P, N, richtung=(0.15, 1.0, 0.3), weite=0.55, versatz=0.006):
    from mathutils import Vector
    r = norm(v3(*richtung))
    D = [r, norm(r + v3(0.25, 0, 0.0)), norm(r - v3(0.25, 0, 0)), norm(r + v3(0, 0, 0.25))]
    out = np.zeros(len(P))
    for i, (p, n) in enumerate(zip(P, N)):
        if np.dot(n, r) < 0:
            continue                                      # abgewandte Flaechen dunkelt schon die Licht-Richtung im Spiel
        o = Vector(p + n * versatz)
        out[i] = sum(baum.ray_cast(o, Vector(d), weite)[0] is not None for d in D) / len(D)
    return out


def _bild_laden(pfad):
    import bpy
    img = bpy.data.images.load(pfad, check_existing=False)
    img.colorspace_settings.name = "Non-Color"
    w, h = img.size
    a = np.array(img.pixels[:], np.float32).reshape(h, w, 4)[..., :3] * 255
    bpy.data.images.remove(img)
    return np.round(a)


def _stufen(reihe, v, erlaubt):
    return np.asarray(reihe, float)[TB.stufe_waehlen(v, erlaubt)]


def _erde(v, erlaubt):
    """Wie _stufen fuer Erde. Gemalt ist in den 12 Stufen von r1; r2 legt sie mit weniger Spanne um die Stufe des neuen Bodens
    (7,2 statt 5,1), damit Haufen und Wurzeln zu ihm so stehen wie frueher zum alten."""
    if ERDFASSUNG == "r1":
        return _stufen(ERDE, v, erlaubt)
    um = lambda s: 7.2 + 1.35 * (np.asarray(s, float) - 5.1)
    unten, oben = (int(np.clip(np.round(um(s)), 0, len(ERDE_R2) - 1)) for s in (min(erlaubt), max(erlaubt)))
    return _stufen(ERDE_R2, um(v), tuple(range(unten, oben + 1)))


def malen(bau, dichte=64.0, verdecker=(), schattierung=True, bvh_weite=0.3):
    """Atlas anlegen und malen. verdecker: Vierecke (Waende, Boden, Decke), die nur fuer die Verdeckung zaehlen.
    Liefert (Bild h x b x 3 mit Zeile 0 unten, Liste je Flaeche mit UVs)."""
    pal = TB.palette_laden(PALETTE)
    holz, eisen, stein = pal["Holz"], pal["Eisen"], pal["Stein"]
    mauer = _bild_laden(WAND_A)                            # Zeile 0 = unten
    breite, hoehe, infos = atlas(bau, dichte)
    baum = _bvh(bau, verdecker)
    bild = np.zeros((hoehe, breite, 3))
    belegt = np.zeros((hoehe, breite), bool)
    knoten = {}

    for inf in infos:
        f, (x0, y0), (w, h) = inf["f"], inf["pos"], inf["groesse"]
        i, j = np.meshgrid(np.arange(w) + 0.5, np.arange(h) + 0.5)
        cu = inf["lo"][0] + i.ravel() / w * inf["spann"][0]
        cv = inf["lo"][1] + j.ravel() / h * inf["spann"][1]
        P = inf["o"][None] + cu[:, None] * inf["u"][None] + cv[:, None] * inf["w"][None]
        n = f["n"]
        N = np.repeat(n[None], len(P), 0)
        art = f["art"]
        saat = f["saat"]
        a = (P - f["p0"]) @ (f["achse"] if f["achse"] is not None else v3(0, 1, 0)) + f["a0"]
        # Umfangs-Koordinate: s0 an der einen Ecke der Flaeche, Verlauf quer zur Achse
        s = f["s0"] + (cv - cv.min()) if not f["kappe"] else cu
        occ = _verdeckung(baum, P, N, weite=bvh_weite) if schattierung else np.zeros(len(P))
        sch = _schatten(baum, P, N) if schattierung else np.zeros(len(P))
        dunkel = TB.verlauf(occ, 0.05, 0.42) * 2.3 + sch * 1.2 if schattierung else 0.0
        fase = (not f["kappe"]) and f["n_ecken"] == 8 and f["k"] % 2 == 1
        oben = n[1] > 0.7

        def R(sx, sy, sd, okt=1):
            return TB.rauschen3(np.stack([sx, sy, np.full(len(sx), saat % 97 * 0.37)], 1), 1.0, sd, okt)

        if art in ("holz", "brett"):
            grund = 3.15
            v = grund + 0.7 * R(s * 24, a * 1.5, saat % 53) + 0.4 * R(s * 48, a * 3.5, saat % 31)
            riss = R(s * 38 + 0.6 * R(a * 6, s * 3, 5), a * 1.1, saat % 41 + 3)
            v[riss > 0.6] -= 1.3
            v[(riss < -0.62)] += 0.7
            rk = knoten.setdefault(saat, np.random.default_rng(saat).random((3, 2)))
            for (k1, k2) in rk:
                ak, sk = k1 * 3.4, k2 * 0.9
                d = np.hypot((a - ak) / 2.2, s - sk)
                v[d < 0.028] -= 1.6
                v[(d >= 0.028) & (d < 0.045)] += 0.7
            if f["kappe"]:
                m = f["mitte"]
                q = P - m
                r = np.linalg.norm(q - np.outer(q @ n, n), axis=1)
                v = 3.0 + 0.8 * np.sin(r * 130 + 3 * R(cu * 9, cv * 9, saat % 17)) - 0.8 * (r < 0.025)
                winkel = np.arctan2(q @ inf["w"], q @ inf["u"])
                v[(np.abs(winkel - (saat % 7 - 3) * 0.6) < 0.2) & (r > 0.03)] -= 1.4
            v += 0.45 * fase + 0.35 * oben
            v -= 1.3 * TB.verlauf(P[:, 1], 0.55, 0.05) * (0.6 + 0.8 * (R(cu * 11, cv * 11, 7) > 0))
            v = v - dunkel
            farbe = _stufen(holz, v, (0, 1, 2, 3, 4, 5))
            if oben:                                          # Erdstaub auf waagerechten Flaechen
                staub = R(P[:, 0] * 14, P[:, 2] * 14, 9) > 0.15
                farbe[staub] = _erde(5.0 + 1.2 * R(P[:, 0] * 30, P[:, 2] * 30, 3) - dunkel if not np.isscalar(dunkel)
                                     else 5.0 + 0 * a, (2, 3, 4, 5, 6))[staub]
        elif art == "eisen":
            v = 2.2 + 0.8 * R(cu * 40, cv * 40, 3) + 0.6 * fase + 0.6 * oben - dunkel
            farbe = _stufen(eisen, v, (0, 1, 2, 3, 4))
        elif art == "stein":
            v = 5.5 + 1.6 * R(P[:, 0] * 9 + P[:, 1] * 5, P[:, 2] * 9 + P[:, 1] * 7, saat % 11, 2) + 1.2 * oben + 0.6 * fase
            v -= 1.0 * TB.verlauf(P[:, 1], 0.1, 0.0)
            farbe = _stufen(stein, v - dunkel, (2, 3, 4, 5, 6, 7, 8, 9))
        elif art == "mauer":                                   # Mauerkachel der Katakombe nach Weltlage, mit Schattierung
            achse_n = int(np.argmax(np.abs(n)))
            hu, hv = {0: (2, 1), 1: (0, 2), 2: (0, 1)}[achse_n]
            tx = np.mod((P[:, hu] * 64).astype(int), 64)
            ty = np.mod((P[:, hv] * 64).astype(int), 64)
            grund = mauer[ty, tx]
            d = ((grund[:, None, :] - np.asarray(stein, float)[None]) ** 2).sum(-1).argmin(1)
            v = d.astype(float) + 0.8 * oben + 0.6 * fase - dunkel
            farbe = _stufen(stein, v, tuple(range(1, 12)))
        elif art == "erde":
            v = 5.6 + 1.3 * R(P[:, 0] * 8 + P[:, 1] * 5, P[:, 2] * 8 + P[:, 1] * 6, saat % 13, 2) + 1.1 * oben
            kies = R(P[:, 0] * 17 + P[:, 1] * 9, P[:, 2] * 17 + P[:, 1] * 11, saat % 19 + 1)
            v += 2.0 * (kies > 0.55) - 1.4 * (kies < -0.6)
            v -= 1.6 * TB.verlauf(P[:, 1], 0.09, 0.0)
            farbe = _erde(v - dunkel, tuple(range(1, 9)))
        elif art == "wurzel":
            v = (9.0 if ERDFASSUNG == "r1" else 8.2) + 0.8 * R(s * 60, a * 3, saat % 23) - 1.8 * (R(s * 90, a * 5, saat % 29) > 0.4)
            v += 0.9 * oben                                   # fahl: Wurzeln heben sich von der Erde ab, auch von unten
            farbe = _erde(v - (dunkel * 0.3 if not np.isscalar(dunkel) else 0), tuple(range(5, 12)))
        else:
            raise ValueError(art)
        bild[y0:y0 + h, x0:x0 + w] = farbe.reshape(h, w, 3)
        belegt[y0:y0 + h, x0:x0 + w] = True
        lo, sp = inf["lo"], inf["spann"]
        inf["uv"] = [((x0 + (c[0] - lo[0]) / sp[0] * w) / breite, (y0 + (c[1] - lo[1]) / sp[1] * h) / hoehe) for c in inf["co"]]
    bild = TB.ausbluten(bild, belegt, 1)
    bild[bild.sum(axis=2) == 0] = (30, 19, 26)                  # freie Atlasflaeche: Palettenfarbe statt Schwarz
    farben = len(np.unique(bild[belegt].astype(int), axis=0))
    print("Atlas %d x %d, %d Farben, Belegung %d %%" % (breite, hoehe, farben, round(100 * belegt.mean())))
    return bild, infos


# =================================================================================================================================
# Blender
# =================================================================================================================================
def objekte(bau, infos, material, sammlung, name):
    """Ein Netz aus allen Teilen (Spiel-Achsen -> Blender), Normalen nach aussen, UVs aus dem Atlas."""
    import bmesh
    import bpy
    ecken, flaechen, uvs = [], [], []
    starts = {}
    for t in bau.teile:
        starts[id(t)] = len(ecken)
        ecken.extend((p[0], -p[2], p[1]) for p in t["ecken"])
    for inf in infos:
        o = starts[id(inf["t"])]
        idx = [o + i for i in inf["f"]["idx"]]
        # Umlaufsinn: Aussen-Normale in Blender-Achsen (x, -z, y)
        n = inf["f"]["n"]
        nb = np.array((n[0], -n[2], n[1]))
        p = [np.array(ecken[i]) for i in idx]
        ist = np.zeros(3)
        for k in range(len(p)):
            a, b = p[k], p[(k + 1) % len(p)]
            ist += np.array(((a[1] - b[1]) * (a[2] + b[2]), (a[2] - b[2]) * (a[0] + b[0]), (a[0] - b[0]) * (a[1] + b[1])))
        uv = list(inf["uv"])
        if np.dot(ist, nb) < 0:
            idx, uv = idx[::-1], uv[::-1]
        flaechen.append(idx)
        uvs.append(uv)
    me = bpy.data.meshes.new(name)
    me.from_pydata(ecken, [], flaechen)
    me.update()
    lay = me.uv_layers.new(name="UVMap")
    for poly, uv in zip(me.polygons, uvs):
        for li, q in zip(poly.loop_indices, uv):
            lay.data[li].uv = q
    me.materials.append(material)
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.triangulate(bm, faces=bm.faces[:])
    bm.to_mesh(me)
    bm.free()
    for poly in me.polygons:
        poly.use_smooth = False
    ob = bpy.data.objects.new(name, me)
    ob["smooth"] = False
    sammlung.objects.link(ob)
    return ob


# =================================================================================================================================
# Fertige Teile
# =================================================================================================================================
def joch(spann=6.0, hoehe=4.0, seed=1):
    """Tuerstock-Joch quer durch den Raum: zwei Staender an den Waenden (z = 0 und z = spann), je auf einem Fundamentstein,
    Kappe darauf, Kopfbaender, Eisenlaschen und Holznaegel. Ursprung: Bodenmitte der Jochebene an der Wand z = 0; die
    Ebene liegt bei x = 0. Kappen-Oberkante = hoehe - 0,07 (darauf liegen die Bretter)."""
    b = Bau(seed)
    wz = 0.18                                                  # Staender-Mitte vor der Wand (dahinter der Wandverzug)
    kappe_unten = hoehe - 0.37
    for i, (z, r) in enumerate(((wz, 1), (spann - wz, -1))):
        b.balken(f"fundament{i}", (0, 0, z), (0, 0.13, z), 0.36, 0.34, art="stein", fase=0.05, ringe=2, stoer=0.012,
                 oben=(0, 0, 1))
        b.balken(f"staender{i}", (0, 0.11, z), (0, kappe_unten + 0.02, z), 0.24, 0.24, fase=0.045, ringe=4, stoer=0.012,
                 oben=(0, 0, 1))
        # Kopfband: vom Staender schraeg unter die Kappe
        b.balken(f"kopfband{i}", (0, hoehe - 1.28, z + r * 0.08), (0, kappe_unten + 0.05, z + r * 0.98), 0.15, 0.14,
                 fase=0.03, ringe=2, stoer=0.004, oben=(0, 0, 1))
        # Lasche am Staenderkopf, beidseitig (x), und Holznaegel an Kopfband
        for x in (-0.124, 0.124):
            b.balken(f"lasche{i}{'l' if x < 0 else 'r'}", (x, kappe_unten - 0.22, z), (x, kappe_unten + 0.2, z), 0.016, 0.07,
                     art="eisen", fase=0.004, ringe=2, stoer=0.001, oben=(0, 0, 1))
        for k, (y, dz) in enumerate(((hoehe - 1.19, 0.12), (kappe_unten + 0.02, 0.9))):
            zz = z + r * dz
            b.balken(f"nagel{i}{k}", (-0.11, y, zz), (0.11, y, zz), 0.045, 0.045, fase=0.012, ringe=2, stoer=0.001)
    b.balken("kappe", (0, hoehe - 0.22, 0.01), (0, hoehe - 0.22, spann - 0.01), 0.28, 0.30, fase=0.055, ringe=6, stoer=0.014)
    return b


def tuerstock(weite=2.0, hoehe=2.5, seed=3):
    """Eingangsrahmen am Uebergang: Schwelle, zwei Staender darauf, Sturzbalken, kleine Kopfbaender, Laschen. Ursprung:
    Bodenmitte, Rahmenebene z = 0. weite = lichte Breite zwischen den Mauern (Pfosten stehen an ihnen)."""
    b = Bau(seed)
    xp = weite / 2 - 0.11
    b.balken("schwelle", (-weite / 2, 0.035, 0), (weite / 2, 0.035, 0), 0.26, 0.11, fase=0.025, ringe=4, stoer=0.01)
    for s in (-1, 1):
        x = s * xp
        b.balken(f"pfosten{s}", (x, 0.08, 0), (x, hoehe + 0.02, 0), 0.20, 0.22, fase=0.035, ringe=4, stoer=0.01,
                 oben=(0, 0, 1))
        b.balken(f"band{s}", (x - s * 0.07, hoehe - 0.45, 0), (x - s * 0.47, hoehe + 0.04, 0), 0.10, 0.10, fase=0.02,
                 ringe=2, stoer=0.003, oben=(0, 0, 1))
        for z in (-0.114, 0.114):
            b.balken(f"lasche{s}{z > 0}", (x, hoehe - 0.24, z), (x, hoehe + 0.17, z), 0.07, 0.014, art="eisen",
                     fase=0.003, ringe=2, stoer=0.001, oben=(0, 0, 1))
    b.balken("sturz", (-weite / 2, hoehe + 0.13, 0), (weite / 2, hoehe + 0.13, 0), 0.28, 0.26, fase=0.045, ringe=4,
             stoer=0.012)
    return b


def deckenverzug(laenge, hoehe, spann=6.0, seed=5):
    """Bretter auf zwei Kappen (Laengsrichtung x von 0 bis laenge), Unterkante = hoehe - 0,07. Mit Luecken, damit die Erde
    mit Wurzeln durchscheint; jedes Brett reicht von Kappe zu Kappe (und 0,1 darueber hinaus)."""
    b = Bau(seed)
    rng = np.random.default_rng(seed + 1)
    y = hoehe - 0.04
    plaetze = []
    z = 0.16
    while z < spann - 0.1:
        w = rng.uniform(0.20, 0.32)
        rand = min(z, spann - z - w)
        if rand < 1.3 or (2.45 < z < 2.75):                     # an den Waenden dicht, in der Mitte offen
            if rng.random() > 0.12:
                plaetze.append((z + w / 2, w))
        z += w + rng.uniform(0.03, 0.10)
    for i, (zm, w) in enumerate(plaetze):
        y0, y1 = y + rng.uniform(-0.005, 0.005), y + rng.uniform(-0.005, 0.005)
        b.brett(f"brett{i}", (-0.1 - rng.uniform(0, 0.06), y0, zm + rng.uniform(-0.01, 0.01)),
                (laenge + 0.1 + rng.uniform(0, 0.06), y1, zm), w, 0.05, stoer=0.01)
    return b


def wandverzug(laenge, hoehen, seed=7):
    """Waagerechte Bretter hinter den Staendern an der Wand z = 0, von Joch (x = 0) zu Joch (x = laenge)."""
    b = Bau(seed)
    rng = np.random.default_rng(seed)
    for i, (y, w) in enumerate(hoehen):
        b.brett(f"wand{i}", (-0.02, y + rng.uniform(-0.02, 0.02), 0.03), (laenge + 0.02, y + rng.uniform(-0.02, 0.02), 0.03),
                w, 0.05, stoer=0.012, oben=(0, 0, 1))
    return b


def erdhaufen(seed=11):
    """Herabgerieselte Erde am Wandfuss: ein grosser und zwei kleine Haufen, Brocken dazwischen (Breite etwa 1,6 m)."""
    b = Bau(seed)
    b.haufen("haufen", (0, 0, 0.18), 0.62, 0.36, 0.28)
    b.haufen("neben", (0.62, 0, 0.14), 0.30, 0.22, 0.14, ecken=8)
    b.haufen("neben2", (-0.55, 0, 0.12), 0.26, 0.18, 0.10, ecken=7)
    rng = np.random.default_rng(seed)
    for i in range(5):                                          # unregelmaessige Brocken (stehende Kantstuecke lasen sich wie Huelsen)
        x, z, r = rng.uniform(-0.7, 0.85), rng.uniform(0.24, 0.55), rng.uniform(0.045, 0.09)
        b.haufen(f"brocken{i}", (x, 0, z), r * 1.25, r * 0.95, r * 1.1, ecken=5, art="stein" if i % 2 == 0 else "erde")
    return b


def wurzeln(seed=13, haengend=0.95):
    """Eine Wurzel in der Erddecke (Ursprung an der Decke, y = 0, Deckenflaeche): Ein Hauptstrang laeuft in EINE Richtung halb
    eingewachsen unter der Decke entlang, gabelt sich spitz und verschwindet wieder; die Haarwurzeln haengen an verschiedenen
    Stellen davon herab. Kein Knoten in der Mitte: strahlenfoermig gespreizte Aeste lasen sich wie eine Spinne."""
    b = Bau(seed)
    rng = np.random.default_rng(seed)
    haupt = [(-0.78, 0.07, -0.05), (-0.52, -0.03, 0.03), (-0.2, -0.05, -0.04), (0.14, -0.045, 0.07), (0.46, -0.04, 0.02),
             (0.72, -0.02, 0.11), (0.92, 0.04, 0.13)]
    b.rohr("haupt", haupt, [0.095, 0.082, 0.07, 0.056, 0.044, 0.032, 0.018])
    b.rohr("gabel", [haupt[2], (0.04, -0.035, -0.2), (0.28, -0.03, -0.3), (0.52, 0.04, -0.36)], [0.055, 0.04, 0.028, 0.014])

    def strang(name, start, laenge, r0, n):
        pts, rad = [tuple(start)], [r0]
        p = np.array(start, float)
        phase = rng.uniform(0, 6.28)
        for i in range(n):
            q = (i + 1) / n
            p = p + np.array((0.045 * math.sin(phase + 2.2 * i), -laenge / n, 0.035 * math.sin(phase * 2 + 1.7 * i)))
            pts.append(tuple(p))
            rad.append(r0 * (1 - 0.82 * q))
        b.rohr(name, pts, rad)
        return pts, rad

    p0, r0 = strang("h0", haupt[2], haengend * 0.85, 0.045, 5)
    strang("h1", haupt[3], haengend * 0.45, 0.03, 3)
    strang("h2", haupt[5], haengend * 0.3, 0.024, 2)
    strang("t0", p0[2], haengend * 0.25, r0[2] * 0.6, 2)
    return b


def bruchkante(weite=1.75, hoehe=3.0, seed=17):
    """Ausgebrochene Mauersteine um die Oeffnung (Ebene z = 0, Ursprung Bodenmitte): links, rechts und oben ragen
    unregelmaessige Bruchsteine in die Oeffnung; unten liegen ein paar herausgefallene Steine an den Seiten."""
    b = Bau(seed)
    rng = np.random.default_rng(seed)
    hb = weite / 2

    def klotz(name, mitte, groesse, dreh=0.12):
        x, y, z = mitte
        sx, sy, sz = groesse
        p0 = (x - sx / 2, y + rng.uniform(-dreh, dreh) * sy, z)
        p1 = (x + sx / 2, y + rng.uniform(-dreh, dreh) * sy, z)
        b.balken(name, p0, p1, sz, sy, art="mauer", fase=min(sy, sz) * 0.12, ringe=2, stoer=min(sy, sz) * 0.14)

    y = 0.0
    i = 0
    while y < hoehe - 0.45:
        h = rng.uniform(0.24, 0.42)
        for s in (-1, 1):
            tief = rng.uniform(0.0, 0.2) * (1 if y < 2.2 else 1.6)
            if 0.9 < y < 1.9:                                   # auf Augenhoehe weniger weit, die Oeffnung bleibt frei
                tief *= 0.6
            klotz(f"seite{i}{s}", (s * (hb - tief / 2 + 0.07), y + h / 2, rng.uniform(-0.05, 0.05)),   # Stein liegt auf Stein
                  (tief + 0.14, h * 1.06, 0.3), 0.04)
        y += h
        i += 1
    for s in (-1, 1):                                           # Ecken oben: die Oeffnung ist rund ausgebrochen
        klotz(f"ecke{s}", (s * (hb - 0.1), hoehe - 0.3, rng.uniform(-0.05, 0.05)), (0.36, 0.28, 0.3), 0.3)
    x = -hb + 0.05
    i = 0
    while x < hb - 0.1:
        w = rng.uniform(0.28, 0.5)
        mitte = 1 - abs(x + w / 2) / hb                          # oben in der Mitte am hoechsten
        haengt = rng.uniform(0.0, 0.16) + 0.14 * (1 - mitte)
        klotz(f"oben{i}", (x + w / 2, hoehe - haengt / 2 + 0.05, rng.uniform(-0.07, 0.07)), (w, haengt + 0.2, 0.3), 0.25)
        x += w - 0.02
        i += 1
    for i, (x, z, s) in enumerate(((-0.72, -0.34, 0.22), (-0.55, -0.56, 0.12), (0.68, -0.42, 0.26), (0.5, 0.36, 0.14),
                                  (-0.66, 0.34, 0.13))):
        klotz(f"schutt{i}", (x, s * 0.34, z), (s * 1.3, s * 0.72, s), 0.4)
    # Bodenfuge zum Erdraum (+z): Plattenreste der durchbrochenen Mauer greifen ungleich weit in die Erde, keine gerade Kante
    for i, (x, z, rx, rz) in enumerate(((-0.72, 0.1, 0.2, 0.24), (-0.36, 0.03, 0.22, 0.14), (0.02, 0.14, 0.17, 0.26),
                                        (0.36, 0.02, 0.23, 0.13), (0.7, 0.09, 0.2, 0.2), (0.2, 0.46, 0.09, 0.08))):
        b.platte(f"platte{i}", (x, 0, z), rx, rz, 0.03 + 0.012 * (i % 2))
    return b
