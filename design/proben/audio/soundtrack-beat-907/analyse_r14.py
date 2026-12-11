"""Runde 14 (Issue #907): wo liegen die Instrumente im Spektrum? Nur Messung, damit die Mischgriffe ihre Frequenzen aus Zahlen bekommen.

Aufruf:  python analyse_r14.py        (SILVERASH_MUSIK_CACHE muss auf den Ordner mit roh-r8.pkl zeigen)
Je Instrument: staerkste Spitzen (Hz) und Energieanteile je Band, per Goertzel auf einem Raster von 25 bis 4000 Hz (logarithmisch, 160 Punkte).
Quelle: die Rohspuren (mono, vor Pan und Hall) im Fenster Takt 13 bis 16; Einzelklaenge des Kits ueber ihre ganze Laenge.
"""
import math
import os
import pickle
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))

import bauen_r7 as B7  # noqa: E402,I001
import bauen_r3 as R  # noqa: E402
from synth import SR, n_of  # noqa: E402

RASTER = [25.0 * (4000.0 / 25.0) ** (i / 159.0) for i in range(160)]
BAENDER = ((25, 60), (60, 120), (120, 250), (250, 500), (500, 1000), (1000, 4000))


def goertzel(x, f):
    w = 2 * math.pi * f / SR
    c = 2 * math.cos(w)
    s1 = s2 = 0.0
    for v in x:
        s0 = v + c * s1 - s2
        s2 = s1
        s1 = s0
    return (s1 * s1 + s2 * s2 - c * s1 * s2) / len(x) ** 2


def spektrum(x):
    return [(f, goertzel(x, f)) for f in RASTER]


def beschreiben(name, x):
    sp = spektrum(x)
    gesamt = sum(e for _, e in sp)
    spitzen = sorted([(e, f) for i, (f, e) in enumerate(sp) if 0 < i < len(sp) - 1 and e > sp[i - 1][1] and e > sp[i + 1][1]], reverse=True)[:5]
    anteile = []
    for a, b in BAENDER:
        anteile.append(sum(e for f, e in sp if a <= f < b) / gesamt)
    print("%-8s Spitzen %s | Anteile %s" % (name, ", ".join("%.0f Hz (%.0f%%)" % (f, 100 * e / gesamt) for e, f in spitzen),
                                            " ".join("%d-%d: %.0f%%" % (a, b, 100 * v) for (a, b), v in zip(BAENDER, anteile))), flush=True)


def main():
    B7.setup()
    cache = os.environ["SILVERASH_MUSIK_CACHE"]
    rs0, motiv_b = pickle.loads((Path(cache) / "roh-r8.pkl").read_bytes())
    kit = R.kit()
    for nm in ("kick", "snare", "ghost", "tomE", "tomB", "hat"):
        beschreiben(nm, kit[nm])
    a, b = n_of(13 * R.BAR), n_of(16 * R.BAR)
    for nm, x in (("bass", rs0["bass"]), ("choir", rs0["choir"]), ("bell", rs0["bell"]), ("motiv", motiv_b)):
        beschreiben(nm, x[a:b])
    print("FERTIG")


if __name__ == "__main__":
    main()
