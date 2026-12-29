"""Abwicklung und Bemalung von Gewehr und Donnerbuechse (Issue #1378, angenommen am 2026-12-23; im Spiel seit Issue #1476).

tools/models/long_weapons.py ruft bauen() nach dem Bau der Form auf; von hier allein aus entsteht nur eine Probe.

Ursache der alten Maengel: Alle Teile beider Waffen teilen elf Felder EINES Atlas. Jede Flaeche zeigt dasselbe Feld in
anderer Streckung, deshalb liegen Maserung, Rost und Kanten nie dort, wo die Form sie braucht. Hier bekommt jede Waffe
eine eigene Textur (128 x 128) mit ueberlappungsfreier Abwicklung, und jeder Texel wird aus seiner Lage im Raum bemalt:

  Material       je Bauteil (TEILE), eine Rampe je Material; Farben an der Textur der Pistole gemessen (RAMPEN)
  Verdeckung     Strahlen in die Halbkugel gegen die Waffe selbst: dunkle Fugen an Baendern, Schloss, unter dem Lauf
  Licht          von oben; Metall bekommt je Flaeche einen eigenen Ton (wie der Lauf der Pistole)
  Kanten         abgegriffene Lichtkante nur auf aussen liegenden, freien Kanten
  Maserung       laengs zum Schaft (Achse z der Datei), im Raum gerechnet, laeuft also ueber jede Naht weiter
  Anlauf, Russ   nur wo es einen Grund gibt: in Fugen, an der Muendung, in der Glocke

Die Form bleibt: Dreiecke, Ecken und Normalen kommen Bit fuer Bit aus der Vorlage, nur UV und Bild sind neu (geprueft).

Aufruf (Wurzelverzeichnis; NumPy und BVH kommen aus Blender):
    blender --background --python-exit-code 1 --python tools/models/langwaffen_textur.py -- <ausgabe> [--ohne-schatten] [--vorlage <ordner>]
Schreibt <ausgabe>/rifle.glb, blunderbuss.glb und je ein PNG. Vorlage (Form) ist assets/models oder der Ordner nach --vorlage.
Nach assets/ schreibt es nie. Nichts heruntergeladen.
"""
import json
import math
import os
import struct
import sys
import zlib

import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
TEX = 128

# --- Farben -----------------------------------------------------------------------------------------------------------
# Holz, Stahl, Silber und Feuerstein sind die gemessenen Toene der Pistole (assets/models/pistol.glb, eingebettetes Bild),
# Messing ist neu: gleiche Helligkeitsstufen wie Holz und Stahl, warm, aber deutlich weniger satt als die Palettenreihe.
RAMPEN = {
    "holz": [(46, 31, 22), (58, 39, 27), (67, 45, 30), (73, 49, 33), (81, 54, 37), (91, 61, 41), (106, 71, 49)],
    "stahl": [(33, 31, 36), (55, 52, 59), (69, 65, 71), (93, 90, 95), (111, 111, 117), (128, 128, 136), (168, 170, 181)],
    "silber": [(55, 52, 59), (93, 90, 95), (128, 128, 136), (150, 148, 151), (168, 170, 181), (193, 196, 209), (235, 233, 225)],
    "messing": [(38, 29, 22), (60, 45, 28), (83, 62, 36), (106, 80, 45), (129, 98, 56), (154, 120, 71), (194, 161, 106)],
    "stein": [(110, 103, 92), (150, 148, 151), (175, 165, 146)],
    "schwarz": [(14, 12, 14)],
}

# Bauteile in der Reihenfolge ihres ersten Dreiecks: (Name, Material, Grundton 0..1, Dichte)
TEILE = {
    "rifle": {
        "cock": [("Hahn", "stahl", 0.36, 1), ("Lippen", "stahl", 0.40, 1), ("Kies", "stein", 0.7, 1)],
        "gun": [("Schaft", "holz", 0.56, 1), ("Griff", "holz", 0.50, .7), ("Griffkappe", "silber", 0.40, .5), ("Buegel", "silber", 0.42, .6),
                ("Abzug", "stahl", 0.5, .5), ("Lauf", "stahl", 0.33, 1), ("Muendungsring", "silber", 0.60, 1), ("Bohrung", "schwarz", 0, .1),
                ("Schaftkappe", "silber", 0.55, 1), ("Halsband", "silber", 0.47, 1), ("Kolbenplatte", "silber", 0.42, .6), ("Schiene", "stahl", 0.32, .6),
                ("Tuelle", "stahl", 0.42, .9), ("Dorn", "silber", 0.60, .8), ("Schlossplatte", "stahl", 0.30, 1), ("Rad", "stahl", 0.42, 1),
                ("Nabe", "silber", 0.55, .9), ("Pfanne", "stahl", 0.30, 1)],
    },
    "blunderbuss": {
        "cock": [("Hahn", "stahl", 0.38, 1), ("Lippen", "stahl", 0.42, 1), ("Feuerstein", "stein", 0.7, 1), ("Schraube", "stahl", 0.40, 1)],
        "gun": [("Schaft", "holz", 0.56, 1), ("Buegel", "messing", 0.45, .6), ("Abzug", "stahl", 0.5, .5), ("Fingersporn", "messing", 0.42, .5),
                ("Glocke", "messing", 0.52, 1), ("Laufband", "stahl", 0.36, 1), ("Pulversackring", "stahl", 0.36, 1), ("Kolbenplatte", "messing", 0.45, .6),
                ("Schlossplatte", "stahl", 0.36, 1), ("Pfanne", "stahl", 0.28, 1), ("Batterie", "stahl", 0.40, 1)],
    },
}


# --- GLB lesen und schreiben ------------------------------------------------------------------------------------------

def glb_lesen(pfad):
    d = open(pfad, "rb").read()
    n = struct.unpack("<I", d[12:16])[0]
    return json.loads(d[20:20 + n]), d[28 + n:]


def feld(j, b, i):
    a = j["accessors"][i]
    v = j["bufferViews"][a["bufferView"]]
    k = {"SCALAR": 1, "VEC2": 2, "VEC3": 3}[a["type"]]
    t = {5126: "<f4", 5123: "<u2", 5125: "<u4"}[a["componentType"]]
    r = np.frombuffer(b, t, a["count"] * k, v.get("byteOffset", 0) + a.get("byteOffset", 0))
    return r if k == 1 else r.reshape(-1, k)


def png(bild):
    h, w, _ = bild.shape
    roh = b"".join(b"\0" + bild[y].astype(np.uint8).tobytes() for y in range(h))

    def stueck(t, x):
        return struct.pack(">I", len(x)) + t + x + struct.pack(">I", zlib.crc32(t + x))
    return b"\x89PNG\r\n\x1a\n" + stueck(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 2, 0, 0, 0)) + stueck(b"IDAT", zlib.compress(roh, 9)) + stueck(b"IEND", b"")


def glb_schreiben(pfad, j, netze, bild, name):
    """netze: je Mesh-Nummer (Ecken, Normalen, UV, Indizes). Material, Knoten und Sampler bleiben wie in der Vorlage."""
    j = json.loads(json.dumps(j))
    puffer, sichten, zugriffe = bytearray(), [], []

    def ablegen(daten, ziel=None):
        while len(puffer) % 4:
            puffer.append(0)
        s = {"buffer": 0, "byteOffset": len(puffer), "byteLength": len(daten)}
        if ziel:
            s["target"] = ziel
        puffer.extend(daten)
        sichten.append(s)
        return len(sichten) - 1

    for m, (P, N, U, I) in netze.items():
        q = j["meshes"][m]["primitives"][0]
        q["attributes"] = {}
        for sem, arr, typ in (("POSITION", P, "VEC3"), ("NORMAL", N, "VEC3"), ("TEXCOORD_0", U, "VEC2")):
            z = {"bufferView": ablegen(arr.astype("<f4").tobytes(), 34962), "componentType": 5126, "count": len(arr), "type": typ}
            if sem == "POSITION":
                z["min"], z["max"] = [float(x) for x in arr.min(0)], [float(x) for x in arr.max(0)]
            zugriffe.append(z)
            q["attributes"][sem] = len(zugriffe) - 1
        zugriffe.append({"bufferView": ablegen(I.astype("<u2").tobytes(), 34963), "componentType": 5123, "count": len(I), "type": "SCALAR"})
        q["indices"] = len(zugriffe) - 1
    j["images"] = [{"bufferView": ablegen(png(bild)), "mimeType": "image/png", "name": name}]
    while len(puffer) % 4:
        puffer.append(0)
    j["accessors"], j["bufferViews"], j["buffers"] = zugriffe, sichten, [{"byteLength": len(puffer)}]
    kopf = json.dumps(j, separators=(",", ":")).encode()
    kopf += b" " * (-len(kopf) % 4)
    with open(pfad, "wb") as f:
        f.write(struct.pack("<III", 0x46546C67, 2, 28 + len(kopf) + len(puffer)) + struct.pack("<II", len(kopf), 0x4E4F534A) + kopf
                + struct.pack("<II", len(puffer), 0x004E4942) + bytes(puffer))


# --- Flaechen zu Karten zusammenfassen und packen -----------------------------------------------------------------------

def gruppen(n, paare):
    p = list(range(n))

    def f(x):
        while p[x] != x:
            p[x] = p[p[x]]
            x = p[x]
        return x
    for a, b in paare:
        p[f(a)] = f(b)
    g = {}
    for i in range(n):
        g.setdefault(f(i), []).append(i)
    return sorted(g.values(), key=lambda t: t[0])


class Waffe:
    def __init__(self, pfad):
        self.j, self.b = glb_lesen(pfad)
        self.P, self.N, knoten = [], [], []
        self.netz = {}
        for k in self.j["nodes"]:
            if "mesh" not in k:
                continue
            q = self.j["meshes"][k["mesh"]]["primitives"][0]
            P, N, I = (feld(self.j, self.b, i) for i in (q["attributes"]["POSITION"], q["attributes"]["NORMAL"], q["indices"]))
            I = I.astype(int).reshape(-1, 3)
            self.netz[k["mesh"]] = (P, N, I, len(knoten))
            self.P.append(P[I].astype(float) + np.array(k.get("translation", [0, 0, 0])))
            self.N.append(N[I].astype(float).mean(1))
            knoten += [k["name"]] * len(I)
        self.P, self.N, self.knoten = np.concatenate(self.P), np.concatenate(self.N), knoten
        g = np.cross(self.P[:, 1] - self.P[:, 0], self.P[:, 2] - self.P[:, 0])
        self.A = np.linalg.norm(g, axis=1) / 2
        self.N = g / np.maximum(np.linalg.norm(g, axis=1, keepdims=True), 1e-12)
        ecke = [[(kn,) + tuple(np.round(p, 5)) for p in t] for kn, t in zip(knoten, self.P)]
        kanten = {}
        for t, e in enumerate(ecke):
            for a in range(3):
                kanten.setdefault(frozenset((e[a], e[(a + 1) % 3])), []).append((t, a))
        self.nachbarn = [(v[0], v[1]) for v in kanten.values() if len(v) == 2]
        self.schalen = gruppen(len(ecke), [(a[0], b[0]) for a, b in self.nachbarn])

    def teile(self, liste):
        """Bauteil je Dreieck; Reihenfolge der Schalen je Knoten wie in TEILE."""
        zaehler, erg = {}, [None] * len(self.P)
        for s in self.schalen:
            kn = self.knoten[s[0]]
            k = zaehler.get(kn, 0)
            zaehler[kn] = k + 1
            for t in s:
                erg[t] = (kn, k) + liste[kn][k]
        assert {k: len(v) for k, v in liste.items()} == zaehler, zaehler
        return erg

    def karten(self, grenze=26.0):
        """Fast ebene Nachbarn zusammenfassen: ein Streifen je Seite des Schafts, je Laufkante einer."""
        c = math.cos(math.radians(grenze))
        paare = []
        for (a, i), (b, _) in self.nachbarn:
            if self.N[a] @ self.N[b] < c:
                continue
            k = self.P[a][(i + 1) % 3] - self.P[a][i]
            laengs = abs(k[2]) / max(np.linalg.norm(k), 1e-9)
            if laengs > 0.8 and self.N[a] @ self.N[b] < 0.995:        # Laengskanten sind Kanten der Form, dort trennen
                continue
            paare.append((a, b))
        return gruppen(len(self.P), paare)


class Karte:
    def __init__(self, w, dreiecke, gewicht):
        self.t, self.g = dreiecke, gewicht
        n = (w.N[dreiecke] * w.A[dreiecke, None]).sum(0)
        n /= np.linalg.norm(n)
        z = np.array([0, 0, 1.0]) if abs(n[2]) < 0.8 else np.array([1.0, 0, 0])
        u = z - n * (z @ n)
        u /= np.linalg.norm(u)
        v = np.cross(n, u)
        self.q = np.stack([w.P[dreiecke] @ u, w.P[dreiecke] @ v], -1)          # (Dreieck, Ecke, 2) in Metern
        self.q -= self.q.reshape(-1, 2).min(0)
        self.m = self.q.reshape(-1, 2).max(0)


def packen(karten, dichte):
    """Grosse Karten zuerst, jede an die erste freie Stelle (Zeile fuer Zeile), auch in Luecken; Lagen oder None."""
    masse = []
    for k in karten:
        s = dichte * k.g
        masse.append((max(1, math.ceil(k.m[0] * s - 0.35)), max(1, math.ceil(k.m[1] * s - 0.35))))
    if sum(a * b for a, b in masse) > TEX * TEX or max(max(m) for m in masse) > TEX:
        return None
    voll = np.zeros((TEX, TEX), int)
    lage = [None] * len(karten)
    for i in sorted(range(len(karten)), key=lambda i: (-masse[i][1], -masse[i][0])):
        bw, bh = masse[i]
        s = np.pad(voll.cumsum(0).cumsum(1), ((1, 0), (1, 0)))
        frei = np.argwhere(s[bh:, bw:] - s[:-bh, bw:] - s[bh:, :-bw] + s[:-bh, :-bw] == 0)
        if not len(frei):
            return None
        y, x = frei[0]
        voll[y:y + bh, x:x + bw] = 1
        lage[i] = (int(x), int(y), bw, bh)
    return lage


# --- Lage im Raum -> Felder -------------------------------------------------------------------------------------------

def rauschen(P, seed):
    """Wertrauschen im Raum, 0..1, weich; P in Zellen."""
    P = np.asarray(P, float)
    i = np.floor(P).astype(np.int64)
    f = P - i
    f = f * f * (3 - 2 * f)
    r = 0.0
    for dx in (0, 1):
        for dy in (0, 1):
            for dz in (0, 1):
                h = ((i[..., 0] + dx) * 73856093 ^ (i[..., 1] + dy) * 19349663 ^ (i[..., 2] + dz) * 83492791 ^ seed * 2654435) & 0xFFFFFFFF
                h = ((h ^ (h >> 13)) * 1274126177) & 0xFFFFFFFF
                w = np.where(dx, f[..., 0], 1 - f[..., 0]) * np.where(dy, f[..., 1], 1 - f[..., 1]) * np.where(dz, f[..., 2], 1 - f[..., 2])
                r = r + w * (((h ^ (h >> 16)) & 0xFFFF) / 65535.0)
    return r


def strahlen(anzahl=64):
    k = np.arange(anzahl) + 0.5
    z = np.sqrt(1 - k / anzahl)
    a = k * math.pi * (3 - math.sqrt(5))
    r = np.sqrt(1 - z * z)
    return np.stack([r * np.cos(a), r * np.sin(a), z], -1)


RICHTUNGEN = strahlen()


def verdeckung(baum, P, N, weit):
    """0 frei .. 1 ganz verdeckt; nahe Treffer zaehlen mehr."""
    erg = np.zeros(len(P))
    for i, (p, n) in enumerate(zip(P, N)):
        h = np.array([1.0, 0, 0]) if abs(n[0]) < 0.8 else np.array([0, 1.0, 0])
        t = np.cross(n, h)
        t /= np.linalg.norm(t)
        b = np.cross(n, t)
        o = Vector(p + n * 0.0004)
        s = 0.0
        for d in RICHTUNGEN @ np.stack([t, b, n]):
            tr = baum.ray_cast(o, Vector(d), weit)
            if tr[0] is not None:
                s += 1 - 0.6 * tr[3] / weit
        erg[i] = s / len(RICHTUNGEN)
    return erg


def kanten_abstand(P, segmente):
    if not len(segmente):
        return np.full(len(P), 1.0)
    a, b = segmente[:, 0], segmente[:, 1]
    d = b - a
    t = np.clip(((P[:, None] - a) * d).sum(-1) / np.maximum((d * d).sum(-1), 1e-12), 0, 1)
    return np.linalg.norm(P[:, None] - (a + d * t[..., None]), axis=-1).min(1)


def weich(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


# --- Bemalung ---------------------------------------------------------------------------------------------------------

def malen(waffe, teil, P, N, ao, kante, texel, schatten):
    """Wert 0..1 je Texel. P in Metern (z = Laufachse), kante = Abstand zur naechsten freien Aussenkante."""
    _, _, name, mat, grund, _ = teil
    v = np.full(len(P), float(grund))
    frei = 1 - weich(0.25, 0.6, ao)
    griff = rauschen(P / 0.022, 7)                                              # wo abgegriffen, in Stuecken von 2 bis 4 cm
    if mat == "holz":
        q = P + 0.0035 * (rauschen(P / np.array([0.03, 0.03, 0.07]), 3)[:, None] - 0.5)      # die Fasern laufen leicht krumm
        v += 0.20 * (rauschen(q / np.array([0.0085, 0.0085, 0.13]), 11) - 0.5)
        faser = rauschen(q / np.array([0.0042, 0.0042, 0.075]), 12)
        v -= 0.13 * weich(0.70, 0.80, faser)
        v += 0.05 * np.clip(N[:, 1], -1, 1)
        kh = 0.17
    elif mat in ("stahl", "silber", "messing"):
        # Jede Flaeche spiegelt etwas anderes: oben Licht, auf Hoehe der Achse das Dunkel des Raums, unten schwacher Boden
        v += 0.23 * weich(0.2, 1.0, N[:, 1]) - 0.12 * (1 - np.abs(N[:, 1])) - 0.05 * weich(0.0, 1.0, -N[:, 1])
        rohr = name in ("Lauf", "Glocke")
        v += (0.05 if rohr else 0.10) * (rauschen(P / np.array([0.03, 0.03, 0.05]), 21) - 0.5)
        kh = 0.26
        if rohr:                                                                # schmale Laengsflaechen: Lichtkante nur an den oberen,
            kh = 0.20 * weich(0.5, 0.75, N[:, 1])                               # durchgehend statt in Stuecken, sonst wird sie zum Streifenmuster
            griff = np.ones(len(P))
    else:
        kh = 0.2
    if schatten:
        if name == "Glocke":                                                    # im Trichter und am Pulversack ruhig, nur die Lippe glaenzt
            kh = np.where(P[:, 2] > 0.277, 0.26, kh * (1 - weich(0.16, 0.18, P[:, 2])) * weich(0.0, 0.01, P[:, 2]))
        v += kh * (kante < texel * 0.95) * frei * weich(0.25, 0.55, griff)
        v -= (0.75 if mat == "holz" else 0.55) * np.clip(ao - 0.10, 0, 1)
    return v


# Drahteinlage auf den Schaftseiten: (von z, bis z, Hoehe y) in Metern der Datei. Die Hoehe ist fest, damit der Draht in
# einer Texelreihe bleibt und keine Treppe wird; sie liegt auf der ganzen Laenge innerhalb der Seitenflaeche.
DRAHT = {"rifle": (0.004, 0.176, 0.0356), "blunderbuss": (0.012, 0.166, 0.0342)}


def sonder(waffe, teil, P, N, ao, kante, texel, innen, v):
    """Was nur an einer Stelle einen Grund hat."""
    name, mat = teil[2], teil[3]
    z = P[:, 2]
    if name == "Schaft":                                                        # Drahteinlage wie am Griff der Pistole
        a, e, y = DRAHT[waffe]
        draht = (np.abs(P[:, 1] - y) < 0.5 * texel) & (np.abs(N[:, 0]) > 0.75) & (z > a) & (z < e) & innen
        v = np.where(draht, -1 - np.clip(0.55 - 0.9 * ao, 0.2, 1), v)           # negativ: Metall des Drahts, siehe bauen
    if name == "Lauf":                                                          # gedrehte Ringe vor dem Pulversack
        for m in (0.052, 0.066):
            v = np.where(np.abs(z - m) < 0.5 * texel, v - 0.28, np.where(np.abs(z - m - texel) < 0.5 * texel, v + 0.14, v))
        v -= 0.16 * weich(0.300, 0.325, z)                                      # Pulverrauch an der Muendung
    if name == "Halsband":                                                      # gravierte Randlinie, einen Texel vor der Kante
        v -= 0.30 * (kante > 1.0 * texel) * (kante < 2.0 * texel) * (np.abs(N[:, 2]) < 0.8)
    if name == "Glocke":
        v += 0.16 * weich(0.20, 0.278, z) - 0.10 * weich(0.15, 0.185, z) * (z < 0.23)
        trichter = ((N[:, 0] * P[:, 0] + N[:, 1] * (P[:, 1] - 0.0594)) < -0.0005) & (z > 0.2)
        v = np.where(trichter, 0.30 - 0.30 * weich(0.283, 0.258, z), v)
        boden = (N[:, 2] > 0.8) & (z > 0.20) & (z < 0.27)
        v = np.where(boden, 0.02, v)                                            # der Grund des Trichters liegt im Dunkeln
    return v


def bauen(name, ziel, schatten, vorlage=os.path.join(ROOT, "assets", "models")):
    w = Waffe(os.path.join(vorlage, name + ".glb"))
    teile = w.teile(TEILE[name])
    gun = [t for t in range(len(w.P)) if w.knoten[t] == "gun"]
    baum = {}
    for kn, menge in (("gun", gun), ("cock", range(len(w.P)))):                 # der Hahn bewegt sich: er wirft keinen festen Schatten
        ecken = [Vector(p) for t in menge for p in w.P[t]]
        baum[kn] = BVHTree.FromPolygons(ecken, [(3 * i, 3 * i + 1, 3 * i + 2) for i in range(len(menge))])
    mitte = w.P.mean(1)
    ao_m = np.zeros(len(w.P))
    for kn in baum:
        idx = [t for t in range(len(w.P)) if w.knoten[t] == kn]
        probe = np.concatenate([mitte[idx] * 0.4 + w.P[idx, k] * 0.6 for k in range(3)] + [mitte[idx]])
        ao_m[idx] = verdeckung(baum[kn], probe, np.tile(w.N[idx], (4, 1)), 0.03).reshape(4, -1).min(0)
    karten = []
    for g in w.karten():
        verborgen = ao_m[g].min() > 0.72
        dichte = 0.22 if verborgen else teile[g[0]][5] * (0.75 if w.N[g].mean(0)[1] < -0.75 else 1)
        karten.append(Karte(w, np.array(g), dichte))
    lo, hi = 50.0, 1500.0
    for _ in range(30):
        m = (lo + hi) / 2
        if packen(karten, m):
            lo = m
        else:
            hi = m
    lage = packen(karten, lo)
    # freie Aussenkanten je Schale
    schale = {}
    for i, s in enumerate(w.schalen):
        for t in s:
            schale[t] = i
    seg = {}
    for (a, i), (b, _) in w.nachbarn:
        if w.N[a] @ w.N[b] < math.cos(math.radians(24)) and (mitte[b] - mitte[a]) @ w.N[a] < 0:
            seg.setdefault(schale[a], []).append([w.P[a][i], w.P[a][(i + 1) % 3]])
    bild = np.zeros((TEX, TEX, 3)) + RAMPEN["schwarz"][0]
    uv = np.zeros((len(w.P), 3, 2))
    belegt = 0
    for k, (x, y, bw, bh) in zip(karten, lage):
        s = np.array([bw, bh]) / np.maximum(k.m, 1e-9)                          # die Karte fuellt ihr Rechteck genau
        rand = 0.02
        q = np.clip(k.q * s, rand, np.array([bw, bh]) - rand)
        uv[k.t] = (q + [x, y]) / TEX
        belegt += bw * bh
        X, Y = np.meshgrid(np.arange(bw) + 0.5, np.arange(bh) + 0.5)
        pkt = np.stack([X.ravel(), Y.ravel()], -1)
        best, P, N = np.full(len(pkt), 1e9), np.zeros((len(pkt), 3)), np.zeros((len(pkt), 3))
        for t, d in zip(k.t, k.q * s):
            T = np.stack([d[1] - d[0], d[2] - d[0]], -1)
            if abs(np.linalg.det(T)) < 1e-9:
                continue
            bc = np.linalg.solve(T, (pkt - d[0]).T).T
            bc = np.concatenate([1 - bc.sum(1, keepdims=True), bc], 1)
            bk = np.clip(bc, 0, None)
            bk /= bk.sum(1, keepdims=True)
            ab = np.linalg.norm(bk @ d - pkt, axis=1)
            neu = ab < best
            best[neu], P[neu], N[neu] = ab[neu], (bk @ w.P[t])[neu], w.N[t]
        teil = teile[k.t[0]]
        ao = verdeckung(baum[teil[0]], P, N, 0.03) if schatten else np.zeros(len(P))
        texel = min(1 / s.min(), 1.6 / (lo * k.g))
        ka = kanten_abstand(P, np.array(seg.get(schale[k.t[0]], [])).reshape(-1, 2, 3))
        v = sonder(name, teil, P, N, ao, ka, texel, best < 0.5, malen(name, teil, P, N, ao, ka, texel, schatten))
        r = np.array(RAMPEN[teil[3]])
        f = r[np.clip((v * len(r)).astype(int), 0, len(r) - 1)]
        d = np.array(RAMPEN["silber" if name == "rifle" else "messing"])        # Drahteinlage
        f = np.where((v < -0.99)[:, None], d[np.clip((-(v + 1) * len(d)).astype(int), 0, len(d) - 1)], f)
        bild[y:y + bh, x:x + bw] = f.reshape(bh, bw, 3)
    farben = len({tuple(c) for c in bild.reshape(-1, 3)})
    assert farben <= 32, farben
    netze = {}
    for m, (P, N, I, ab) in w.netz.items():
        eck, tab, idx = {}, [], []
        for t, tri in enumerate(I):
            for e, i in enumerate(tri):
                u = np.float32(uv[ab + t, e])
                s = (P[i].tobytes(), N[i].tobytes(), u.tobytes())
                if s not in eck:
                    eck[s] = len(tab)
                    tab.append((P[i], N[i], u))
                idx.append(eck[s])
        nP, nN, nU = (np.array([z[c] for z in tab]) for c in range(3))
        idx = np.array(idx)
        assert np.array_equal(nP[idx], P[I.ravel()]) and np.array_equal(nN[idx], N[I.ravel()])        # Form Bit fuer Bit gleich
        netze[m] = (nP, nN, nU, idx)
    glb_schreiben(os.path.join(ziel, name + ".glb"), w.j, netze, bild, name)
    open(os.path.join(ziel, name + ".png"), "wb").write(png(bild))
    print("TEXTUR %s: %d Karten, %.0f Texel je Meter, %.0f %% belegt, %d Farben, %d Dreiecke, %d Ecken" % (
        name, len(karten), lo, 100 * belegt / TEX ** 2, farben, len(w.P), sum(len(n[0]) for n in netze.values())))


if __name__ == "__main__":
    arg = sys.argv[sys.argv.index("--") + 1:]
    vorlage = {}
    if "--vorlage" in arg:
        i = arg.index("--vorlage")
        vorlage["vorlage"] = arg[i + 1]
        del arg[i:i + 2]
    ziel = [a for a in arg if not a.startswith("--")][0]
    os.makedirs(ziel, exist_ok=True)
    for name in TEILE:
        bauen(name, ziel, "--ohne-schatten" not in arg, **vorlage)
