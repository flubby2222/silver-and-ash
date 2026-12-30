"""Prueft die Uebergaenge des Sprungs (#1581).
  anschluss.py abbruch            jede Haltung beider Fassungen bricht ab und blendet in 12 Ticks in den Stand aus (wie GhoulStrikes nach einem Taumeln)
  anschluss.py mitschrift <datei> die im Spiel wirklich gezeigten Haltungen (GhoulLeapProbe.Log): Sprung je Tick, tiefster Punkt, Rutschen"""
import sys

import numpy as np

from figur import AT, GROESSE, Modell
from runde2 import bewegung

mod = Modell()
WINKEL = [i for i in range(20) if i not in (AT["RootLift"], AT["Forward"])]


def tief(w):
    return min(e[:, 1].min() for e in mod.ecken(w))


if sys.argv[1] == "abbruch":
    for f in (sys.argv[2] if len(sys.argv) > 2 else "ABNDY"):
        for e in ("treffer", "daneben"):
            b = bewegung(f, e)
            schnell, boden = (0, 0), (9, 0)
            for t, w in enumerate(b.haltungen):
                y, v, vor = b.hoehe(t), 0.0, w
                for i in range(1, 13):
                    x = i / 12
                    jetzt = w * (1 - x * x * (3 - 2 * x))
                    v += 20 / 3600 / GROESSE
                    y = max(0.0, y - v)
                    schnell = max(schnell, (np.abs(jetzt - vor)[WINKEL].max(), t))
                    if t % 2 == 0 and i % 3 == 0:
                        boden = min(boden, (tief(jetzt) + y, t))
                    vor = jetzt
            print(f"{f} {e}: Abbruch in jedem Tick 0-{b.dauer}: schnellstes Gelenk {schnell[0]:.0f} Grad/Tick (Abbruch bei Tick {schnell[1]}), "
                  f"tiefster Punkt {boden[0] * GROESSE * 100:.1f} cm (Abbruch bei Tick {boden[1]})")
else:
    z = np.loadtxt(sys.argv[2], delimiter=";")
    vor = None
    for r in z:
        t, zustand, ort, blick, w = int(r[0]), int(r[1]), r[2:5], r[5:7], r[7:]
        welt = [np.c_[(e[:, 2] * blick[0] + e[:, 0] * blick[1]) * GROESSE + ort[0], e[:, 1] * GROESSE + ort[1],
                      (e[:, 2] * blick[1] - e[:, 0] * blick[0]) * GROESSE + ort[2]] for e in mod.ecken(w)]
        if vor is not None:
            sprung = np.abs(w - vor[0])[WINKEL]
            rutsch = {}
            for n, teil in (("l.Hand", 4), ("r.Hand", 6), ("l.Fuss", 8), ("r.Fuss", 10)):
                a, c = vor[1][teil], welt[teil]
                i = int(np.argmin(a[:, 1] + c[:, 1]))
                if max(a[i, 1], c[i, 1]) < .03:
                    rutsch[n] = round(100 * float(np.hypot(c[i, 0] - a[i, 0], c[i, 2] - a[i, 2])), 1)
            print(f"{t:4d} Zustand {zustand} Gelenk {sprung.max():5.1f} (Wert {WINKEL[int(sprung.argmax())]}) tief {100 * min(e[:, 1].min() for e in welt):5.1f} cm  Rutschen cm {rutsch}")
        vor = (w, welt)
