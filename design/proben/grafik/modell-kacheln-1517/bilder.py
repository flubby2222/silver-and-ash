"""Bilder zu den Kacheln aus #1517 (Nachbau des Spielbilds, siehe tools/models/raumbild.py; kein Spielstart).

Aufruf (Blenders Python, weil es numpy mitbringt):
  "D:/Program Files/Blender Foundation/Blender 5.3/5.3/python/bin/python.exe" design/proben/grafik/modell-kacheln-1517/bilder.py [was,...]
was: stuecke, abnahme, vergleich, bestand, kneif, schattierung (Vorgabe: alle), dazu naht (Randpruefung, nur Ausgabe). Ausgabe in ansichten/.
"""
import json
import math
import os
import sys

import numpy as np

HIER = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HIER, "..", "..", "..", ".."))
sys.path.insert(0, os.path.join(ROOT, "tools", "models"))
sys.path.insert(0, os.path.join(ROOT, "tools", "textures"))
sys.dont_write_bytecode = True

import kachelblatt as KBL  # noqa: E402  (Beschriftung)
import raumbild as R  # noqa: E402

MODELL = os.path.join(HIER, "modell")
ZIEL = os.path.join(HIER, "ansichten")
BESTAND = os.path.join(ROOT, "assets", "models")
NEU = os.path.join(ROOT, "design", "proben", "grafik", "texturen-paket2-1400", "texturen")
SPIEL = os.path.join(ROOT, "assets", "textures")
with open(os.path.join(MODELL, "kennzahlen.json"), encoding="utf-8") as f:
    ZAHL = {z["name"]: z for z in json.load(f)}

WAENDE = ("grabfaecher", "schaedelreihe", "wandgrab", "einsturz", "wasserspeier")
BOEDEN = ("abfluss", "ablaufrinne", "grabplatte")
TITEL = {"grabfaecher": "GRABFAECHER", "schaedelreihe": "SCHAEDELREIHE", "wandgrab": "WANDGRAB MIT FIGUR",
         "einsturz": "EINGESTUERZTE STELLE", "wasserspeier": "WASSERSPEIER", "abfluss": "RUNDER ABFLUSS",
         "ablaufrinne": "ABLAUFRINNE MIT GITTER", "grabplatte": "VERSCHOBENE GRABPLATTE"}


def texturen(wand, boden="g", decke="g"):
    w = os.path.join(SPIEL, "catacomb_wall.png") if wand == "a" else os.path.join(NEU, "catacomb_wall_%s.png" % wand)
    if boden == "a":
        return {"wand": w, "boden": os.path.join(SPIEL, "catacomb_floor.png"),
                "decke": os.path.join(SPIEL, "catacomb_ceiling.png")}
    return {"wand": w, "boden": os.path.join(NEU, "catacomb_floor_%s.png" % boden),
            "decke": os.path.join(NEU, "catacomb_ceiling_%s.png" % decke)}


def raum(s, i0, j0, nx, nz, hoehe, tex):
    for i in range(i0, i0 + nx):
        for j in range(j0, j0 + nz):
            s.zelle(i, j, hoehe=hoehe, **tex)


GIER = {"nord": 0.0, "sued": 180.0, "west": 90.0, "ost": -90.0}


def wandmitte(i, j, seite):
    return {"nord": (i * 2 + 1, 0.0, j * 2.0), "sued": (i * 2 + 1, 0.0, (j + 1) * 2.0),
            "west": (i * 2.0, 0.0, j * 2 + 1), "ost": ((i + 1) * 2.0, 0.0, j * 2 + 1)}[seite]


def an_wand(s, name, wand, i, j, seite, ohne_loch=False, nur_vorn=False):
    """Wandkachel an die Wandflaeche 'seite' der Zelle (i, j)."""
    datei = "%s_%s" % (name, wand)
    z = ZAHL[datei]
    pos = np.array(wandmitte(i, j, seite))
    gier = GIER[seite]
    anker = s.modell(os.path.join(MODELL, datei + ".glb"), tuple(pos), gier, nur_vorn=nur_vorn)
    a = z["ausschnitt"]
    r = R.dreh(gier)
    p = r @ np.array((a["a0"], a["b0"], 0.0)) + pos
    q = r @ np.array((a["a1"], a["b1"], 0.0)) + pos
    if not ohne_loch:
        s.loch_wand(*p, *q)
    return anker


def am_boden(s, name, x, z, gier=0.0):
    a = ZAHL[name]["ausschnitt"]
    r = R.dreh(gier)
    s.modell(os.path.join(MODELL, name + ".glb"), (x, 0.0, z), gier)
    p = r @ np.array((a["a0"], 0.0, -a["b0"])) + (x, 0, z)
    q = r @ np.array((a["a1"], 0.0, -a["b1"])) + (x, 0, z)
    s.loch_boden(p[0], p[2], q[0], q[2])


def aus_datei(s, pfad, i, j, seite, ab=0.0):
    pos = np.array(wandmitte(i, j, seite)) + R.dreh(GIER[seite]) @ np.array((0.0, 0.0, ab))
    s.modell(pfad, tuple(pos), GIER[seite])


def rissig(s, i, j, seite, wand="a"):
    """Rissige Geheimwand wie im Spiel: Platte vor der Wand, Broesel davor (Modellmitte 1 m hinter der Flaeche)."""
    aus_datei(s, os.path.join(BESTAND, "cracked_wall_%s.glb" % wand), i, j, seite, ab=-1.0)


def marke(bild, text, x=8, y=8):
    for dx, dy in ((2, 0), (0, 2), (2, 2)):
        KBL.schreibe_text(bild, x + dx, y + dy, text, farbe=(12, 8, 14))
    KBL.schreibe_text(bild, x, y, text, farbe=(236, 224, 206))
    return bild


def trenner(bild):
    bild[:2], bild[-2:], bild[:, :2], bild[:, -2:] = 4, 4, 4, 4
    return bild


# ====================================================================================================== Einzelblaetter
def allein(datei, az, el, breite=427, hoehe=427):
    """Modell ohne Level, neutral beleuchtet (nur gebackene Schattierung und Flaechenhelligkeit)."""
    z = ZAHL[datei]
    s = R.Szene()
    s.modell(os.path.join(MODELL, datei + ".glb"))
    lo, hi = np.array(z["min"]), np.array(z["max"])
    mitte = (lo + hi) / 2
    radius = np.linalg.norm(hi - lo) / 2
    d = radius / math.sin(math.radians(18.0)) * 0.92
    a, e = math.radians(az), math.radians(el)
    auge = mitte + d * np.array((math.sin(a) * math.cos(e), math.sin(e), math.cos(a) * math.cos(e)))
    return s.bild(auge, mitte, breite=breite, hoehe=hoehe, fov=40.0, licht=False, hintergrund=(104, 112, 108))


def pruefraum(name, wand):
    s = R.Szene()
    raum(s, 0, 0, 5, 6, 6.0, texturen(wand))
    if name in WAENDE:
        an_wand(s, name, wand, 1, 0, "nord")
    else:
        am_boden(s, name, 3.0, 2.0)
    return s


def drei_neun(name, wand):
    s = pruefraum(name, wand)
    if name in WAENDE:
        h = {"schaedelreihe": 1.35, "wasserspeier": 1.7}.get(name, 1.1)
        n = s.bild((3.9, 1.6, 3.0), (3.0, h, 0.0))
        f = s.bild((4.8, 1.6, 9.0), (3.0, 1.5, 0.0))
    else:
        n = s.bild((3.7, 1.6, 4.7), (3.0, 0.0, 2.0))
        f = s.bild((4.2, 1.6, 10.9), (3.0, 0.5, 2.0))
    return n, f


def stuecke(namen=WAENDE + BOEDEN):
    for name in namen:
        wand = name in WAENDE
        datei = name + "_f" if wand else name
        n, f = drei_neun(name, "f")
        tris = ZAHL[datei]["dreiecke"]
        marke(n, "%s  3 M  854X480  %d DREIECKE  NACHBAU" % (TITEL[name], tris))
        marke(f, "9 M  854X480  NACHBAU")
        el = (8, 10, 10, 30) if wand else (55, 20, 20, 55)
        az = (0, 90, 180, 35) if wand else (0, 90, 180, 40)
        unten = [trenner(marke(allein(datei, a, e), t))
                 for a, e, t in zip(az, el, ("VORN", "SEITE", "HINTEN", "SCHRAEG OBEN"))]
        oben = np.concatenate([trenner(n), trenner(f)], 1)
        leiste = np.concatenate(unten, 1)
        leiste = np.pad(leiste, ((0, 0), (0, oben.shape[1] - leiste.shape[1]), (0, 0)))
        R.speichern(os.path.join(ZIEL, "%s.png" % name), np.concatenate([oben, leiste], 0))
        print("BLATT", name)


# ====================================================================================================== Abnahmebild
def gang():
    s = R.Szene()
    tex = texturen("e", "i", "h")
    raum(s, 0, 0, 1, 7, 3.5, tex)
    an_wand(s, "einsturz", "e", 0, 3, "west")
    an_wand(s, "wasserspeier", "e", 0, 3, "ost")
    an_wand(s, "schaedelreihe", "e", 0, 2, "west")
    am_boden(s, "ablaufrinne", 1.0, 8.6)
    return s


def saal():
    s = R.Szene()
    tex = texturen("f", "g", "g")
    raum(s, 0, 0, 5, 5, 6.0, tex)
    an_wand(s, "grabfaecher", "f", 0, 0, "nord")
    an_wand(s, "grabfaecher", "f", 1, 0, "nord")
    an_wand(s, "wandgrab", "f", 2, 0, "nord")
    an_wand(s, "schaedelreihe", "f", 3, 0, "nord")
    an_wand(s, "schaedelreihe", "f", 4, 0, "nord")
    an_wand(s, "grabfaecher", "f", 0, 1, "west")
    an_wand(s, "grabfaecher", "f", 0, 2, "west")
    am_boden(s, "grabplatte", 5.0, 2.4)
    am_boden(s, "abfluss", 3.4, 4.6)
    return s


def abnahme():
    s, g = saal(), gang()
    a = s.bild((7.4, 1.6, 7.6), (3.8, 0.8, 0.6))
    b = s.bild((5.6, 1.6, 4.6), (1.4, 0.55, 1.2))
    c = g.bild((0.35, 1.6, 10.4), (1.6, 1.35, 5.4))
    d = g.bild((1.7, 1.6, 10.6), (0.2, 0.75, 6.0))
    marke(a, "RAUM 10 X 10 M, WAND F, BODEN G  (NACHBAU)")
    marke(b, "RAUM, SCHRAEG AN DER WAND")
    marke(c, "GANG 2 M, WAND E, BODEN I: SPEIER, RINNE")
    marke(d, "GANG: EINSTURZ, SCHAEDEL, RINNE")
    R.speichern(os.path.join(ZIEL, "abnahme.png"),
                np.concatenate([np.concatenate([trenner(a), trenner(b)], 1),
                                np.concatenate([trenner(c), trenner(d)], 1)], 0))
    print("BLATT abnahme")


# ====================================================================================================== Vergleiche
def vergleich():
    """Eingestuerzte Stelle neben rissiger Geheimwand, 4 m und 9 m; dazu der Gang."""
    bilder = []
    for wand, riss in (("a", "a"),):
        s = R.Szene()
        raum(s, 0, 0, 5, 6, 6.0, texturen(wand, "a"))
        an_wand(s, "einsturz", wand, 1, 0, "nord")
        rissig(s, 3, 0, "nord", riss)
        n = s.bild((5.0, 1.6, 4.0), (5.0, 1.15, 0.0))
        f = s.bild((5.0, 1.6, 9.0), (5.0, 1.4, 0.0))
        marke(n, "4 M   LINKS: EINGESTUERZT (NEU)   RECHTS: RISSIGE WAND (SPIEL)")
        marke(f, "9 M   NACHBAU, WAND A WIE IM SPIEL")
        bilder.append(np.concatenate([trenner(n), trenner(f)], 1))
    g = R.Szene()
    raum(g, 0, 0, 1, 7, 3.5, texturen("a", "a"))
    an_wand(g, "einsturz", "a", 0, 1, "west")
    rissig(g, 0, 1, "ost")
    n = g.bild((1.0, 1.6, 6.5), (1.0, 1.05, 3.0))
    f = g.bild((1.0, 1.6, 11.5), (1.0, 1.2, 3.0))
    marke(n, "GANG, CA. 4 M: LINKS EINGESTUERZT, RECHTS RISSIG")
    marke(f, "GANG, CA. 9 M")
    bilder.append(np.concatenate([trenner(n), trenner(f)], 1))
    R.speichern(os.path.join(ZIEL, "vergleich-geheimwand.png"), np.concatenate(bilder, 0))
    print("BLATT vergleich-geheimwand")


def bestand():
    """Neue Stuecke im selben Massstab neben Modellen aus dem Spiel (Wand a, ein Raum, eine Kamera)."""
    s = R.Szene()
    raum(s, 0, 0, 7, 4, 6.0, texturen("a", "a"))
    deep = os.path.join(BESTAND, "wall_niche_deep_a.glb")
    aus_datei(s, deep, 0, 0, "nord")
    s.loch_wand(0.0, 0.0, 0.0, 2.0, 3.0, 0.0)
    an_wand(s, "grabfaecher", "a", 1, 0, "nord")
    an_wand(s, "wandgrab", "a", 2, 0, "nord")
    aus_datei(s, os.path.join(BESTAND, "wall_niche_room_a.glb"), 3, 0, "nord")
    an_wand(s, "schaedelreihe", "a", 4, 0, "nord")
    an_wand(s, "wasserspeier", "a", 5, 0, "nord")
    aus_datei(s, os.path.join(BESTAND, "wall_pillar_room_a.glb"), 6, 0, "nord")
    links = s.bild((3.9, 1.6, 4.3), (3.9, 1.3, 0.0))
    rechts = s.bild((9.9, 1.6, 4.3), (9.9, 1.3, 0.0))
    marke(links, "SPIEL: TIEFE NISCHE | NEU: GRABFAECHER, WANDGRAB")
    marke(rechts, "SPIEL: RELIEFNISCHE, PFEILER | NEU: SCHAEDEL, SPEIER")
    R.speichern(os.path.join(ZIEL, "vergleich-bestand.png"), np.concatenate([trenner(links), trenner(rechts)], 1))
    print("BLATT vergleich-bestand")


def schattierung():
    """Ohne und mit gebackener Schattierung (Regel 33). Vorher: kacheln.py -- --wand f --schatten 0."""
    global MODELL
    mit, ohne = MODELL, os.path.join(ROOT, "tmp", "ohne")
    zeilen = []
    for gruppe in (("grabfaecher", "wandgrab", "einsturz", "wasserspeier"),
                   ("schaedelreihe", "abfluss", "ablaufrinne", "grabplatte")):
        for ordner, wort in ((ohne, "OHNE"), (mit, "MIT")):
            MODELL = ordner
            zeile = []
            for name in gruppe:
                datei = name + "_f" if name in WAENDE else name
                zeile.append(trenner(marke(allein(datei, 25, 12 if name in WAENDE else 50), wort + " SCHATTIERUNG")))
            zeilen.append(np.concatenate(zeile, 1))
    MODELL = mit
    R.speichern(os.path.join(ZIEL, "schattierung.png"), np.concatenate(zeilen, 0))
    print("BLATT schattierung")


def naht():
    """Randpruefung: Entlang der linken, rechten und oberen Kante des Ausschnitts (2 Bildpunkte breit) muss die
    Vorderflaeche der Kachel Bildpunkt fuer Bildpunkt wie die glatte Wand aussehen. Geprueft werden nur die Punkte,
    die die Vorderflaeche selbst zeichnet (Rahmen und Simse am Rand sind gewollt). Drei Blicke mit Laterne,
    je Wandsorte."""
    blicke = (((3.0, 1.6, 2.6), (3.0, 1.2, 0.0)), ((5.6, 1.6, 1.2), (3.0, 1.2, 0.0)), ((0.4, 1.6, 4.5), (3.0, 1.0, 0.0)))
    bunt = (255, 0, 255)
    gesamt = geprueft = 0
    for name in WAENDE:
        for wand in ("a", "e", "f"):
            a = ZAHL["%s_%s" % (name, wand)]["ausschnitt"]
            vorn, loch, glatt = R.Szene(), R.Szene(), R.Szene()
            for s in (vorn, loch, glatt):
                raum(s, 0, 0, 5, 6, 6.0, texturen(wand))
            an_wand(vorn, name, wand, 1, 0, "nord", nur_vorn=True)
            an_wand(loch, name, wand, 1, 0, "nord")
            loch.modelle = []
            anders = punkte = 0
            for auge, ziel in blicke:
                mit = vorn.bild(auge, ziel, hintergrund=bunt)
                leer = loch.bild(auge, ziel, hintergrund=bunt)
                ohne = glatt.bild(auge, ziel)
                f = np.array(ziel, float) - np.array(auge, float)
                f /= np.linalg.norm(f)
                rechts = np.cross(f, (0.0, 1.0, 0.0))
                rechts /= np.linalg.norm(rechts)
                m = np.stack([rechts, np.cross(rechts, f), f])
                brenn = R.HOEHE / 2 / math.tan(math.radians(R.FOV / 2))
                maske = np.zeros((R.HOEHE, R.BREITE), bool)
                x0, x1, y0, y1 = 3.0 + a["a0"], 3.0 + a["a1"], max(a["b0"], 0.03), a["b1"]
                for p, q in (((x0, y0), (x0, y1)), ((x1, y0), (x1, y1)), ((x0, y1), (x1, y1))):
                    for t in np.linspace(0, 1, 900):
                        v = m @ (np.array((p[0] + (q[0] - p[0]) * t, p[1] + (q[1] - p[1]) * t, 0.0)) - auge)
                        if v[2] < 0.1:
                            continue
                        px = int(R.BREITE / 2 + v[0] / v[2] * brenn)
                        py = int(R.HOEHE / 2 - v[1] / v[2] * brenn)
                        if 1 <= px < R.BREITE - 1 and 1 <= py < R.HOEHE - 1:
                            maske[py - 1:py + 1, px - 1:px + 1] = True
                maske &= (mit != leer).any(2)                      # nur, was die Vorderflaeche der Kachel zeichnet
                punkte += int(maske.sum())
                anders += int((mit[maske] != ohne[maske]).any(1).sum())
            gesamt += anders
            geprueft += punkte
            print("NAHT %-16s Wand %s: %5d Randpunkte der Vorderflaeche, %d abweichend" % (name, wand, punkte, anders))
    print("NAHT gesamt: %d geprueft, %d abweichend" % (geprueft, gesamt))


def kneif():
    """Alle Stuecke aus 3 m, auf ein Achtel verkleinert (und wieder vergroessert): bleibt die Form lesbar?"""
    felder = []
    for name in WAENDE + BOEDEN:
        n, _ = drei_neun(name, "f")
        klein = R.kneifen(n, 8)[:480, 104:752]
        klein = np.pad(klein, ((0, 0), (0, 648 - klein.shape[1]), (0, 0)))
        felder.append(trenner(marke(klein[::2, ::2].copy(), TITEL[name])))
    zeilen = [np.concatenate(felder[i:i + 4], 1) for i in (0, 4)]
    R.speichern(os.path.join(ZIEL, "kneiftest.png"), np.concatenate(zeilen, 0))
    print("BLATT kneiftest")


if __name__ == "__main__":
    os.makedirs(ZIEL, exist_ok=True)
    was = sys.argv[1].split(",") if len(sys.argv) > 1 else ["stuecke", "abnahme", "vergleich", "bestand", "kneif", "schattierung"]
    for w in was:
        {"stuecke": stuecke, "abnahme": abnahme, "vergleich": vergleich, "bestand": bestand, "kneif": kneif, "schattierung": schattierung,
         "naht": naht}[w]()
