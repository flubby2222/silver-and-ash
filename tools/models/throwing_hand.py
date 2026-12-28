"""Wurfhand des Jaegers (Throwing Knives), Fassung B "der Vorrat steckt zwischen den Fingern" (Probe #1452, Einbau #1459)

  throwing_hand.glb   rechte Handschuh-Hand, die ein Wurfmesser an der Klinge zwischen Daumenkuppe und Zeigefinger haelt; zwei
                      weitere klemmen zwischen Mittel-, Ring- und kleinem Finger. Die Messer selbst sind throwing_knife.glb.

Teile (Knoten), jeder um seinen Drehpunkt:
  hand              Mittelhand, Mittel-, Ring- und kleiner Finger: In jeder Haltung gleich, deshalb nur einmal in der Datei.
  grip0 .. grip2    Zeigefinger und Daumen: haelt, gibt frei, ausgeschwungen. Gleiche Ecken in gleicher Reihenfolge, das Spiel blendet
                    zwischen ihnen ueber und zeichnet immer nur einen.
  arm_cuff          Manschette, arm_forearm Unterarm: Masse aus tools/models/arm.py (Fassung k), gerade am Handgelenk.

Dreiecke: Die Probe hatte 2476 in der Datei. Jetzt steht die Mittelhand nur einmal darin, Zeigefinger und Daumen haben 7 statt
8 Seiten, und dem geraden Unterarm fehlt ein Ring, der auf der Linie lag. Obergrenze 1500 (Art Bible, W1) fuer die Datei und
fuer das, was im Bild steht: Hand, eine Haltung, Aermel und drei Messer.

Handachsen in Millimetern wie in tools/models/schlauchhand.py: x zur Daumenseite, y zu den Fingern, z zur Handflaeche, Ursprung im
Handgelenk. Es endet in einer Kugel um den Ursprung, damit sich die Hand im Aermel drehen laesst, ohne dass etwas aufreisst.
Schattierung nach Regel 33 der Art Bible: je Dreieck eine Stufe aus Licht, Verdeckung und Rolle, Farben = Lederstufen der Pistolenhand.

Aufruf (aus dem Repository-Wurzelverzeichnis, TEMP und TMP auf einen Zwischenordner setzen):
    "D:\\Program Files\\Blender Foundation\\Blender 5.3\\blender.exe" --background --python tools/models/throwing_hand.py
        [-- --out <Ordner>] [--pruefen [--gegenprobe]]

Ohne --pruefen schreibt es throwing_hand.glb (nach assets/models oder --out) und nennt die Lage der Messer als C#-Zeilen fuer
KnifeHandPose; geht es nach assets/models, notiert es in throwing_hand_sources.sha256, aus welchen Modellen es gelesen hat. --pruefen schreibt nichts, sondern zaehlt Dreieckspaare, die sich schneiden (Messer gegen Hand, Finger gegen Finger,
Messer gegen Messer, in fuenf Stufen von "haelt" bis "offen"); Ende mit Fehler, wenn es mehr als 0 sind. --gegenprobe schiebt die Messer
dafuer 3 mm in den Finger. Danach: python tools/models/checksums.py.
Herkunft: alles per Skript, nichts heruntergeladen.
"""
import os as _os, sys as _sys; _sys.path.append(_os.path.join(_os.path.dirname(_os.path.abspath(__file__)), ".."))
import arbeitsordner  # noqa: E402,F401  temporary files go to tmp/t of this worktree (#1563)
import hashlib
import json
import math
import os
import struct
import sys
import tempfile

import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import psx  # noqa: E402
import schlauchhand as SH  # noqa: E402

MODELLE = os.path.join(HERE, "..", "..", "assets", "models")
DATEI = "throwing_hand.glb"
SOURCES = os.path.join(HERE, "throwing_hand_sources.sha256")
QUELLEN = ("pistol_hand.glb", "throwing_knife.glb")       # Textur mit den Lederstufen; Messer, um das die Finger liegen
HOECHSTENS = 1500                                        # Dreiecke, Datei und Bild (Art Bible, W1)
n_ = SH._n


# --- Form: Schlaeuche in Handachsen ------------------------------------------------------------------------------------------

FINGER = {"Zeige": ((28.0, 80, -1), 10.6, (43, 26, 19)), "Mittel": ((9.0, 86, -2.5), 10.9, (46, 30, 20)),
          "Ring": ((-9.8, 82, -2), 10.4, (43, 28, 19)), "Klein": ((-27.0, 73, -0.5), 9.2, (34, 21, 17))}
FEST = ("Hand", "Mittel", "Ring", "Klein")               # bleiben beim Wurf stehen
BEWEGT = ("Zeige", "Daumen")
CMC, META, DAUMENGLIEDER = np.array((17.0, 16.0, 9.0)), 44.0, (33.0, 25.0)


def drehen(v, achse, grad):
    a, k = math.radians(grad), n_(achse)
    v = np.asarray(v, float)
    return v * math.cos(a) + np.cross(k, v) * math.sin(a) + k * (k @ v) * (1 - math.cos(a))


def finger(name, spreiz, beugen):
    """Gelenke, Richtungen und Handflaechenseite je Glied."""
    k, r, glieder = FINGER[name]
    s = math.radians(spreiz)
    d = np.array((math.sin(s), math.cos(s), 0.0))
    p = np.array((0.0, 0.0, 1.0))
    achse = np.cross(d, p)
    q, gel, ds, ps = np.array(k, float), [np.array(k, float)], [], []
    for g, b in zip(glieder, beugen):
        d, p = drehen(d, achse, b), drehen(p, achse, b)
        q = q + d * g
        gel.append(q)
        ds.append(d)
        ps.append(p)
    return dict(gel=gel, d=ds, p=ps, achse=achse, r=r)


def daumen(ziel, seite, hoch):
    """Daumen bis zur Beere bei `ziel`. seite: Richtung vom Knochen zur Beere, hoch: wohin sich das Gelenk beugt."""
    ziel, seite, hoch = np.asarray(ziel, float), n_(seite), np.asarray(hoch, float)
    a, b = DAUMENGLIEDER
    knochen = ziel - seite * 8.6
    m = CMC + META * n_(0.60 * n_(knochen - CMC) + 0.40 * n_((0.75, 0.62, 0.35)))
    v = knochen - m
    l = min(np.linalg.norm(v), 0.985 * (a + b - 5))
    v = n_(v)
    b2 = b - 5
    c = max(-1.0, min(1.0, (a * a + l * l - b2 * b2) / (2 * a * l)))
    q = n_(hoch - v * (hoch @ v))
    j = m + a * (v * c + q * math.sqrt(1 - c * c))
    return dict(m=m, j=j, kuppe=m + v * l, d=n_(m + v * l - j), seite=seite)


def bauen(h):
    """h: Zeige, Mittel, Ring, Klein = (spreiz, (Grundgelenk, Mittelgelenk, Endgelenk)); Daumen = (ziel, seite, hoch)."""
    netz = SH.neu()
    kugel = [(0, -21.5, 0, 9.5, 8), (0, -15, 0, 18, 14.5), (0, -3, 0, 24.5, 18.5)]
    hand = kugel + [(0, 10, 0.5, 27.5, 19), (1, 34, 1.5, 34.5, 18.5), (1, 60, 0.5, 40.5, 15.5), (0.5, 75, 0, 38.5, 12.5), (0, 84, 0, 31, 8)]
    SH.schlauch(netz, "Hand", hand, (1, 0, 0), 10, {0: "saum", 1: "saum", 5: "knoechel"}, drehung=0.5)
    for name, (k, _, glieder) in FINGER.items():
        f = finger(name, *h[name])
        g, d, p, r, beugen = f["gel"], f["d"], f["p"], f["r"], h[name][1]
        d0 = n_(d[0] + np.array((0, 1.0, 0)))

        def ecke(i, dicke):
            """Am gebeugten Gelenk wandert die Mitte nach aussen, sonst faellt der Knoechel in der Beuge zusammen."""
            aus = -n_(p[i] + p[i - 1]) if i else -p[0]
            return (*(g[i] + aus * r * 0.16 * math.sin(math.radians(beugen[i]))), dicke)
        bahn = [(*(np.array(k) - 24 * d0 - (0, 0, 0.5)), r * 0.62), ecke(0, r + 1.4), (*(g[0] + d[0] * glieder[0] * 0.52), r),
                ecke(1, r + 0.5), (*(g[1] + d[1] * glieder[1] * 0.52), r - 0.5), ecke(2, r - 0.1),
                (*(g[3] - d[2] * 7.5 + p[2] * 0.4), r - 0.9), (*(g[3] - d[2] * 1.6), r * 0.68), (*(g[3] + d[2] * 0.4), r * 0.34)]
        # Sieben Seiten, so gedreht: Flaechen, keine Kanten, liegen am Messer und am Mittelfinger an, sonst schneiden sie sich.
        SH.schlauch(netz, name, bahn, f["achse"], 7 if name in BEWEGT else 6, {1: "knoechel", 3: "knoechel"},
                    drehung=0.8 if name in BEWEGT else 0.5)
    t = daumen(*h["Daumen"])
    m, j, e, dd, seite = t["m"], t["j"], t["kuppe"], t["d"], t["seite"]
    bahn = [(6, -1, 7, 12.5), (*(CMC + (0, 1, 0)), 15.0), (*((CMC * 0.45 + m * 0.55)), 14.6), (*m, 12.4), (*((m + j) / 2), 10.4),
            (*(j - seite * 0.8), 11.0), (*((j + e) / 2 + seite * 0.2), 10.8), (*(e - dd * 1.0), 9.6), (*(e + dd * 6.0), 6.6),
            (*(e + dd * 8.6), 3.0)]
    SH.schlauch(netz, "Daumen", bahn, n_(np.cross(dd, seite)), 7, {3: "knoechel", 5: "knoechel"}, drehung=0.5)
    netz["v"] = np.array(netz["v"])
    return netz


# --- Haltungen und Lage im Bild (abgenommen: "B ist es.") ---------------------------------------------------------------------

K = 0.85                                                 # Hand-mm -> Datei-mm
MESSER = 0.74                                            # Messer-mm (Erzeugermass) -> Datei-mm
AUFLAGE = (-1.2, -0.3)                                   # Luft Zeigefinger/Daumen (Hand-mm); negativ, weil die Klinge dort duenner ist als ihr Ruecken
GRIFFPUNKT = 90.0                                        # so weit (Messer-mm) vor dem Ansatz haelt die Hand die Klinge
GRIFF, ZURUECK, HOCH = 48, 9.0, (0.6, 0.5, 0.2)          # Griff gegen den Zeigefinger (Grad), Beere vor der Fingerspitze (mm), Daumenbeuge

REST = dict(Mittel=(1, (50, 56, 34)), Ring=(-10, (57, 58, 36)), Klein=(-24, (62, 58, 36)))
VORRAT = (("Mittel", "Ring", -10, 90, 14), ("Ring", "Klein", -7, 90, 5))
HALTUNGEN = [dict(REST, Zeige=(4, (46, 44, 16))),
             dict(REST, Zeige=(6, (30, 24, 10)), daumen=(54, 96, 44)),
             dict(REST, Zeige=(10, (14, 16, 8)), daumen=(72, 96, 28))]

# Dateiachsen: x links, y hoch, z vorn
ARM = n_((0.42, 0.52, 0.70))                             # Richtung Ellbogen -> Hand
HANDACHSE = n_((0.38, 0.42, 0.82))
FLAECHE = (0.80, -0.10, -0.55)                           # wohin die Handflaeche zeigt (wird rechtwinklig gemacht)
GELENK = np.array((-0.150, -0.105, 0.160))               # Handgelenk
LICHT = n_((0.38, 0.62, -0.68))


def rahmen():
    y = HANDACHSE
    z = n_(np.array(FLAECHE) - y * (y @ np.array(FLAECHE)))
    return np.stack([np.cross(y, z), y, z], 1)


def messerlage(zeige):
    """Rahmen des Messers (Spalten x Dicke, y Schneide, z Spitze; Handachsen) und Griffpunkt auf der Beere des Zeigefingers."""
    n, d = zeige["p"][2], zeige["d"][2]
    z = -drehen(d, n, -GRIFF)
    beere = zeige["gel"][3] - d * ZURUECK + n * zeige["r"] * 0.9
    return np.stack([n, np.cross(z, n), z], 1), beere + n * (0.1 * zeige["r"] + 2.7 * MESSER / K + AUFLAGE[0])


def klemme(fs, eins, zwei, winkel, punkt, kipp):
    """Messer zwischen zwei Fingern auf Hoehe der Mittelgelenke. winkel: Griff von den Fingern (0) zum Handruecken (90), negativ zur
    Handflaeche. punkt: Stelle der Klinge (mm vor dem Ansatz), die klemmt. kipp: Griff zur Daumenseite (Grad)."""
    a, b = fs[eins], fs[zwei]
    ort = (a["gel"][1] * b["r"] + b["gel"][1] * a["r"]) / (a["r"] + b["r"])
    x = n_(a["gel"][1] - b["gel"][1])
    w = math.radians(winkel)
    griff = np.array((0, math.cos(w), -math.sin(w)))
    griff = n_(griff - x * (x @ griff))
    griff, x = drehen(griff, np.cross(griff, x), kipp), drehen(x, np.cross(griff, x), kipp)
    z = -griff
    return np.stack([x, np.cross(z, x), z], 1), ort + z * (GRIFFPUNKT - punkt) * MESSER / K


def fertig(h):
    """Die Haltung mit Daumen (Beere auf der anderen Seite der Klinge oder bei `daumen`) und die Lagen der drei Messer."""
    fs = {n: finger(n, *h[n]) for n in FINGER}
    M, ort = messerlage(fs["Zeige"])
    n = M[:, 0]
    if "daumen" in h:
        ziel, n = np.array(h["daumen"], float), n_((0.2, -0.6, -0.75))
    else:
        quer = rahmen().T @ np.array((1.0, 0.5, 0.0))     # quer ueber die Klinge, vom Auge aus nach links: die Beere liegt sichtbar auf
        ziel = ort + n * (2.7 * MESSER / K + AUFLAGE[1]) + n_(quer - n * (n @ quer)) * 14.0
    return dict(h, Daumen=(ziel, -n, HOCH)), [(M, ort)] + [klemme(fs, *v) for v in VORRAT]


# --- Aermel ----------------------------------------------------------------------------------------------------------------------

S = 1.8
MANSCHETTE = ((0.0, 0.040), (0.013, 0.031), (0.037, 0.029), (0.082, 0.031))      # Abstand vom Mund, Radius (ohne Massstab)
UNTERARM = ((-0.018, 0.027), (0.0, 0.030), (0.72, 0.052))
MUND_VOR = 0.016                                         # so weit liegt der Mund vor dem Handgelenk (Dateimass)
U0, U1, V1, DUNKEL_V = 0.5, 1.0, 48 / 128, 0.007
SEITEN = 12


def drehpunkt():
    """Der Unterarm dreht am hinteren Ende der Manschette."""
    return GELENK + ARM * (MUND_VOR - MANSCHETTE[-1][0] * S)


def aermel():
    """[(Name, Drehpunkt, Ecken, Flaechen, uv je Flaeche und Ecke)] im Dateiraum."""
    aus = []
    for name, ort, reihen, start, zacken, v in (("arm_cuff", GELENK, MANSCHETTE, GELENK + ARM * MUND_VOR, 3, (1.0, 0.5)),
                                                ("arm_forearm", drehpunkt(), UNTERARM, drehpunkt(), 0, (0.5, 0.02))):
        u = n_(np.cross(-ARM, (0, 1.0, 0)))
        w, n = np.cross(-ARM, u), len(reihen)
        V = np.array([start - ARM * s * S + r * S * (0.8 if i < zacken and k % 2 else 1.0) *
                      (math.cos(2 * math.pi * k / SEITEN) * u + math.sin(2 * math.pi * k / SEITEN) * w)
                      for i, (s, r) in enumerate(reihen) for k in range(SEITEN)])
        F = [(i * SEITEN + k, i * SEITEN + (k + 1) % SEITEN, (i + 1) * SEITEN + (k + 1) % SEITEN, (i + 1) * SEITEN + k)
             for i in range(n - 1) for k in range(SEITEN)]
        uv = []
        for f in F:
            ks = [e % SEITEN for e in f]
            if max(ks) - min(ks) > 6:
                ks = [SEITEN if k == 0 else k for k in ks]
            # Hoehe im Bild nach der Laenge, nicht nach der Nummer des Rings: So verzieht der gesparte Ring die Bemalung nicht.
            hoehe = [(v[0] + (v[1] - v[0]) * LAGE[name][e // SEITEN]) * V1 for e in f]
            uv.append([(U0 + (U1 - U0) * k / SEITEN, y) for k, y in zip(ks, hoehe)])
        for deckel in (tuple(range(SEITEN))[::-1], tuple((n - 1) * SEITEN + k for k in range(SEITEN))):
            F.append(deckel)
            uv.append([((U0 + U1) / 2, DUNKEL_V * V1)] * SEITEN)
        aus.append((name, ort, V, F, uv))
    return aus


# Lage der Ringe auf der Bemalung (0 vorn, 1 hinten). Der Unterarm der Probe hatte einen Ring mehr, bei 0,30 m, auf zwei Dritteln.
LAGE = {"arm_cuff": (0, 1 / 3, 2 / 3, 1), "arm_forearm": (0, 1 / 3, 1)}


# --- Schattierung und Ausgabe --------------------------------------------------------------------------------------------------

def blender(p):
    return (p[0], -p[2], p[1])


def messer_netz():
    """Ecken im Skriptmass (mm, Spitze +z) und Flaechen des Wurfmessers aus dem Spiel."""
    vorher = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=os.path.join(MODELLE, QUELLEN[1]))
    neu = [o for o in bpy.data.objects if o not in vorher]
    m = [o for o in neu if o.type == "MESH"][0]
    V = np.array([(lambda v: (v.x, v.z, -v.y))(m.matrix_world @ v.co) for v in m.data.vertices]) / 1.8 * 1000
    F = [tuple(p.vertices) for p in m.data.polygons]
    for o in neu:
        bpy.data.objects.remove(o)
    return V, F


def in_hand(V, lage):
    """Messer-Ecken (Skriptmass) -> Handachsen (mm)."""
    M, ort = lage
    return (V - (0, 0, GRIFFPUNKT)) * MESSER / K @ M.T + ort


def dreiecke(netz):
    """Feste Zerlegung, in allen Haltungen gleich: Dreiecke und die Flaeche, zu der jedes gehoert."""
    D, von = [], []
    for i, f in enumerate(netz["f"]):
        for k in range(1, len(f) - 1):
            D.append((f[0], f[k], f[k + 1]))
            von.append(i)
    return D, von


KUGEL = [Vector((math.cos(a) * math.sqrt(1 - z * z), math.sin(a) * math.sqrt(1 - z * z), z))
         for i in range(48) for z in [1 - (2 * i + 1) / 48] for a in [i * 2.39996]]


def verdeckung(P, D, N, mehr, weite=26.0):
    """0 frei .. 1 zu, je Dreieck, mit Hand und Messern als Hindernis."""
    V, F = [tuple(p) for p in P], list(D)
    for W, G in mehr:
        n = len(V)
        V += [tuple(p) for p in W]
        F += [tuple(n + i for i in g) for g in G]
    baum, aus = BVHTree.FromPolygons(V, F), []
    for d, nn in zip(D, N):
        n, summe, zu, mitte = Vector(nn), 0.0, 0.0, P[list(d)].mean(0)
        for g in [mitte] + [P[e] * .6 + mitte * .4 for e in d]:
            start = Vector(g) + n * 0.5
            for r in KUGEL:
                c = r.dot(n)
                if c <= 0.05:
                    continue
                summe += c
                treffer = baum.ray_cast(start, r, weite)
                if treffer[0] is not None:
                    zu += c * (1 - 0.5 * treffer[3] / weite)
        aus.append(zu / summe)
    return np.array(aus)


def uv_feld(stufe, nr):
    """Mitte des Lederfelds, je Ecke um einen Bruchteil versetzt: So legt der Export keine Ecken zusammen."""
    return ((8 * stufe + 4 + (nr % 60 - 30) * 0.05) / 128, 1 - (96 + (nr // 60 - 25) * 0.05) / 128)


def objekt(name, ort, V, F, uv, mat):
    """V um den Drehpunkt ort."""
    m = bpy.data.meshes.new(name)
    m.from_pydata([blender(p) for p in V], [], F)
    lage = m.uv_layers.new(name="UVMap")
    for p, u in zip(m.polygons, uv):
        for l, k in zip(p.loop_indices, u):
            lage.data[l].uv = k
    m.materials.append(mat)
    o = bpy.data.objects.new(name, m)
    o.location = blender(ort)
    bpy.context.scene.collection.objects.link(o)
    return o


def handteile(nr, h, messer, mat):
    """grip<nr>, bei der ersten Haltung dazu die feste Hand."""
    h, lagen = fertig(h)
    netz = bauen(h)
    D, von = dreiecke(netz)
    P = netz["v"]
    N = np.array([n_(np.cross(P[b] - P[a], P[c] - P[a]) + 1e-12) for a, b, c in D])
    ao = verdeckung(P, D, N, [(in_hand(messer[0], l), messer[1]) for l in (lagen if nr == 0 else lagen[1:])])
    R = rahmen()
    rolle, teil = np.array(netz["rolle"])[von], np.array(netz["teil"])[von]
    stufe = 3.3 + 2.5 * ((N @ R.T) @ LICHT) - 3.4 * np.clip(ao - 0.10, 0, 1)
    stufe += 0.8 * ((rolle == "knoechel") & (ao < 0.35)) - 1.2 * (rolle == "saum")
    stufe = np.clip(np.round(stufe), 0, 7).astype(int)
    welt = P @ R.T * K * 0.001
    aus = []
    for name, dazu in (("hand", FEST), ("grip%d" % nr, BEWEGT)):
        if name == "hand" and nr:
            continue
        ecken, flaechen, uv = [], [], []
        for i in np.flatnonzero(np.isin(teil, dazu)):
            n = len(ecken)
            ecken += [welt[e] for e in D[i]]
            flaechen.append((n, n + 1, n + 2))
            uv.append([uv_feld(stufe[i], n + k) for k in range(3)])
        aus.append(objekt(name, GELENK, ecken, flaechen, uv, mat))
    return aus


def csharp(lage):
    """Zeilen-Matrix: Datei des Messers (Meter) -> Datei der Hand, um das Handgelenk."""
    M, ort = lage
    A = rahmen() @ M * (MESSER / 1.8)                      # Spalten = Bilder der Messerachsen
    t = (ort - M @ np.array((0, 0, GRIFFPUNKT)) * MESSER / K) @ rahmen().T * K * 0.001
    return "new(" + ", ".join("%.5ff" % x for x in (*A[:, 0], 0, *A[:, 1], 0, *A[:, 2], 0, *t, 1)) + ")"


def pruefe_reihenfolge(pfad):
    """grip0 bis grip2 muessen im glb dieselben Indizes und dieselbe Eckenfolge haben (an den Bruchteilen der uv erkannt)."""
    b = open(pfad, "rb").read()
    l = struct.unpack("<I", b[12:16])[0]
    j, roh = json.loads(b[20:20 + l]), b[20 + l + 8:]

    def lies(i, t, k):
        a = j["accessors"][i]
        v = j["bufferViews"][a["bufferView"]]
        return np.frombuffer(roh, t, a["count"] * k, v.get("byteOffset", 0) + a.get("byteOffset", 0)).reshape(-1, k)
    erste = None
    for m in j["meshes"]:
        if not m["name"].startswith("grip"):
            continue
        p = m["primitives"][0]
        idx, uv = lies(p["indices"], "<u2", 1), lies(p["attributes"]["TEXCOORD_0"], "<f4", 2)
        nr = np.round((uv * 128 - (4, 96)) / 0.05)
        nr = (nr[:, 0] + 30) % 160 + 60 * (nr[:, 1] + 25)
        if len(np.unique(nr)) != len(nr):
            raise SystemExit("REIHENFOLGE: Ecken nicht eindeutig")
        erste = erste or (idx, nr)
        if len(idx) != len(erste[0]) or (idx != erste[0]).any() or (nr != erste[1]).any():
            raise SystemExit("REIHENFOLGE falsch: " + m["name"])
    print("REIHENFOLGE gleich,", len(erste[1]), "Ecken je Haltung")


def write_sources():
    """SHA-256 und Groesse der gelesenen Modelle (wie warden_death_sources.sha256)."""
    zeilen = ["# sha256 size name - the models tools/models/throwing_hand.py built throwing_hand.glb from"]
    for name in QUELLEN:
        with open(os.path.join(MODELLE, name), "rb") as f:
            data = f.read()
        zeilen.append(f"{hashlib.sha256(data).hexdigest()} {len(data)} {name}")
    with open(SOURCES, "w", encoding="ascii", newline="\n") as f:
        f.write("\n".join(zeilen) + "\n")


def ablegen(ordner):
    messer = messer_netz()
    bpy.ops.import_scene.gltf(filepath=os.path.join(MODELLE, QUELLEN[0]))
    bild = [i for i in bpy.data.images if i.size[0] == 128][0]
    with tempfile.TemporaryDirectory() as zwischen:
        quelle = bild.filepath_raw = os.path.join(zwischen, "textur.png")
        bild.file_format = "PNG"
        bild.save()
        for sammlung in (bpy.data.objects, bpy.data.materials):
            for o in list(sammlung):
                sammlung.remove(o)
        mat = psx.export_material("wurfhand", bpy.data.images.load(quelle))
        teile = [t for nr, h in enumerate(HALTUNGEN) for t in handteile(nr, h, messer, mat)]
        teile += [objekt(name, ort, V - ort, F, uv, mat) for name, ort, V, F, uv in aermel()]
        zahl = {t.name: sum(len(p.vertices) - 2 for p in t.data.polygons) for t in teile}
        datei, im_bild = sum(zahl.values()), sum(z for n, z in zahl.items() if n not in ("grip1", "grip2")) + 3 * len(messer[1])
        print("DREIECKE", zahl, "Datei", datei, "im Bild mit drei Messern", im_bild)
        if max(datei, im_bild) > HOECHSTENS:
            raise SystemExit("FEHLER: ueber %d Dreiecke" % HOECHSTENS)
        bpy.context.view_layer.update()
        os.makedirs(ordner, exist_ok=True)
        pfad = os.path.join(ordner, DATEI)
        psx.export_glb(teile, pfad)
        pruefe_reihenfolge(pfad)
    if os.path.abspath(ordner) == os.path.abspath(MODELLE):  # ein Probelauf in einen anderen Ordner aendert die Notiz nicht
        write_sources()
    print("DREHPUNKT Unterarm", np.round(drehpunkt(), 5), "Arm", np.round(ARM, 5))
    for l in fertig(HALTUNGEN[0])[1]:
        print(csharp(l))


# --- Pruefung ------------------------------------------------------------------------------------------------------------------

def baum(V, F):
    return BVHTree.FromPolygons([tuple(p) for p in V], [tuple(f) for f in F])


def pruefen(gegenprobe):
    MV, MF = messer_netz()
    folge = [fertig(h) for h in HALTUNGEN]
    netze = [bauen(h) for h, _ in folge]
    D, von = dreiecke(netze[0])
    teile = {n: [d for d, i in zip(D, von) if netze[0]["teil"][i] == n] for n in ("Hand", *FINGER, "Daumen")}
    glieder, summe = [*FINGER, "Daumen"], 0
    for offen in (0.0, 0.5, 1.0, 1.5, 2.0):
        i = min(int(offen), 1)
        P = netze[i]["v"] * (1 - offen + i) + netze[i + 1]["v"] * (offen - i)
        lagen = folge[0][1][0 if offen == 0 else 1:]                  # ab dem Loslassen ist das geworfene Messer weg
        messer = [baum(in_hand(MV, (M, ort - M[:, 0] * (3 / K if gegenprobe else 0))), MF) for M, ort in lagen]
        z = {}
        for n, F in teile.items():
            b = baum(P, F)
            for k, m in enumerate(messer):
                z["Messer%d-%s" % (k + 1 + (offen > 0), n)] = len(b.overlap(m))
            for n2 in glieder[glieder.index(n) + 1:] if n in glieder else ():
                # Schwimmhaut: Die Wurzeln der Finger liegen in der Hand aneinander. Gezaehlt wird erst etwa 16 mm hinter den Grundgelenken.
                weit = lambda f: P[list(f)].mean(0)[1] > 102 or P[list(f)].mean(0)[2] > 24
                z["%s-%s" % (n, n2)] = sum(1 for x, y in b.overlap(baum(P, teile[n2])) if weit(F[x]) or weit(teile[n2][y]))
        for a in range(len(messer)):
            for b in range(a + 1, len(messer)):
                z["Messer-Messer"] = z.get("Messer-Messer", 0) + len(messer[a].overlap(messer[b]))
        z = {k: v for k, v in z.items() if v}
        summe += sum(z.values())
        print("SCHNITT offen %.1f" % offen, z or 0)
    print("SUMME", summe)
    if summe:
        raise SystemExit(1)


def main():
    a = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    bpy.ops.wm.read_factory_settings(use_empty=True)
    if "--pruefen" in a:
        pruefen("--gegenprobe" in a)
    else:
        ablegen(a[a.index("--out") + 1] if "--out" in a else MODELLE)


if __name__ == "__main__":
    main()
