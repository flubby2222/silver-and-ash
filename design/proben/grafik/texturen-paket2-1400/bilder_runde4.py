"""Alle Pruefbilder der Runde 4 (#1400) - nur numpy, ohne Spiel und ohne Blender-Start. KEINE Spielbilder.

Aufruf (aus dem Repository-Wurzelverzeichnis, nach runde3.py und runde4.py):
    "D:/Program Files/Blender Foundation/Blender 5.3/5.3/python/bin/python.exe" -B design/proben/grafik/texturen-paket2-1400/bilder_runde4.py <Arbeitsordner>

'Vorher' ist der gemischte Raum der Runde 3 (kleine Akzente, Schicht B in Staerke 1), 'nachher' derselbe Raum bei
gleicher Kamera und gleichem Licht mit den grossen Akzenten und Schicht B in Staerke 2.
"""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import bilder_runde3 as r3  # noqa: E402  (setzt auch die Pfade zu tools/textures)
import kachelblatt  # noqa: E402
import numpy as np  # noqa: E402

n, bild, kneif, ORDNER = r3.n, r3.bild, r3.kneif, r3.ORDNER

# Wenige Stellen mit Grund, keine zweimal: der alte Durchgang in der Rueckwand; die Kalkfahne unter dem groessten
# Leck der Decke; das Salz am Fuss der feuchten linken Wand; das eingebrochene Grab davor; eine Grabplatte.
BOGEN_U, SINTER_U = 4, 8                                                 # Wand 1 (hinten), linke Kante in Metern
LAUF = "1,8.5,1.5,0.9;1,1.4,2.6,0.7;0,8.6,2.8,0.7;2,2.4,1.9,0.55;0,2.2,1.6,0.5"


def gemischt(titel, akzente=True, **mehr):
    a = r3.gemischt(titel=titel, flecken="B", lauf=LAUF)
    if akzente:
        pil = n("wall_pilaster")
        a["staerke"] = "2"
        a["wandakzent"] = ";".join(
            ["%s,0,5,%d" % (pil, z) for z in range(4)] + ["%s,2,6,%d" % (pil, z) for z in range(4)]
            + ["%s,1,%d" % (n("wall_f_arch_2x2"), BOGEN_U), "%s,1,%d" % (n("wall_f_sinter_1x2"), SINTER_U),
               "%s,0,8" % n("wall_f_salt_2x1")])
        a["bodenakzent"] = "%s,-5,8;%s,1,7" % (n("floor_i_bones_2x2"), n("floor_i_grave_1x2"))
    else:
        a["lauf"] = r3.LAUF
    a.update(mehr)
    return a


def blatt(pfad):
    """Alle neuen Stuecke zwischen ihrer Grundkachel, dreifach vergroessert (ein Meter = 192 Bildpunkte)."""
    zoom = 3

    def bett(name, grund):
        a, g = kachelblatt.lesen(n(name)), kachelblatt.lesen(n(grund))
        h, w = a.shape[:2]
        feld = np.tile(g, (128 // 64, w // 64 + 2, 1))
        feld[128 - h:, 64:64 + w] = a
        return np.repeat(np.repeat(feld, zoom, 0), zoom, 1)

    zeilen = []
    for stuecke in ((("wall_f_arch_2x2", "wall_f"), ("wall_f_sinter_1x2", "wall_f"), ("wall_f_salt_2x1", "wall_f")),
                    (("floor_i_bones_2x2", "floor_i"), ("floor_i_grave_1x2", "floor_i"))):
        teile = [bett(*s) for s in stuecke]
        breit = sum(t.shape[1] for t in teile) + 12 * (len(teile) - 1)
        zeile = np.full((teile[0].shape[0] + 26, breit, 3), 24, np.uint8)
        x = 0
        for t, (name, _) in zip(teile, stuecke):
            zeile[26:, x:x + t.shape[1]] = t
            h, w = kachelblatt.lesen(n(name)).shape[:2]
            kachelblatt.schreibe_text(zeile, x + 6, 6, "%s %dX%d M" % (name.replace("_", " ").upper(), w // 64, h // 64),
                                      sc=2)
            x += t.shape[1] + 12
        zeilen.append(zeile)
    breit = max(z.shape[1] for z in zeilen)
    aus = np.full((sum(z.shape[0] for z in zeilen) + 12, breit, 3), 24, np.uint8)
    y = 0
    for z in zeilen:
        aus[y:y + z.shape[0], :z.shape[1]] = z
        y += z.shape[0] + 12
    kachelblatt.schreiben(pfad, aus)


def main(ordner):
    ordner = ordner.replace("\\", "/")
    os.makedirs(ordner, exist_ok=True)
    blatt(ORDNER + "/runde4_blatt.png")

    # gemischter Raum vorher / nachher, gleiche Kamera, gleiches Licht
    paar = (gemischt("VORHER_RUNDE_3", akzente=False), gemischt("NACHHER_RUNDE_4"))
    bild(ORDNER + "/runde4_gemischt.png", *paar)
    pfade = [ordner + "/r4_vorher.png", ordner + "/r4_nachher.png"]
    for pfad, a in zip(pfade, paar):
        bild(pfad, a)
    kneif(ORDNER + "/runde4_gemischt_kneif.png", *pfade)

    # die Rueckwand aus 10 m, gerade davor
    paar = [dict(a, kamera="0,2,0") for a in (gemischt("VORHER_RUNDE_3_10_M", akzente=False),
                                              gemischt("NACHHER_RUNDE_4_10_M"))]
    bild(ORDNER + "/runde4_zehn_meter.png", *paar)
    pfade = [ordner + "/r4_zehn_vorher.png", ordner + "/r4_zehn_nachher.png"]
    for pfad, a in zip(pfade, paar):
        bild(pfad, a)
    kneif(ORDNER + "/runde4_zehn_meter_kneif.png", *pfade)

    # aus der Naehe: die Stuecke im Raum
    nah = [dict(gemischt("NAH_" + t), kamera=k) for t, k in (("RUECKWAND", "0,6.2,0"), ("LINKE_ECKE", "-1.0,6.0,38"))]
    bild(ORDNER + "/runde4_nah.png", *nah)


if __name__ == "__main__":
    main(sys.argv[1])
