"""Schreibt je Aufnahme der Runde 5 eine Tabelle fuer GhoulRunLeapProbe.cs. Aufruf (Blender-Python): runde5_tabelle.py <Zielordner>"""
import sys
from pathlib import Path

import numpy as np

import runde5
from figur import GROESSE, Modell

ziel, mod = Path(sys.argv[-1]), Modell()
ziel.mkdir(parents=True, exist_ok=True)
for name, weit, treffer in (("hit55", 5.5, True), ("miss55", 5.5, False), ("hit4", 4, True), ("hit7", 7, True), ("miss7", 7, False)):
    b = runde5.Sprung(weit, treffer, mod)
    k0, zeilen = b.kurs[0], []
    for t in range(b.ende + 1):
        w, o, k = b.haltung(t)
        d = (o - b.ort[0]) * GROESSE
        # in die Blickrichtung bei Tick 0 gedreht
        x, z = d[0] * np.cos(k0) - d[1] * np.sin(k0), d[0] * np.sin(k0) + d[1] * np.cos(k0)
        zeilen.append(";".join("%.6g" % v for v in [x, z, k - k0, *w, b.phase[t] % 1]))
    (ziel / (name + ".txt")).write_text("\n".join(zeilen) + "\n", encoding="ascii")
    print(name, len(zeilen), "Ticks, Endphase %.3f" % (b.phase[-1] % 1))
