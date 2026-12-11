"""Nachgestellte Steam-Liste: die kleine Kapsel (462 x 174) neben neutralen grauen Platzhaltern.

Zweck: pruefen, ob die Kapsel in einer Liste mit hundert anderen Spielen auffaellt und in einer Sekunde lesbar ist.
Die Platzhalter sind absichtlich grau und ohne Motiv; sie zeigen nur Helligkeit und Flaeche, nicht fremde Spiele.
Als Modul aus zuschnitt.py oder eigenen Skripten: liste_bild(kapsel_array, spalten=2, zeilen=4, platz=(Spalte, Zeile)).
"""

import numpy as np

KAPSEL_B, KAPSEL_H = 462, 174


def _platzhalter(grau, variante):
    """Grauer Block mit schwachem Verlauf und einem blassen Balken (steht fuer einen Schriftzug)."""
    arr = np.empty((KAPSEL_H, KAPSEL_B, 3), np.float32)
    ys = np.linspace(-1, 1, KAPSEL_H)[:, None]
    arr[...] = (grau + 8 * ys)[..., None]
    bx0 = 40 + 18 * (variante % 3)
    by0 = 70 + 10 * (variante % 4)
    arr[by0:by0 + 22, bx0:bx0 + 200 - 12 * (variante % 2)] += 22
    return arr


def liste_bild(kapsel, spalten=2, zeilen=4, platz=(1, 1), rand=26, grund=(24, 28, 34)):
    """Gibt ein Bild zurueck: Raster aus Platzhaltern, an `platz` (Spalte, Zeile) die echte Kapsel."""
    breite = rand + spalten * (KAPSEL_B + rand)
    hoehe = rand + zeilen * (KAPSEL_H + rand)
    canvas = np.empty((hoehe, breite, 3), np.float32)
    canvas[...] = np.array(grund, np.float32)
    grau = [92, 78, 104, 86, 98, 74, 90, 82]
    n = 0
    for z in range(zeilen):
        for s in range(spalten):
            x = rand + s * (KAPSEL_B + rand)
            y = rand + z * (KAPSEL_H + rand)
            if (s, z) == tuple(platz):
                canvas[y:y + KAPSEL_H, x:x + KAPSEL_B] = np.asarray(kapsel, np.float32)[..., :3]
            else:
                canvas[y:y + KAPSEL_H, x:x + KAPSEL_B] = _platzhalter(grau[n % len(grau)], n)
                n += 1
    return canvas
