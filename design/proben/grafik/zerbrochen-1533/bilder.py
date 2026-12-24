"""Beurteilungsbilder zu #1533. Kein Spielbild: Blender-Nachbau (tools/models/probe_raum.py) mit Katakomben-Texturen,
Nebel und 15-Bit-Punktmuster, 854 x 480.

Aufruf: blender --background --python-exit-code 1 --python bilder.py [-- --nur uebersicht,paare,ansichten,raum,bestand]
        und fuer die Vergleiche: -- --nur runde2 --r1 ORDNER bzw. -- --nur runde3 --r2 ORDNER
Braucht modell/ (zerbrochen.py). Ziel: blaetter/. TEMP/TMP auf einen freien Ordner setzen.
"""
import math
import os
import shutil
import sys
import tempfile

import numpy as np

HIER = os.path.dirname(os.path.abspath(__file__))
PROBEN = os.path.dirname(HIER)
sys.path.insert(0, os.path.abspath(os.path.join(HIER, "..", "..", "..", "..", "tools", "models")))
sys.dont_write_bytecode = True
import probe_raum as R  # noqa: E402

BLATT = os.path.join(HIER, "blaetter")
NEU = os.path.join(HIER, "modell")
TMP = os.path.join(tempfile.gettempdir(), "z1533")
P2 = os.path.join(PROBEN, "props-paket2-1465", "runde2", "modell")
P3 = os.path.join(PROBEN, "props-paket3-1473", "runde2", "modell")
P4 = os.path.join(PROBEN, "props-paket4-1516", "modell")
ALT = os.path.join(PROBEN, "props-zerbrochen-1418")

# Stueck: (Titel, [(Spaltenname, Ordner, Datei)], Gier im Raum, Blickhoehe)
STUECKE = (
    ("Sarg (Teilung)", (("heil", NEU, "sarg"), ("zerbrochen", NEU, "sarg_zerbrochen")), 25, 0.2),
    ("Sargstapel", (("heil", P2, "sargstapel"), ("zerbrochen", NEU, "sargstapel_zerbrochen")), 12, 0.6),
    ("Strohbett", (("heil", P3, "strohbett"), ("zerbrochen", NEU, "strohbett_zerbrochen")), 15, 0.2),
    ("Teller mit Krug", (("heil", P3, "teller"), ("zerbrochen", NEU, "teller_zerbrochen")), 0, 0.15),
    ("Karren", (("heil", P4, "karren"), ("angeschlagen", NEU, "karren_angeschlagen"),
                ("zerbrochen", NEU, "karren_zerbrochen")), 38, 0.55),
    ("Regal", (("heil", P4, "regal"), ("angeschlagen", NEU, "regal_angeschlagen"),
               ("zerbrochen", NEU, "regal_zerbrochen")), 12, 1.0),
    ("Betbank", (("heil", P4, "betbank"), ("angeschlagen", NEU, "betbank_angeschlagen"),
                 ("zerbrochen", NEU, "betbank_zerbrochen")), 18, 0.5),
)
FOV = 62


def zimmer(netze):
    R.leer()
    R.raum(3.5, -3.0, 10.0, 3.5)
    for ordner, datei, x, z, gier in netze:
        R.laden(os.path.join(ordner, datei + ".glb"), x, z, gier)


def spiel(ordner, datei, gier, ziel_y, dist):
    zimmer([(ordner, datei, 0.0, 0.0, gier)])
    ziel = ziel_y if dist < 5 else max(ziel_y, 1.0)
    return R.aufnahme((0.0, 1.6, dist), (0.0, ziel, 0.0), FOV, (854, 480))


def ausschnitt(img, faktor=3):
    """Mitte eines Spielbilds, ganzzahlig vergroessert: so liest es sich auf 9 m."""
    h, w = img.shape[:2]
    bw, bh = 854 // faktor, 480 // faktor
    x0, y0 = (w - bw) // 2, int(h * 0.56) - bh // 2
    teil = img[y0:y0 + bh, x0:x0 + bw]
    return np.repeat(np.repeat(teil, faktor, 0), faktor, 1)


def paare():
    for titel, spalten, gier, ziel_y in STUECKE:
        kurz = spalten[0][2]
        nah, fern = [], []
        for name, ordner, datei in spalten:
            nah.append(R.titel(spiel(ordner, datei, gier, ziel_y, 2.3 if kurz not in ("sarg", "teller") else 2.0),
                               "%s %s, %s m" % (titel, name, "2" if kurz in ("sarg", "teller") else "2,3"), 17))
            fern.append(R.titel(ausschnitt(spiel(ordner, datei, gier, ziel_y, 9.0)), "%s, 9 m (Ausschnitt x3)" % name, 17))
        R.speichern(R.raster([nah, fern]), BLATT, "paar_%s" % kurz)


def hell(ordner, datei, az, hoch, d, mitte, groesse):
    R.leer()
    R.laden(os.path.join(ordner, datei + ".glb"), 0.0, 0.0, 0.0)
    a, e = math.radians(az), math.radians(hoch)
    ort = (math.sin(a) * math.cos(e) * d, mitte + math.sin(e) * d, math.cos(a) * math.cos(e) * d)
    return R.aufnahme(ort, (0.0, mitte, 0.0), 30, groesse, "hell", grund=(22, 18, 26))


MASSE = {"sarg": (4.2, 0.2), "sargstapel": (6.6, 0.6), "strohbett": (4.6, 0.25), "teller": (2.2, 0.18),
         "karren": (6.4, 0.6), "regal": (6.4, 1.1), "betbank": (4.6, 0.55)}


def uebersicht():
    """Je Zeile ein Stueck, gleiche Kamera je Zeile: heil, (angeschlagen,) zerbrochen - schraeg von vorn."""
    zeilen = []
    for titel, spalten, _, _ in STUECKE:
        d, m = MASSE[spalten[0][2]]
        zeile = [R.titel(hell(ordner, datei, 30, 30, d, m, (380, 280)), "%s %s" % (titel, name), 15)
                 for name, ordner, datei in spalten]
        if len(zeile) == 2:
            zeile.insert(1, np.full((280, 380, 3), (22, 18, 26), float))
        zeilen.append(zeile)
    R.speichern(R.raster(zeilen), BLATT, "uebersicht")


def ansichten():
    for titel, spalten, _, _ in STUECKE:
        d, m = MASSE[spalten[0][2]]
        zeilen = []
        for name, ordner, datei in spalten[1:]:
            zeilen.append([R.titel(hell(ordner, datei, az, h, d, m, (360, 280)), "%s %s: %s" % (titel, name, t), 14)
                           for az, h, t in ((0, 12, "vorn"), (90, 12, "Seite"), (180, 12, "hinten"),
                                            (35, 48, "schraeg oben"))])
        R.speichern(R.raster(zeilen), BLATT, "ansicht_%s" % spalten[0][2])


STELLEN = (("Sargstapel", -1.9, -1.9, 14), ("Regal", 0.15, -2.65, 0), ("Betbank", 2.0, -1.6, -30),
           ("Strohbett", -1.9, 0.0, 70), ("Karren", 1.75, 0.35, -40), ("Teller mit Krug", 0.0, -0.3, 10),
           ("Sarg (Teilung)", -0.35, -1.25, -15))


def raumbild(spalte):
    netze = []
    for titel, x, z, gier in STELLEN:
        spalten = next(s for t, s, _, _ in STUECKE if t == titel)
        name, ordner, datei = spalten[spalte]
        netze.append((ordner, datei, x, z, gier))
    zimmer(netze)
    return R.aufnahme((0.0, 2.0, 3.6), (0.0, 0.5, -1.2), 68, (854, 480))


def raum():
    a, b = raumbild(0), raumbild(-1)
    R.speichern(b, BLATT, "raum_zerbrochen_854x480")
    R.speichern(R.raster([[R.titel(a, "heil, 854 x 480 (Blender-Nachbau, kein Spielbild)", 16)],
                          [R.titel(b, "zerbrochen, gleiche Stellen und Kamera", 16)]]), BLATT, "raum")
    R.speichern(R.raster([[R.verkleinert(a), R.verkleinert(b)]]), BLATT, "raum_kneif")


def bestand():
    """Neue Truemmer im selben Massstab neben zwei angenommenen aus #1418."""
    R.leer()
    R.raum(4.0, -3.0, 6.0, 3.5)
    R.laden(os.path.join(ALT, "modell_r2", "kistenstapel_zerbrochen.glb"), -2.4, -1.4, 20)
    R.laden(os.path.join(ALT, "modell", "tisch_zerbrochen.glb"), -0.8, -1.4, -10)
    R.laden(os.path.join(NEU, "sarg_zerbrochen.glb"), 0.9, -1.1, 25)
    R.laden(os.path.join(NEU, "betbank_zerbrochen.glb"), 2.9, -1.7, -15)
    img = R.aufnahme((0.2, 2.0, 2.8), (0.2, 0.35, -1.4), 58, (854, 480))
    gross = np.repeat(np.repeat(img, 2, 0), 2, 1)
    R.speichern(R.titel(gross, "links angenommen (#1418): Kistenstapel, Tisch - rechts neu: Sarg, Betbank", 26), BLATT,
                "bestand")


def runde2(r1):
    """Die drei nachgebesserten Zustaende neben Runde 1 (runde2.png) und im Raum aus 3 m und 6 m (runde2_raum.png).
    r1: Ordner mit den Modellen aus Runde 1 (git show 07bcdd59:design/proben/grafik/zerbrochen-1533/modell/<name>.glb)."""
    leer = np.full((280, 380, 3), (22, 18, 26), float)

    def zelle(ordner, datei, text, d, m, gier, ziel):
        oben = R.titel(hell(ordner, datei, 30, 24, d, m, (380, 280)), text, 15)
        unten = spiel(ordner, datei, gier, ziel, 2.6)[70:430, 237:617]
        return np.concatenate((oben, unten), 0)

    for_zeile = []
    for kurz, spalten, gier, ziel in (
            ("karren", ((P4, "karren", "heil"), (r1, "karren_angeschlagen", "angeschlagen, Runde 1"),
                        (NEU, "karren_angeschlagen", "angeschlagen, Runde 2"), None,
                        (NEU, "karren_zerbrochen", "zerbrochen (unveraendert)")), 38, 0.55),
            ("regal", ((P4, "regal", "heil"), (r1, "regal_angeschlagen", "angeschlagen, Runde 1"),
                       (NEU, "regal_angeschlagen", "angeschlagen, Runde 2"),
                       (r1, "regal_zerbrochen", "zerbrochen, Runde 1"),
                       (NEU, "regal_zerbrochen", "zerbrochen, Runde 2")), 12, 0.9)):
        d, m = MASSE[kurz]
        for_zeile.append([np.full((640, 380, 3), (22, 18, 26), float) if sp is None else
                          zelle(sp[0], sp[1], "%s %s" % (kurz.capitalize(), sp[2]), d, m, gier, ziel)
                          for sp in spalten])
    R.speichern(R.raster(for_zeile), BLATT, "runde2")

    zimmer([(NEU, "karren_angeschlagen", -2.1, 0.0, 30), (NEU, "regal_angeschlagen", 0.0, -0.3, 0),
            (NEU, "regal_zerbrochen", 2.0, 0.0, -12)])
    bilder = [R.titel(R.aufnahme((0.0, 1.6, dist), (0.0, 0.8, 0.0), FOV, (854, 480)),
                      "%d m, 854 x 480: Karren angeschlagen, Regal angeschlagen, Regal zerbrochen (Nachbau)" % dist, 16)
              for dist in (3.0, 6.0)]
    R.speichern(R.raster([[bilder[0]], [bilder[1]]]), BLATT, "runde2_raum")


def runde3(r2):
    """Regal und Sarg zerbrochen: vorher und nachher von vorn, hinten, Seite und auf 3 m (runde3.png).
    r2: Ordner mit den Modellen aus Runde 2 (git show 2516fa6a:design/proben/grafik/zerbrochen-1533/modell/<name>.glb)."""
    zeilen = []
    for titel, datei, gier, ziel, d, m in (("Regal zerbrochen", "regal_zerbrochen", 12, 0.5, 4.6, 0.5),
                                           ("Sarg zerbrochen", "sarg_zerbrochen", 25, 0.2, 3.8, 0.18)):
        for name, ordner in (("vorher", r2), ("nachher", NEU)):
            zeile = [R.titel(hell(ordner, datei, az, h, d, m, (380, 280)), "%s %s: %s" % (titel, name, t), 14)
                     for az, h, t in ((0, 16, "vorn"), (180, 16, "hinten"), (90, 16, "Seite"))]
            nah = spiel(ordner, datei, gier, ziel, 3.0)[130:410, 237:617]
            zeile.append(R.titel(nah, "%s %s: 3 m, 854 x 480 (Ausschnitt)" % (titel, name), 14))
            zeilen.append(zeile)
    R.speichern(R.raster(zeilen), BLATT, "runde3")


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    wahl = argv[argv.index("--nur") + 1].split(",") if "--nur" in argv else ["uebersicht", "paare", "ansichten", "raum",
                                                                             "bestand"]
    R.einrichten(TMP)
    if "runde2" in wahl:
        runde2(os.path.abspath(argv[argv.index("--r1") + 1]))
        wahl = [w for w in wahl if w != "runde2"]
    if "runde3" in wahl:
        runde3(os.path.abspath(argv[argv.index("--r2") + 1]))
        wahl = [w for w in wahl if w != "runde3"]
    for w in wahl:
        {"uebersicht": uebersicht, "paare": paare, "ansichten": ansichten, "raum": raum, "bestand": bestand}[w]()
    shutil.rmtree(TMP, ignore_errors=True)


if __name__ == "__main__":
    main()
