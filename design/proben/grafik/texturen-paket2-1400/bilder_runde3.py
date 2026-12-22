"""Alle Pruefbilder der Runde 3 (#1400) - nur numpy, ohne Spiel und ohne Blender-Start.

Aufruf (aus dem Repository-Wurzelverzeichnis, nach runde3.py):
    "D:/Program Files/Blender Foundation/Blender 5.3/5.3/python/bin/python.exe" -B design/proben/grafik/texturen-paket2-1400/bilder_runde3.py <Arbeitsordner>

Der Arbeitsordner nimmt Zwischenbilder auf. Das 'vorher' liest die Kacheln der Runde 2 aus <Arbeitsordner>/r2
(herstellen mit: texturen.py <Arbeitsordner>/r2 --runde 2).
"""
import contextlib
import io
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "..", "..", "..", "tools", "textures"))
import numpy as np  # noqa: E402

import fleckenschicht  # noqa: E402
import kachelblatt  # noqa: E402
import kneiftest  # noqa: E402
import spielbild  # noqa: E402

ORDNER = "design/proben/grafik/texturen-paket2-1400"
NEU = ORDNER + "/texturen"
BESTAND = "assets/textures"


def n(name):
    return "%s/catacomb_%s.png" % (NEU, name)


def bild(pfad, *ansichten, spalten=2):
    args = ["--out", pfad, "--spalten", str(spalten)]
    for a in ansichten:
        args += ["--ansicht"] + ["%s=%s" % kv for kv in a.items()]
    spielbild.main(args)


def kneif(pfad, *bilder):
    kneiftest.main(["--out", pfad, "--spalten", "1", "--zoom", "1"] + list(bilder))


def gemischt(**mehr):
    """Zwei Raeume in einem: vorn Bruchstein und Platten (Wand E, Boden G), hinten feuchte Quader und Pflaster
    (Wand F, Boden I); an der Grenze je ein Pilaster und eine Schwelle. Akzente nur hinten, auf ihrer Grundkachel."""
    pil, sill = n("wall_pilaster"), n("floor_sill")
    a = dict(
        w=n("wall_e"), b=n("floor_g"), d=n("ceiling_g"), raum="10x12x3.5", kamera="0.6,1.0,3",
        wandfeld=";".join(["%s,0,6,12" % n("wall_f"), "%s,1,0,10" % n("wall_f"), "%s,2,0,6" % n("wall_f")]),
        bodenfeld=";".join(["%s,-5,6,5,12" % n("floor_i"), "%s,-5,5,5,6" % sill]),
        wandakzent=";".join(["%s,0,%d,%d" % (pil, 5, z) for z in range(4)] + ["%s,2,%d,%d" % (pil, 6, z) for z in range(4)]
                            + ["%s,1,5" % n("wall_f_arch"), "%s,1,1" % n("wall_f_moss_a"), "%s,1,2" % n("wall_f_moss_b"),
                               "%s,0,9" % n("wall_f_moss_a"), "%s,2,3" % n("wall_f_moss_b")]),
        bodenakzent=";".join(["%s,-5,7" % n("floor_i_bones_a"), "%s,-4,7" % n("floor_i_bones_b"),
                              "%s,3,11" % n("floor_i_bones_a"), "%s,0,9" % n("floor_i_grave")]),
        fackel="0,5.5,2.1;2,6.5,2.1;1,7.6,2.1")
    a.update(mehr)
    return a


LAUF = "1,1.6,2.4,0.7;1,8.6,1.5,0.45;0,8.6,2.8,0.7;2,2.4,1.9,0.55;0,2.2,1.6,0.5"


def vorher(ordner):
    """Die Mischung der Runde 2: Sorten wechseln alle 2 m hart, Moos und Knochen als ganze Flaechen."""
    def r(name):
        return "%s/r2/catacomb_%s.png" % (ordner, name)
    return dict(w=",".join(r("wall_" + k) for k in "efgh"), b=",".join(r("floor_" + k) for k in "ghi"), d=r("ceiling_g"),
                raum="10x12x3.5", kamera="0.6,1.0,3", wandakzent="%s,1,5" % r("wall_i"),
                bodenakzent="%s,0,9" % r("floor_f"), fackel="0,5.5,2.1;2,6.5,2.1;1,7.6,2.1", titel="VORHER_RUNDE_2")


def abwicklung(ordner):
    """Lange Wand (10 x 3 m) ausgerollt, ohne Laterne und Nebel: hier sieht man den 1-m-Takt ohne Ausreden."""
    breite, hoch, pfade = 10, 3, []
    u, z = np.meshgrid((np.arange(breite * 64) + 0.5) / 64, (hoch * 64 - np.arange(hoch * 64) - 0.5) / 64)
    p = np.stack([u.ravel() - breite / 2, np.full(u.size, 12.0), z.ravel()], axis=1)
    art, nr = np.zeros(u.size, int), np.ones(u.size, int)
    for wand in ("wall_e", "wall_f"):
        kachel = kachelblatt.lesen(n(wand)).astype(int)
        farbe = np.tile(kachel, (hoch, breite, 1)).reshape(-1, 3)
        for kurz, teile in (("ohne", ""), ("schicht_a_b", "AB")):
            neu = farbe if not teile else fleckenschicht.anwenden(farbe, p, art, nr, (breite, 12.0, hoch), teile=teile,
                                                                  laeufe=((1, 1.6, 2.4, 0.7), (1, 8.6, 1.5, 0.45)))
            pfade.append("%s/%s_%s.png" % (ordner, wand, kurz))
            kachelblatt.schreiben(pfade[-1], neu.reshape(hoch * 64, breite * 64, 3).astype(np.uint8))
    kneif(ORDNER + "/runde3_schicht_abwicklung.png", *pfade)


def main(ordner):
    ordner = ordner.replace("\\", "/")
    os.makedirs(ordner, exist_ok=True)

    # 1. Kacheln, jede zwischen ihren Nachbarn
    kachelblatt.main(["--out", ORDNER + "/runde3_blatt.png", "--zoom", "3", "--kacheln", "1x2",
                      "--reihe", ",".join([n("wall_f"), n("wall_f_moss_a"), n("wall_f_moss_b"), n("wall_f")]),
                      "--reihe", ",".join([n("wall_f"), n("wall_f_arch"), n("wall_f"), n("wall_pilaster"), n("wall_e"),
                                           n("wall_e"), n("wall_pilaster"), n("wall_g")]),
                      "--reihe", ",".join([n("floor_i"), n("floor_i_bones_a"), n("floor_i_bones_b"), n("floor_i")]),
                      "--reihe", ",".join([n("floor_i"), n("floor_i_grave"), n("floor_i"), n("floor_sill"), n("floor_g")])])

    # 2. Jede Grundkachel als ganzer Raum aus 10 m
    raeume = []
    for name, w, b, d in (("e_g", "wall_e", "floor_g", "ceiling_g"), ("f_i", "wall_f", "floor_i", "ceiling_h"),
                          ("g_g", "wall_g", "floor_g", "ceiling_i")):
        pfad = "%s/wand_%s.png" % (ordner, name)
        bild(pfad, dict(w=n(w), b=n(b), d=n(d), raum="10x11x3.5", kamera="0,1,0",
                        titel="WAND_%s_BODEN_%s_10_M" % (w[-1], b[-1])))
        raeume.append(pfad)
    kneif(ORDNER + "/runde3_zehn_meter_kneif.png", *raeume)

    # 3. Gemischter Raum vorher / nachher
    pv, pn = ordner + "/vorher.png", ordner + "/nachher.png"
    bild(pv, vorher(ordner))
    bild(pn, gemischt(titel="NACHHER_RUNDE_3"))
    kneif(ORDNER + "/runde3_gemischt_kneif.png", pv, pn)

    # 4. Zweite Schicht: ohne, nur A, nur B, A und B - derselbe Raum, dieselbe Kamera
    fassungen, pfade = [], []
    for kurz, teile in (("ohne", ""), ("a", "A"), ("b", "B"), ("a_b", "AB")):
        a = gemischt(titel="SCHICHT_" + kurz.upper(), flecken=teile, lauf=LAUF)
        fassungen.append(a)
        pfade.append("%s/%s.png" % (ordner, kurz))
        bild(pfade[-1], a)
    bild(ORDNER + "/runde3_schicht.png", *fassungen)
    kneif(ORDNER + "/runde3_schicht_kneif.png", *pfade)

    # 5. Lange Wand einer Sorte von vorn (9 m): hier zeigt sich das Raster am deutlichsten
    wand = []
    for kurz, teile in (("ohne", ""), ("nur_a", "A"), ("nur_b", "B"), ("a_und_b", "AB")):
        wand.append(dict(w=n("wall_e"), b=n("floor_g"), d=n("ceiling_g"), raum="10x12x3.5", kamera="4,6,90",
                         flecken=teile, lauf=LAUF, titel="WAND_E_VON_VORN_" + kurz.upper()))
    bild(ORDNER + "/runde3_schicht_wand.png", *wand)

    # 6. Aus der Naehe: nur Reihe Stein (Voreinstellung) gegen die zwei Toenungen mit Eisen/Holz
    nah = [dict(gemischt(flecken="AB", lauf=LAUF, toenung=t, titel="NAH_" + name), kamera="-1.5,7.6,28")
           for t, name in (("0", "NUR_REIHE_STEIN"), ("punkt", "TOENUNG_PUNKT"), ("fuge", "TOENUNG_FUGE"))]
    bild(ORDNER + "/runde3_schicht_nah.png", *nah, spalten=1)

    # 7. Lange Wand ausgerollt, ohne und mit Schicht
    abwicklung(ordner)

    # 8. Die drei Pruefbilder des Auftrags als eigene Dateien
    bild(ORDNER + "/runde3_gemischt.png", vorher(ordner), gemischt(titel="NACHHER_RUNDE_3"))
    bild(ORDNER + "/runde3_zehn_meter.png",
         *[dict(w=n(w), b=n(b), d=n(d), raum="10x11x3.5", kamera="0,1,0", titel="WAND_%s_BODEN_%s_10_M" % (w[-1], b[-1]))
           for w, b, d in (("wall_e", "floor_g", "ceiling_g"), ("wall_f", "floor_i", "ceiling_h"),
                           ("wall_g", "floor_g", "ceiling_i"))], spalten=1)


if __name__ == "__main__":
    main(sys.argv[1])
