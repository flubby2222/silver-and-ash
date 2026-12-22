"""Baut das Spielbild der Level-Texturen nach - ohne das Spiel zu starten (nur numpy). KEIN Spielbild.

Aufruf (aus dem Repository-Wurzelverzeichnis, mit jedem Python mit numpy, z. B. dem von Blender):
    python tools/textures/spielbild.py --out bild.png [--spalten 2]
        --ansicht w=a.png,b.png b=c.png d=e.png [raum=8x12x4] [kamera=0,0.5,0] [feld=2] [titel=TEXT]
        [wandfeld=pfad,wand,u0,u1;...] [bodenfeld=pfad,x0,t0,x1,t1;...]
        [wandakzent=pfad,wand,u[,z];...] [bodenakzent=pfad,x,tiefe;...]
        [flecken=A|B|AB] [staerke=1|2] [toenung=0|punkt|fuge] [lauf=wand,u,laenge,breite;...] [fackel=wand,u,z;...]
        [--ansicht ...]

Je --ansicht ein Raum (Breite x Tiefe x Hoehe in Metern), 854 x 480, Blickwinkel 70 Grad senkrecht, Augenhoehe 1,6 m.
w/b/d nennen die Texturen fuer Wand, Boden, Decke: eine Textur belegt die ganze Flaeche (so teilt das Spiel die
Varianten je Raum zu), mehrere wechseln in Feldern von 'feld' Metern (nur zum Vergleichen). kamera = x, Tiefe,
Drehung in Grad. Waende: 0 links, 1 hinten, 2 rechts, 3 vorn; u = Meter vom Wandanfang, im Raum stehend nach rechts.
wandfeld/bodenfeld legen eine andere Sorte auf einen Bereich (zweiter Raum, Pilaster, Schwelle), die Akzente ein
einzelnes Stueck darueber: 64 Pixel = 1 m, ein 128 x 128 grosses belegt also 2 x 2 m (u/x und z/tiefe nennen die
linke untere Ecke, auf ganze Meter abgerundet). flecken/lauf/fackel: die zweite Schicht aus fleckenschicht.py
(Fackeln sind Platzhalter).

Nachgebildet nach assets/shaders/level.fs und LookSettings: Texel ungefiltert, Helligkeit je Flaechenrichtung,
Laternenlicht, Nebel und 15-Bit-Farbe mit 4x4-Punktmuster. Es fehlen Figuren, Effekte und Anzeigen.
"""
import argparse
import math
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import fleckenschicht  # noqa: E402
import kachelblatt  # noqa: E402

BREITE, HOEHE, FOV, AUGE = 854, 480, 70.0, 1.6
NEBEL_AB, NEBEL_BIS, LATERNE_MIN = 3.25, 18.2, 0.35
NEBEL = np.array([16, 11, 20]) / 255
BODEN_HELL, DECKE_HELL = 0.9, 0.55
WAND_HELL = (1.0, 0.82, 0.62, 0.72)                              # links, hinten, rechts, vorn
BAYER = np.array([0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5]).reshape(4, 4)


def strahlen(kamera, raum):
    """Je Pixel (Zeile 0 = oben): Trefferpunkt, Flaechenart (0 Wand, 1 Boden, 2 Decke), Wandnummer, Abstand."""
    breite, tiefe, hoch = raum
    kx, ky, dreh = kamera
    brenn = HOEHE / 2 / math.tan(math.radians(FOV / 2))
    i, j = np.meshgrid(np.arange(BREITE) + 0.5, np.arange(HOEHE) + 0.5)
    rechts, oben = ((i - BREITE / 2) / brenn).ravel(), ((HOEHE / 2 - j) / brenn).ravel()
    s, c = math.sin(math.radians(dreh)), math.cos(math.radians(dreh))
    r = np.stack([-s + c * rechts, c + s * rechts, oben], axis=1)
    start = np.array([kx, ky, AUGE])
    with np.errstate(divide="ignore", invalid="ignore"):
        t = np.stack([(ebene - start[a]) / r[:, a] for a, ebene in
                      ((0, -breite / 2), (1, tiefe), (0, breite / 2), (1, 0.0), (2, 0.0), (2, hoch))], axis=1)
    t = np.where(t > 1e-6, t, np.inf)
    welche = t.argmin(axis=1)
    tt = t[np.arange(len(welche)), welche]
    p = start + r * tt[:, None]
    for nr, (a, ebene) in enumerate(((0, -breite / 2), (1, tiefe), (0, breite / 2), (1, 0.0), (2, 0.0), (2, hoch))):
        p[welche == nr, a] = ebene
    art = np.where(welche < 4, 0, welche - 3)
    return p, art, np.where(welche < 4, welche, 0), tt * np.linalg.norm(r, axis=1)


def lade(pfad, speicher):
    if pfad not in speicher:
        speicher[pfad] = kachelblatt.lesen(pfad).astype(int)
    return speicher[pfad]


def texel(pfad, u, v, speicher, dichte=None):
    """Ungefilterter Texel an (u, v) in Metern, v nach oben. Ohne dichte wiederholt sich die Textur je Meter,
    mit dichte (Pixel je Meter) so oft, wie ihre Groesse es ergibt."""
    a = lade(pfad, speicher)
    h, w = a.shape[:2]
    return a[h - 1 - np.floor(v * (dichte or h)).astype(int) % h, np.floor(u * (dichte or w)).astype(int) % w]


def liste(a, schluessel):
    return [e.split(",") for e in filter(None, a.get(schluessel, "").split(";"))]


def albedo(a, p, art, nr, raum):
    """Texturfarbe je Pixel samt Feldern und Akzenten."""
    breite, tiefe, _ = raum
    x, y, z = p[:, 0], p[:, 1], p[:, 2]
    feld = float(a.get("feld", 2))
    wand, boden, decke = (a[k].split(",") for k in ("w", "b", "d"))
    welt_u = np.select([nr == 0, nr == 1, nr == 2], [y, x, -y], -x)           # Kachelraster laengs der Wand
    anfang = (0.0, -breite / 2, -tiefe, -breite / 2)                          # Weltkoordinate am Wandanfang
    u = np.where(art == 0, welt_u, np.where(art == 2, -x, x))
    v = np.where(art == 0, z, y)
    aus = np.zeros((len(x), 3), int)
    speicher = {}

    def male(maske, pfad, links=0.0, unten=0.0, dichte=None):
        if maske.any():
            aus[maske] = texel(pfad, u[maske] - links, v[maske] - unten, speicher, dichte)

    def masse(pfad):
        h, w = lade(pfad, speicher).shape[:2]
        return w / 64, h / 64

    fx, fy, fu = (np.floor(w / feld + 1e-6).astype(int) for w in (x, y, welt_u))
    for k, pfad in enumerate(wand):
        male((art == 0) & ((fu + nr) % len(wand) == k), pfad)
    for k, pfad in enumerate(boden):
        male((art == 1) & ((fx + 2 * fy) % len(boden) == k), pfad)
    for k, pfad in enumerate(decke):
        male((art == 2) & ((fx + fy) % len(decke) == k), pfad)
    for pfad, w, u0, u1 in liste(a, "wandfeld"):
        w = int(w)
        s = anfang[w]
        male((art == 0) & (nr == w) & (welt_u >= s + float(u0) - 1e-6) & (welt_u < s + float(u1) - 1e-6), pfad)
    for pfad, x0, t0, x1, t1 in liste(a, "bodenfeld"):
        male((art == 1) & (x >= float(x0)) & (x < float(x1)) & (y >= float(t0)) & (y < float(t1)), pfad)
    for pfad, w, um, *hoehe in liste(a, "wandakzent"):
        w = int(w)
        links = math.floor(anfang[w] + float(um) + 1e-6)
        z0 = float(hoehe[0]) if hoehe else 0.0
        br, ho = masse(pfad)
        male((art == 0) & (nr == w) & (welt_u >= links) & (welt_u < links + br) & (z >= z0) & (z < z0 + ho), pfad,
             links, z0, 64)
    for pfad, xa, ya in liste(a, "bodenakzent"):
        xa, ya = math.floor(float(xa)), math.floor(float(ya))
        br, ho = masse(pfad)
        male((art == 1) & (x >= xa) & (x < xa + br) & (y >= ya) & (y < ya + ho), pfad, xa, ya, 64)
    return aus


def fackeln(farbe, p, art, nr, raum, stellen):
    """Platzhalter: dunkler Halter und eine Flamme in Messing. Liefert die Maske der selbst leuchtenden Pixel."""
    breite, tiefe, _ = raum
    x, y, z = p[:, 0], p[:, 1], p[:, 2]
    laengs = np.select([nr == 0, nr == 1, nr == 2], [y, x + breite / 2, tiefe - y], breite / 2 - x)
    leuchtet = np.zeros(len(x), bool)
    for w, u, fz in stellen:
        hier = (art == 0) & (nr == w)
        halter = hier & (np.abs(laengs - u) < 0.05) & (z > fz - 0.42) & (z < fz - 0.08)
        farbe[halter] = fleckenschicht.STEIN[2]
        d = np.abs(laengs - u) / 0.09 + np.abs(z - fz + 0.02) / (0.12 + 0.06 * (z > fz))
        for grenze, stufe in ((1.0, 5), (0.55, 7)):
            flamme = hier & (d < grenze)
            farbe[flamme] = fleckenschicht.REIHEN["Messing/Gold"][stufe]
            leuchtet |= flamme
    return leuchtet


def rendern(a):
    raum = tuple(float(v) for v in a.get("raum", "8x12x4").split("x"))
    p, art, nr, abstand = strahlen(tuple(float(v) for v in a.get("kamera", "0,0.5,0").split(",")), raum)
    farbe = albedo(a, p, art, nr, raum)
    stellen = [(int(w), float(u), float(z)) for w, u, z in liste(a, "fackel")]
    if a.get("flecken"):
        laeufe = [(int(w), float(u), float(l), float(b)) for w, u, l, b in liste(a, "lauf")]
        farbe = fleckenschicht.anwenden(farbe, p, art, nr, raum, a["flecken"], a.get("toenung", "0"), laeufe,
                                        stellen if "B" in a["flecken"] else (), int(a.get("staerke", 1)))
    leuchtet = fackeln(farbe, p, art, nr, raum, stellen)
    hell = np.where(art == 0, np.array(WAND_HELL)[nr], np.where(art == 1, BODEN_HELL, DECKE_HELL))
    laterne = 1.0 - (1.0 - LATERNE_MIN) * np.clip(abstand / NEBEL_BIS, 0.0, 1.0)
    n = np.clip((abstand - NEBEL_AB) / (NEBEL_BIS - NEBEL_AB), 0.0, 1.0)
    nebel = (n * n * (3 - 2 * n))[:, None]
    licht = np.where(leuchtet, 1.0, laterne * hell)
    px = (farbe / 255 * licht[:, None]) * (1 - nebel) + NEBEL * nebel
    px = px.astype(np.float32).reshape(HOEHE, BREITE, 3)[::-1]          # Zeile 0 = unten, wie gl_FragCoord
    schwelle = (np.tile(BAYER, (HOEHE // 4, BREITE // 4 + 1))[:, :BREITE] + 0.5) / 16.0
    stufe = np.clip(np.floor(np.clip(px, 0, 1) * 31.0 + schwelle[:, :, None]), 0, 31)
    fertig = np.floor(stufe / 31.0 * 255 + 0.5).astype(np.uint8)[::-1].copy()
    titel = "KEIN SPIELBILD - NACHBAU"
    if a.get("titel"):
        titel += " - " + a["titel"].replace("_", " ").upper()
    kachelblatt.schreibe_text(fertig, 8, HOEHE - 18, titel, sc=1)
    return fertig


def main(argv):
    ap = argparse.ArgumentParser()
    ap.add_argument("--out", required=True)
    ap.add_argument("--spalten", type=int, default=2)
    ap.add_argument("--ansicht", action="append", nargs="+", required=True)
    args = ap.parse_args(argv)
    bilder = [rendern(dict(t.split("=", 1) for t in teile)) for teile in args.ansicht]
    spalten = min(args.spalten, len(bilder))
    zeilen = (len(bilder) + spalten - 1) // spalten
    blatt = np.zeros((zeilen * (HOEHE + 4) - 4, spalten * (BREITE + 4) - 4, 3), np.uint8)
    for i, b in enumerate(bilder):
        y, x = (i // spalten) * (HOEHE + 4), (i % spalten) * (BREITE + 4)
        blatt[y:y + HOEHE, x:x + BREITE] = b
    kachelblatt.schreiben(args.out, blatt)
    print("Bild:", args.out)


if __name__ == "__main__":
    main(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else sys.argv[1:])
