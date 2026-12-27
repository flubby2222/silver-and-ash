"""Liest die Zeitpunkte der Klaenge aus den Bewegungsproben (nur lesen) und schreibt sie nach zeiten.json.

  <Blender-Python> zeiten.py <repo> <ordner skelett-bewegungen-1538> <skelett_A.tod>

Bewegungen (#1538): dieselbe Simulation wie im Film, dazu je Tick der Moment, in dem ein Fuss aufsetzt.
Tod (#1264, Fassung A): aus der Tabelle je Tick der Aufschlag jedes Knochens (Fall wird gestoppt).
Braucht numpy (Python von Blender).
"""
import json
import os
import struct
import sys

sys.dont_write_bytecode = True
HERE = os.path.dirname(os.path.abspath(__file__))
repo, bew, tod = sys.argv[1], sys.argv[2], sys.argv[3]
sys.path.insert(0, bew)
import numpy as np            # noqa: E402
import bewegung as b          # noqa: E402


schritte = []
alt = b.Fuss.tick


def tick(self, t):
    vorher = self.schwung
    alt(self, t)
    if vorher is not None and self.schwung is None:
        t0, dauer, von, nach, g0, g1, hub = vorher
        weg = float(np.linalg.norm(nach - von))
        schritte.append((t, float(hub), weg))


b.Fuss.tick = tick


def main():
    import inspect
    quelle = inspect.getsource(b.main)
    lade = [z.strip() for z in quelle.splitlines() if z.strip().startswith("g = ")]
    g = eval(lade[0][4:], vars(b), {"sys": sys, "repo": repo})
    aus = {}
    for name in ("schuss", "treffer", "gehen", "ausweichen-b", "abbruch-b"):
        schritte.clear()
        s = b.SZENEN[name](g)
        anzahl = None
        for attr in ("bilder", "tabelle", "ticks", "frames", "matrizen"):
            wert = getattr(s, attr, None)
            if isinstance(wert, list):
                anzahl = len(wert)
                break
        aus[name] = {"ticks": anzahl if anzahl is not None else int(s.t),
                     "marken": sorted([(int(t), w) for t, w in s.marken]),
                     "schritte": [(int(t), round(h, 3), round(w, 3)) for t, h, w in schritte if w > 0.02 or h > 0.02]}
    aus["tod"] = aufschlaege()
    with open(os.path.join(HERE, "zeiten.json"), "w", encoding="utf-8", newline="\n") as f:
        json.dump(aus, f, indent=1)
    for k, v in aus.items():
        print(k, v)


def aufschlaege():
    """[(Tick, Knochenname, Fallgeschwindigkeit m/s)]: erster Tick je Knochen, in dem ein Fall gestoppt wird."""
    d = open(tod, "rb").read()
    nk, nt = struct.unpack_from("<ii", d, 4)
    o = 12 + nk * 12
    (nteile,) = struct.unpack_from("<i", d, o)
    o += 4
    for _ in range(nteile):
        (ln,) = struct.unpack_from("<i", d, o)
        o += 4 + ln
        (ne,) = struct.unpack_from("<i", d, o)
        o += 4 + ne
    bilder = np.frombuffer(d, np.float32, nt * nk * 7, o).reshape(nt, nk, 7).astype(float)
    namen = [n for n, _ in b.rig.KNOCHEN]
    vy = np.diff(bilder[:, :, 1], axis=0) * 60.0
    liste = []
    for k in range(min(nk, len(namen))):
        for t in range(1, len(vy)):
            if vy[t - 1, k] < -0.8 and vy[t, k] > vy[t - 1, k] * 0.45 and bilder[t + 1, k, 1] < 0.35:
                liste.append((t + 1, namen[k], round(float(-vy[t - 1, k]), 2)))
    return sorted(liste)


main()
