"""Bildprobe Minimap (Issue #992): drei Entwuerfe auf echte Spielbilder legen, mit Kartendaten aus einem echten Seed.

Aufruf (Blenders Python wegen numpy; nichts wird heruntergeladen):
  "D:\\Program Files\\Blender Foundation\\Blender 5.3\\5.3\\python\\bin\\python.exe" -I minimap_probe.py
Voraussetzung: Debug-Build des Spiels (dotnet build src/SilverAndAsh.Game). Fehlende Fotos (--photo --hidden, ohne Ton) und
kartendaten.json (kartendaten.cs) erzeugt das Skript selbst nach tmp-fahrten/minimap/. Ausgabe: neben diesem Skript.

Alle Karten sind in Zeichenflaechen-Pixeln (480 Zeilen) gezeichnet und wie der HUD-Atlas im doppelten Raster abgelegt; auf das
Spielbild kommen sie mit Punktfilter im Massstab Bildhoehe/480 (wie die HUD-Kamera des Spiels). Rahmen: Teil frame_item_0 aus
assets/hud/hud_parts_x2.png, neunfach geteilt (Entwurf C: Achteck in denselben Silberstufen, Nieten aus tools/hud/hud_nieten.py).
"""
import importlib.util
import json
import math
import os
import subprocess
import sys

import numpy as np

HIER = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HIER, "..", "..", "..", ".."))
TMP = os.path.join(REPO, "tmp-fahrten", "minimap")
EXE = os.path.join(REPO, "src", "SilverAndAsh.Game", "bin", "Debug", "net10.0", "SilverAndAsh.Game.exe")


def lade(name, datei):
    spec = importlib.util.spec_from_file_location(name, os.path.join(REPO, "tools", "hud", datei))
    modul = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(modul)
    return modul


LB = lade("lebensbalken", "hud_lebensbalken.py")      # read_png / write_png
NIETEN = lade("nieten", "hud_nieten.py")


def lies(pfad):
    """PNG als RGBA uint8. Die Spielfotos sind RGB oder RGBA; read_png kann nur RGBA, darum der eigene Leser fuer RGB."""
    import struct
    import zlib
    d = open(pfad, "rb").read()
    p, idat = 8, b""
    while p < len(d):
        n, t = struct.unpack(">I4s", d[p:p + 8])
        body = d[p + 8:p + 8 + n]
        if t == b"IHDR":
            w, h, _, ct = struct.unpack(">IIBB", body[:10])
        elif t == b"IDAT":
            idat += body
        p += 12 + n
    ch = 4 if ct == 6 else 3
    raw = zlib.decompress(idat)
    st = w * ch
    out = np.zeros((h, st), np.uint8)
    prev = np.zeros(st, np.uint8)
    for r in range(h):
        f = raw[r * (st + 1)]
        line = np.frombuffer(raw, np.uint8, st, r * (st + 1) + 1)
        if f == 0:
            cur = line.copy()
        elif f == 2:
            cur = line + prev
        elif f == 1:
            cur = np.cumsum(line.reshape(w, ch).astype(np.uint32), 0).astype(np.uint8).reshape(st)
        else:
            cur = bytearray(st)
            lb, pb = line.tobytes(), prev.tobytes()
            for i in range(st):
                a = cur[i - ch] if i >= ch else 0
                b = pb[i]
                c = pb[i - ch] if i >= ch else 0
                if f == 3:
                    v = lb[i] + (a + b) // 2
                else:
                    q = a + b - c
                    pa, pb2, pc = abs(q - a), abs(q - b), abs(q - c)
                    v = lb[i] + (a if pa <= pb2 and pa <= pc else b if pb2 <= pc else c)
                cur[i] = v & 255
            cur = np.frombuffer(bytes(cur), np.uint8)
        out[r] = cur
        prev = cur
    a = out.reshape(h, w, ch)
    if ch == 3:
        a = np.dstack([a, np.full((h, w), 255, np.uint8)])
    return a


def schreib(pfad, bild):
    LB.write_png(pfad, np.ascontiguousarray(bild))


# ---------------------------------------------------------------- Palette
PAL = json.load(open(os.path.join(REPO, "assets", "palette", "hauptpalette.json"), encoding="utf-8"))
ERLAUBT = {tuple(PAL["nebelfarbe"])}
REIHE = {}
for gruppe in ("grund", "akzent"):
    for r in PAL[gruppe]:
        REIHE[r["name"]] = [tuple(c) for c in r["farben"]]
        ERLAUBT.update(REIHE[r["name"]])
STEIN, KNOCHEN, HOLZ, EISEN, GOLD, BLUT, VIOLETT = (REIHE[n] for n in (
    "Stein", "Haut/Knochen", "Holz", "Eisen", "Messing/Gold", "Blutrot", "Violett"))

# Grosse Karte (MapView.cs) -> naechste Palettenfarbe; rechts in messwerte.md.
F = {
    "Floor": STEIN[9], "CorridorFloor": STEIN[5], "StartFloor": KNOCHEN[2], "BossFloor": BLUT[2], "TreasureFloor": GOLD[2],
    "SecretFloor": VIOLETT[3], "Cleared": STEIN[13],
    "DoorClosed": HOLZ[4], "DoorOpen": KNOCHEN[6], "DoorBarred": EISEN[6], "DoorBoss": BLUT[5], "DoorLocked": GOLD[5],
    "Lock": GOLD[6], "LockDark": GOLD[0], "Bone": KNOCHEN[7], "Player": GOLD[7], "ChestBody": HOLZ[5], "ChestBand": HOLZ[1],
    "Vial": BLUT[6], "VialRim": BLUT[0], "Pale": KNOCHEN[7], "Dunkel": tuple(PAL["nebelfarbe"]),
}
VERWENDET = set()

# ---------------------------------------------------------------- Zeichen (Formen der grossen Karte als Pixelraster)
# D = LockDark/Rand, Y = Schloss, B = Knochen, H = Kistenkoerper, K = Kistenband, T = blasse Raute, R = Phiole
SCHLOSS = ["..DDDDD..", ".DYYYYYD.", ".DYD.DYD.", ".DYD.DYD.", "DDDDDDDDD", "DYYYYYYYD", "DYYYDYYYD", "DYYYDYYYD",
           "DYYYYYYYD", "DDDDDDDDD"]
SCHAEDEL = ["..DDDDD..", ".DBBBBBD.", "DBBBBBBBD", "DBDDBDDBD", "DBDDBDDBD", "DBBBBBBBD", ".DBBBBBD.", "..DBBBD..",
            "..DBDBD..", "..DDDDD.."]
KISTE = ["DDDDDDDDDDD", "DHHHHHHHHHD", "DHHHHHHHHHD", "DKKKKKKKKKD", "DHHHHHHHHHD", "DHHHHHHHHHD", "DHHHHHHHHHD",
         "DDDDDDDDDDD"]
# Randmarken (Ziel ausserhalb des Ausschnitts): dieselben Zeichen, klein
RAND_SCHLOSS = ["..DDD..", ".DYYYD.", ".DYDYD.", ".DYDYD.", "DYYYYYD", "DYYDYYD", "DYYYYYD", "DDDDDDD"]
RAND_SCHAEDEL = [".DDDDD.", "DBBBBBD", "DBDBDBD", "DBBBBBD", ".DBBBD.", ".DBDBD.", "..DDD.."]
RAND_RAUTE = ["...d...", "..dTd..", ".dTTTd.", "dTTTTTd", ".dTTTd.", "..dTd..", "...d..."]
MINISCHLOSS = [".DDD.", "DYDYD", "DYYYD", "DYDYD", "DDDDD"]
RAUTE = ["....d....", "...dTd...", "..dTTTd..", ".dTTTTTd.", "dTTTTTTTd", ".dTTTTTd.", "..dTTTd..", "...dTd...", "....d...."]
PHIOLE = [".vvv.", "vRRRv", "vRRRv", "vRRRv", ".vvv."]
CODE = {"D": "LockDark", "Y": "Lock", "B": "Bone", "H": "ChestBody", "K": "ChestBand", "T": "Pale", "d": "Dunkel",
        "R": "Vial", "v": "VialRim"}


def stempel(karte, muster, cx, cy):
    h, w = len(muster), len(muster[0])
    x0, y0 = int(round(cx - w / 2)), int(round(cy - h / 2))
    for j, zeile in enumerate(muster):
        for i, z in enumerate(zeile):
            if z != "." and 0 <= y0 + j < karte.shape[0] and 0 <= x0 + i < karte.shape[1]:
                setze(karte, x0 + i, y0 + j, F[CODE[z]])


def setze(karte, x, y, farbe):
    karte[y, x] = (*farbe, 255)
    VERWENDET.add(farbe)


# ---------------------------------------------------------------- Kartenschicht
class Sicht:
    """Abbildung Karte (Zellen, x nach rechts, z nach unten) <-> Schicht (Pixel). dreht=True: Blickrichtung nach oben."""

    def __init__(self, breite, hoehe, fokus, zelle, yaw, dreht):
        self.w, self.h, self.zelle = breite, hoehe, zelle
        self.fokus = np.array(fokus, float)
        f = np.array([math.sin(yaw), math.cos(yaw)])
        if dreht:
            self.rechts = np.array([-f[1], f[0]])   # rechte Hand des Spielers
            self.unten = -f
        else:
            self.rechts, self.unten = np.array([1.0, 0.0]), np.array([0.0, 1.0])

    def zu_schicht(self, p):
        d = (np.array(p, float) - self.fokus) * self.zelle
        return (self.w / 2 + float(d @ self.rechts), self.h / 2 + float(d @ self.unten))

    def zu_karte(self, x, y):
        return self.fokus + ((x - self.w / 2) * self.rechts + (y - self.h / 2) * self.unten) / self.zelle


# (Flaeche, Wandkante) je Raumart, ab 4 Pixel Zellgroesse; darunter nur die helle Flaeche aus F.
ZWEITON = {
    "Floor": (STEIN[6], STEIN[12]), "Cleared": (STEIN[9], STEIN[14]), "CorridorFloor": (STEIN[4], STEIN[9]),
    "StartFloor": (KNOCHEN[2], KNOCHEN[4]), "BossFloor": (BLUT[1], BLUT[3]), "TreasureFloor": (GOLD[1], GOLD[4]),
    "SecretFloor": (VIOLETT[2], VIOLETT[4]),
}


def raumfarbe(raum, nah):
    k = raum["kind"]
    name = {"Start": "StartFloor", "Corridor": "CorridorFloor", "Boss": "BossFloor", "Treasure": "TreasureFloor",
            "Secret": "SecretFloor"}.get(k) or ("Cleared" if raum["cleared"] else "Floor")
    return ZWEITON[name] if nah else (F[name], None)


def tuerfarbe(t):
    name = ("DoorBarred" if t["barred"] else "DoorOpen" if t["open"] else "DoorBoss" if t["kind"] == "Boss"
            else "DoorLocked" if t["kind"] == "Locked" else "DoorClosed")
    return F[name]


def karte_zeichnen(daten, sicht, randmarken, rund=None):
    karte = np.zeros((sicht.h, sicht.w, 4), np.uint8)
    nah = sicht.zelle >= 4
    boden = {}
    for raum in daten["rooms"]:
        for c in raum["cells"]:
            boden[tuple(c)] = raumfarbe(raum, nah)
    tueren = {}
    for t in daten["doors"]:
        for c in t["cells"]:
            tueren[tuple(c)] = tuerfarbe(t)
    rand = 0.15 if nah else 0.0
    zellen = np.full((sicht.h, sicht.w, 2), 10 ** 6, int)
    for y in range(sicht.h):
        for x in range(sicht.w):
            m = sicht.zu_karte(x + 0.5, y + 0.5)
            z = (int(math.floor(m[0])), int(math.floor(m[1])))
            zellen[y, x] = z
            if z in tueren:
                lx, lz = m[0] - z[0], m[1] - z[1]
                if rand <= lx < 1 - rand and rand <= lz < 1 - rand:
                    setze(karte, x, y, tueren[z])
            elif z in boden:
                setze(karte, x, y, boden[z][0])
    if nah:   # Wandkante: Bodenpixel, deren Nachbar weder Boden noch Tuer ist (der Ausschnittrand ist keine Wand)
        for y in range(sicht.h):
            for x in range(sicht.w):
                z = tuple(zellen[y, x])
                if z in tueren or z not in boden:
                    continue
                for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                    xx, yy = x + dx, y + dy
                    if 0 <= xx < sicht.w and 0 <= yy < sicht.h:
                        n = tuple(zellen[yy, xx])
                        if n not in boden and n not in tueren:
                            setze(karte, x, y, boden[z][1])
                            break

    ausserhalb = []   # (Schichtlage, Farbe): bekannte Ziele ausserhalb des Ausschnitts

    def merke(ort, zeichen):
        px, py = sicht.zu_schicht(ort)
        draussen = (math.hypot(px - sicht.w / 2, py - sicht.h / 2) > rund if rund
                    else not (4 <= px < sicht.w - 4 and 4 <= py < sicht.h - 4))
        if draussen:
            ausserhalb.append(((px, py), zeichen))
            return None
        return px, py

    for t in daten["doors"]:
        mitte = (np.mean([c[0] for c in t["cells"]]) + 0.5, np.mean([c[1] for c in t["cells"]]) + 0.5)
        boss, zu = t["kind"] == "Boss", t["kind"] == "Locked" and not t["open"]
        if boss or zu:
            p = merke(mitte, RAND_SCHAEDEL if boss else RAND_SCHLOSS)
            if p:
                stempel(karte, SCHAEDEL if boss else SCHLOSS, *p)
    for k in daten["chests"]:
        px, py = sicht.zu_schicht((k["x"], k["z"]))
        stempel(karte, KISTE, px, py)
        if k["locked"]:
            stempel(karte, MINISCHLOSS, px, py + 1)
    for t in daten["teleporters"]:
        p = merke((t["x"] + 0.5, t["z"] + 0.5), RAND_RAUTE)
        if p:
            stempel(karte, RAUTE, *p)

    if randmarken:   # nur Bekanntes: das kleine Zeichen am Rand zeigt die Richtung
        mx, my = sicht.w / 2, sicht.h / 2
        for (px, py), zeichen in ausserhalb:
            dx, dy = px - mx, py - my
            if rund:
                s_ = rund / max(math.hypot(dx, dy), 1e-6)
            else:
                s_ = min((mx - 4) / max(abs(dx), 1e-6), (my - 4.5) / max(abs(dy), 1e-6))
            stempel(karte, zeichen, mx + dx * s_, my + dy * s_)

    spieler_zeichnen(karte, daten, sicht)
    return karte


def spieler_zeichnen(karte, daten, sicht):
    p = daten["player"]
    c = np.array(sicht.zu_schicht((p["x"], p["z"])))
    f = np.array([math.sin(p["yaw"]), math.cos(p["yaw"])])
    f = np.array([float(f @ sicht.rechts), float(f @ sicht.unten)])
    s = np.array([-f[1], f[0]])
    # Pfeilspitze mit eingekerbtem Ruecken: auch schraeg eindeutig, wohin die Spitze zeigt
    laenge = 9.0
    spitze, kerbe = c + f * laenge * 0.85, c - f * laenge * 0.2
    links, rechts = c - f * laenge * 0.65 + s * laenge * 0.62, c - f * laenge * 0.65 - s * laenge * 0.62
    innen = np.zeros(karte.shape[:2], bool)
    for y in range(max(0, int(c[1]) - 14), min(sicht.h, int(c[1]) + 15)):
        for x in range(max(0, int(c[0]) - 14), min(sicht.w, int(c[0]) + 15)):
            q = np.array([x + 0.5, y + 0.5])
            for ecken in ((spitze, links, kerbe), (spitze, kerbe, rechts)):
                vz = []
                for i in range(3):
                    a, b = ecken[i], ecken[(i + 1) % 3]
                    vz.append((b[0] - a[0]) * (q[1] - a[1]) - (b[1] - a[1]) * (q[0] - a[0]))
                if all(v >= 0 for v in vz) or all(v <= 0 for v in vz):
                    innen[y, x] = True
    saum = innen.copy()
    for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
        saum |= np.roll(innen, (dy, dx), (0, 1))
    for y, x in zip(*np.nonzero(saum)):
        setze(karte, x, y, F["Player"] if innen[y, x] else F["Dunkel"])


# ---------------------------------------------------------------- Rahmen
ATLAS = LB.read_png(os.path.join(REPO, "assets", "hud", "hud_parts_x2.png"))
TEIL = ATLAS[0:76, 0:72].copy()                      # frame_item_0: body [6, 10, 60, 60] im doppelten Raster
GRUND_MAX = 40                                       # Grundflaeche des Rahmens: alle Kanaele unter diesem Wert
BOX = (6, 10, 6, 6)                                  # links, oben, rechts, unten ausserhalb des Body (Texel)


def neunfach(bw, bh):
    """Rahmenteil mit Body bw x bh (Zeichenflaechen-Pixel) aus den vier Ecken (Nieten) und gekachelten Kanten."""
    W, H = 2 * bw + 12, 2 * bh + 16
    l, o, r, u = 22, 26, 22, 22
    spalten = [*range(l), *[22 + (i % 28) for i in range(W - l - r)], *range(72 - r, 72)]
    zeilen = [*range(o), *[26 + (i % 28) for i in range(H - o - u)], *range(76 - u, 76)]
    return TEIL[np.ix_(zeilen, spalten)].copy()


def grundmaske(teil):
    return (teil[..., 3] > 0) & (teil[..., :3].max(-1) < GRUND_MAX) & (teil[..., 3] > 200)


def rahmen_quadrat(bw, bh, karte):
    teil = neunfach(bw, bh)
    voll = np.zeros_like(teil)
    ky, kx = 2 * (10 // 2 + 3), 2 * (6 // 2 + 3)       # Kartenfeld beginnt 3 Pixel innerhalb des Body
    gross = np.repeat(np.repeat(karte, 2, 0), 2, 1)
    voll[ky:ky + gross.shape[0], kx:kx + gross.shape[1]] = gross
    m = grundmaske(teil) & (voll[..., 3] > 0)
    teil[m] = voll[m]
    return teil, (-3, -5)                             # Lage des Teils relativ zur Body-Ecke (Zeichenflaeche)


def achteck(bw, karte, norden):
    """Body bw x bw: Achteck-Ring wie der HUD-Rahmen (2 Texel Aussenkante, 2 Mitte, 2 Innenkante), Nieten an den Ecken."""
    n = 2 * bw
    schnitt = int(round(n * 0.29))
    teil = np.zeros((n + 6, n + 6, 4), np.uint8)
    yy, xx = np.mgrid[0:n, 0:n].astype(float) + 0.5
    # Abstand nach innen von den acht Kanten
    d = np.minimum.reduce([xx, n - xx, yy, n - yy,
                           (xx + yy - schnitt) / math.sqrt(2), (n - xx + yy - schnitt) / math.sqrt(2),
                           (xx + n - yy - schnitt) / math.sqrt(2), (n - xx + n - yy - schnitt) / math.sqrt(2)])
    drin = d >= 0
    schatten = np.zeros((n + 6, n + 6), bool)
    schatten[4:n + 4, 4:n + 4] = drin
    teil[schatten] = (8, 6, 10, 96)
    feld = teil[:n, :n]
    licht = (xx + yy) < n                             # oben links heller
    feld[drin] = (17, 14, 24, 244)
    feld[drin & (d < 6)] = (100, 100, 100, 255)
    feld[drin & (d < 2)] = (72, 72, 72, 255)
    feld[drin & (d >= 4) & (d < 6)] = (72, 72, 72, 255)
    feld[drin & (d >= 2) & (d < 4) & licht] = (132, 132, 132, 255)
    gross = np.repeat(np.repeat(karte, 2, 0), 2, 1)
    off = (n - gross.shape[0]) // 2
    voll = np.zeros_like(feld)
    voll[off:off + gross.shape[0], off:off + gross.shape[1]] = gross
    m = drin & (d >= 8) & (voll[..., 3] > 0)
    feld[m] = voll[m]
    a, b = schnitt + 1, n - schnitt - 2
    for cx, cy in ((a, 5), (b, 5), (a, n - 6), (b, n - 6), (5, a), (5, b), (n - 6, a), (n - 6, b)):
        NIETEN.stamp_dome_u8(teil, cx, cy, 6)
    # Nordmarke: dunkle Scheibe mit hellem N auf dem Ring, in Richtung Norden
    mitte = n / 2
    r = mitte - 9
    k = min(1.0, (mitte - 9 + (mitte - 9)) / 2 / max(1.0, r))
    nx, ny = mitte + norden[0] * r * k, mitte + norden[1] * r * k
    yy2, xx2 = np.mgrid[0:n, 0:n] + 0.5
    scheibe = (xx2 - nx) ** 2 + (yy2 - ny) ** 2
    feld[scheibe <= 121] = (132, 132, 132, 255)
    feld[scheibe <= 81] = (17, 14, 24, 255)
    N = ["X...X", "XX..X", "X.X.X", "X..XX", "X...X"]
    for j, z in enumerate(N):
        for i, c in enumerate(z):
            if c == "X":
                x0, y0 = int(round(nx)) - 5 + 2 * i, int(round(ny)) - 5 + 2 * j
                feld[max(0, y0):y0 + 2, max(0, x0):x0 + 2] = (222, 228, 234, 255)
    return teil, (0, 0)


# ---------------------------------------------------------------- Entwuerfe
ENTWUERFE = {
    "A": dict(titel="A  GANZE KARTE, NORDEN FEST", w=128, h=128),
    "B": dict(titel="B  AUSSCHNITT, NORDEN FEST", w=144, h=112),
    "C": dict(titel="C  MITDREHEND, KOMPASS", w=124, h=124),
}
ABSTAND = 6
ZELLE_NAH = 8


def entwurf(name, daten):
    """Gibt (teil im doppelten Raster, Lage der Teil-Ecke relativ zur Body-Ecke, Body-Breite, -Hoehe, Messwerte)."""
    e = ENTWUERFE[name]
    w, h = e["w"], e["h"]
    spieler = (daten["player"]["x"], daten["player"]["z"])
    yaw = daten["player"]["yaw"]
    werte = {}
    if name == "A":
        zellen = [c for r in daten["rooms"] for c in r["cells"]] + [c for t in daten["doors"] for c in t["cells"]]
        x0, z0 = min(c[0] for c in zellen), min(c[1] for c in zellen)
        x1, z1 = max(c[0] for c in zellen) + 1, max(c[1] for c in zellen) + 1
        iw, ih = w - 6, h - 6
        zelle = min(float(ZELLE_NAH), (iw - 8) / (x1 - x0), (ih - 8) / (z1 - z0))
        sicht = Sicht(iw, ih, ((x0 + x1) / 2, (z0 + z1) / 2), zelle, yaw, False)
        werte["Zellgroesse"] = round(zelle, 2)
        teil, lage = rahmen_quadrat(w, h, karte_zeichnen(daten, sicht, False))
    elif name == "B":
        sicht = Sicht(w - 6, h - 6, spieler, ZELLE_NAH, yaw, False)
        werte["Zellgroesse"] = ZELLE_NAH
        teil, lage = rahmen_quadrat(w, h, karte_zeichnen(daten, sicht, True))
    else:
        iw = w - 8
        sicht = Sicht(iw, iw, spieler, ZELLE_NAH, yaw, True)
        werte["Zellgroesse"] = ZELLE_NAH
        norden_welt = np.array([0.0, -1.0])
        norden = (float(norden_welt @ sicht.rechts), float(norden_welt @ sicht.unten))
        teil, lage = achteck(w, karte_zeichnen(daten, sicht, True, iw / 2 - 5), norden)
    return teil, lage, w, h, werte


def flaeche(W, H):
    """Zeichenflaeche und Massstab wie HudCanvas.For: (Breite, Hoehe, Bildschirmpixel je Flaechenpixel)."""
    bw = W * 480 / H
    if bw >= 768:
        return bw, 480, H / 480
    return 768, H * 768 / W, W / 768


def komponiert(name, bild, daten):
    teil, (dx, dy), w, h, werte = entwurf(name, daten)
    _, fh, zoom = flaeche(bild.shape[1], bild.shape[0])
    x, y = ABSTAND, int(round(fh)) - ABSTAND - h
    ex, ey = x + dx, y + dy
    H = bild.shape[0]
    th, tw = teil.shape[:2]
    out = bild.copy()
    ys = np.floor(((np.arange(H) + 0.5) / zoom - ey) * 2).astype(int)
    xs = np.floor(((np.arange(bild.shape[1]) + 0.5) / zoom - ex) * 2).astype(int)
    iy = np.nonzero((ys >= 0) & (ys < th))[0]
    ix = np.nonzero((xs >= 0) & (xs < tw))[0]
    quelle = teil[np.ix_(ys[iy], xs[ix])].astype(np.float32)
    ziel = out[np.ix_(iy, ix)].astype(np.float32)
    a = quelle[..., 3:] / 255
    ziel[..., :3] = quelle[..., :3] * a + ziel[..., :3] * (1 - a)
    out[np.ix_(iy, ix)] = np.round(ziel).astype(np.uint8)
    return out, (x, y, w, h), werte


# ---------------------------------------------------------------- Schrift (Kapitell) fuer den Bogen
FONT = json.load(open(os.path.join(REPO, "assets", "fonts", "kapitell.json"), encoding="utf-8"))
FBILD = LB.read_png(os.path.join(REPO, "assets", "fonts", "kapitell.png"))
GLYPHEN = {g["char"]: g for g in FONT["glyphs"]}


def text(bild, x, y, s, massstab=2, farbe=(216, 210, 192)):
    for c in s:
        if c == " ":
            x += (FONT["space"] + FONT["gap"]) * massstab
            continue
        g = GLYPHEN.get(c, FONT["fallback"])
        zelle = FBILD[g["y"]:g["y"] + FONT["lineHeight"], g["x"]:g["x"] + g["w"]]
        gross = np.repeat(np.repeat(zelle, massstab, 0), massstab, 1)
        h, w = gross.shape[:2]
        if x + w <= bild.shape[1] and y + h <= bild.shape[0]:
            m = gross[..., 3] > 127
            bild[y:y + h, x:x + w][m] = (*farbe, 255)
        x += w + FONT["gap"] * massstab


# ---------------------------------------------------------------- Fotos und Daten
SZENEN = ["room-combat", "room-corridor", "room-treasure", "ghoul-strong-strike", "cracked-wall-break", "hud-pickup"]


def foto(szene, breite, hoehe):
    ziel = os.path.join(TMP, f"p{breite}", szene)
    pfad = os.path.join(ziel, f"{szene}-screen.png")
    if not os.path.exists(pfad):
        os.makedirs(os.path.dirname(ziel), exist_ok=True)
        subprocess.run([EXE, "--photo", szene, "--hidden", "--window", f"{breite}x{hoehe}", "--out", ziel], check=True, timeout=120)
    return lies(pfad)


def daten_laden():
    pfad = os.path.join(HIER, "kartendaten.json")
    if not os.path.exists(pfad):
        env = dict(os.environ, TEMP=os.path.join(TMP, "temp"), TMP=os.path.join(TMP, "temp"))
        os.makedirs(env["TEMP"], exist_ok=True)
        subprocess.run(["dotnet", "run", "kartendaten.cs", "--", REPO, pfad], cwd=HIER, check=True, env=env, timeout=300)
    return json.load(open(pfad, encoding="utf-8"))


def main():
    daten = daten_laden()
    messung = {}
    # Szene -> Kartendaten; Kampf und helle Wand haben keine eigene Karte (Testarena bzw. Geheimraum): siehe messwerte.md.
    bilder = [("854", "room-treasure", "room-treasure", 854, 480), ("1280", "room-treasure", "room-treasure", 1280, 720),
              ("1920", "room-treasure", "room-treasure", 1920, 1080), ("kampf", "ghoul-strong-strike", "room-combat", 1280, 720),
              ("hellwand", "cracked-wall-break", "spaet", 854, 480),
              ("klein", "hud-pickup", "room-treasure", 640, 480)]
    for name in ENTWUERFE:
        for kurz, szene, satz, W, H in bilder:
            out, kasten, werte = komponiert(name, foto(szene, W, H), daten[satz])
            schreib(os.path.join(HIER, f"{name}_{kurz}.png"), out)
            messung.setdefault(name, {})[kurz] = dict(kasten=kasten, **werte)

    # Bogen: Spalten = Entwuerfe; Zeilen = vier Erkundungsstaende (Ausschnitt unten links, dreifach), darunter das alte HUD.
    staende = [("room-combat", "FRUEH 5 VON 25 RAEUMEN", "room-combat"), ("room-corridor", "MITTE 9 VON 25", "room-corridor"),
               ("room-treasure", "SCHATZRAUM 18 VON 25", "room-treasure"), ("room-treasure", "SPAET 21 VON 25, BOSSTOR", "spaet")]
    kw, kh, f = 160, 140, 3
    breite = 3 * kw * f + 40
    hoehe = 40 + len(staende) * (kh * f + 30) + 240
    bogen = np.zeros((hoehe, breite, 4), np.uint8)
    bogen[:] = (26, 22, 30, 255)
    for i, name in enumerate(ENTWUERFE):
        x = 10 + i * (kw * f + 10)
        text(bogen, x, 10, ENTWUERFE[name]["titel"])
        for j, (szene, titel, satz) in enumerate(staende):
            out, kasten, werte = komponiert(name, foto(szene, 854, 480), daten[satz])
            messung[name].setdefault("staende", {})[satz] = werte
            ausschnitt = out[480 - kh:480, 0:kw]
            gross = np.repeat(np.repeat(ausschnitt, f, 0), f, 1)
            y = 40 + j * (kh * f + 30)
            if i == 0:
                pass
            text(bogen, x, y, titel, 2, (163, 175, 187))
            bogen[y + 20:y + 20 + gross.shape[0], x:x + gross.shape[1]] = gross
    y = 40 + len(staende) * (kh * f + 30)
    text(bogen, 10, y, "BISHER: ITEMANZEIGE UNTEN LINKS (WIRD MIT ISSUE 993 ENTFERNT)", 2, (163, 175, 187))
    alt = foto("hud-pickup", 854, 480)[480 - 70:480, 0:200]
    gross = np.repeat(np.repeat(alt, 3, 0), 3, 1)
    bogen[y + 22:y + 22 + gross.shape[0], 10:10 + gross.shape[1]] = gross
    schreib(os.path.join(HIER, "bogen.png"), bogen)

    # Meldung verschieben (Ueberdeckungsprobe): Kasten aus hud-pickup ueber die Karte gesetzt, dazu 4:3-Fenster (Flaeche 768 x 576).
    alt = foto("hud-pickup", 854, 480)
    meldung = alt[417:433, 4:172].copy()
    out, (x, y, w, h), _ = komponiert("B", foto("room-treasure", 854, 480), daten["room-treasure"])
    ziel_y = y - 6 - 16
    out[ziel_y:ziel_y + 16, 4:172] = meldung
    schreib(os.path.join(HIER, "meldung-ueber-karte.png"), out)
    messung["meldung"] = dict(oben=int(ziel_y), unten=int(ziel_y + 16))

    fehlend = sorted(VERWENDET - ERLAUBT)
    messung["palette"] = dict(farben=len(VERWENDET), ausserhalb=fehlend)
    json.dump(messung, open(os.path.join(TMP, "messung.json"), "w"), indent=1)
    print(json.dumps(messung))


if __name__ == "__main__":
    main()
