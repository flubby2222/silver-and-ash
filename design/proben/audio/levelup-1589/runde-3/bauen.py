#!/usr/bin/env python3
"""#1589, Runde 3: die abgenommene Kirchturmglocke (A) kuerzer und leiser.

    python design/proben/audio/levelup-1589/runde-3/bauen.py

Urteil Runde 2: "A ist es, aber zu laut und zu lang". Dieselbe Glocke (gleiche Teiltoene, gleicher Zufall, gleicher
Anschlag des Kloeppels): jeder Teilton und der Hall klingen schneller ab (natuerlich, nichts abgeschnitten), 2,0 statt
4,6 s, lauteste 100 ms 5 dB unter Runde 2.
"""
import importlib.util
import random
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.dont_write_bytecode = True
_spec = importlib.util.spec_from_file_location("glocke_runde2", HERE.parent / "runde-2" / "bauen.py")
r2 = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(r2)
k, s = r2.k, r2.s

LAENGE = 2.0
ABFALL = 0.45          # Anteil der Abklingzeiten von Runde 2
ZIEL_L100 = -19.5      # Runde 2: -14,5


def kirchturm_kurz():
    rng = random.Random(158911)
    x = k.moden(s.n_of(LAENGE), r2.teile(523.25, r2.KIRCHE, dauer=ABFALL), rng, 0.0004)
    r2.anschlag(x, LAENGE, 2200, 7500, 28, -7.0, rng, -13.0, 3200)
    r2.hall(x, 0.22, 0.9 * ABFALL, rng)
    return k.fertig(x, LAENGE, 0.7, ZIEL_L100, -1.5)


if __name__ == "__main__":
    k.schreibe_alle(HERE, {"glocke-a-kurz": kirchturm_kurz})
