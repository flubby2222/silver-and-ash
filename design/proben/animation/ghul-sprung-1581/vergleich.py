"""Bilderbogen alt gegen neu: je Phase eine Spalte; Zeilen: alt Seite, neu Seite, alt vorn, neu vorn (5,5 m vor dem Ghul).
Aufruf: vergleich.py <treffer|daneben> <aus.png> [Ticks neu, mit Komma] [Paar, sonst ND = Runde 2 gegen Runde 3; AN = Runde 1 gegen Runde 2].
Alt zeigt denselben Anteil derselben Phase."""
import sys

import numpy as np

import bild
from runde2 import bewegung

ende, aus = sys.argv[1:3]
paar = sys.argv[4] if len(sys.argv) > 4 else "ND"
alt, neu = (bewegung(f, ende) for f in paar)
ticks = [int(x) for x in sys.argv[3].split(",")] if len(sys.argv) > 3 else [0, 10, 20, 34, 41, 45, 54, 64, 70, 75, 82, 94]


def gleich(t):
    if t <= neu.ab:
        return round(t * alt.ab / neu.ab)
    if t <= neu.an:
        return alt.ab + round((t - neu.ab) * (alt.an - alt.ab) / (neu.an - neu.ab))
    return min(alt.an + t - neu.an, alt.dauer)


zeilen = [[], [], [], []]
for t in ticks:
    for i, (b, u) in enumerate(((alt, gleich(t)), (neu, t))):
        zeilen[i].append(bild.zahl(bild.seite(b, u, 250, 230, 78), u))
        zeilen[2 + i].append(bild.zahl(bild.vorn(b, u, 250, 200, fov=52 if t <= neu.ab else 74), u))
halb = (len(ticks) + 1) // 2
bloecke = [np.concatenate([np.concatenate(z[a:a + halb], 1) for z in zeilen], 0) for a in (0, halb)]
bild.png(aus, np.concatenate(bloecke, 0))
