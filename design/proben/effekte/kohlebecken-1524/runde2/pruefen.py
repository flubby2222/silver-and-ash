"""Liegt jede Kohle auf? (#1524, Runde 2) Misst je Stueck die Auflage an der .glb und zeichnet die Seitenansicht.

Aufruf: blender --background --python pruefen.py -- --alt kohlebecken.glb --neu kohlebecken.glb --aus <Ordner>
Ein Stueck ist ein zusammenhaengendes Netz der Gruppe "coals" (wie tools/models/truemmer_pruefen.py). Es gilt als
aufliegend, wenn es die Schale oder ein selbst aufliegendes Stueck beruehrt oder darin steckt (hoechstens 5 mm Abstand).
Gegenproben: die alte Fassung (schwebende Brocken muessen gemeldet werden) und die neue mit einem um 6 cm angehobenen
Brocken (er muss gemeldet werden). Schreibt auflage.txt und seite_{alt,neu}.png (Blick waagrecht, Schale weggeschnitten).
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

KONTAKT = 0.005
PROFIL = ((0.0, 0.93), (0.33, 0.965), (0.385, 1.065), (0.46, 1.065), (0.46, 0.975), (0.43, 0.955))   # Schale, innen


def lies(pfad):
    """{Knoten: (Positionen im Spiel, UVs, Dreiecke)} und das eingebettete Bild (H x W x 3, Zeile 0 oben)."""
    daten = open(pfad, "rb").read()
    lang = struct.unpack("<I", daten[12:16])[0]
    doc = json.loads(daten[20:20 + lang])
    binaer = daten[20 + lang + 8:]
    arten = {5126: np.float32, 5123: np.uint16, 5125: np.uint32}
    breite = {"SCALAR": 1, "VEC2": 2, "VEC3": 3}

    def feld(i):
        a = doc["accessors"][i]
        v = doc["bufferViews"][a["bufferView"]]
        n = breite[a["type"]]
        ab = v.get("byteOffset", 0) + a.get("byteOffset", 0)
        return np.frombuffer(binaer, arten[a["componentType"]], a["count"] * n, ab).reshape(a["count"], n)

    teile = {}
    for k in doc["nodes"]:
        p = doc["meshes"][k["mesh"]]["primitives"][0]
        schub = np.array(k.get("translation", [0, 0, 0]), float)
        at = p["attributes"]
        teile[k["name"]] = (feld(at["POSITION"]) + schub, feld(at["TEXCOORD_0"]), feld(p["indices"]).reshape(-1, 3))
    sicht = doc["bufferViews"][doc["images"][0]["bufferView"]]
    ab = sicht.get("byteOffset", 0)
    return teile, png_lesen(binaer[ab:ab + sicht["byteLength"]])


def png_lesen(daten):
    """8-Bit-PNG ohne Zeilensprung, RGB oder RGBA."""
    at, stuecke, kopf = 8, b"", None
    while at < len(daten):
        lang = struct.unpack(">I", daten[at:at + 4])[0]
        art = daten[at + 4:at + 8]
        if art == b"IHDR":
            kopf = struct.unpack(">IIBBBBB", daten[at + 8:at + 21])
        if art == b"IDAT":
            stuecke += daten[at + 8:at + 8 + lang]
        at += 12 + lang
    b, h, tiefe, farbart = kopf[:4]
    assert tiefe == 8 and farbart in (2, 6)
    n = 3 if farbart == 2 else 4
    roh = zlib.decompress(stuecke)
    aus = np.zeros((h, b * n), np.uint8)
    for y in range(h):
        f = roh[y * (b * n + 1)]
        zeile = np.frombuffer(roh, np.uint8, b * n, y * (b * n + 1) + 1).astype(int)
        oben = aus[y - 1].astype(int) if y else np.zeros(b * n, int)
        neu = np.zeros(b * n, int)
        for x in range(b * n):
            a = neu[x - n] if x >= n else 0
            o = oben[x]
            c = oben[x - n] if x >= n else 0
            if f == 0:
                v = 0
            elif f == 1:
                v = a
            elif f == 2:
                v = o
            elif f == 3:
                v = (a + o) // 2
            else:
                q = a + o - c
                pa, pb, pc = abs(q - a), abs(q - o), abs(q - c)
                v = a if pa <= pb and pa <= pc else o if pb <= pc else c
            neu[x] = (zeile[x] + v) & 255
        aus[y] = neu
    return aus.reshape(h, b, n)[..., :3]


def png_schreiben(pfad, bild):
    h, b = bild.shape[:2]
    roh = b"".join(b"\0" + bild[y].astype(np.uint8).tobytes() for y in range(h))

    def stueck(art, inhalt):
        return struct.pack(">I", len(inhalt)) + art + inhalt + struct.pack(">I", zlib.crc32(art + inhalt))

    with open(pfad, "wb") as f:
        f.write(b"\x89PNG\r\n\x1a\n" + stueck(b"IHDR", struct.pack(">IIBBBBB", b, h, 8, 2, 0, 0, 0))
                + stueck(b"IDAT", zlib.compress(roh, 9)) + stueck(b"IEND", b""))


def stuecke(ecken, dreiecke):
    """Dreiecke, die Ecken gleicher Lage teilen, sind ein Stueck."""
    eltern = {}

    def finde(a):
        while eltern.setdefault(a, a) != a:
            eltern[a] = eltern[eltern[a]]
            a = eltern[a]
        return a

    schl = [tuple(np.round(p, 4)) for p in ecken]
    for t in dreiecke:
        for o in t[1:]:
            eltern[finde(schl[o])] = finde(schl[t[0]])
    gruppen = {}
    for i, t in enumerate(dreiecke):
        gruppen.setdefault(finde(schl[t[0]]), []).append(i)
    return list(gruppen.values())


def netz(ecken, dreiecke):
    tris = [[Vector(ecken[i]) for i in t] for t in dreiecke]
    pts = [p for t in tris for p in t]
    return tris, BVHTree.FromPolygons(pts, [(3 * i, 3 * i + 1, 3 * i + 2) for i in range(len(tris))])


def proben(tris, schritt=0.008):
    for a, b, c in tris:
        n = max(2, int(math.ceil(max((b - a).length, (c - a).length, (c - b).length) / schritt)))
        for i in range(n + 1):
            for j in range(n + 1 - i):
                yield a + (b - a) * (i / n) + (c - a) * (j / n)


def abstand(a, b):
    """Kleinster Abstand zweier Oberflaechen; 0, wenn sie sich schneiden."""
    if a[1].overlap(b[1]):
        return 0.0
    weit = 9.0
    for von, zu in ((a, b), (b, a)):
        for p in proben(von[0]):
            h = zu[1].find_nearest(p, weit)
            if h[0] is not None:
                weit = min(weit, h[3])
    return weit


def messen(teile, heben=None):
    ecken, _, dreiecke = teile["coals"]
    ecken = ecken.copy()
    gruppen = stuecke(ecken, dreiecke)
    bett = max(range(len(gruppen)), key=lambda i: np.ptp(ecken[dreiecke[gruppen[i]].ravel()][:, 0]))
    mitte = [ecken[dreiecke[g].ravel()].mean(0) for g in gruppen]
    reihenfolge = sorted(range(len(gruppen)), key=lambda i: (i != bett, mitte[i][1]))
    if heben is not None:                                        # Gegenprobe: ein Brocken 6 cm hoeher
        opfer = reihenfolge[heben]
        ecken[np.unique(dreiecke[gruppen[opfer]])] += (0.0, 0.06, 0.0)
    netze = [netz(ecken, dreiecke[g]) for g in gruppen]
    schale = netz(teile["bowl"][0], teile["bowl"][2])
    weit = [[abstand(a, b) if i < j else 0.0 for j, b in enumerate(netze)] for i, a in enumerate(netze)]
    an_schale = [abstand(n, schale) for n in netze]
    getragen = {i for i in range(len(gruppen)) if an_schale[i] <= KONTAKT}
    while True:
        dazu = {i for i in range(len(gruppen)) if i not in getragen
                and any(weit[min(i, j)][max(i, j)] <= KONTAKT for j in getragen)}
        if not dazu:
            break
        getragen |= dazu
    zeilen = []
    for nr, i in enumerate(reihenfolge):
        traeger = [("Schale" if an_schale[i] <= KONTAKT else None)] + \
            [str(reihenfolge.index(j)) for j in reihenfolge
             if j != i and weit[min(i, j)][max(i, j)] <= KONTAKT and mitte[j][1] < mitte[i][1]]
        traeger = [t for t in traeger if t]
        luft = min([an_schale[i]] + [weit[min(i, j)][max(i, j)] for j in range(len(gruppen)) if j != i])
        # wie tief steckt die Unterseite in dem, was darunter liegt (senkrecht gemessen)
        unter = [netze[j] for j in range(len(gruppen)) if j != i and mitte[j][1] < mitte[i][1]] + [schale]
        tief = 0.0
        for p in proben(netze[i][0]):
            if p.y > mitte[i][1]:
                continue
            for _, b in unter:
                h = b.ray_cast(p, Vector((0, 1, 0)), 0.15)
                if h[0] is not None and h[1].y > 0.05:            # von unten durch eine Oberseite: p steckt darin
                    tief = max(tief, h[3])
        zeilen.append(dict(stueck=nr, mitte=[round(float(v), 3) for v in mitte[i]], aufliegt=i in getragen,
                           auf=traeger, abstand_mm=round(luft * 1000, 1), eingesunken_mm=round(tief * 1000, 1),
                           bett=i == bett, index=gruppen[i]))
    return zeilen


def seite(pfad, teile, bild, schwebt):
    """Blick waagrecht von vorn (-z), Orthografie, 900 px je Meter; die Schale nur als Schnittlinie."""
    mass, breit, hoch, unten = 900.0, 900, 420, 0.90
    aus = np.zeros((hoch, breit, 3), np.uint8)
    aus[:] = (58, 52, 60)
    tief = np.full((hoch, breit), -9.0)
    ecken, uv, dreiecke = teile["coals"]
    h, b = bild.shape[:2]
    px = np.stack([breit / 2 + ecken[:, 0] * mass, hoch - (ecken[:, 1] - unten) * mass], 1)
    for nr, t in enumerate(dreiecke):
        a, c, d = px[t]
        nenner = (c[1] - d[1]) * (a[0] - d[0]) + (d[0] - c[0]) * (a[1] - d[1])
        if abs(nenner) < 1e-9:
            continue
        x0, y0 = np.floor(px[t].min(0)).astype(int)
        x1, y1 = np.ceil(px[t].max(0)).astype(int)
        xs, ys = np.meshgrid(np.arange(x0, x1 + 1) + 0.5, np.arange(y0, y1 + 1) + 0.5)
        l0 = ((c[1] - d[1]) * (xs - d[0]) + (d[0] - c[0]) * (ys - d[1])) / nenner
        l1 = ((d[1] - a[1]) * (xs - d[0]) + (a[0] - d[0]) * (ys - d[1])) / nenner
        l2 = 1 - l0 - l1
        drin = (np.minimum(np.minimum(l0, l1), l2) >= -1e-6)
        z = l0 * ecken[t[0], 2] + l1 * ecken[t[1], 2] + l2 * ecken[t[2], 2]
        xi, yi = np.clip(xs.astype(int), 0, breit - 1), np.clip(ys.astype(int), 0, hoch - 1)
        vorn = drin & (z > tief[yi, xi])
        if not vorn.any():
            continue
        uvp = l0[..., None] * uv[t[0]] + l1[..., None] * uv[t[1]] + l2[..., None] * uv[t[2]]
        farbe = bild[(np.floor(uvp[..., 1] * h).astype(int)) % h, (np.floor(uvp[..., 0] * b).astype(int)) % b].astype(float)
        # Kanten zeigen: Flaechen je nach Neigung leicht abgedunkelt
        n = np.cross(ecken[t[1]] - ecken[t[0]], ecken[t[2]] - ecken[t[0]])
        n = n / max(np.linalg.norm(n), 1e-9)
        farbe = farbe * (0.80 + 0.20 * abs(n[2])) + 14 * abs(n[1])
        if nr in schwebt:
            farbe = farbe * 0.35 + np.array((40, 255, 120)) * 0.65
        aus[yi[vorn], xi[vorn]] = np.clip(farbe[vorn], 0, 255)
        tief[yi[vorn], xi[vorn]] = z[vorn]
    for seiten in (-1, 1):                                       # Schnitt durch die Schale
        for (r0, y0), (r1, y1) in zip(PROFIL, PROFIL[1:]):
            for s in np.linspace(0, 1, 500):
                x = int(breit / 2 + seiten * (r0 + (r1 - r0) * s) * mass)
                y = int(hoch - (y0 + (y1 - y0) * s - unten) * mass)
                aus[max(y - 1, 0):y + 2, max(x - 1, 0):x + 2] = (214, 208, 196)
    png_schreiben(pfad, aus)


def main():
    argv = sys.argv[sys.argv.index("--") + 1:]
    wert = {k: argv[argv.index("--" + k) + 1] for k in ("alt", "neu", "aus")}
    text, ergebnis = [], {}
    for name in ("alt", "neu"):
        teile, bild = lies(wert[name])
        zeilen = messen(teile)
        frei = [z for z in zeilen if not z["aufliegt"]]
        ergebnis[name] = (len(zeilen), len(frei))
        text.append("%s: %d Stuecke, davon %d ohne Auflage" % (name, len(zeilen), len(frei)))
        for z in zeilen:
            text.append("  %2d %s mitte=%s auf=%s abstand=%.1f mm eingesunken=%.1f mm%s" % (
                z["stueck"], "Bett   " if z["bett"] else "Brocken", z["mitte"], ",".join(z["auf"]) or "-",
                z["abstand_mm"], z["eingesunken_mm"], "" if z["aufliegt"] else "  SCHWEBT"))
        seite(os.path.join(wert["aus"], "seite_%s.png" % name), teile, bild, {i for z in frei for i in z["index"]})
    teile, _ = lies(wert["neu"])
    probe = [z for z in messen(teile, heben=-1) if not z["aufliegt"]]
    text.append("Gegenprobe (oberster Brocken der neuen Fassung 6 cm angehoben): %d ohne Auflage" % len(probe))
    with open(os.path.join(wert["aus"], "auflage.txt"), "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(text) + "\n")
    print("\n".join(text))
    ok = ergebnis["neu"][1] == 0 and len(probe) >= 1
    print("ERGEBNIS %s" % ("alles liegt auf" if ok else "FEHLER"))
    sys.exit(0 if ok else 1)


if __name__ == "__main__":
    main()
