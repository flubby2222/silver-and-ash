"""Schreibt die Tabellen der Runde 6 im Format von runde5_tabelle.py: <Zielordner>/a und <Zielordner>/b, je hit4, hit55, hit7, miss4, miss55, miss7.
Spalten: x, z, Drehung gegen Tick 0, 20 Werte wie GhoulPosture, Phase des Laufs. Aufruf (Blender-Python): runde6_tabelle.py <Zielordner>"""
import sys
from pathlib import Path

import numpy as np

import runde5
import runde6
from figur import GROESSE, Modell


def tabelle(b):
    k0, zeilen = b.kurs[0], []
    for t in range(b.ende + 1):
        w, o, k = b.haltung(t)
        d = (o - b.ort[0]) * GROESSE
        zeilen.append([d[0] * np.cos(k0) - d[1] * np.sin(k0), d[0] * np.sin(k0) + d[1] * np.cos(k0), k - k0, *w, b.phase[t] % 1])
    return np.array(zeilen)


if __name__ == "__main__":
    mod = Modell()
    for k, klasse in runde6.FASSUNGEN.items():
        ziel = Path(sys.argv[-1]) / k.lower()
        ziel.mkdir(parents=True, exist_ok=True)
        for name, weit, treffer in (("hit4", 4, True), ("hit55", 5.5, True), ("hit7", 7, True), ("miss4", 4, False), ("miss55", 5.5, False), ("miss7", 7, False)):
            t = tabelle(klasse(weit, treffer, mod))
            (ziel / (name + ".txt")).write_text("\n".join(";".join("%.6g" % v for v in z) for z in t) + "\n", encoding="ascii")
            alt = tabelle(runde5.Sprung(weit, treffer, mod))
            print(k, name, "ab Tick 70 gegen Runde 5: Winkel hoechstens %.1f Grad, Hoehe %.1f cm, Weg seit Tick 70 %.1f cm" % (
                np.abs(np.delete(t - alt, [0, 1, 2, 16, 22, 23], 1)[70:]).max(), np.abs((t - alt)[70:, 16]).max() * GROESSE * 100,
                np.abs(((t - alt)[70:, 1] - (t - alt)[70, 1])).max() * 100))
