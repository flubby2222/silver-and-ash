#!/usr/bin/env python3
"""Film zur Runde 3 von #1523 (hoerprobe-gittertuer-r3.mp4): neu A aus Runde 2, dann A1 und A2, je zweimal.

Aufbau, Einblendungen und Ton wie ../runde-2/film.py.
    python design/proben/audio/prop-klang2-1523/runde-3/film.py
"""
import importlib.util
import sys
from pathlib import Path

sys.dont_write_bytecode = True
HERE = Path(__file__).resolve().parent
R2 = HERE.parent / "runde-2"
spec = importlib.util.spec_from_file_location("film_r2", R2 / "film.py")
Z = importlib.util.module_from_spec(spec)
spec.loader.exec_module(Z)
F = Z.F

# (Name, Titel, Unterzeile, Farbe, Schloss, Schwung)
TUER = [("neu A", "Vergleich: neu A aus Runde 2", "angenommene Richtung, Quietschen noch hell und unruhig", F.GRAU,
         R2 / "gitter-schloss-a.wav", R2 / "gitter-schwung-a.wav"),
        ("A1", "Fassung A1  -  Länge wie bisher", "Quietschen dumpfer und gleichmäßiger", F.BLAU,
         HERE / "gitter-schloss.wav", HERE / "gitter-schwung-a1.wav"),
        ("A2", "Fassung A2  -  deutlich länger", "wie A1, das Quietschen dauert doppelt so lang", F.ROT,
         HERE / "gitter-schloss.wav", HERE / "gitter-schwung-a2.wav")]


def segmente():
    out = []
    for nr, (name, titel, unter, farbe, schloss, schwung) in enumerate(TUER, 1):
        k = F.karte(f"t{nr}", "b_tuer.png", titel, unter, "Gittertür, jede Fassung zweimal  |  Issue #1523, Runde 3",
                    farbe)
        a, b = F.lese(schloss), F.lese(schwung)
        teile = []
        for durchgang in (1, 2):
            teile.append((f"{name} Schloss ({durchgang}.)", f"{durchgang}. Mal: aufschließen", a,
                          0.0 if durchgang == 1 else Z.NOCHMAL))
            teile.append((f"{name} Schwung ({durchgang}.)", f"{durchgang}. Mal: aufschwingen", b, Z.ZWISCHEN))
        out.append((k, teile))
    return out


Z.HERE = HERE
Z.ZIEL = HERE / "hoerprobe-gittertuer-r3.mp4"
Z.segmente = segmente
F.TMP = F.REPO / "tmp" / "prop-klang2" / "film-r3"

if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    Z.main()
