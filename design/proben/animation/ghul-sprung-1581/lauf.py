"""Die echte Laufbewegung des Spiels in Python: GhoulCrawlTable.cs lesen und wie GhoulPose/GhoulPosture auswerten. Nichts nachgebaut, nur gelesen."""
import re

import numpy as np

from figur import AT, WERTE, WURZEL

_T = {n: np.array([float(x) for x in w.replace("f", "").split(",")]) for n, w in
      re.findall(r"float\[\] (\w+) = \[([^\]]+)\]", (WURZEL / "src/SilverAndAsh.Core/Presentation/GhoulCrawlTable.cs").read_text(encoding="utf8"))}
STRECKE = 1.5            # Meter je Runde (Phase 0..1) im Spiel, unabhaengig von der Groesse des Ghuls
TEMPO = 5 / 60           # Meter je Tick


def lauf(phase):
    """20 Werte der Laufhaltung bei phase (Runden, beliebig gross)."""
    w = np.zeros(20)
    p = (phase % 1) * 18
    i, r = int(p) % 18, p - int(p)
    for n, z in _T.items():
        if n in AT:
            w[AT[n]] = z[i] + (z[(i + 1) % 18] - z[i]) * r
    return w


assert len([n for n in _T if n in AT]) == 17, sorted(set(WERTE) - set(_T))
