"""Vorher/Nachher der eigenen Schlagwerk-Klaenge (#907 Runde 3): Runde 1 c gegen Runde 3, gleiche Messung wie bei den Vorlagen.
Aufruf: python messen_vorher_nachher.py"""
import sys
from pathlib import Path
HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
sys.path.insert(0, str(HERE.parents[3] / "tools" / "audio"))
import bauen_musik as M  # noqa: E402
import bauen_r3 as R3  # noqa: E402
import messen_vorlagen as V  # noqa: E402
from synth import SR  # noqa: E402

alt = M.samples_for("c")
neu = R3.kit()
paare = [("Bassdrum", alt["kick"], neu["kick"]), ("Snare", alt["snare"], neu["snare"]), ("Geisterschlag", alt["ghost"], neu["ghost"]),
         ("Hi-Hat", alt["hat"], neu["hat"]), ("Pauke H1", None, neu["tomB"]), ("Pauke E2", None, neu["tomE"])]
print("| Klang | Runde | Dauer s | Spitze dBFS | Anstieg ms | Abfall -20 dB ms | Abfall -40 dB ms | Grundton Hz | Teiltoene | Schwerpunkt Hz Anschlag / Koerper | Anteil > 3 kHz Anschlag / Koerper |")
print("|---|---|---|---|---|---|---|---|---|---|---|")
for name, a, b in paare:
    for tag, x in (("1 c", a), ("3", b)):
        if x is None:
            continue
        m = V.messen_signal(list(x), SR, name)
        z = V.zeile(m).split("|")
        print("| %s | %s |%s" % (name, tag, "|".join(z[2:])))
