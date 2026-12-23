"""Beurteilungsbilder zu den zerbrochenen Props (#1418). Kein Spielbild: Blender-Nachbau (Werkzeuge aus
props-paket1-1399/bilder.py).

Aufruf: blender --background --python bilder_zerbrochen.py [-- --nur uebersicht,abnahme,...]     Ziel: blaetter/
Braucht modell/ hier (zerbrochen.py) und ../props-paket1-1399/modell. TEMP/TMP auf einen freien Ordner setzen.
Blaetter: uebersicht, abnahme (heil und zerbrochen im Raum, 854 x 480), paare_2m, paare_10m, kneif, ansicht_<stueck>,
texturen, bestand.
"""
import math
import os
import sys
import tempfile

import numpy as np

HIER = os.path.dirname(os.path.abspath(__file__))
HEIL = os.path.abspath(os.path.join(HIER, "..", "props-paket1-1399"))
sys.dont_write_bytecode = True
sys.path.insert(0, HEIL)
sys.path.insert(1, HIER)
import bilder as B  # noqa: E402  (aus props-paket1-1399)
import psx  # noqa: E402
import zerbrochen as Z  # noqa: E402

B.ZIEL = os.path.join(HIER, "blaetter")
B.TMP = os.path.join(tempfile.gettempdir(), "props1418")
MODELL = os.path.join(HIER, "modell")
MODELL_HEIL = os.path.join(HEIL, "modell")
FLACH = os.path.join(B.TMP, "flach")
NAMEN = B.NAMEN
TITEL_STAND = "Blender-Nachbau, kein Spielbild"


def heil(name, x=0.0, z=0.0, gier=0.0):
    return B.laden(os.path.join(MODELL_HEIL, name + ".glb"), x, z, gier)


def kaputt(name, x=0.0, z=0.0, gier=0.0, ordner=MODELL):
    return B.laden(os.path.join(ordner, name + "_zerbrochen.glb"), x, z, gier)


def masse(netze):
    """(breite, hoehe, tiefe) der geladenen Netze in Spiel-Metern."""
    p = [o.matrix_world @ v.co for o in netze for v in o.data.vertices]
    l = [max(q[i] for q in p) - min(q[i] for q in p) for i in range(3)]
    return (l[0], l[2], l[1])


def heil_masse(name):
    B.szene()
    return masse(heil(name))


def blick(lader, hm, az, hoch, groesse=(330, 260), fov=30, weit=1.1):
    """Kamera auf das heile Mass abgestimmt, damit heil und zerbrochen im selben Massstab stehen."""
    w, h, t = hm
    r = 0.5 * math.sqrt(w * w + h * h + t * t)
    d = r / math.sin(math.radians(fov / 2)) * weit
    a, e = math.radians(az), math.radians(hoch)
    mitte = (0.0, h * 0.42, 0.0)
    B.szene()
    lader()
    ort = (math.sin(a) * math.cos(e) * d, mitte[1] + math.sin(e) * d, math.cos(a) * math.cos(e) * d)
    return B.aufnahme(ort, mitte, fov, groesse, "hell")


def uebersicht():
    zeilen, zeile = [], []
    for name in Z.STUECKE:
        hm = heil_masse(name)
        a = B.titel(blick(lambda: heil(name), hm, 32, 30), "%s heil" % NAMEN[name])
        b = B.titel(blick(lambda: kaputt(name), hm, 32, 30), "zerbrochen")
        zeile.append(np.concatenate([a, np.full((a.shape[0], 2, 3), 90.0), b], 1))
        if len(zeile) == 2:
            zeilen.append(zeile)
            zeile = []
    if zeile:
        zeilen.append(zeile)
    img = B.raster(zeilen, 12, (24, 24, 24))
    img = np.concatenate([np.full((34, img.shape[1], 3), 24.0), img], 0)          # Platz fuer die Ueberschrift
    B.speichern(B.titel(img, "#1418: je Paar links heil, rechts zerbrochen - gleiche Kamera, ohne Nebel", 19), "uebersicht")


def raum():
    B.szene((3.5, 4.5, -7.0, 3.25), ende=-3.25)


STELLEN = (("kistenstapel", -2.35, -2.3, 24), ("tisch", 0.15, -1.9, -6), ("stuhl", -1.0, -1.45, 40),
           ("fass", 1.9, -2.2, 12), ("urne", -1.55, -0.45, 0), ("kuerbis", -0.45, -0.3, 25), ("eimer", 1.3, -0.45, -30))


def raumbild(lader):
    raum()
    for name, x, z, gier in STELLEN:
        lader(name, x, z, gier)
    return B.aufnahme((0.0, 1.6, 1.9), (0.0, 0.45, -1.4), 70, (854, 480), "spiel")


def abnahme():
    a, b = raumbild(heil), raumbild(kaputt)
    B.speichern(b, "abnahme_spielaufloesung")
    gross = [np.repeat(np.repeat(i, 2, 0), 2, 1) for i in (a, b)]
    B.speichern(B.raster([[B.titel(gross[0], "heil, 854 x 480 (x2) - " + TITEL_STAND, 18)],
                          [B.titel(gross[1], "zerbrochen, gleiche Stellen und Kamera", 18)]]), "abnahme")


def spielpaar(name, dist, hm):
    h = hm[1]
    bilder = []
    for lader in (heil, kaputt):
        B.szene((3.0, 3.5, -12.0, 3.0), ende=-3.0)
        lader(name, 0.0, 0.0, 20.0)
        ziel = h * 0.45 if dist < 5 else 1.2
        bilder.append(B.aufnahme((0.0, 1.6, dist), (0.0, ziel, 0.0), 70, (854, 480), "spiel"))
    return bilder


def paare(dist, blattname):
    zeilen = []
    for name in Z.STUECKE:
        hm = heil_masse(name)
        a, b = spielpaar(name, dist, hm)
        if dist > 5:                                        # Ausschnitt um das Stueck, dreifach vergroessert
            a, b = [np.repeat(np.repeat(i[195:315, 337:517], 3, 0), 3, 1) for i in (a, b)]
        zeilen.append([B.titel(a, "%s heil, %d m - %s" % (NAMEN[name], dist, TITEL_STAND)),
                       B.titel(b, "zerbrochen")])
    B.speichern(B.raster(zeilen), blattname)


def kneif():
    """Kneif-Test (kurzauftrag.md): auf ein Achtel verkleinern und wieder vergroessern."""
    def klein(img, k=8):
        h, w = img.shape[0] // k * k, img.shape[1] // k * k
        k_ = img[:h, :w].reshape(h // k, k, w // k, k, 3).mean((1, 3))
        return np.repeat(np.repeat(k_, k, 0), k, 1)

    a, b = raumbild(heil), raumbild(kaputt)
    zeilen = [[B.titel(klein(a), "heil, 1/8"), B.titel(klein(b), "zerbrochen, 1/8")]]
    for name in Z.STUECKE:
        hm = heil_masse(name)
        x, y = spielpaar(name, 2.0, hm)
        zeilen.append([B.titel(klein(x[110:450, 190:664]), "%s heil, 2 m, 1/8" % NAMEN[name]),
                       B.titel(klein(y[110:450, 190:664]), "zerbrochen")])
    B.speichern(B.raster(zeilen), "kneif")


def ansichten(name):
    hm = heil_masse(name)
    g = (330, 280)
    oben = [B.titel(blick(lambda: kaputt(name), hm, az, hoch, g), t)
            for az, hoch, t in ((0, 16, "%s zerbrochen: vorn" % NAMEN[name]), (90, 16, "Seite"), (180, 16, "hinten"),
                                (35, 38, "schraeg oben"))]
    unten = [B.titel(blick(lambda: kaputt(name, ordner=FLACH), hm, 35, 30, g), "ohne gebackene Schattierung"),
             B.titel(blick(lambda: kaputt(name), hm, 35, 30, g), "mit Schattierung"),
             B.titel(blick(lambda: kaputt(name), hm, 0, 89, g), "von oben (Zone)"),
             B.titel(blick(lambda: heil(name), hm, 0, 89, g), "heil von oben")]
    B.speichern(B.raster([oben, unten]), "ansicht_" + name)


def texturen():
    teile = {}
    for name in Z.STUECKE:
        a = psx.load_png(os.path.join(MODELL, name + "_zerbrochen.png"))[::-1]
        a = np.repeat(np.repeat(a, 3, 0), 3, 1)
        a = np.concatenate([np.full((24, a.shape[1], 3), 24.0), a], 0)
        B.text(a, "%s  %d x %d (x3)" % (NAMEN[name], a.shape[1] // 3, (a.shape[0] - 24) // 3), 2, 0, 15)
        teile[name] = a
    d = teile
    B.speichern(B.raster([[d["fass"], d["tisch"]], [d["kistenstapel"], d["kuerbis"], d["stuhl"]],
                          [d["eimer"], d["urne"]]], 10, (24, 24, 24)), "texturen")


def bestand():
    """Neue Stuecke neben Modellen aus dem Spiel: gleiche Kamera, gleiches Licht."""
    A = os.path.join(B.WURZEL, "assets", "models")

    def stellen():
        B.laden(os.path.join(A, "chest.glb"), -2.9, 0.0, 0.0, weich=False)
        kaputt("kistenstapel", -1.4, 0.0, 0.0)
        kaputt("fass", -0.1, 0.0, 0.0)
        kaputt("tisch", 1.35, -0.1, 0.0)
        kaputt("urne", 2.45, 0.2, 0.0)
        B.laden(os.path.join(A, "well_of_sirius_bereit.glb"), 3.8, -0.3, 0.0, weich=False)

    B.szene()
    stellen()
    hell = B.aufnahme((0.45, 2.3, 7.4), (0.45, 0.45, 0.0), 30, (1600, 560), "hell", grund=(46, 40, 52))
    hell = B.titel(hell, "Bestand: Truhe (links) und Brunnen (rechts) - dazwischen zerbrochen: Kisten, Fass, Tisch, Urne", 17)
    B.szene((4.5, 4.5, -8.0, 2.5), ende=-2.5)
    stellen()
    spiel = B.aufnahme((0.45, 1.6, 4.0), (0.45, 0.4, 0.0), 70, (854, 480), "spiel")
    B.speichern(B.raster([[hell], [B.titel(spiel, "dasselbe unter Spielbedingungen (4 m) - kein Spielbild")]]), "bestand")


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    nur = argv[argv.index("--nur") + 1].split(",") if "--nur" in argv else None
    os.makedirs(B.ZIEL, exist_ok=True)
    os.makedirs(B.TMP, exist_ok=True)
    psx.TMP = os.path.join(B.TMP, "passes")

    def dran(n):
        return nur is None or n in nur

    ans = [n for n in Z.STUECKE if nur is None or "ansichten" in nur or "ansicht_" + n in nur]
    if ans:
        for name in ans:                                          # Vergleichsstand ohne gebackene Schattierung
            B.szene()
            Z.bauen(name, FLACH, schattiert=False)
    if dran("uebersicht"):
        uebersicht()
    if dran("abnahme"):
        abnahme()
    if dran("paare_2m"):
        paare(2.0, "paare_2m")
    if dran("paare_10m"):
        paare(10.0, "paare_10m")
    if dran("kneif"):
        kneif()
    for name in ans:
        ansichten(name)
    if dran("texturen"):
        B.szene()
        texturen()
    if dran("bestand"):
        bestand()


if __name__ == "__main__":
    main()
